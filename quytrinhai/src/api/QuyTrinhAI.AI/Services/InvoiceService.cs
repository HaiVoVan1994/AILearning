using System.Text.Json;
using Microsoft.AspNetCore.Http;
using QuyTrinhAI.AI.Prompts;
using QuyTrinhAI.Core.DTOs;
using QuyTrinhAI.Core.Interfaces;

namespace QuyTrinhAI.AI.Services;

public class InvoiceService(ILlmService llm)
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public async Task<InvoiceExtractionResult> ExtractAsync(
        IFormFile file,
        string userId,
        CancellationToken ct = default)
    {
        byte[] imageBytes;
        using (var ms = new MemoryStream())
        {
            await file.CopyToAsync(ms, ct);
            imageBytes = ms.ToArray();
        }
        var base64Image = Convert.ToBase64String(imageBytes);

        // Step 1: llava reads the image and transcribes all visible text.
        // Vision model does one focused task — OCR — not OCR + JSON formatting simultaneously.
        var transcription = await llm.CompleteWithImageAsync(
            base64Image,
            InvoiceExtractionPrompt.TranscribeSystem,
            InvoiceExtractionPrompt.TranscribeUser,
            userId,
            "invoice",
            ct);

        if (string.IsNullOrWhiteSpace(transcription))
            throw new InvalidOperationException(
                "Vision model could not read any text from the image. " +
                "Ensure the image is clear and well-lit.");

        // Step 2: llama3.1 structures the plain transcription into JSON.
        // Text model is given one focused task — parsing and formatting — not vision.
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var raw = await llm.CompleteAsync(
                InvoiceExtractionPrompt.StructureSystem,
                InvoiceExtractionPrompt.BuildStructureUser(transcription),
                userId,
                "invoice",
                ct);

            var extracted = JsonExtractor.TryExtract(raw);
            if (extracted is null) continue;

            try
            {
                var result = JsonSerializer.Deserialize<InvoiceExtractionResult>(extracted, JsonOpts);
                if (result is not null) return result;
            }
            catch (JsonException) { }
        }

        throw new InvalidOperationException(
            "AI could not structure the invoice data as valid JSON after 3 attempts.");
    }
}
