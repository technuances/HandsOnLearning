// This record corresponds to an entry in manifest.json.
namespace KnowledgeIngestion.Knowledge
{
    /// <summary>
    /// Describes a source knowledge document and its
    /// associated metadata.
    /// </summary>
    internal sealed record KnowledgeDocument(
        string DocumentId,
        string Title,
        string DocumentType,
        string Service,
        string Environment,
        int Revision,
        DateTimeOffset UpdatedAtUtc,
        string FileName);
}