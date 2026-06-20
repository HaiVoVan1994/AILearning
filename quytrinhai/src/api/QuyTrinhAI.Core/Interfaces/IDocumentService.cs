using Microsoft.AspNetCore.Http;
using QuyTrinhAI.Core.Models;

namespace QuyTrinhAI.Core.Interfaces;

public interface IDocumentService
{
    Task<Document> UploadAsync(IFormFile file, string userId, CancellationToken ct = default);
    Task<List<Document>> GetAllAsync(string userId, CancellationToken ct = default);
    Task<List<DocumentChunk>> SearchAsync(Guid documentId, float[] queryEmbedding, int topK, CancellationToken ct = default);
}
