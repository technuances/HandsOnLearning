namespace Lab2ModelIntegrationAndAbstraction
{
    /// <summary>
    /// Defines the responsibilities, model requirements
    /// and execution boundaries of an agent.
    /// Contains configuration, not execution behaviour.
    /// </summary>
    public sealed record AgentDefinition(
        string Name,
        string Instructions,
        string ModelKey,
        bool RequiresToolCalling,
        int MaxModelInvocations = 8,
        int MaxToolCalls = 6);
}