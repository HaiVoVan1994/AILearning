using System.Text.RegularExpressions;

namespace QuyTrinhAI.AI.Services;

public static partial class JsonExtractor
{
    [GeneratedRegex(@"\{[\s\S]*\}", RegexOptions.None)]
    private static partial Regex JsonObjectRegex();

    [GeneratedRegex(@"\[[\s\S]*\]", RegexOptions.None)]
    private static partial Regex JsonArrayRegex();

    [GeneratedRegex(@"^```(?:json)?\s*|\s*```$", RegexOptions.Multiline)]
    private static partial Regex FenceRegex();

    public static string? TryExtract(string raw)
    {
        var trimmed = raw.Trim();

        // Happy path: valid JSON directly (object or array)
        if (IsJsonObject(trimmed) || IsJsonArray(trimmed))
            return trimmed;

        // Strip markdown fences: ```json ... ``` or ``` ... ```
        var fenceStripped = FenceRegex().Replace(trimmed, "").Trim();
        if (IsJsonObject(fenceStripped) || IsJsonArray(fenceStripped))
            return fenceStripped;

        // Last resort: extract first { ... } or [ ... ] block via regex
        var objMatch = JsonObjectRegex().Match(fenceStripped);
        if (objMatch.Success) return objMatch.Value;

        var arrMatch = JsonArrayRegex().Match(fenceStripped);
        return arrMatch.Success ? arrMatch.Value : null;
    }

    private static bool IsJsonObject(string s) => s.StartsWith('{') && s.EndsWith('}');
    private static bool IsJsonArray(string s) => s.StartsWith('[') && s.EndsWith(']');
}
