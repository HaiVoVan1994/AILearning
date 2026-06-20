using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QuyTrinhAI.Core.DTOs;
using QuyTrinhAI.Core.Models;
using QuyTrinhAI.Infrastructure.Data;

// ─── Config ──────────────────────────────────────────────────────────────────

const string ApiBaseUrl    = "http://localhost:5000";
const string OllamaBaseUrl = "http://localhost:11434";
const string JudgeModel    = "llama3.1";
const string Module        = "kpi";
const string PromptVersion = "v1";

var jsonOpts = new JsonSerializerOptions(JsonSerializerDefaults.Web);

// ─── Load .env.local for DB connection ───────────────────────────────────────

var envPath = FindEnvFile();
if (envPath is not null)
{
    foreach (var line in File.ReadAllLines(envPath))
    {
        var parts = line.Split('=', 2);
        if (parts.Length == 2 && !parts[0].StartsWith('#'))
            Environment.SetEnvironmentVariable(parts[0].Trim(), parts[1].Trim());
    }
}

var databaseUrl = Environment.GetEnvironmentVariable("DATABASE_URL")
    ?? throw new InvalidOperationException("DATABASE_URL not found. Ensure .env.local exists with DATABASE_URL set.");

var connString = ConvertPostgresUrl(databaseUrl);

// ─── Load golden test cases ───────────────────────────────────────────────────

var evalFilePath = Path.GetFullPath(
    Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "..", "evals", "kpi.eval.json"));

if (!File.Exists(evalFilePath))
    throw new FileNotFoundException($"Golden eval file not found at: {evalFilePath}");

var goldens = JsonSerializer.Deserialize<List<EvalCase>>(
    await File.ReadAllTextAsync(evalFilePath), jsonOpts)
    ?? throw new InvalidOperationException("Failed to parse kpi.eval.json");

Console.WriteLine($"Loaded {goldens.Count} test cases from kpi.eval.json");
Console.WriteLine(new string('─', 70));

// ─── HTTP clients ─────────────────────────────────────────────────────────────

using var apiClient    = new HttpClient { BaseAddress = new Uri(ApiBaseUrl) };
using var ollamaClient = new HttpClient { BaseAddress = new Uri(OllamaBaseUrl) };

// ─── DB context ───────────────────────────────────────────────────────────────

var dbOptions = new DbContextOptionsBuilder<AppDbContext>()
    .UseNpgsql(connString)
    .Options;

// ─── Run evals ────────────────────────────────────────────────────────────────

var runId   = Guid.NewGuid().ToString("N")[..8];
var results = new List<EvalResultSummary>();

foreach (var golden in goldens)
{
    Console.Write($"  [{golden.Id}] {golden.Description[..Math.Min(50, golden.Description.Length)]} ... ");

    EvalResultSummary summary;
    try
    {
        summary = await RunCaseAsync(golden, runId);
    }
    catch (Exception ex)
    {
        summary = new EvalResultSummary(golden.Id, golden.Description, false, 0, 0,
            $"Exception: {ex.Message}");
    }

    results.Add(summary);

    var icon  = summary.Passed ? "PASS" : "FAIL";
    var color = summary.Passed ? ConsoleColor.Green : ConsoleColor.Red;
    Console.ForegroundColor = color;
    Console.Write($"[{icon}]");
    Console.ResetColor();
    Console.WriteLine($"  det={summary.DeterministicScore}/100  judge={summary.JudgeScore}/100");

    if (!summary.Passed && summary.FailureReason is not null)
        Console.WriteLine($"         Reason: {summary.FailureReason}");
}

// ─── Summary ──────────────────────────────────────────────────────────────────

Console.WriteLine(new string('─', 70));
var passed   = results.Count(r => r.Passed);
var total    = results.Count;
var avgJudge = results.Average(r => r.JudgeScore);

Console.WriteLine($"Result: {passed}/{total} passed  |  avg judge score: {avgJudge:F1}/100  |  run: {runId}");

// ─── Helpers (non-static so they can access outer variables) ─────────────────

async Task<EvalResultSummary> RunCaseAsync(EvalCase golden, string runId)
{
    // 1. Call the live API
    var response = await apiClient.PostAsJsonAsync("/api/kpi/evaluate", golden.Input, jsonOpts);
    if (!response.IsSuccessStatusCode)
    {
        var err = await response.Content.ReadAsStringAsync();
        return new EvalResultSummary(golden.Id, golden.Description, false, 0, 0,
            $"API returned {(int)response.StatusCode}: {err[..Math.Min(200, err.Length)]}");
    }

    var result = await response.Content.ReadFromJsonAsync<KpiEvaluationResult>(jsonOpts)
        ?? throw new InvalidOperationException("API returned null result.");

    // 2. Deterministic checks
    var failures = new List<string>();

    if (result.Rating != golden.Expected.Rating)
        failures.Add($"rating={result.Rating} (expected {golden.Expected.Rating})");

    if (result.OverallScore < golden.Expected.OverallScoreMin || result.OverallScore > golden.Expected.OverallScoreMax)
        failures.Add($"overallScore={result.OverallScore} (expected [{golden.Expected.OverallScoreMin},{golden.Expected.OverallScoreMax}])");

    var deterministicScore = failures.Count == 0 ? 100 : 0;

    // 3. LLM-as-judge for recommendations
    var judgeResult = await RunJudgeAsync(result, golden.Expected.JudgeQuestion);

    // 4. Overall pass = deterministic checks passed AND judge score >= 60.
    // Use the numeric score (C# decision), not the LLM boolean — the judge sometimes
    // returns pass=false with score>=60, which is inconsistent.
    var judgePass     = judgeResult.Score >= 60;
    var passed        = failures.Count == 0 && judgePass;
    var failureReason = failures.Count > 0
        ? string.Join("; ", failures) + (judgePass ? "" : $"; judge: {judgeResult.Reason}")
        : judgePass ? null : $"judge: {judgeResult.Reason}";

    // 5. Save to DB
    await using var db = new AppDbContext(dbOptions);
    db.EvalResults.Add(new EvalResult
    {
        Module             = Module,
        RunId              = runId,
        CaseId             = golden.Id,
        Description        = golden.Description,
        Passed             = passed,
        DeterministicScore = deterministicScore,
        JudgeScore         = judgeResult.Score,
        FailureReason      = failureReason,
        Model              = JudgeModel,
        PromptVersion      = PromptVersion,
    });
    await db.SaveChangesAsync();

    return new EvalResultSummary(golden.Id, golden.Description, passed,
        deterministicScore, judgeResult.Score, failureReason);
}

