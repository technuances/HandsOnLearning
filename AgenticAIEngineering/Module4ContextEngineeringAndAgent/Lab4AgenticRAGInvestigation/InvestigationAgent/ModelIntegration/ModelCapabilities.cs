namespace InvestigationAgent.ModelIntegration
{
    /// <summary>
    /// Describes the capabilities of a configured model
    /// that are relevant to agent execution.
    /// </summary>
    public sealed record ModelCapabilities(
        bool SupportsToolCalling);
}