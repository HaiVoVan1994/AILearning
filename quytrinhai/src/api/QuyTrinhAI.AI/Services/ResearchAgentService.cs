using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using QuyTrinhAI.AI.Prompts;
using QuyTrinhAI.Core.DTOs;
using QuyTrinhAI.Core.Interfaces;
using QuyTrinhAI.Core.Models;
using QuyTrinhAI.Infrastructure.Data;

namespace QuyTrinhAI.AI.Services;

// Pattern 8 — ReAct agent loop (Reason + Act + Observe).
//
// Each iteration:
//   1. Call LLM with system prompt + question + scratchpad so far → get Thought + Action
//   2. Parse the Action and execute the corresponding tool (C# code, not LLM)
//   3. Append Observation to scratchpad
//   4. Repeat until the model emits FINAL_ANSWER: or MaxIterations is reached
//
// Why CompleteAsync (not streaming) per step:
//   We need the full model output to detect "Action:" before deciding what to execute.
//   Steps appear one at a time in the UI, which is clear and natural for an agent.
public class ResearchAgentService(
    ILlmService llm,
    IMemoryService memoryService,
    IEmbeddingService embeddingService,
    AppDbContext db,
    ITenantContext tenantContext)
{
    private const int MaxIterations = 8;

    public async IAsyncEnumerable<object> RunAsync(
        string question,
        string userId,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        var scratchpad = new StringBuilder();

        for (var iteration = 0; iteration < MaxIterations; iteration++)
        {
            ct.ThrowIfCancellationRequested();

            var userMessage = ResearchAgentPrompt.BuildUser(question, scratchpad.ToString());
            var output = await llm.CompleteAsync(
                ResearchAgentPrompt.System, userMessage, userId, "research", ct);

            // FINAL_ANSWER: takes priority — model is done reasoning
            if (TryExtractFinalAnswer(output, out var finalAnswer))
            {
                var thought = ExtractThought(output);
                if (!string.IsNullOrWhiteSpace(thought))
                    yield return new ResearchStepEvent("thought", thought);

                yield return new ResearchStepEvent("finalAnswer", finalAnswer!);
                yield return new DoneEvent(new UsageInfo(0, 0, "llama3.1"));
                yield break;
            }

            // Emit the thought so the UI shows reasoning in real time
            var thoughtText = ExtractThought(output);
            if (!string.IsNullOrWhiteSpace(thoughtText))
                yield return new ResearchStepEvent("thought", thoughtText);

            // Parse Action + Action Input lines
            if (TryParseAction(output, out var tool, out var actionInput))
            {
                yield return new ResearchStepEvent("action", $"{tool}: {actionInput}", tool, actionInput);

                var observation = await ExecuteToolAsync(tool!, actionInput!, userId, ct);

                // Append this full iteration to the scratchpad for the next LLM call
                scratchpad.AppendLine(output.TrimEnd());
                scratchpad.AppendLine($"Observation: {observation}");

                yield return new ResearchStepEvent("observation", observation);
            }
            else
            {
                // Model didn't follow the format — add its output to scratchpad and continue
                scratchpad.AppendLine(output.TrimEnd());
            }
        }

        yield return new ErrorEvent(
            $"Research agent reached the step limit ({MaxIterations} steps) without a final answer. Try a more specific question.");
    }

    // --- Tool execution ---

    private Task<string> ExecuteToolAsync(string tool, string input, string userId, CancellationToken ct) =>
        tool switch
        {
            "search_documents" => SearchDocumentsAsync(input, userId, ct),
            "recall_memory"    => RecallMemoryAsync(input, userId, ct),
            "calculate"        => Task.FromResult(Calculate(input)),
            _ => Task.FromResult(
                $"Unknown tool '{tool}'. Available tools: search_documents, recall_memory, calculate")
        };

    private async Task<string> SearchDocumentsAsync(string query, string userId, CancellationToken ct)
    {
        var queryEmbedding = await embeddingService.EmbedAsync(query, ct);

        var docs = await db.Documents.Where(d => d.TenantId == tenantContext.TenantId).ToListAsync(ct);
        if (docs.Count == 0)
            return "No documents found. Ask the user to upload documents first.";

        var docNames = docs.ToDictionary(d => d.Id, d => d.FileName);
        var docIds = docNames.Keys.ToList();

        var chunks = await db.DocumentChunks
            .Where(c => docIds.Contains(c.DocumentId))
            .ToListAsync(ct);

        if (chunks.Count == 0)
            return "Documents exist but have no searchable content.";

        var top = chunks
            .Select(c => (chunk: c, score: CosineSimilarity(c.Embedding, queryEmbedding)))
            .OrderByDescending(x => x.score)
            .Take(3)
            .ToList();

        return string.Join("\n\n---\n\n", top.Select(x =>
            $"[Source: {docNames.GetValueOrDefault(x.chunk.DocumentId, "Unknown")}]\n{x.chunk.Content}"));
    }

    private async Task<string> RecallMemoryAsync(string query, string userId, CancellationToken ct)
    {
        var memories = await memoryService.RecallAsync(userId, query, topK: 5, minSimilarity: 0.2f, ct);
        if (memories.Count == 0)
            return "No relevant facts found. Try uploading and processing contracts first.";

        return string.Join("\n", memories.Select((m, i) =>
            $"{i + 1}. [{m.Entry.SourceDocumentName ?? "unknown"}] {m.Entry.Content}"));
    }

    private static string Calculate(string expression)
    {
        try
        {
            var result = new System.Data.DataTable().Compute(expression.Trim(), null);
            return $"Result: {result}";
        }
        catch (Exception ex)
        {
            return $"Calculation error: {ex.Message}. Try a simpler expression like '1500 * 0.05'.";
        }
    }

    // --- Output parsing ---

    private static readonly Regex ActionRegex =
        new(@"Action:\s*(\S+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex ActionInputRegex =
        new(@"Action Input:\s*(.+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex ThoughtRegex =
        new(@"Thought:\s*(.+?)(?=\n(?:Action|FINAL_ANSWER)|$)",
            RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

    private static readonly Regex FinalAnswerRegex =
        new(@"FINAL_ANSWER:\s*(.+)",
            RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

    private static bool TryParseAction(string output, out string? tool, out string? input)
    {
        tool = null; input = null;
        var actionMatch = ActionRegex.Match(output);
        var inputMatch = ActionInputRegex.Match(output);
        if (!actionMatch.Success || !inputMatch.Success) return false;

        // Normalise tool name: lowercase, spaces → underscores
        tool = actionMatch.Groups[1].Value.Trim().ToLowerInvariant()
            .Replace(" ", "_").Replace("-", "_");
        input = inputMatch.Groups[1].Value.Trim();
        return !string.IsNullOrWhiteSpace(tool) && !string.IsNullOrWhiteSpace(input);
    }

    private static string ExtractThought(string output)
    {
        var match = ThoughtRegex.Match(output);
        return match.Success ? match.Groups[1].Value.Trim() : "";
    }

    private static bool TryExtractFinalAnswer(string output, out string? answer)
    {
        var match = FinalAnswerRegex.Match(output);
        if (match.Success) { answer = match.Groups[1].Value.Trim(); return true; }
        answer = null;
        return false;
    }

    private static float CosineSimilarity(float[] a, float[] b)
    {
        var dot = 0f; var magA = 0f; var magB = 0f;
        for (var i = 0; i < a.Length; i++) { dot += a[i] * b[i]; magA += a[i] * a[i]; magB += b[i] * b[i]; }
        return dot / (MathF.Sqrt(magA) * MathF.Sqrt(magB) + 1e-10f);
    }
}
