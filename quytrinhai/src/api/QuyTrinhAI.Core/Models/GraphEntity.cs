namespace QuyTrinhAI.Core.Models;

public class GraphEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DocumentId { get; set; }
    public string EntityType { get; set; } = string.Empty; // party|obligation|sla|penalty|deadline|payment_term|deliverable|clause
    public string Name { get; set; } = string.Empty;
    public string AttributesJson { get; set; } = "{}";
    public float[] Embedding { get; set; } = [];
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Document? Document { get; set; }
}
