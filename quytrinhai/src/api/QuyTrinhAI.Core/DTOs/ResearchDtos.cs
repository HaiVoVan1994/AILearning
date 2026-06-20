namespace QuyTrinhAI.Core.DTOs;

public record ResearchRequest(string Question);

// SSE event emitted for each reasoning step in the ReAct loop.
// stepType values: "thought" | "action" | "observation" | "finalAnswer"
public record ResearchStepEvent(
    string StepType,
    string Text,
    string? Tool = null,
    string? Input = null);