async Task<JudgeVerdict> RunJudgeAsync(KpiEvaluationResult result, string judgeQuestion)
{
    var recList = string.Join("\n",
        (result.Recommendations ?? []).Select((r, i) => $"{i + 1}. {r}"));

    // $$""" — double-dollar raw string: {{expr}} is interpolation, single { is literal
    var userMessage = $$"""
        Evaluate the following AI-generated KPI recommendations.

        Employee: {{result.EmployeeName}}
        Period: {{result.Period}}
        Rating: {{result.Rating}}
        Overall Score: {{result.OverallScore}}/100

        Recommendations from the AI:
        {{recList}}

        Evaluation question: {{judgeQuestion}}

        Score the recommendations 0-100 where:
        - 80-100: Specific, actionable, clearly appropriate for this performance level
        - 60-79: Reasonable but somewhat generic
        - 40-59: Vague or only partially relevant
        - 0-39: Inappropriate, contradictory, or nonsensical

        Return JSON with this exact shape:
        {"pass": true or false, "score": integer 0-100, "reason": "one sentence"}

        "pass" is true when score >= 60. Respond ONLY with JSON.
        """;

    var body = new
    {
        model    = JudgeModel,
        messages = new[]
        {
            new { role = "system", content = "You are an AI output evaluator. Respond ONLY with valid JSON." },
            new { role = "user",   content = userMessage },
        },
        stream = false,
    };

    var req = new HttpRequestMessage(HttpMethod.Post, "/api/chat")
    {
        Content = new StringContent(
            JsonSerializer.Serialize(body, jsonOpts), Encoding.UTF8, "application/json")
    };

    var response = await ollamaClient.SendAsync(req);
    var json     = await response.Content.ReadAsStringAsync();

    using var doc    = JsonDocument.Parse(json);
    var content = doc.RootElement
        .GetProperty("message")
        .GetProperty("content")
        .GetString() ?? "{}";

    content = content.Trim();
    if (content.StartsWith("```"))
    {
        var start = content.IndexOf('\n') + 1;
        var end   = content.LastIndexOf("```");
        if (end > start) content = content[start..end].Trim();
    }

    try
    {
        using var verdictDoc = JsonDocument.Parse(content);
        var root   = verdictDoc.RootElement;
        var pass   = root.GetProperty("pass").GetBoolean();
        var score  = root.GetProperty("score").GetInt32();
        var reason = root.GetProperty("reason").GetString() ?? "";
        return new JudgeVerdict(pass, score, reason);
    }
    catch
    {
        return new JudgeVerdict(false, 0,
            $"Judge returned unparseable output: {content[..Math.Min(100, content.Length)]}");
    }
}

string? FindEnvFile()
{
    var dir = Directory.GetCurrentDirectory();
    for (var i = 0; i < 6; i++)
    {
        var candidate = Path.Combine(dir, ".env.local");
        if (File.Exists(candidate)) return candidate;
        var parent = Directory.GetParent(dir);
        if (parent is null) break;
        dir = parent.FullName;
    }
    return null;
}

string ConvertPostgresUrl(string url)
{
    var uri      = new Uri(url.Replace("postgres://", "postgresql://"));
    var userInfo = uri.UserInfo.Split(':');
    var user     = userInfo[0];
    var password = userInfo.Length > 1 ? userInfo[1] : "";
    var db       = uri.AbsolutePath.TrimStart('/');
    var port     = uri.Port > 0 ? uri.Port : 5432;
    return $"Host={uri.Host};Port={port};Database={db};Username={user};Password={password};";
}

// ─── Types ────────────────────────────────────────────────────────────────────

record EvalCase(
    string Id,
    string Description,
    KpiEvaluationRequest Input,
    ExpectedResult Expected);

record ExpectedResult(
    string Rating,
    int OverallScoreMin,
    int OverallScoreMax,
    string JudgeQuestion);

record JudgeVerdict(bool Pass, int Score, string Reason);

record EvalResultSummary(
    string CaseId,
    string Description,
    bool Passed,
    int DeterministicScore,
    int JudgeScore,
    string? FailureReason);
