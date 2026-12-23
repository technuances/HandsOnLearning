namespace InvestigationAgent.Runtime
{
    /// <summary>
    /// Establishes the execution and resource consumption
    /// boundaries of an agent run.
    /// </summary>
    public sealed record ExecutionPolicy(
        int MaxModelInvocations = 10,
        int MaxToolCalls = 15,
        int MaxParallelToolCalls = 3,
        int MaxOutputTokens = 4096);
}