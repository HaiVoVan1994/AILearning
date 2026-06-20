using System.Text.Json;
using QuyTrinhAI.Core.DTOs;

namespace QuyTrinhAI.Core.Interfaces;

public interface ILlmService
{
    IAsyncEnumerable<object> StreamChatAsync(string message, string userId, string module, CancellationToken ct = default);
    IAsyncEnumerable<object> StreamWithContextAsync(string question, string context, string userId, string module, CancellationToken ct = default);
    IAsyncEnumerable<object> StreamChatWithHistoryAsync(IList<MessageDto> history, string newMessage, string userId, string module, CancellationToken ct = default);

    // Streams a response using a caller-supplied system prompt (no history).
    // Used when the system prompt is assembled dynamically (e.g. with injected memory blocks).
    IAsyncEnumerable<object> StreamWithSystemPromptAsync(string systemPrompt, string userMessage, string userId, string module, CancellationToken ct = default);

    // Collects the full LLM response as a single string (no streaming).
    // Used for structured output: wait for all tokens, then parse JSON.
    Task<string> CompleteAsync(string systemPrompt, string userMessage, string userId, string module, CancellationToken ct = default);

    // Sends an image (base64-encoded) to a vision LLM alongside a text prompt.
    // Returns the full response as a string — caller must parse JSON.
    Task<string> CompleteWithImageAsync(
        string base64Image,
        string systemPrompt,
        string userMessage,
        string userId,
        string module,
        CancellationToken ct = default);

    // Agentic loop: sends messages to the LLM, executes any tool calls it requests,
    // feeds results back, and repeats until the model returns a plain text response.
    // toolExecutor(toolName, argsAsJsonElement) → result string sent back to the model.
    Task<string> CompleteWithToolsAsync(
        string systemPrompt,
        string userMessage,
        IReadOnlyList<ToolDefinition> tools,
        Func<string, JsonElement, Task<string>> toolExecutor,
        string userId,
        string module,
        CancellationToken ct = default);
}
