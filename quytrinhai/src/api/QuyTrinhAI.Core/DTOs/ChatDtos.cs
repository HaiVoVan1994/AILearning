namespace QuyTrinhAI.Core.DTOs;

public record ChatRequest(string Message, string? ConversationId = null);

public record TokenEvent(string Text);

public record DoneEvent(UsageInfo Usage);

public record UsageInfo(int InputTokens, int OutputTokens, string Model);

public record ErrorEvent(string Message);

public record MessageDto(string Role, string Content);

public record CreateConversationRequest(string FirstMessage);

public record ConversationResponse(Guid Id, string Title, DateTime CreatedAt, DateTime UpdatedAt);

public record MessageResponse(Guid Id, string Role, string Content, int InputTokens, int OutputTokens, DateTime CreatedAt);
