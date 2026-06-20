using System.Text.Json;
using Microsoft.AspNetCore.Http;
using QuyTrinhAI.AI.Prompts;
using QuyTrinhAI.Core.DTOs;
using QuyTrinhAI.Core.Interfaces;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace QuyTrinhAI.AI.Services;

public class HrScreeningService(ILlmService llm)
{
    private const int MaxRetries = 2;
    private const int MaxCandidates = 10;

    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    // Internal record includes jobTitle so the LLM can extract it from the JD in the system prompt.
    // jobTitle is the same for all CVs but we pull it from the first successful evaluation.
    private record CandidateEvaluation(
        string JobTitle,
        string CandidateName,
        int OverallScore,
        string MatchLevel,
        List<string> MatchedSkills,
        List<string> MissingSkills,
        int YearsOfExperience,
        string ExperienceSummary,
        string Reasoning,
        string Recommendation
    );

    public async Task<HrScreeningResult> ScreenAsync(
        string jdText,
        IFormFileCollection cvFiles,
        string userId,
        CancellationToken ct = default)
    {
        var systemPrompt = HrScreeningPrompt.BuildSystem(jdText);
        var scores = new List<CandidateScore>();
        var jobTitle = "Position";

        foreach (var file in cvFiles.Take(MaxCandidates))
        {
            string cvText;
            try
            {
                cvText = await ExtractTextAsync(file, ct);
            }
            catch
            {
                scores.Add(FallbackScore(file.FileName, "Could not extract text from this file."));
                continue;
            }

            var userMessage = HrScreeningPrompt.BuildUserMessage(cvText);
            CandidateScore? score = null;

            for (var attempt = 0; attempt <= MaxRetries; attempt++)
            {
                try
                {
                    var raw = await llm.CompleteAsync(systemPrompt, userMessage, userId, "hr-screening", ct);
                    var extracted = JsonExtractor.TryExtract(raw);
                    if (extracted is null) continue;

                    var eval = JsonSerializer.Deserialize<CandidateEvaluation>(extracted, JsonOpts);
                    if (eval is null) continue;

                    if (!string.IsNullOrWhiteSpace(eval.JobTitle) && jobTitle == "Position")
                        jobTitle = eval.JobTitle;

                    score = new CandidateScore(
                        eval.CandidateName,
                        Math.Clamp(eval.OverallScore, 0, 100),
                        eval.MatchLevel,
                        eval.MatchedSkills ?? [],
                        eval.MissingSkills ?? [],
                        eval.YearsOfExperience,
                        eval.ExperienceSummary,
                        eval.Reasoning,
                        eval.Recommendation
                    );
                    break;
                }
                catch (JsonException) when (attempt < MaxRetries) { }
            }

            scores.Add(score ?? FallbackScore(file.FileName, "AI could not evaluate this CV after multiple attempts."));
        }

        var ranked = scores.OrderByDescending(s => s.OverallScore).ToList();
        return new HrScreeningResult(jobTitle, ranked.Count, ranked);
    }

    private static async Task<string> ExtractTextAsync(IFormFile file, CancellationToken ct)
    {
        var contentType = file.ContentType.ToLowerInvariant();
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();

        if (contentType == "application/pdf" || extension == ".pdf")
            return ExtractPdfText(file);

        if (contentType.StartsWith("text/") || extension is ".txt" or ".md")
        {
            using var reader = new StreamReader(file.OpenReadStream());
            return await reader.ReadToEndAsync(ct);
        }

        throw new NotSupportedException(
            $"File '{file.FileName}' is not supported. Upload PDF or plain text (.txt) files.");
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

    private static CandidateScore FallbackScore(string fileName, string reason) =>
        new(
            CandidateName: Path.GetFileNameWithoutExtension(fileName),
            OverallScore: 0,
            MatchLevel: "Weak Match",
            MatchedSkills: [],
            MissingSkills: [],
            YearsOfExperience: 0,
            ExperienceSummary: reason,
            Reasoning: reason,
            Recommendation: "Not recommended"
        );
}
