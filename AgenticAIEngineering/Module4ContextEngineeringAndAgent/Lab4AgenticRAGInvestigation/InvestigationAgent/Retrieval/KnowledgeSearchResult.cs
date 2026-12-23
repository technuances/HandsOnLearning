// design note:
// The result does not contain the embedding vector.
// The agent needs the retrieved information and its source metadata, not the underlying numerical representation used to find that information.
namespace InvestigationAgent.Retrieval
{
    /// <summary>
    /// Represents a retrieved knowledge chunk, its source
    /// metadata and the scores produced during retrieval.
    /// </summary>
    public sealed record KnowledgeSearchResult(
        string ChunkId,
        string DocumentId,
        string Title,
        string Section,
        string Content,
        string DocumentType,
        string Service,
        string Environment,
        int Revision,
        DateTimeOffset UpdatedAtUtc,
        double? Score,
        double? RerankerScore = null);
}