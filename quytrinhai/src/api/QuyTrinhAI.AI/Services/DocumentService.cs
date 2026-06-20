using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using QuyTrinhAI.Core.Interfaces;
using QuyTrinhAI.Core.Models;
using QuyTrinhAI.Infrastructure.Data;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace QuyTrinhAI.AI.Services;

public class DocumentService(
    AppDbContext db,
    IEmbeddingService embeddingService,
    ILogger<DocumentService> logger,
    ITenantContext tenantContext) : IDocumentService
{
    private const int ChunkSize = 1500;
    private const int ChunkOverlap = 150;
    private const int MinChunkSize = 50;

    public async Task<Document> UploadAsync(IFormFile file, string userId, CancellationToken ct = default)
    {
        logger.LogInformation("Uploading document {FileName} ({Bytes} bytes) for user {UserId}",
            file.FileName, file.Length, userId);

        var text = await ExtractTextAsync(file, ct);

        var doc = new Document
        {
            FileName = file.FileName,
            ContentType = file.ContentType,
            FileSizeBytes = file.Length,
            TenantId = tenantContext.TenantId,
            UserId = userId,
        };
        db.Documents.Add(doc);
        await db.SaveChangesAsync(ct);

        var chunks = Chunk(text);
        logger.LogInformation("Document {Id} split into {Count} chunks, embedding now...", doc.Id, chunks.Count);

        for (var i = 0; i < chunks.Count; i++)
        {
            var embedding = await embeddingService.EmbedAsync(chunks[i], ct);
            db.DocumentChunks.Add(new DocumentChunk
            {
                DocumentId = doc.Id,
                ChunkIndex = i,
                Content = chunks[i],
                Embedding = embedding,
            });
        }

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Document {Id} fully embedded ({Count} chunks saved)", doc.Id, chunks.Count);

        doc.Chunks = await db.DocumentChunks
            .Where(c => c.DocumentId == doc.Id)
            .ToListAsync(ct);

        return doc;
    }

    public async Task<List<Document>> GetAllAsync(string userId, CancellationToken ct = default) =>
        await db.Documents
            .Where(d => d.TenantId == tenantContext.TenantId)
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync(ct);

    public async Task<List<DocumentChunk>> SearchAsync(
        Guid documentId,
        float[] queryEmbedding,
        int topK,
        CancellationToken ct = default)
    {
        // Load all chunks for this document and rank by cosine similarity in memory.
        // Phase 1: document sizes are small (< 100 chunks), so in-memory ranking is fast.
        var chunks = await db.DocumentChunks
            .Where(c => c.DocumentId == documentId)
            .ToListAsync(ct);

        return chunks
            .OrderByDescending(c => CosineSimilarity(c.Embedding, queryEmbedding))
            .Take(topK)
            .ToList();
    }

    private static float CosineSimilarity(float[] a, float[] b)
    {
        var dot = 0f;
        var magA = 0f;
        var magB = 0f;
        for (var i = 0; i < a.Length; i++)
        {
            dot += a[i] * b[i];
            magA += a[i] * a[i];
            magB += b[i] * b[i];
        }
        return dot / (MathF.Sqrt(magA) * MathF.Sqrt(magB) + 1e-10f);
    }

    // --- Text extraction ---

    private static async Task<string> ExtractTextAsync(IFormFile file, CancellationToken ct)
    {
        var contentType = file.ContentType.ToLowerInvariant();
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();

        if (contentType == "application/pdf" || extension == ".pdf")
            return ExtractPdfText(file);

        if (contentType.StartsWith("text/") || extension is ".txt" or ".md" or ".csv")
        {
            using var reader = new StreamReader(file.OpenReadStream());
            return await reader.ReadToEndAsync(ct);
        }

        throw new NotSupportedException(
            $"File type '{contentType}' is not supported. Upload a PDF or plain text file (.txt, .md, .csv).");
    }

    private static string ExtractPdfText(IFormFile file)
    {
        using var stream = file.OpenReadStream();
        using var pdf = PdfDocument.Open(stream);
        var sb = new System.Text.StringBuilder();

        foreach (Page page in pdf.GetPages())
        {
            sb.AppendLine(page.Text);
            sb.AppendLine();
        }

        return sb.ToString();
    }

    // --- Chunking ---

    internal static List<string> Chunk(string text)
    {
        var chunks = new List<string>();
        var normalized = text.ReplaceLineEndings("\n");
        var pos = 0;

        while (pos < normalized.Length)
        {
            var end = Math.Min(pos + ChunkSize, normalized.Length);
            var slice = normalized[pos..end];

            if (end < normalized.Length)
            {
                var paraBreak = slice.LastIndexOf("\n\n", StringComparison.Ordinal);
                if (paraBreak > MinChunkSize)
                {
                    slice = slice[..paraBreak];
                }
                else
                {
                    var sentenceBreak = FindLastSentenceBoundary(slice, MinChunkSize);
                    if (sentenceBreak > MinChunkSize)
                        slice = slice[..sentenceBreak];
                }
            }

            var trimmed = slice.Trim();
            if (trimmed.Length >= MinChunkSize)
                chunks.Add(trimmed);

            var advance = slice.Length - ChunkOverlap;
            pos += advance > 0 ? advance : slice.Length;
        }

        return chunks;
    }

    private static int FindLastSentenceBoundary(string text, int minPos)
    {
        for (var i = text.Length - 1; i > minPos; i--)
        {
            if (text[i] == ' ' && i > 0 && text[i - 1] is '.' or '!' or '?')
                return i;
        }
        return -1;
    }
}
