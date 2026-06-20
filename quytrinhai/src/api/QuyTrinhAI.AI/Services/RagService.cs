using Microsoft.Extensions.Logging;
using QuyTrinhAI.Core.DTOs;
using QuyTrinhAI.Core.Interfaces;

namespace QuyTrinhAI.AI.Services;

public class RagService(
    IEmbeddingService embeddingService,
    IDocumentService documentService,
    ILlmService llmService,
    ILogger<RagService> logger)
{
    private const int TopK = 5;

    public async IAsyncEnumerable<object> StreamAnswerAsync(
        Guid documentId,
        string question,
        string userId,
        string module,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        logger.LogInformation("RAG query on document {DocId} for user {UserId}", documentId, userId);

        var queryEmbedding = await embeddingService.EmbedAsync(question, ct);
        var chunks = await documentService.SearchAsync(documentId, queryEmbedding, TopK, ct);

        if (chunks.Count == 0)
        {
            logger.LogWarning("No relevant chunks found for document {DocId}", documentId);
            yield return new ErrorEvent("No relevant content found in this document.");
            yield break;
        }

        logger.LogInformation("Retrieved {Count} chunks, streaming answer...", chunks.Count);

        var context = string.Join(
            "\n\n---\n\n",
            chunks.Select((c, i) => $"[Excerpt {i + 1}]\n{c.Content}"));

        await foreach (var evt in llmService.StreamWithContextAsync(question, context, userId, module, ct))
            yield return evt;
    }
}
