// Design note:
// There is a one-to-many relationship between a source document and its chunks.
// This relationship is particularly important for source attribution when the agent eventually produces its investigation findings.

namespace KnowledgeIngestion.Knowledge
{
    /// <summary>
    /// Represents a searchable section of a source document
    /// while preserving its original document identity.
    /// </summary>
    internal sealed record KnowledgeChunk(
        string ChunkId,
        KnowledgeDocument Document,
        string Section,
        string Content);
}