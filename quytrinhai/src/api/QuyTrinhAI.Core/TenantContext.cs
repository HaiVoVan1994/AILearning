using QuyTrinhAI.Core.Interfaces;

namespace QuyTrinhAI.Core;

public class TenantContext : ITenantContext
{
    public Guid TenantId { get; set; }
    public string UserId { get; set; } = "";
}
