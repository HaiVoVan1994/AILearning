using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using QuyTrinhAI.AI.Prompts;
using QuyTrinhAI.Core.DTOs;
using QuyTrinhAI.Core.Interfaces;
using QuyTrinhAI.Core.Models;
using QuyTrinhAI.Infrastructure.Data;

namespace QuyTrinhAI.AI.Services;

// Handles contract upload: extract text → embed chunks (for RAG) → extract memories via LLM.
// Reuses DocumentService for text extraction + chunking/embedding (RAG side).
// Adds the memory extraction step on top: LLM reads the full contract and extracts key facts.
public class ContractService(
    AppDbContext db,
    IDocumentService documentService,
    ILlmService llm,
    IMemoryService memoryService,
    GraphRagService graphRagService,
    ITenantContext tenantContext)
{
    private const string Module = "contract-review";

    public async Task<ContractUploadResponse> UploadAsync(IFormFile file, CancellationToken ct = default)
    {
        // Step 1: Store document + chunks + embeddings (same as DocumentQA upload)
        var doc = await documentService.UploadAsync(file, tenantContext.UserId, ct);

        // Step 2: Extract the full contract text again for memory + graph extraction.
        // We pass the full text to the LLM (not chunks) so it can reason across the whole contract.
        var fullText = await ExtractFullTextAsync(file, ct);
        var truncated = fullText.Length > 8000 ? fullText[..8000] : fullText;

        Console.WriteLine($"[ContractService] Extracted text length: {fullText.Length} chars");
        if (fullText.Length < 50)
        {
            Console.WriteLine("[ContractService] WARNING: Very little text extracted — PDF may be image-based (scanned). PdfPig cannot OCR scanned PDFs.");
            return new ContractUploadResponse(doc.Id, doc.FileName, 0, 0, doc.CreatedAt);
        }

        // Step 3: Ask the LLM to extract key facts for semantic memory (Pattern 7)
        var raw = await llm.CompleteAsync(
            ContractMemoryPrompt.System,
            ContractMemoryPrompt.BuildUserMessage(truncated),
            tenantContext.UserId, Module, ct);

        Console.WriteLine($"[ContractService] LLM raw output: {raw}");
        var facts = ParseFactsJson(raw);

        // Step 4: Embed and store each fact in memory_entries
        foreach (var fact in facts)
        {
            if (!string.IsNullOrWhiteSpace(fact))
                await memoryService.RememberAsync(tenantContext.UserId, fact, doc.Id, doc.FileName, ct);
        }

        // Step 5: Extract entity/relationship graph (Pattern 11 — GraphRAG)
        var entityCount = await graphRagService.ExtractAndStoreAsync(doc.Id, fullText, tenantContext.UserId, Module, ct);

        return new ContractUploadResponse(doc.Id, doc.FileName, facts.Count, entityCount, doc.CreatedAt);
    }

    public async Task<IReadOnlyList<ContractListResponse>> GetAllAsync(CancellationToken ct = default)
    {
        var docs = await db.Documents
            .Where(d => d.TenantId == tenantContext.TenantId)
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync(ct);

        var memoryCounts = await db.MemoryEntries
            .Where(m => m.TenantId == tenantContext.TenantId && m.SourceDocumentId != null)
            .GroupBy(m => m.SourceDocumentId)
            .Select(g => new { DocId = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var countMap = memoryCounts.ToDictionary(x => x.DocId!.Value, x => x.Count);

        return docs.Select(d => new ContractListResponse(
            d.Id, d.FileName, d.FileSizeBytes,
            countMap.GetValueOrDefault(d.Id, 0),
            d.CreatedAt)).ToList();
    }

    // Re-read the file stream to get full text (DocumentService already consumed it for chunking)
    private static async Task<string> ExtractFullTextAsync(IFormFile file, CancellationToken ct)
    {
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (file.ContentType == "application/pdf" || ext == ".pdf")
        {
            using var stream = file.OpenReadStream();
            using var pdf = UglyToad.PdfPig.PdfDocument.Open(stream);
            var sb = new System.Text.StringBuilder();
            foreach (var page in pdf.GetPages())
            {
                sb.AppendLine(page.Text);
                sb.AppendLine();
            }
            return sb.ToString();
        }

        using var reader = new StreamReader(file.OpenReadStream());
        return await reader.ReadToEndAsync(ct);
    }

    private static List<string> ParseFactsJson(string raw)
    {
        try
        {
            var extracted = JsonExtractor.TryExtract(raw) ?? string.Empty;
            var facts = JsonSerializer.Deserialize<List<string>>(extracted);
            Console.WriteLine($"[ContractService] Parsed {facts?.Count ?? 0} facts from LLM output.");
            return facts ?? [];
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ContractService] JSON parse failed: {ex.Message}");
            return [];
        }
    }
}
