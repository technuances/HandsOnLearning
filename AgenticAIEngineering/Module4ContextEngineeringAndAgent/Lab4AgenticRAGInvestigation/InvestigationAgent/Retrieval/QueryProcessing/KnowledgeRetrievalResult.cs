using InvestigationAgent.Retrieval.QueryProcessing;

namespace InvestigationAgent.Retrieval
{
    /// <summary>
    /// Represents a retrieval operation, preserving the
    /// query transformation and the resulting knowledge chunks.
    /// </summary>
    public sealed record KnowledgeRetrievalResult(
        QueryRewriteResult Query,
        IReadOnlyList<KnowledgeSearchResult> Results);
}