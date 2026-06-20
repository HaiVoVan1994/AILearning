using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QuyTrinhAI.AI.Prompts;
using QuyTrinhAI.Core.DTOs;
using QuyTrinhAI.Core.Interfaces;
using QuyTrinhAI.Core.Models;
using QuyTrinhAI.Infrastructure.Data;

namespace QuyTrinhAI.AI.Services;

// Pattern 6 — Multi-agent orchestration via Task.WhenAll.
//
// Three specialist agents run in parallel, each isolated in its own service scope.
// KEY INSIGHT: DbContext is not thread-safe — parallel agents MUST NOT share one instance.
//              IServiceScopeFactory creates independent scopes so each agent gets
//              its own DbContext, embedding service, and LLM client.
//
// Fan-out:  orchestrator starts 3 Tasks concurrently (Task.WhenAll)
// Fan-in:   all results arrive when WhenAll completes → synthesis LLM call → streaming narrative
//
// Agent roles:
//   contract  — recalls memory entries for vendor's linked contracts
//   invoice   — pure C# DB query: mismatch rate, disputes, spend (no AI needed)
//   search    — cosine search across all user documents for vendor-related risk signals
public class VendorRiskService(IServiceScopeFactory scopeFactory, ITenantContext tenantContext)
{
    private const string Module = "vendor-risk";

    public async IAsyncEnumerable<object> RunAsync(
        Guid vendorId,
        string vendorName,
        string userId,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        yield return new VendorRiskStepEvent("start", "all",
            $"Running 3 agents in parallel for '{vendorName}'...");

        // Each agent gets its own scope — DbContext is NOT thread-safe under concurrent use.
        // Without isolated scopes, parallel EF Core queries on the same DbContext throw.
        // TenantContext is populated per-scope because middleware only runs on the request scope.
        // We capture tenantId here (request scope) and seed each child scope's TenantContext.
        var tenantId = tenantContext.TenantId;

        using var contractScope = scopeFactory.CreateScope();
        using var invoiceScope  = scopeFactory.CreateScope();
        using var searchScope   = scopeFactory.CreateScope();

        SeedTenantContext(contractScope.ServiceProvider, tenantId, userId);
        SeedTenantContext(invoiceScope.ServiceProvider,  tenantId, userId);
        SeedTenantContext(searchScope.ServiceProvider,   tenantId, userId);

        // Fan-out: all three agents start concurrently. No agent waits for another.
        var contractTask = ContractAgentAsync(contractScope.ServiceProvider, vendorId, vendorName, userId, ct);
        var invoiceTask  = InvoiceAgentAsync(invoiceScope.ServiceProvider, vendorId, ct);
        var searchTask   = SearchAgentAsync(searchScope.ServiceProvider, vendorName, tenantId, ct);

        // Fan-in: block until ALL three agents are done.
        await Task.WhenAll(contractTask, invoiceTask, searchTask);

        var (contractContent, contractStatus) = contractTask.Result;
        var (invoiceContent,  invoiceStatus)  = invoiceTask.Result;
        var (searchContent,   searchStatus)   = searchTask.Result;

        yield return new VendorRiskStepEvent("agent_done", "contract", contractStatus);
        yield return new VendorRiskStepEvent("agent_done", "invoice",  invoiceStatus);
        yield return new VendorRiskStepEvent("agent_done", "search",   searchStatus);
        yield return new VendorRiskStepEvent("synthesis",  "orchestrator", "Synthesizing risk score...");

        // Structured synthesis: one CompleteAsync call → parse JSON { riskScore, riskLevel, riskFactors }
        // Separate from the streaming narrative so the UI can show the score badge immediately.
        using var synthScope = scopeFactory.CreateScope();
        SeedTenantContext(synthScope.ServiceProvider, tenantId, userId);
        var llm = synthScope.ServiceProvider.GetRequiredService<ILlmService>();

        var scoreJson = await llm.CompleteAsync(
            VendorRiskPrompt.SynthesisSystem,
            VendorRiskPrompt.BuildSynthesisUser(vendorName, contractContent, invoiceContent, searchContent),
            userId, Module, ct);

        var (score, level, factors) = ParseRiskScore(scoreJson);
        yield return new VendorRiskResultEvent(score, level, factors);

        // Streaming narrative: token-by-token prose analysis after the structured score.
        // Same pattern as Chat/ContractQA — StreamWithSystemPromptAsync → SSE tokens.
        var narrativeUser = VendorRiskPrompt.BuildNarrativeUser(
            vendorName, contractContent, invoiceContent, searchContent, level, score, factors);

        await foreach (var evt in llm.StreamWithSystemPromptAsync(
            VendorRiskPrompt.NarrativeSystem, narrativeUser, userId, Module, ct))
        {
            yield return evt;
        }
    }

    // Agent 1: Contract — recalls memory entries linked to this vendor's contracts.
    // Uses hybrid BM25+cosine search via MemoryService; filters results to vendor-owned docs.
    private static async Task<(string Content, string Status)> ContractAgentAsync(
        IServiceProvider sp, Guid vendorId, string vendorName, string userId, CancellationToken ct)
    {
        var db            = sp.GetRequiredService<AppDbContext>();
        var memoryService = sp.GetRequiredService<IMemoryService>();

        var vendorDocIds = await db.Documents
            .Where(d => d.VendorId == vendorId)
            .Select(d => d.Id)
            .ToListAsync(ct);

        if (vendorDocIds.Count == 0)
            return ("No contracts are linked to this vendor.", "No contracts found");

        var memories = await memoryService.RecallAsync(
            userId, $"{vendorName} contract obligations risk penalty breach", topK: 10, ct: ct);

        var vendorMemories = memories
            .Where(m => m.Entry.SourceDocumentId.HasValue
                     && vendorDocIds.Contains(m.Entry.SourceDocumentId.Value))
            .ToList();

        if (vendorMemories.Count == 0)
            return (
                $"{vendorDocIds.Count} contract(s) found but no memory entries extracted. Upload contracts via the Contracts module to enable memory recall.",
                $"{vendorDocIds.Count} contracts, no memory extracted");

        var content = string.Join("\n", vendorMemories.Select(m =>
            $"- [{m.Entry.SourceDocumentName ?? "contract"}] {m.Entry.Content}"));

        return (content, $"{vendorDocIds.Count} contract(s), {vendorMemories.Count} key terms recalled");
    }

