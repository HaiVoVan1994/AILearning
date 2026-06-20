using QuyTrinhAI.Core.Models;

namespace QuyTrinhAI.Core.Interfaces;

public record MemoryRecallResult(MemoryEntry Entry, float Similarity);

public interface IMemoryService
{
    Task RememberAsync(string userId, string content, Guid? sourceDocumentId, string? sourceDocumentName, CancellationToken ct = default);
    Task<IReadOnlyList<MemoryRecallResult>> RecallAsync(string userId, string query, int topK = 5, float minSimilarity = 0.25f, CancellationToken ct = default);
    Task<IReadOnlyList<MemoryEntry>> GetAllAsync(string userId, CancellationToken ct = default);
}
