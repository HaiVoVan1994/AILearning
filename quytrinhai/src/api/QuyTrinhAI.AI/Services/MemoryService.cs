using Microsoft.EntityFrameworkCore;
using QuyTrinhAI.Core.Interfaces;
using QuyTrinhAI.Core.Models;
using QuyTrinhAI.Infrastructure.Data;

// MemoryRecallResult is defined in QuyTrinhAI.Core.Interfaces — no extra using needed.

namespace QuyTrinhAI.AI.Services;

// Stores and retrieves semantic memories for a user.
// Same embedding + cosine similarity approach as DocumentService,
// but scoped to the user (not a document) and persists across sessions.
public class MemoryService(AppDbContext db, IEmbeddingService embeddingService, ITenantContext tenantContext) : IMemoryService
{
    public async Task RememberAsync(
        string userId,
        string content,
        Guid? sourceDocumentId,
        string? sourceDocumentName,
        CancellationToken ct = default)
    {
        var embedding = await embeddingService.EmbedAsync(content, ct);
        db.MemoryEntries.Add(new MemoryEntry
        {
            TenantId = tenantContext.TenantId,
            UserId = userId,
            Content = content,
            Embedding = embedding,
            SourceDocumentId = sourceDocumentId,
            SourceDocumentName = sourceDocumentName,
        });
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<MemoryRecallResult>> RecallAsync(
        string userId,
        string query,
        int topK = 5,
        float minSimilarity = 0.25f,
        CancellationToken ct = default)
    {
        var queryEmbedding = await embeddingService.EmbedAsync(query, ct);

        var entries = await db.MemoryEntries
            .Where(m => m.TenantId == tenantContext.TenantId)
            .ToListAsync(ct);

        if (entries.Count == 0)
            return [];

        // Semantic signal: cosine similarity on embeddings
        var semanticScores = entries.Select(m => CosineSimilarity(m.Embedding, queryEmbedding)).ToArray();

        // Keyword signal: BM25 over raw content text, normalized to [0, 1]
        var bm25Raw    = BM25Scorer.Score(entries.Select(e => e.Content).ToList(), query);
        var bm25Max    = bm25Raw.Max();
        var bm25Scores = bm25Max > 0f
            ? bm25Raw.Select(s => s / bm25Max).ToArray()
            : bm25Raw;

        // Hybrid blend: semantic carries more weight but keyword catches exact legal terms
        // that embeddings smear (clause numbers, percentages, defined terms)
        const float SemanticWeight = 0.6f;
        const float KeywordWeight  = 0.4f;

        return entries
            .Select((m, i) =>
            {
                var hybrid = SemanticWeight * semanticScores[i] + KeywordWeight * bm25Scores[i];
                return new MemoryRecallResult(m, hybrid);
            })
            .Where(r => r.Similarity >= minSimilarity)
            .OrderByDescending(r => r.Similarity)
            .Take(topK)
            .ToList();
    }

    public async Task<IReadOnlyList<MemoryEntry>> GetAllAsync(string userId, CancellationToken ct = default) =>
        await db.MemoryEntries
            .Where(m => m.TenantId == tenantContext.TenantId)
            .OrderByDescending(m => m.CreatedAt)
            .ToListAsync(ct);

    private static float CosineSimilarity(float[] a, float[] b)
    {
        var dot = 0f;
        var magA = 0f;
        var magB = 0f;
        for (var i = 0; i < a.Length; i++)
        {
            dot += a[i] * b[i];
            magA += a[i] * a[i];
            magB += b[i] * b[i];
        }
        return dot / (MathF.Sqrt(magA) * MathF.Sqrt(magB) + 1e-10f);
    }
}
