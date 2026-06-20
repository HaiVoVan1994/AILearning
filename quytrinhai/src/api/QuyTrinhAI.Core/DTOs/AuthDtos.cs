namespace QuyTrinhAI.Core.DTOs;

public record RegisterRequest(string Email, string Password, string CompanyName);
public record LoginRequest(string Email, string Password);
public record TokenResponse(string Token, string Email, string UserId, string TenantId);
