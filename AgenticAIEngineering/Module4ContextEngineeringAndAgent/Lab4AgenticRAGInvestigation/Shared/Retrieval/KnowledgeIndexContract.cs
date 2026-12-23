// Design note:
// The index effectively represents a data contract between two independently executing applications.
// The ingestion application writes records according to this contract, while the investigation application queries and interprets those records.
// However, the actual index creation logic belongs exclusively to KnowledgeIngestion. We do not want the investigation agent to assume provisioning responsibilities.

namespace Shared.Retrieval
{
    /// <summary>
    /// Defines the index field names shared by the knowledge
    /// ingestion and retrieval applications.
    /// </summary>
    public static class KnowledgeIndexContract
    {
        public const string ChunkId = "chunkId";
        public const string DocumentId = "documentId";
        public const string Title = "title";
        public const string Section = "section";
        public const string Content = "content";
        public const string DocumentType = "documentType";
        public const string Service = "service";
        public const string Environment = "environment";
        public const string Revision = "revision";
        public const string UpdatedAtUtc = "updatedAtUtc";
        public const string ContentVector = "contentVector";

        public const string SemanticConfiguration =
            "knowledge-semantic";
    }
}