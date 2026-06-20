namespace QuyTrinhAI.Core.Models;

public class GraphRelationship
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DocumentId { get; set; }
    public Guid FromEntityId { get; set; }
    public Guid ToEntityId { get; set; }
    public string RelationshipType { get; set; } = string.Empty; // must_provide|must_maintain|breach_triggers|due_by|terminates_if|paid_by|references|governs
    public string AttributesJson { get; set; } = "{}";

    public GraphEntity? FromEntity { get; set; }
    public GraphEntity? ToEntity { get; set; }
}
