namespace QuyTrinhAI.Core.DTOs;

public record ModuleUsage(
    string Module,
    int Calls,
    int InputTokens,
    int OutputTokens,
    double EstimatedCostUsd);

public record DailyUsage(
    string Date,
    int Calls,
    int InputTokens,
    int OutputTokens);

public record UsageSummaryResponse(
    int PeriodDays,
    int TotalCalls,
    int TotalInputTokens,
    int TotalOutputTokens,
    double EstimatedProdCostUsd,
    IReadOnlyList<ModuleUsage> ByModule,
    IReadOnlyList<DailyUsage> ByDay);
