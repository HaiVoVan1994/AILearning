namespace QuyTrinhAI.Core.DTOs;

public record ContractUploadResponse(
    Guid DocumentId,
    string FileName,
    int MemoriesExtracted,
    int EntitiesExtracted,
    DateTime CreatedAt);

public record ContractListResponse(
    Guid DocumentId,
    string FileName,
    long FileSizeBytes,
    int MemoryCount,
    DateTime CreatedAt);

public record ContractQARequest(
    Guid DocumentId,
    string Question);

public record ContractMemoryQueryRequest(string Question);

public record ContractGraphQARequest(Guid DocumentId, string Question);

public record MemoryEntryResponse(
    Guid Id,
    string Content,
    string? SourceDocumentName,
    DateTime CreatedAt);
