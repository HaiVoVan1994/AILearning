using QuyTrinhAI.AI.Prompts;
using QuyTrinhAI.Core.DTOs;
using QuyTrinhAI.Core.Interfaces;
using QuyTrinhAI.Core.Models;

namespace QuyTrinhAI.AI.Services;

// Two query modes:
//   StreamContractAnswerAsync  — contract-specific: RAG on the document + memory recall
//   StreamMemoryAnswerAsync    — cross-contract: memory recall only, no specific document
public class ContractQAService(
    IEmbeddingService embeddingService,
    IDocumentService documentService,
    IMemoryService memoryService,
    ILlmService llm,
    GraphRagService graphRagService)
{
    private const int RagTopK = 5;
    private const int MemoryTopK = 8;
    private const string UserId = "dev-user-001";
    private const string Module = "contract-review";

    // If the top memory scores above this threshold AND is from a different contract than selected,
    // the question is cross-contract — skip the selected doc's RAG chunks (they're noise).
    private const float CrossContractMinScore = 0.50f;

    // Mode 1: user has a specific contract open — RAG chunks + cross-contract memory recall.
    // Smart routing: if the best recalled memory is from a different contract (high confidence),
    // drop [Context] entirely so the LLM isn't anchored to the wrong document.
    public async IAsyncEnumerable<object> StreamContractAnswerAsync(
        Guid documentId,
        string question,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        var queryEmbedding = await embeddingService.EmbedAsync(question, ct);

        var memoryResults = await memoryService.RecallAsync(UserId, question, MemoryTopK, ct: ct);
        var memoryBlock = FormatMemories(memoryResults);

        // DEBUG: log recalled memories and scores
        Console.WriteLine($"[ContractQA] Recalled {memoryResults.Count} memories for question: \"{question}\"");
        foreach (var r in memoryResults)
            Console.WriteLine($"[ContractQA]   score={r.Similarity:F3} doc={r.Entry.SourceDocumentName} | {r.Entry.Content[..Math.Min(80, r.Entry.Content.Length)]}");

        // Detect cross-contract question: top memory is from a different doc with high confidence
        var top = memoryResults.Count > 0 ? memoryResults[0] : null;
        var answerIsInOtherContract = top is not null
            && top.Similarity >= CrossContractMinScore
            && top.Entry.SourceDocumentId != documentId;

        Console.WriteLine($"[ContractQA] answerIsInOtherContract={answerIsInOtherContract} (top score={top?.Similarity:F3}, top doc={top?.Entry.SourceDocumentName}, selected={documentId})");

        string systemPrompt;

        if (answerIsInOtherContract)
        {
            // Cross-contract: skip RAG chunks from the selected doc — they're irrelevant noise
            systemPrompt = memoryBlock.Length > 0
                ? ContractQAPrompt.BuildMemoryOnlySystem(memoryBlock)
                : "You are a contract assistant. No relevant contract information was found.";
        }
        else
        {
            // Same-contract question: add RAG for fine-grained detail
            var chunks = await documentService.SearchAsync(documentId, queryEmbedding, RagTopK, ct);
            var ragContext = chunks.Count > 0
                ? string.Join("\n\n---\n\n", chunks.Select((c, i) => $"[Excerpt {i + 1}]\n{c.Content}"))
                : string.Empty;

            systemPrompt = (ragContext.Length > 0, memoryBlock.Length > 0) switch
            {
                (true, true)  => ContractQAPrompt.BuildMemoryAndContextSystem(memoryBlock, ragContext),
                (true, false) => ContractQAPrompt.BuildContextOnlySystem(ragContext),
                (false, true) => ContractQAPrompt.BuildMemoryOnlySystem(memoryBlock),
                _             => "You are a contract assistant. Answer the user's question about their contracts.",
            };
        }

        await foreach (var evt in llm.StreamWithSystemPromptAsync(systemPrompt, question, UserId, Module, ct))
            yield return evt;
    }

    // Mode 3: GraphRAG — graph traversal + RAG chunks + memory facts, all three combined.
    // The graph provides explicit relationship chains that cosine search alone cannot reconstruct.
    public async IAsyncEnumerable<object> StreamGraphAnswerAsync(
        Guid documentId,
        string question,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        var queryEmbedding = await embeddingService.EmbedAsync(question, ct);

        // Graph traversal — explicit entity/relationship chains
        var graphContext = await graphRagService.QueryGraphAsync(documentId, question, ct);

        // RAG chunks — fine-grained verbatim detail
        var chunks = await documentService.SearchAsync(documentId, queryEmbedding, RagTopK, ct);
        var ragContext = chunks.Count > 0
            ? string.Join("\n\n---\n\n", chunks.Select((c, i) => $"[Excerpt {i + 1}]\n{c.Content}"))
            : string.Empty;

        // Semantic memory — cross-session distilled facts
        var memoryResults = await memoryService.RecallAsync(UserId, question, MemoryTopK, ct: ct);
        var memoryBlock   = FormatMemories(memoryResults);

        Console.WriteLine($"[ContractQA/Graph] graph={graphContext.Length > 0} rag={ragContext.Length > 0} memory={memoryBlock.Length > 0}");

        var systemPrompt = ContractQAPrompt.BuildGraphSystem(graphContext, ragContext, memoryBlock);

        await foreach (var evt in llm.StreamWithSystemPromptAsync(systemPrompt, question, UserId, Module, ct))
            yield return evt;
    }

    // Mode 2: no document selected — search across all contract memories
    public async IAsyncEnumerable<object> StreamMemoryAnswerAsync(
        string question,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        var memoryResults = await memoryService.RecallAsync(UserId, question, MemoryTopK, ct: ct);

        if (memoryResults.Count == 0)
        {
            yield return new ErrorEvent("No contract memories found. Upload a contract first.");
            yield break;
        }

        var memoryBlock = FormatMemories(memoryResults);
        var systemPrompt = ContractQAPrompt.BuildMemoryOnlySystem(memoryBlock);

        await foreach (var evt in llm.StreamWithSystemPromptAsync(systemPrompt, question, UserId, Module, ct))
            yield return evt;
    }

    // Format as "From [SourceDocumentName]: [fact]" so LLM attribution is unambiguous
    private static string FormatMemories(IReadOnlyList<MemoryRecallResult> results)
    {
        if (results.Count == 0) return string.Empty;
        return string.Join("\n", results.Select(r =>
        {
            var source = r.Entry.SourceDocumentName is not null ? $"From {r.Entry.SourceDocumentName}: " : string.Empty;
            return $"{source}{r.Entry.Content}";
        }));
    }
}
