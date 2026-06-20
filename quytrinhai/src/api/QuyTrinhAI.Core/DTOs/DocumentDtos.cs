namespace QuyTrinhAI.Core.DTOs;

public record DocumentResponse(Guid Id, string FileName, string ContentType, long FileSizeBytes, DateTime CreatedAt, int ChunkCount);

public record DocumentQARequest(Guid DocumentId, string Question);
