namespace QuyTrinhAI.Core.Models;

public class SupportTicket
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public string UserId { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string Message { get; set; } = "";
    public string Category { get; set; } = "";    // billing | technical | general | escalation
    public string Priority { get; set; } = "";    // low | medium | high | critical
    public int Confidence { get; set; }            // 0-100 — LLM self-reported confidence
    public string SuggestedResponse { get; set; } = "";
    public string Status { get; set; } = "pending_review"; // pending_review | auto_resolved | resolved
    public string? FinalResponse { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ResolvedAt { get; set; }
}
