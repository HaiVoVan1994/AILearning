namespace QuyTrinhAI.Core.Models;

public class PurchaseOrder
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid VendorId { get; set; }
    public string UserId { get; set; } = "";
    public string PoNumber { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal TotalAmount { get; set; }
    public string Currency { get; set; } = "USD";
    public string Status { get; set; } = "issued"; // draft, issued, received, closed
    public DateTime? IssuedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Vendor Vendor { get; set; } = null!;
    public List<ProcurementInvoice> Invoices { get; set; } = [];
}
