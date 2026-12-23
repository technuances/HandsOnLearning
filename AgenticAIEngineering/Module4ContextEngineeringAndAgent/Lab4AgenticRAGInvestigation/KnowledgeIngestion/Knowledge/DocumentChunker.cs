// Design note:
// Why section-based chunking?

//Our knowledge documents have deliberately been organized into meaningful sections.

//For instance, a database connection pool runbook may contain:
//-Symptoms.
//- Diagnostic procedure.
//- Investigation considerations.

//Rather than splitting at arbitrary character or token boundaries, we preserve these information units.
//The chunking strategy is deterministic for an unchanged document. Repeated ingestion will therefore produce the same chunk identifiers.
//For production systems with arbitrary documents, we would need additional handling for large sections, document revisions, deleted sections and stale index entries.

using System.Text.RegularExpressions;

namespace KnowledgeIngestion.Knowledge
{
    /// <summary>
    /// Divides structured Markdown documents into
    /// independently searchable sections.
    /// </summary>
    internal sealed class DocumentChunker
    {
        public IReadOnlyList<KnowledgeChunk> Chunk(
            KnowledgeDocument document,
            string markdown)
        {
            var chunks = new List<KnowledgeChunk>();

            // Each second-level Markdown heading defines
            // a meaningful information boundary.
            string[] sections = Regex.Split(
                markdown, @"(?m)^##[ \t]+");

            // The first element contains the document title
            // and any content preceding the first section.
            foreach (string section in sections.Skip(1))
            {
                string[] parts = section.Split('\n', 2);

                if (parts.Length != 2)
                {
                    continue;
                }

                string heading = parts[0].Trim();
                string content = parts[1].Trim();

                if (string.IsNullOrWhiteSpace(content))
                {
                    continue;
                }

                string chunkId =
                    $"{document.DocumentId}-{chunks.Count + 1:D2}";

                chunks.Add(new KnowledgeChunk(
                    chunkId,
                    document,
                    heading,
                    content));
            }

            return chunks;
        }
    }
}