    // Agent 2: Invoice History — pure C#, zero AI calls.
    // Computes mismatch rate, dispute count, and spend directly from the DB.
    private static async Task<(string Content, string Status)> InvoiceAgentAsync(
        IServiceProvider sp, Guid vendorId, CancellationToken ct)
    {
        var db = sp.GetRequiredService<AppDbContext>();

        var invoices = await db.ProcurementInvoices
            .Where(i => i.VendorId == vendorId)
            .ToListAsync(ct);

        if (invoices.Count == 0)
            return ("No invoices on record for this vendor.", "No invoices found");

        var total        = invoices.Count;
        var mismatches   = invoices.Count(i => i.Status == "mismatch");
        var disputed     = invoices.Count(i => i.Status == "disputed");
        var approved     = invoices.Count(i => i.Status == "approved");
        var totalAmount  = invoices.Where(i => i.Status == "approved").Sum(i => i.TotalAmount);
        var mismatchPct  = total > 0 ? mismatches * 100 / total : 0;

        var content = $"""
            Total invoices: {total}
            Approved: {approved}
            Mismatches: {mismatches} ({mismatchPct}% rate)
            Disputed: {disputed}
            Total approved spend: {totalAmount:C}
            """;

        return (content, $"{total} invoices — {mismatches} mismatches ({mismatchPct}%), {disputed} disputed");
    }

    // Agent 3: Document Search — cosine search across ALL tenant documents for risk signals.
    // Finds vendor mentions in documents beyond vendor-linked contracts (e.g. audit reports).
    private static async Task<(string Content, string Status)> SearchAgentAsync(
        IServiceProvider sp, string vendorName, Guid tenantId, CancellationToken ct)
    {
        var db               = sp.GetRequiredService<AppDbContext>();
        var embeddingService = sp.GetRequiredService<IEmbeddingService>();

        var queryEmbedding = await embeddingService.EmbedAsync(
            $"{vendorName} risk compliance dispute penalty breach late delivery", ct);

        var docLookup = await db.Documents
            .Where(d => d.TenantId == tenantId)
            .ToDictionaryAsync(d => d.Id, d => d.FileName, ct);

        if (docLookup.Count == 0)
            return ("No documents available for risk signal search.", "No documents indexed");

        var chunks = await db.DocumentChunks
            .Where(c => docLookup.Keys.Contains(c.DocumentId))
            .ToListAsync(ct);

        if (chunks.Count == 0)
            return ("No searchable content found in documents.", "No content indexed");

        var top = chunks
            .Select(c => (chunk: c, score: CosineSimilarity(c.Embedding, queryEmbedding)))
            .OrderByDescending(x => x.score)
            .Take(3)
            .Where(x => x.score > 0.2f)
            .ToList();

        if (top.Count == 0)
            return ("No significant risk signals found in documents.", "No risk signals detected");

        var content = string.Join("\n\n", top.Select(x =>
            $"[{docLookup.GetValueOrDefault(x.chunk.DocumentId, "Unknown")}]\n{x.chunk.Content.Trim()}"));

        return (content, $"{top.Count} relevant document excerpt(s) found");
    }

    // Seed a child scope's TenantContext so services resolved from it see the correct tenant/user.
    // Middleware only runs on the request scope; child scopes created by IServiceScopeFactory start empty.
    private static void SeedTenantContext(IServiceProvider sp, Guid tenantId, string userId)
    {
        var tc = sp.GetRequiredService<ITenantContext>();
        if (tc is QuyTrinhAI.Core.TenantContext mutable)
        {
            mutable.TenantId = tenantId;
            mutable.UserId = userId;
        }
    }

    private static (int Score, string Level, string[] Factors) ParseRiskScore(string raw)
    {
        var extracted = JsonExtractor.TryExtract(raw);
        if (extracted is null)
            return (50, "medium", ["Unable to parse risk assessment — defaulting to medium"]);

        try
        {
            using var doc = JsonDocument.Parse(extracted);
            var root = doc.RootElement;

            var score = root.TryGetProperty("riskScore", out var s) ? Math.Clamp(s.GetInt32(), 0, 100) : 50;

            var level = root.TryGetProperty("riskLevel", out var l) ? l.GetString() ?? "medium" : "medium";
            if (!new[] { "low", "medium", "high", "critical" }.Contains(level)) level = "medium";

            var factors = root.TryGetProperty("riskFactors", out var f) && f.ValueKind == JsonValueKind.Array
                ? f.EnumerateArray().Select(e => e.GetString() ?? "").Where(x => x.Length > 0).ToArray()
                : ["No specific risk factors identified"];

            return (score, level, factors);
        }
        catch
        {
            return (50, "medium", ["Risk assessment parsing failed"]);
        }
    }

    private static float CosineSimilarity(float[] a, float[] b)
    {
        var dot = 0f; var magA = 0f; var magB = 0f;
        for (var i = 0; i < a.Length; i++) { dot += a[i] * b[i]; magA += a[i] * a[i]; magB += b[i] * b[i]; }
        return dot / (MathF.Sqrt(magA) * MathF.Sqrt(magB) + 1e-10f);
    }
}
