using InvestigationAgent.Runtime;

namespace InvestigationAgent.Agents
{
    /// <summary>
    /// Describes an agent's domain behaviour and
    /// application-controlled execution requirements.
    /// </summary>
    public sealed record AgentDefinition(
        string Name,
        string Instructions,
        ExecutionPolicy Policy,
        IReadOnlyList<string> RequiredSuccessfulTools);
}