using InvestigationAgent.ModelIntegration;

namespace InvestigationAgent.Runtime
{
    /// <summary>
    /// Represents the terminal execution state of an agent run.
    /// </summary>
    public enum AgentRunStatus
    {
        Completed,
        Incomplete,
        LimitReached,
        Failed
    }

    /// <summary>
    /// Records a requested tool call and its execution result
    /// for subsequent investigation and evaluation.
    /// </summary>
    public sealed record AgentToolExecution(
        int ModelInvocation,
        ModelToolCall Call,
        ToolResultModelMessage Result);

    /// <summary>
    /// Captures the agent's final response, execution outcome,
    /// resource consumption and tool execution history.
    /// </summary>
    public sealed record AgentRunResult(
        AgentRunStatus Status,
        string Description,
        string? FinalResponse,
        int ModelInvocations,
        int ToolCalls,
        long ReportedTotalTokens,
        IReadOnlyList<AgentToolExecution> ToolExecutions);
}