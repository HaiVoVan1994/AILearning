namespace QuyTrinhAI.Core.DTOs;

// SSE event emitted for each agent step in the parallel vendor risk check.
// stepType: "start" | "agent_done" | "synthesis"
// agentName: "all" | "contract" | "invoice" | "search" | "orchestrator"
public record VendorRiskStepEvent(string StepType, string AgentName, string Text);

// Emitted once after synthesis — the structured risk score before the streaming narrative.
public record VendorRiskResultEvent(int RiskScore, string RiskLevel, string[] RiskFactors);
