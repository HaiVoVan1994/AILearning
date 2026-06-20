using System.Text.Json;
using QuyTrinhAI.Core.DTOs;

namespace QuyTrinhAI.AI.Tools;

// The actual tool implementation — deterministic C# math.
// The LLM decides WHEN to call this; C# decides WHAT the answer is.
public static class KpiCalculator
{
    // Schema sent to the LLM so it knows the tool exists and how to call it.
    public static readonly ToolDefinition Definition = ToolDefinition.Create(
        name: "calculate_kpi_score",
        description: "Calculates the achievement percentage and performance status for a single KPI. Call this tool for every KPI in the evaluation — do not calculate percentages yourself.",
        properties: new Dictionary<string, ToolPropertySchema>
        {
            ["kpi_name"] = new ToolPropertySchema("string", "The name of the KPI being evaluated"),
            ["target"]   = new ToolPropertySchema("number", "The target value for this KPI"),
            ["actual"]   = new ToolPropertySchema("number", "The actual achieved value for this KPI"),
        },
        required: ["kpi_name", "target", "actual"]);

    // Executes when the LLM calls the tool.
    // args is the JsonElement the model passed — we extract fields and compute precisely.
    public static string Execute(JsonElement args)
    {
        var kpiName = args.GetProperty("kpi_name").GetString() ?? "";
        var target  = args.GetProperty("target").GetDouble();
        var actual  = args.GetProperty("actual").GetDouble();

        var achievementPercent = target == 0 ? 0 : (int)Math.Round(actual / target * 100);
        var status = achievementPercent >= 110 ? "Exceeded Target"
                   : achievementPercent >= 85  ? "Met Target"
                   : "Below Target";

        return JsonSerializer.Serialize(new { kpiName, achievementPercent, status });
    }
}
