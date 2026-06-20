using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using QuyTrinhAI.AI.Prompts;
using QuyTrinhAI.Core.Interfaces;
using QuyTrinhAI.Core.Models;
using QuyTrinhAI.Infrastructure.Data;

namespace QuyTrinhAI.AI.Services;

// Pattern 11 — GraphRAG
// Upload: LLM reads contract → extracts entity/relationship graph → embed entity names → store in DB.
// Query:  embed question → cosine match entity names → BFS depth 2 → serialize subgraph as context text.
public class GraphRagService(AppDbContext db, ILlmService llm, IEmbeddingService embedding)
{
    private const int StartingNodes = 3;
    private const int BfsDepth = 2;
    private const float MinStartScore = 0.2f;

    // ── Extraction (called at upload time) ─────────────────────────────────

    public async Task<int> ExtractAndStoreAsync(
        Guid documentId, string fullText, string userId, string module, CancellationToken ct = default)
    {
        var truncated = fullText.Length > 8000 ? fullText[..8000] : fullText;

        var raw = await llm.CompleteAsync(
            ContractGraphExtractionPrompt.System,
            ContractGraphExtractionPrompt.BuildUserMessage(truncated),
            userId, module, ct);

        Console.WriteLine($"[GraphRagService] LLM raw output: {raw}");

        var (entities, relationships) = ParseGraphJson(raw);
        if (entities.Count == 0) return 0;

        // Map entity name → DB record (needed to resolve relationship FKs)
        var entityMap = new Dictionary<string, GraphEntity>(StringComparer.OrdinalIgnoreCase);

        foreach (var e in entities)
        {
            var searchKey = $"{e.EntityType}: {e.Name}";
            var emb = await embedding.EmbedAsync(searchKey, ct);

            var record = new GraphEntity
            {
                DocumentId = documentId,
                EntityType  = e.EntityType,
                Name        = e.Name,
                AttributesJson = e.AttributesJson,
                Embedding   = emb,
            };

            db.GraphEntities.Add(record);
            entityMap[e.Name] = record;
        }

        await db.SaveChangesAsync(ct); // entities must be persisted before FK relationships

        foreach (var r in relationships)
        {
            if (!entityMap.TryGetValue(r.From, out var fromEntity)) continue;
            if (!entityMap.TryGetValue(r.To,   out var toEntity))   continue;

            db.GraphRelationships.Add(new GraphRelationship
            {
                DocumentId       = documentId,
                FromEntityId     = fromEntity.Id,
                ToEntityId       = toEntity.Id,
                RelationshipType = r.RelationshipType,
                AttributesJson   = "{}",
            });
        }

        await db.SaveChangesAsync(ct);

        Console.WriteLine($"[GraphRagService] Stored {entityMap.Count} entities, {relationships.Count} relationships for doc {documentId}");
        return entityMap.Count;
    }

    // ── Query (called at Q&A time) ──────────────────────────────────────────

    // Returns a serialized subgraph as plain text ready to inject into a system prompt.
    // Empty string if no graph data or no relevant entities found.
    public async Task<string> QueryGraphAsync(Guid documentId, string question, CancellationToken ct = default)
    {
        var entities = await db.GraphEntities
            .Where(e => e.DocumentId == documentId)
            .ToListAsync(ct);

        if (entities.Count == 0) return string.Empty;

        var qEmbedding = await embedding.EmbedAsync(question, ct);

        // Pick top starting nodes by cosine similarity on entity embeddings
        var startNodes = entities
            .Select(e => (entity: e, score: CosineSimilarity(qEmbedding, e.Embedding)))
            .OrderByDescending(x => x.score)
            .Take(StartingNodes)
            .Where(x => x.score >= MinStartScore)
            .Select(x => x.entity)
            .ToList();

        if (startNodes.Count == 0) return string.Empty;

        Console.WriteLine($"[GraphRagService] Starting BFS from {startNodes.Count} nodes: {string.Join(", ", startNodes.Select(e => e.Name))}");

        var relationships = await db.GraphRelationships
            .Where(r => r.DocumentId == documentId)
            .ToListAsync(ct);

        // BFS depth 2 to collect subgraph
        var entityIndex  = entities.ToDictionary(e => e.Id);
        var visitedIds   = new HashSet<Guid>(startNodes.Select(e => e.Id));
        var subEntities  = new Dictionary<Guid, GraphEntity>(startNodes.ToDictionary(e => e.Id));
        var subRelations = new List<GraphRelationship>();
        var frontier     = startNodes.Select(e => e.Id).ToList();

        for (var depth = 0; depth < BfsDepth; depth++)
        {
            var nextFrontier = new List<Guid>();
            foreach (var nodeId in frontier)
            {
                foreach (var rel in relationships.Where(r => r.FromEntityId == nodeId || r.ToEntityId == nodeId))
                {
                    subRelations.Add(rel);
                    var otherId = rel.FromEntityId == nodeId ? rel.ToEntityId : rel.FromEntityId;
                    if (visitedIds.Add(otherId) && entityIndex.TryGetValue(otherId, out var other))
                    {
                        subEntities[otherId] = other;
                        nextFrontier.Add(otherId);
                    }
                }
            }
            frontier = nextFrontier;
        }

        return SerializeSubgraph(subEntities, subRelations);
    }

