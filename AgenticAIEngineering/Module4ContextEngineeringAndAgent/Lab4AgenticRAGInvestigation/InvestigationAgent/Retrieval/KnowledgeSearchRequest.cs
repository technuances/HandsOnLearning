// Design note:
// The retrieval request does not contain Azure-specific constructs.
// The consuming component specifies what it wants to retrieve without understanding the underlying search provider's API.
namespace InvestigationAgent.Retrieval
{
    /// <summary>
    /// Represents a knowledge retrieval request, including
    /// retrieval strategy, scope and ranking requirements.
    /// </summary>
    public sealed record KnowledgeSearchRequest(
        string Query,
        SearchMode Mode = SearchMode.Hybrid,
        int Top = 5,
        KnowledgeScope? Scope = null,
        bool UseSemanticReranking = false);
}