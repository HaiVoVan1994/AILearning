namespace QuyTrinhAI.AI.Services;

// Pure in-memory BM25 (Okapi BM25) for keyword scoring over a small corpus.
// Supplements cosine similarity with exact-term signal — important for legal text
// where precise terms ("clause 7.3", "SLA breach", "99.5%") carry meaning that
// semantic embeddings can blur together.
internal static class BM25Scorer
{
    private const float K1 = 1.5f;  // term frequency saturation
    private const float B  = 0.75f; // document length normalization

    // Returns a raw BM25 score per document (same index order as documents).
    // Scores are unnormalized — divide by max before blending with cosine.
    public static float[] Score(IReadOnlyList<string> documents, string query)
    {
        var scores = new float[documents.Count];
        if (documents.Count == 0) return scores;

        var tokenizedDocs = documents.Select(Tokenize).ToArray();
        var queryTokens   = Tokenize(query);
        if (queryTokens.Length == 0) return scores;

        var n     = tokenizedDocs.Length;
        var avgdl = tokenizedDocs.Average(d => (float)d.Length);
        if (avgdl == 0f) avgdl = 1f;

        foreach (var term in queryTokens.Distinct(StringComparer.Ordinal))
        {
            // Document frequency: how many docs contain this term
            var df = tokenizedDocs.Count(d => d.Contains(term));
            if (df == 0) continue;

            // Robertson-Sparck Jones IDF — stays positive even when df >= n/2
            var idf = MathF.Log((n - df + 0.5f) / (df + 0.5f) + 1f);

            for (var i = 0; i < n; i++)
            {
                // Term frequency in this document
                var tf = tokenizedDocs[i].Count(t => t == term);
                if (tf == 0) continue;

                var dl          = (float)tokenizedDocs[i].Length;
                var numerator   = tf * (K1 + 1f);
                var denominator = tf + K1 * (1f - B + B * dl / avgdl);
                scores[i]      += idf * (numerator / denominator);
            }
        }

        return scores;
    }

    // Lowercase + split on whitespace and punctuation common in contract text.
    // Tokens shorter than 2 chars are noise (articles, stray chars).
    private static string[] Tokenize(string text) =>
        text.ToLowerInvariant()
            .Split([' ', '\t', '\n', '\r', ',', '.', ';', ':', '(', ')', '"', '\'',
                    '-', '/', '\\', '!', '?', '[', ']', '{', '}', '%', '='],
                   StringSplitOptions.RemoveEmptyEntries)
            .Where(t => t.Length > 1)
            .ToArray();
}
