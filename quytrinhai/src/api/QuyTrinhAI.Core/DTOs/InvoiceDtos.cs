namespace QuyTrinhAI.Core.DTOs;

public record InvoiceLineItem(
    string Description,
    double Quantity,
    double UnitPrice,
    double Total);

public record InvoiceExtractionResult(
    string Vendor,
    string InvoiceNumber,
    string InvoiceDate,
    string DueDate,
    List<InvoiceLineItem> LineItems,
    double Subtotal,
    double TaxAmount,
    double TotalAmount,
    string Currency);
