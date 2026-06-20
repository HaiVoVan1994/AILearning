namespace QuyTrinhAI.Core.Models;

public class Vendor
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public string UserId { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string Category { get; set; } = "other"; // software, hardware, services, consulting, office, logistics, other
    public string Status { get; set; } = "active"; // active, inactive, blacklisted
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<PurchaseOrder> PurchaseOrders { get; set; } = [];
    public List<ProcurementInvoice> Invoices { get; set; } = [];
    public List<Document> Contracts { get; set; } = [];
}
