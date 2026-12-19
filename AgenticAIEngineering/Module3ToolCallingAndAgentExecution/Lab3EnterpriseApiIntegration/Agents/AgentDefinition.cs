using OnboardingAgent.Tools;

namespace OnboardingAgent.Agents
{
    /// <summary>
    /// Defines the resource consumption and execution
    /// boundaries of an individual agent run.
    /// </summary>
    public sealed record AgentExecutionPolicy(
        int MaxModelInvocations = 8,
        int MaxToolCalls = 12,
        int MaxOutputTokens = 4096,
        bool AllowParallelToolCalls = true);

    /// <summary>
    /// Describes an agent's domain behaviour, model
    /// requirements and operational policies.
    /// </summary>
    public sealed record AgentDefinition(
        string Name,
        string Instructions,
        string ModelKey,
        bool RequiresToolCalling,
        ToolExecutionPolicy ToolPolicy,
        AgentExecutionPolicy ExecutionPolicy);
}