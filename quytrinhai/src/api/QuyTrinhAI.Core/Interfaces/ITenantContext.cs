namespace QuyTrinhAI.Core.Interfaces;

public interface ITenantContext
{
    Guid TenantId { get; }
    string UserId { get; }
}
