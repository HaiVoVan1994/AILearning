namespace QuyTrinhAI.Core.DTOs;

// --- Vendor ---
public record CreateVendorRequest(string Name, string? Email, string? Phone, string Category);
public record UpdateVendorRequest(string Name, string? Email, string? Phone, string Category, string Status);

public record VendorSummaryResponse(
    Guid Id, string Name, string? Email, string? Phone,
    string Category, string Status, DateTime CreatedAt,
    int ContractCount, int InvoiceCount, int PurchaseOrderCount);

public record VendorDetailResponse(
    Guid Id, string Name, string? Email, string? Phone,
    string Category, string Status, DateTime CreatedAt,
    List<PurchaseOrderResponse> PurchaseOrders,
    List<ProcurementInvoiceResponse> Invoices,
    List<ContractSummaryResponse> Contracts);

public record ContractSummaryResponse(Guid Id, string FileName, long FileSizeBytes, DateTime CreatedAt);

// --- Purchase Orders ---
public record CreatePurchaseOrderRequest(
    string PoNumber, string Description,
    decimal TotalAmount, string Currency, DateTime? IssuedAt);

public record PurchaseOrderResponse(
    Guid Id, Guid VendorId, string VendorName,
    string PoNumber, string Description,
    decimal TotalAmount, string Currency,
    string Status, DateTime? IssuedAt, DateTime CreatedAt);

// --- Invoices ---
public record LineItemResponse(string Description, decimal Quantity, decimal UnitPrice, decimal Total);

public record ProcurementInvoiceResponse(
    Guid Id, Guid? VendorId, string? VendorName, Guid? PurchaseOrderId,
    string FileName, string VendorNameExtracted, string InvoiceNumber,
    DateTime? InvoiceDate, DateTime? DueDate,
    decimal Subtotal, decimal TaxAmount, decimal TotalAmount, string Currency,
    string Status, string? MatchNotes, DateTime CreatedAt,
    List<LineItemResponse> LineItems);

public record LinkInvoiceVendorRequest(Guid VendorId, Guid? PurchaseOrderId);
public record ApproveInvoiceRequest(string? Note);
public record DisputeInvoiceRequest(string Reason);

// --- Dashboard ---
public record DashboardSummaryResponse(
    int TotalVendors, int ActiveVendors,
    int PendingInvoices, int MatchedInvoices, int DisputedInvoices,
    decimal TotalSpendThisMonth,
    List<RecentInvoiceItem> RecentInvoices,
    List<PendingActionItem> PendingActions);

public record RecentInvoiceItem(Guid Id, string VendorName, decimal TotalAmount, string Currency, string Status, DateTime CreatedAt);
public record PendingActionItem(string Type, string Description, Guid EntityId);
