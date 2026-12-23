// Design note:
// A relevant staging runbook may describe the same failure pattern as a production runbook, but it may contain inappropriate configuration values or diagnostic procedures for the incident under investigation.
// Scope is therefore a constraint on retrieval, not merely a relevance preference.
namespace InvestigationAgent.Retrieval
{
    /// <summary>
    /// Defines the operational scope within which knowledge
    /// retrieval is expected to take place.
    /// </summary>
    public sealed record KnowledgeScope(
        string Service,
        string Environment);
}