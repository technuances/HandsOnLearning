namespace OnboardingAgent.Runtime
{
    /// <summary>
    /// Describes how the agent execution terminated.
    /// </summary>
    public enum AgentRunStatus
    {
        Completed,
        Failed,
        Cancelled,
        LimitReached,
        UnknownOutcome
    }

    /// <summary>
    /// Represents the terminal outcome of an agent run,
    /// including execution state and the final model response.
    /// </summary>
    public sealed record AgentRunResult(
        AgentRunStatus Status,
        string Description,
        AgentExecutionState State,
        string? FinalResponse = null);
}