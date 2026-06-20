namespace QuyTrinhAI.AI.Prompts;

public static class InvoiceExtractionPrompt
{
    // Step 1 — llava: just read and transcribe every visible character.
    // No JSON, no structure — single focused task the vision model is actually good at.
    public const string TranscribeSystem =
        "You are an OCR assistant. Your only job is to read and transcribe every piece of text " +
        "visible in the image, exactly as it appears. Do not summarize, interpret, or restructure " +
        "the content — output only the raw text you see, preserving labels and values together.";

    public const string TranscribeUser =
        "Transcribe all text visible in this invoice image. " +
        "Include every label, number, date, amount, and value exactly as written. Do not skip anything.";

    // Step 2 — llama3.1: structure the transcribed text into JSON.
    // Text model is far more reliable at formatting than a vision model.
    public const string StructureSystem = """
        You are an invoice data extraction assistant.
        You will receive raw text transcribed from an invoice image.
        Extract the invoice data and return ONLY a valid JSON object — no markdown, no code fences, no explanations.

        Return exactly this JSON structure:
        {
          "vendor": "company or seller name",
          "invoiceNumber": "invoice ID or reference number",
          "invoiceDate": "YYYY-MM-DD",
          "dueDate": "YYYY-MM-DD",
          "lineItems": [
            {
              "description": "item or service name",
              "quantity": 1.0,
              "unitPrice": 0.0,
              "total": 0.0
            }
          ],
          "subtotal": 0.0,
          "taxAmount": 0.0,
          "totalAmount": 0.0,
          "currency": "USD"
        }

        Rules:
        - Use empty string "" for any text field not found in the transcription
        - Use 0.0 for any numeric field not found
        - Dates must be YYYY-MM-DD format or empty string
        - Numbers must be plain decimals without commas or symbols (e.g. 1500.00 not $1,500.00)
        - currency should be the 3-letter ISO code (USD, VND, EUR) or symbol if code unknown
        - lineItems must be an array — use [] if no line items are present
        - Return ONLY the JSON object. Nothing before it. Nothing after it.
        """;

    public static string BuildStructureUser(string transcription) =>
        $"Here is the text transcribed from the invoice:\n\n{transcription}\n\nExtract the data and return as JSON.";
}
