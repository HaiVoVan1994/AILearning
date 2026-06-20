namespace QuyTrinhAI.Core.Models;

public class ProcurementInvoiceLineItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid InvoiceId { get; set; }
    public string Description { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Total { get; set; }

    public ProcurementInvoice Invoice { get; set; } = null!;
}
