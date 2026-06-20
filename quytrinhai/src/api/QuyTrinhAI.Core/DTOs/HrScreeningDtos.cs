namespace QuyTrinhAI.Core.DTOs;

public record CandidateScore(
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

public record HrScreeningResult(
    string JobTitle,
    int TotalCandidates,
    List<CandidateScore> RankedCandidates
);
