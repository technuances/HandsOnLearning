namespace InvestigationAgent.Retrieval
{
    /// <summary>
    /// Defines a provider-independent capability for
    /// retrieving relevant knowledge from a searchable corpus.
    /// </summary>
    public interface IKnowledgeSearch
    {
        Task<IReadOnlyList<KnowledgeSearchResult>> SearchAsync(
            KnowledgeSearchRequest request,
            CancellationToken cancellationToken);
    }
}