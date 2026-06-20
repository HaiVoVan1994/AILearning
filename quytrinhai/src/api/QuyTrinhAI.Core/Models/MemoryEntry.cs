namespace QuyTrinhAI.Core.Models;

public class MemoryEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public float[] Embedding { get; set; } = [];
    public Guid? SourceDocumentId { get; set; }
    public string? SourceDocumentName { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
