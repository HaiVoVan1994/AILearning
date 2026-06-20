using System.Text.Json;
using QuyTrinhAI.AI.Prompts;
using QuyTrinhAI.AI.Tools;
using QuyTrinhAI.Core.DTOs;
using QuyTrinhAI.Core.Interfaces;

namespace QuyTrinhAI.AI.Services;

public class KpiEvaluationService(ILlmService llm)
{
    private const int MaxRetries = 2;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    public async Task<KpiEvaluationResult> EvaluateAsync(
        KpiEvaluationRequest request, string userId, CancellationToken ct = default)
    {
        // Step 1: Compute all numeric values deterministically in C# — never trust the LLM for math.
        var kpiData = request.Kpis.Select(k =>
        {
            var target = k.Target == 0 ? 1.0 : k.Target; // guard /0
            var pct = (int)Math.Round(k.Actual / target * 100.0);
            var status = pct >= 110 ? "Exceeded Target"
                       : pct >= 85  ? "Met Target"
                       : "Below Target";
            return (k.Name, k.Target, k.Actual, k.Unit, AchievementPercent: pct, Status: status);
        }).ToList();

        var avgAchievement = request.Kpis.Count == 0 ? 0.0
            : request.Kpis.Average(k => k.Target == 0 ? 0.0 : k.Actual / k.Target * 100.0);
        var overallScore = (int)Math.Min(Math.Round(avgAchievement), 100);
        var rating = avgAchievement >= 110 ? "Excellent"
                   : avgAchievement >= 85  ? "Good"
                   : avgAchievement >= 70  ? "Needs Improvement"
                   : "Unsatisfactory";

        // Step 2: Ask LLM only for prose — it receives the computed scores so it can be specific.
        var userMessage = KpiEvaluationPrompt.BuildProseUserMessage(request, overallScore, rating, kpiData);
        KpiLlmProse? prose = null;

        for (var attempt = 0; attempt <= MaxRetries; attempt++)
        {
            var raw = await llm.CompleteAsync(KpiEvaluationPrompt.ProseSystem, userMessage, userId, "kpi-evaluation", ct);
            var extracted = JsonExtractor.TryExtract(raw);

            if (extracted is null)
            {
                if (attempt == MaxRetries)
                    throw new InvalidOperationException(
                        $"AI returned non-JSON after {MaxRetries + 1} attempts. Raw: {raw[..Math.Min(300, raw.Length)]}");
                continue;
            }

            try
            {
                prose = JsonSerializer.Deserialize<KpiLlmProse>(extracted, JsonOpts);
                if (prose is not null) break;
            }
            catch (JsonException) when (attempt < MaxRetries) { continue; }
        }

        if (prose is null)
            throw new InvalidOperationException("KPI evaluation failed after retries.");

        // Step 3: Merge deterministic numbers with LLM prose.
        var kpiResults = kpiData.Select(k =>
        {
            var comment = prose.KpiResults?
                .FirstOrDefault(r => string.Equals(r.Name, k.Name, StringComparison.OrdinalIgnoreCase))
                ?.Comment ?? "";
            return new KpiResult(k.Name, k.Target, k.Actual, k.AchievementPercent, k.Status, comment);
        }).ToList();

        return new KpiEvaluationResult(
            request.EmployeeName, request.Period,
            overallScore, rating,
            prose.Summary ?? "",
            kpiResults,
            prose.Recommendations ?? []);
    }

    // Internal DTOs for the prose-only LLM response.
    private record KpiLlmProse(string? Summary, List<KpiLlmItem>? KpiResults, List<string>? Recommendations);
    private record KpiLlmItem(string Name, string? Comment);

    // Tool-use version: the LLM calls calculate_kpi_score for each KPI instead of
    // computing percentages itself. C# math is precise; the LLM only does reasoning.
    //
    // Flow:
    //   LLM call 1 → model requests calculate_kpi_score for each KPI
    //   C# executes KpiCalculator.Execute() for each call (deterministic)
    //   LLM call 2 → model receives results, writes the final JSON report
    public async Task<KpiEvaluationResult> EvaluateWithToolsAsync(
        KpiEvaluationRequest request, string userId, CancellationToken ct = default)
    {
        var tools = new[] { KpiCalculator.Definition };
        var userMessage = KpiEvaluationPrompt.BuildUserMessage(request);

        var raw = await llm.CompleteWithToolsAsync(
            systemPrompt: KpiToolUsePrompt.System,
            userMessage: userMessage,
            tools: tools,
            toolExecutor: (name, args) => Task.FromResult(
                name == "calculate_kpi_score"
                    ? KpiCalculator.Execute(args)
                    : JsonSerializer.Serialize(new { error = $"Unknown tool: {name}" })),
            userId: userId,
            module: "kpi-evaluation-tools",
            ct: ct);

        var extracted = JsonExtractor.TryExtract(raw) ?? raw;
        return JsonSerializer.Deserialize<KpiEvaluationResult>(extracted, JsonOpts)
            ?? throw new InvalidOperationException("Failed to deserialize KPI result from tool-aware evaluation.");
    }
}
