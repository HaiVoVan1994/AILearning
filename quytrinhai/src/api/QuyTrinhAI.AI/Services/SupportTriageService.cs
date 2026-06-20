using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QuyTrinhAI.AI.Prompts;
using QuyTrinhAI.Core.DTOs;
using QuyTrinhAI.Core.Interfaces;
using QuyTrinhAI.Core.Models;
using QuyTrinhAI.Infrastructure.Data;

namespace QuyTrinhAI.AI.Services;

// Pattern 9 — Human-in-the-loop.
//
// The LLM returns a confidence score alongside its suggested response.
// C# applies a threshold (AutoResolveThreshold) to decide:
//   - confidence >= 75 → auto_resolved: response is sent immediately, no human needed
//   - confidence <  75 → pending_review: ticket queued for human to approve or edit
//
// Key insight: never let the LLM decide whether it needs human review — use the confidence
// NUMBER in C#. The LLM often returns "I'm confident" even when it shouldn't be.
public class SupportTriageService(ILlmService llm, AppDbContext db, ITenantContext tenantContext)
{
    private const int AutoResolveThreshold = 75;
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    // High-risk patterns that must always go to human review regardless of LLM confidence.
    // Small local models (llama3.1 8B) routinely return confidence=100 for sensitive messages.
    // C# makes the deterministic decision; the LLM score is capped, never trusted for routing.
    private static readonly string[] ForceReviewKeywords =
    [
        "lawyer", "lawsuit", "sue ", "suing", "legal action", "legal threat",
        "court", "attorney", "solicitor",
        "refund", "compensation", "money back",
        "data loss", "lost my data", "lost all my data", "lost data", "deleted my data",
        "data breach", "security breach",
        "cancel", "cancellation", "going to leave", "switching to",
        "contact my lawyer", "call my lawyer"
    ];

    private static int ApplyConfidenceCap(string message, string category, int llmConfidence)
    {
        // Keyword check on the raw customer message
        var lower = message.ToLowerInvariant();
        if (ForceReviewKeywords.Any(k => lower.Contains(k)))
            return Math.Min(llmConfidence, 40);

        // If the LLM itself flagged this as escalation, it also must go to review
        if (string.Equals(category, "escalation", StringComparison.OrdinalIgnoreCase))
            return Math.Min(llmConfidence, 40);

        return llmConfidence;
    }

    // LLM deserialization target — private because it's never exposed in the API.
    // System.Text.Json can deserialize into private records via reflection.
    private record TriageAnalysis(
        string Category,
        string Priority,
        int Confidence,
        string SuggestedResponse);

    public async Task<SupportTicket> TriageAsync(
        string customerName, string message, string userId, CancellationToken ct)
    {
        var userMessage = SupportTriagePrompt.BuildUser(customerName, message);
        TriageAnalysis? analysis = null;

        for (var attempt = 0; attempt < 3 && analysis is null; attempt++)
        {
            var raw = await llm.CompleteAsync(SupportTriagePrompt.System, userMessage, userId, "support", ct);
            var extracted = JsonExtractor.TryExtract(raw);
            if (extracted is null) continue;
            try { analysis = JsonSerializer.Deserialize<TriageAnalysis>(extracted, JsonOpts); }
            catch { }
        }

        if (analysis is null)
            throw new InvalidOperationException("LLM failed to return valid triage JSON after 3 attempts.");

        var confidence = ApplyConfidenceCap(message, analysis.Category, Math.Clamp(analysis.Confidence, 0, 100));
        var status = confidence >= AutoResolveThreshold ? "auto_resolved" : "pending_review";

        var ticket = new SupportTicket
        {
            TenantId = tenantContext.TenantId,
            UserId = userId,
            CustomerName = customerName,
            Message = message,
            Category = analysis.Category,
            Priority = analysis.Priority,
            Confidence = confidence,
            SuggestedResponse = analysis.SuggestedResponse,
            Status = status,
            FinalResponse = status == "auto_resolved" ? analysis.SuggestedResponse : null,
            ResolvedAt = status == "auto_resolved" ? DateTime.UtcNow : null,
        };

        db.SupportTickets.Add(ticket);
        await db.SaveChangesAsync(ct);
        return ticket;
    }

    public async Task<List<SupportTicket>> GetPendingAsync(string userId, CancellationToken ct) =>
        await db.SupportTickets
            .Where(t => t.TenantId == tenantContext.TenantId && t.Status == "pending_review")
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(ct);

    public async Task<SupportTicket?> ResolveAsync(Guid ticketId, string finalResponse, CancellationToken ct)
    {
        var ticket = await db.SupportTickets.FindAsync([ticketId], ct);
        if (ticket is null) return null;

        ticket.FinalResponse = finalResponse;
        ticket.Status = "resolved";
        ticket.ResolvedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return ticket;
    }
}
