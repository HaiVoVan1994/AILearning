namespace QuyTrinhAI.Core.Models;

public class EvalResult
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Module { get; set; } = "";
    public string RunId { get; set; } = "";
    public string CaseId { get; set; } = "";
    public string Description { get; set; } = "";
    public bool Passed { get; set; }
    public int DeterministicScore { get; set; }
    public int JudgeScore { get; set; }
    public string? FailureReason { get; set; }
    public string Model { get; set; } = "";
    public string PromptVersion { get; set; } = "v1";
    public DateTime RunAt { get; set; } = DateTime.UtcNow;
}
