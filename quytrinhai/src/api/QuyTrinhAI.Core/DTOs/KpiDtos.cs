namespace QuyTrinhAI.Core.DTOs;

public record KpiInput(string Name, double Target, double Actual, string Unit);

public record KpiEvaluationRequest(string EmployeeName, string Period, List<KpiInput> Kpis);

public record KpiResult(
    string Name, double Target, double Actual,
    int AchievementPercent, string Status, string Comment);

public record KpiEvaluationResult(
    string EmployeeName, string Period,
    int OverallScore, string Rating, string Summary,
    List<KpiResult> KpiResults, List<string> Recommendations);
