using QuyTrinhAI.Core.Models;

namespace QuyTrinhAI.AI.Services;

// Business concept: 3-way matching
//   1. Purchase Order  — what the company committed to pay
//   2. Goods Receipt   — confirmation delivery happened (simplified: we assume received if PO status = "received")
//   3. Invoice         — what the vendor is billing
//
// If all three agree → auto-approve.
// If there's a discrepancy → flag for human review or auto-reject.
public class InvoiceMatchService
{
    private const decimal TolerancePercent = 0.05m; // 5% tolerance on amounts

    public MatchResult Match(ProcurementInvoice invoice, PurchaseOrder? po)
    {
        var issues = new List<string>();

        if (po is null)
        {
            // No PO linked — can't do a full 3-way match, flag for manual review
            return new MatchResult("pending_match", ["No purchase order linked. Assign a PO to complete matching."], 0);
        }

        // Rule 1: Invoice total must not exceed PO total by more than tolerance
        var excess = invoice.TotalAmount - po.TotalAmount;
        if (excess > po.TotalAmount * TolerancePercent)
        {
            issues.Add(
                $"Invoice total {invoice.TotalAmount:F2} {invoice.Currency} exceeds PO amount " +
                $"{po.TotalAmount:F2} {po.Currency} by {excess:F2} (>{TolerancePercent * 100}% tolerance).");
        }

        // Rule 2: Invoice date must not predate PO issued date
        if (po.IssuedAt.HasValue && invoice.InvoiceDate.HasValue && invoice.InvoiceDate < po.IssuedAt)
        {
            issues.Add(
                $"Invoice date {invoice.InvoiceDate:yyyy-MM-dd} predates PO issue date {po.IssuedAt:yyyy-MM-dd}. " +
                "Vendor cannot bill before the PO was issued.");
        }

        // Rule 3: Currency must match
        if (!string.IsNullOrEmpty(po.Currency) && !string.IsNullOrEmpty(invoice.Currency) &&
            !string.Equals(invoice.Currency, po.Currency, StringComparison.OrdinalIgnoreCase))
        {
            issues.Add($"Currency mismatch: invoice is {invoice.Currency}, PO is {po.Currency}.");
        }

        // Rule 4: Delivery confirmation — PO must be at least in "issued" or "received" state
        if (po.Status == "draft")
        {
            issues.Add("Purchase order is still in draft status. It must be issued before an invoice can be matched.");
        }

        var confidence = issues.Count == 0 ? 100 : Math.Max(0, 100 - issues.Count * 25);
        var status = issues.Count == 0 ? "matched" : "mismatch";

        return new MatchResult(status, issues, confidence);
    }

    public string FormatMatchNotes(MatchResult result, PurchaseOrder? po)
    {
        if (po is null) return result.Issues.FirstOrDefault() ?? "No PO linked.";

        if (result.Status == "matched")
            return $"✓ 3-way match passed. Invoice matches PO {po.PoNumber} within tolerance. Confidence: {result.Confidence}%.";

        var lines = new List<string> { $"✗ Match failed against PO {po.PoNumber}:" };
        lines.AddRange(result.Issues.Select(i => $"  • {i}"));
        return string.Join("\n", lines);
    }
}

public record MatchResult(string Status, List<string> Issues, int Confidence);
