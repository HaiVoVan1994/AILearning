namespace QuyTrinhAI.Core.DTOs;

public record TriageRequest(string CustomerName, string Message);

public record TriageResponse(
    string TicketId,
    string Status,           // "auto_resolved" | "pending_review" | "resolved"
    string Category,
    string Priority,
    int Confidence,
    string SuggestedResponse,
    string? FinalResponse,
    DateTime CreatedAt);

public record PendingTicketResponse(
    string TicketId,
    string CustomerName,
    string Message,
    string Category,
    string Priority,
    int Confidence,
    string SuggestedResponse,
    DateTime CreatedAt);

public record ResolveRequest(string FinalResponse);
