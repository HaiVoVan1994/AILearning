using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using QuyTrinhAI.Core.Interfaces;

namespace QuyTrinhAI.AI.Services;

public class OllamaEmbeddingService(
    IHttpClientFactory httpFactory,
    ILogger<OllamaEmbeddingService> logger) : IEmbeddingService
{
    private const string EmbedModel = "nomic-embed-text";

    public async Task<float[]> EmbedAsync(string text, CancellationToken ct = default)
    {
        var client = httpFactory.CreateClient("ollama");

        // Ollama 0.5+ uses /api/embed with "input" field.
        // Response: { "embeddings": [[...]] } (2D array, one row per input string)
        var body = new { model = EmbedModel, input = text };
        var json = JsonSerializer.Serialize(body);

        var request = new HttpRequestMessage(HttpMethod.Post, "/api/embed")
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

        var response = await client.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();

        var responseJson = await response.Content.ReadAsStringAsync(ct);
        var parsed = JsonSerializer.Deserialize<OllamaEmbedResponse>(responseJson);

        var embedding = parsed?.Embeddings?[0];
        if (embedding is null || embedding.Length == 0)
            throw new InvalidOperationException($"Ollama returned empty embedding for model '{EmbedModel}'");

        logger.LogDebug("Embedded {Chars} chars → {Dims}-dim vector", text.Length, embedding.Length);
        return embedding;
    }
}

file class OllamaEmbedResponse
{
    [JsonPropertyName("embeddings")] public float[][]? Embeddings { get; set; }
}
