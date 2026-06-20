namespace QuyTrinhAI.Core.Models;

public class ProcurementInvoice
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid? VendorId { get; set; }
    public Guid? PurchaseOrderId { get; set; }
    public string UserId { get; set; } = "";
    public string FileName { get; set; } = "";
    public string VendorNameExtracted { get; set; } = "";
    public string InvoiceNumber { get; set; } = "";
    public DateTime? InvoiceDate { get; set; }
    public DateTime? DueDate { get; set; }
    public decimal Subtotal { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public string Currency { get; set; } = "USD";
    // pending_match → matched/mismatch → approved/disputed
    public string Status { get; set; } = "pending_match";
    public string? MatchNotes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Vendor? Vendor { get; set; }
    public PurchaseOrder? PurchaseOrder { get; set; }
    public List<ProcurementInvoiceLineItem> LineItems { get; set; } = [];
}