    // ── Helpers ─────────────────────────────────────────────────────────────

    private static string SerializeSubgraph(
        Dictionary<Guid, GraphEntity> entities,
        List<GraphRelationship> relationships)
    {
        if (relationships.Count == 0) return string.Empty;

        var sb = new StringBuilder();
        sb.AppendLine("Graph relationships extracted from this contract:");

        var seen = new HashSet<Guid>();
        foreach (var rel in relationships)
        {
            if (!seen.Add(rel.Id)) continue;
            if (!entities.TryGetValue(rel.FromEntityId, out var from)) continue;
            if (!entities.TryGetValue(rel.ToEntityId,   out var to))   continue;

            sb.AppendLine($"  {FormatEntity(from)} --[{rel.RelationshipType}]--> {FormatEntity(to)}");
        }

        return sb.ToString();
    }

    private static string FormatEntity(GraphEntity e)
    {
        try
        {
            using var doc  = JsonDocument.Parse(e.AttributesJson);
            var attrs = doc.RootElement.EnumerateObject()
                .Select(p => $"{p.Name}: {p.Value}")
                .ToList();
            return attrs.Count > 0
                ? $"[{e.EntityType}] {e.Name} ({string.Join(", ", attrs)})"
                : $"[{e.EntityType}] {e.Name}";
        }
        catch
        {
            return $"[{e.EntityType}] {e.Name}";
        }
    }

    // Converts invalid JSON set notation produced by some LLMs, e.g.:
    //   "attributes": {"contract expiry date"}  →  "attributes": {"info": "contract expiry date"}
    // A valid attributes object always contains at least one colon; a set never does.
    private static readonly Regex SetAttributePattern = new(
        @"""attributes""\s*:\s*\{([^{}]*)\}",
        RegexOptions.Compiled);

    private static string SanitizeAttributes(string json) =>
        SetAttributePattern.Replace(json, m =>
        {
            var inner = m.Groups[1].Value.Trim();
            if (inner.Length == 0 || inner.Contains(':')) return m.Value; // already valid
            var val = inner.Trim('"').Replace("\\", "\\\\").Replace("\"", "\\\"");
            return $"\"attributes\": {{\"info\": \"{val}\"}}";
        });

    private static (List<RawEntity> entities, List<RawRelationship> relationships) ParseGraphJson(string raw)
    {
        try
        {
            var extracted  = JsonExtractor.TryExtract(raw) ?? string.Empty;
            var sanitized  = SanitizeAttributes(extracted);
            using var doc  = JsonDocument.Parse(sanitized);

            var entities      = new List<RawEntity>();
            var relationships = new List<RawRelationship>();

            if (doc.RootElement.TryGetProperty("entities", out var entArr))
            {
                foreach (var e in entArr.EnumerateArray())
                {
                    var type  = e.TryGetProperty("type",       out var t) ? t.GetString() ?? "" : "";
                    var name  = e.TryGetProperty("name",       out var n) ? n.GetString() ?? "" : "";
                    var attrs = e.TryGetProperty("attributes", out var a) ? a.GetRawText() : "{}";
                    if (!string.IsNullOrWhiteSpace(type) && !string.IsNullOrWhiteSpace(name))
                        entities.Add(new RawEntity(type, name, attrs));
                }
            }

            if (doc.RootElement.TryGetProperty("relationships", out var relArr))
            {
                foreach (var r in relArr.EnumerateArray())
                {
                    var from = r.TryGetProperty("from", out var f) ? f.GetString() ?? "" : "";
                    var type = r.TryGetProperty("type", out var t) ? t.GetString() ?? "" : "";
                    var to   = r.TryGetProperty("to",   out var o) ? o.GetString() ?? "" : "";
                    if (!string.IsNullOrWhiteSpace(from) && !string.IsNullOrWhiteSpace(type) && !string.IsNullOrWhiteSpace(to))
                        relationships.Add(new RawRelationship(from, type, to));
                }
            }

            Console.WriteLine($"[GraphRagService] Parsed {entities.Count} entities, {relationships.Count} relationships");
            return (entities, relationships);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[GraphRagService] JSON parse failed: {ex.Message}");
            return ([], []);
        }
    }

    private static float CosineSimilarity(float[] a, float[] b)
    {
        var dot  = 0f;
        var magA = 0f;
        var magB = 0f;
        for (var i = 0; i < a.Length; i++)
        {
            dot  += a[i] * b[i];
            magA += a[i] * a[i];
            magB += b[i] * b[i];
        }
        return dot / (MathF.Sqrt(magA) * MathF.Sqrt(magB) + 1e-10f);
    }

    private record RawEntity(string EntityType, string Name, string AttributesJson);
    private record RawRelationship(string From, string RelationshipType, string To);
}
