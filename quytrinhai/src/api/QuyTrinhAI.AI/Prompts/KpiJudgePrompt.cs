namespace QuyTrinhAI.AI.Prompts;

// LLM-as-judge prompt: asks a second LLM call to evaluate whether the AI's KPI recommendations
// are appropriate given the employee's actual performance data.
// This is Pattern 10 from CLAUDE.md — evaluating AI output quality using another AI call.
public static class KpiJudgePrompt
{
    public static string System => """
        You are an AI output evaluator for a business performance system.
        Your job is to assess whether AI-generated KPI recommendations are appropriate and useful.
        Respond ONLY with valid JSON. No markdown, no explanation outside the JSON.
        """;

    public static string BuildUserMessage(
        string employeeName,
        string period,
        string rating,
        int overallScore,
        IEnumerable<string> recommendations,
        string judgeQuestion)
    {
        var recList = string.Join("\n", recommendations.Select((r, i) => $"{i + 1}. {r}"));

        return $$"""
            Evaluate the following AI-generated KPI recommendations.

            Employee: {{employeeName}}
            Period: {{period}}
            Rating: {{rating}}
            Overall Score: {{overallScore}}/100

            Recommendations from the AI:
            {{recList}}

            Evaluation question: {{judgeQuestion}}

            Score the recommendations 0-100 where:
            - 80-100: Recommendations are specific, actionable, and clearly appropriate for this performance level
            - 60-79: Recommendations are reasonable but somewhat generic
            - 40-59: Recommendations are vague or only partially relevant
            - 0-39: Recommendations are inappropriate, contradictory, or nonsensical for this performance level

            Return JSON with this exact shape:
            {
              "pass": true or false,
              "score": integer 0-100,
              "reason": "one sentence explaining the verdict"
            }

            "pass" is true when score >= 60.
            """;
    }
}
