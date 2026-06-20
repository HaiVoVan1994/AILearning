using QuyTrinhAI.Core.DTOs;

namespace QuyTrinhAI.AI.Prompts;

public static class KpiEvaluationPrompt
{
    // Used by EvaluateWithToolsAsync — LLM sees raw KPI numbers and calls tools for scoring.
    public static string System => """
        You are a KPI evaluation engine for a business performance system.
        Your ONLY job is to evaluate employee KPI data and return a JSON evaluation.

        RULES:
        - Respond ONLY with a valid JSON object. No explanation, no markdown, no code blocks.
        - Do not write ```json or ``` anywhere.
        - Do not write any text before or after the JSON object.
        - The JSON must match this exact schema:
          {
            "employeeName": string,
            "period": string,
            "overallScore": integer (0-100),
            "rating": "Excellent" | "Good" | "Needs Improvement" | "Unsatisfactory",
            "summary": string (2-3 sentences),
            "kpiResults": [
              {
                "name": string,
                "target": number,
                "actual": number,
                "achievementPercent": integer,
                "status": "Exceeded Target" | "Met Target" | "Below Target",
                "comment": string (1 sentence)
              }
            ],
            "recommendations": [string] (2-3 items)
          }

        Rating guide:
        - Excellent: overall achievement >= 110%
        - Good: 85-109%
        - Needs Improvement: 70-84%
        - Unsatisfactory: < 70%

        achievementPercent = round((actual / target) * 100).
        overallScore = average of all achievementPercent values, capped at 100.
        status: "Exceeded Target" if achievementPercent >= 110, "Met Target" if >= 85, otherwise "Below Target".
        """;

    // Used by EvaluateAsync (structured output) — C# has already computed scores.
    // LLM only writes prose: summary, per-KPI comments, and recommendations.
    // System prompt is intentionally minimal — rating-specific directives go in the user message
    // so llama3.1 (8B) sees them at high attention, not buried in a long system prompt.
    public static string ProseSystem => """
        You are a KPI evaluation assistant. You receive employee KPI data with pre-computed scores.
        Write a performance summary, a one-sentence comment per KPI, and recommendations.

        Respond ONLY with a valid JSON object. No markdown, no code blocks, no extra text.
        Schema:
        {
          "summary": "2-3 sentences",
          "kpiResults": [{ "name": "exact KPI name", "comment": "1 sentence" }],
          "recommendations": ["string", "string"]
        }
        """;

    // Used by EvaluateWithToolsAsync — sends raw KPI numbers for tool-based scoring.
    public static string BuildUserMessage(KpiEvaluationRequest req)
    {
        var kpiLines = string.Join("\n", req.Kpis.Select(k =>
            $"- {k.Name}: target={k.Target} {k.Unit}, actual={k.Actual} {k.Unit}"));

        return $"""
            Evaluate the following employee KPIs and return ONLY the JSON object.

            Employee: {req.EmployeeName}
            Period: {req.Period}
            KPIs:
            {kpiLines}
            """;
    }

    // Used by EvaluateAsync — sends pre-computed scores so LLM writes specific prose.
    public static string BuildProseUserMessage(
        KpiEvaluationRequest req,
        int overallScore,
        string rating,
        IReadOnlyList<(string Name, double Target, double Actual, string Unit, int AchievementPercent, string Status)> kpiData)
    {
        var directive = rating switch
        {
            "Excellent" =>
                "INSTRUCTION: This employee EXCEEDS all targets. Recommendations MUST focus on stretch goals, " +
                "leadership opportunities, and mentoring peers. Do NOT write improvement suggestions.",
            "Good" =>
                "INSTRUCTION: This employee meets targets. Recommendations should sustain momentum and identify " +
                "specific growth opportunities. Keep language positive and forward-looking.",
            "Needs Improvement" =>
                "INSTRUCTION: This employee is BELOW target. Recommendations MUST name each underperforming KPI " +
                "and provide a concrete corrective action with a timeline (e.g. 'improve X from 75% to 85% by Q3').",
            "Unsatisfactory" =>
                "INSTRUCTION: This employee is SIGNIFICANTLY UNDERPERFORMING. Use urgent language. Name every " +
                "failing KPI. Recommend an immediate performance improvement plan with a review date and manager check-ins.",
            _ => ""
        };

        var hasZeroKpi = kpiData.Any(k => k.Actual == 0);
        var zeroNote = hasZeroKpi
            ? "\nNOTE: One or more KPIs have actual=0. Flag these by name and recommend investigating why work was not started."
            : "";

        var hasMixed = kpiData.Any(k => k.Status == "Exceeded Target") && kpiData.Any(k => k.Status == "Below Target");
        var mixedNote = hasMixed
            ? "\nNOTE: Mixed performance — some KPIs exceeded target while others failed. Recommendations MUST acknowledge both the strong KPI(s) by name AND address the failing KPI(s) with specific actions."
            : "";

        var kpiLines = string.Join("\n", kpiData.Select(k =>
            $"- {k.Name}: target={k.Target} {k.Unit}, actual={k.Actual} {k.Unit}, achievement={k.AchievementPercent}%, status={k.Status}"));

        return $"""
            {directive}{zeroNote}{mixedNote}

            Write a performance evaluation for the following employee. Return ONLY the JSON object.

            Employee: {req.EmployeeName}
            Period: {req.Period}
            Overall Score: {overallScore}/100
            Rating: {rating}

            KPI Results:
            {kpiLines}
            """;
    }
}
