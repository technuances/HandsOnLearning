// Design notes:
// we use two distinct Azure AI Search client types:
// Client               Responsibility
// SearchIndexClient	Create and manage index definitions
// SearchClient	        Upload, update, delete and query indexed records

// The SDK supports uploading multiple records in one call and provides individual indexing outcomes in its response, allowing the application to detect partial failures.
// We are generating embeddings and uploading records in single batches because our dataset is deliberately small. A production ingestion pipeline would typically use bounded batches, retry policies, checkpoints and incremental document processing.
using Azure.Search.Documents;
using Azure.Search.Documents.Indexes;
using Azure.Search.Documents.Models;
using KnowledgeIngestion.Knowledge;
using Shared.ModelIntegration;
using System.Text.Json;
using Fields = Shared.Retrieval.KnowledgeIndexContract;

namespace KnowledgeIngestion.Indexing
{
    /// <summary>
    /// Coordinates document loading, chunking, embedding
    /// generation and search index population.
    /// </summary>
    internal sealed class KnowledgeIngestor
    {
        private readonly SearchIndexClient _indexClient;
        private readonly IEmbeddingClient _embeddingClient;
        private readonly string _indexName;

        private readonly DocumentChunker _chunker = new();

        public KnowledgeIngestor(
            SearchIndexClient indexClient,
            IEmbeddingClient embeddingClient,
            string indexName)
        {
            _indexClient = indexClient;
            _embeddingClient = embeddingClient;
            _indexName = indexName;
        }

        public async Task IngestAsync(
            string knowledgeDirectory,
            CancellationToken cancellationToken)
        {
            string manifestPath = Path.Combine(
                knowledgeDirectory, "manifest.json");

            string manifestJson = await File.ReadAllTextAsync(
                manifestPath, cancellationToken);

            var documents =
                JsonSerializer.Deserialize<KnowledgeDocument[]>(
                    manifestJson,
                    new JsonSerializerOptions(
                        JsonSerializerDefaults.Web))
                ?? throw new InvalidOperationException(
                    "Unable to load the knowledge manifest.");

            Console.WriteLine(
                $"Knowledge documents loaded: {documents.Length}");

            var chunks = new List<KnowledgeChunk>();

            foreach (var document in documents)
            {
                string documentPath = Path.Combine(
                    knowledgeDirectory, document.FileName);

                string markdown = await File.ReadAllTextAsync(
                    documentPath, cancellationToken);

                chunks.AddRange(
                    _chunker.Chunk(document, markdown));
            }

            Console.WriteLine(
                $"Knowledge chunks generated: {chunks.Count}");

            if (chunks.Count == 0)
            {
                throw new InvalidOperationException(
                    "No knowledge chunks were generated.");
            }

            // Include the document and section titles so that
            // the embedding captures the context of the chunk.
            string[] embeddingInputs = chunks
                .Select(chunk =>
                    $"{chunk.Document.Title}\n" +
                    $"{chunk.Section}\n" +
                    $"{chunk.Content}")
                .ToArray();

            float[][] embeddings =
                await _embeddingClient.GenerateAsync(
                    embeddingInputs, cancellationToken);

            Console.WriteLine(
                $"Embeddings generated: {embeddings.Length}");

            // Provision the index before uploading records.
            var index = KnowledgeIndex.Create(
                _indexName,
                _embeddingClient.Dimensions);

            await _indexClient.CreateOrUpdateIndexAsync(
                index,
                cancellationToken: cancellationToken);

            Console.WriteLine(
                $"Search index ready: {_indexName}");

            var searchDocuments = new List<SearchDocument>();

            for (int i = 0; i < chunks.Count; i++)
            {
                KnowledgeChunk chunk = chunks[i];

                var searchDocument = new SearchDocument
                {
                    [Fields.ChunkId] = chunk.ChunkId,
                    [Fields.DocumentId] = chunk.Document.DocumentId,
                    [Fields.Title] = chunk.Document.Title,
                    [Fields.Section] = chunk.Section,
                    [Fields.Content] = chunk.Content,
                    [Fields.DocumentType] = chunk.Document.DocumentType,
                    [Fields.Service] = chunk.Document.Service,
                    [Fields.Environment] = chunk.Document.Environment,
                    [Fields.Revision] = chunk.Document.Revision,
                    [Fields.UpdatedAtUtc] = chunk.Document.UpdatedAtUtc,
                    [Fields.ContentVector] = embeddings[i]
                };

                searchDocuments.Add(searchDocument);
            }

            SearchClient searchClient =
                _indexClient.GetSearchClient(_indexName);

            var response = await searchClient.UploadDocumentsAsync(
                searchDocuments,
                cancellationToken: cancellationToken);

            // A successful HTTP response does not necessarily
            // mean that every individual record was indexed.
            foreach (var result in response.Value.Results)
            {
                if (!result.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Indexing failed for {result.Key}: " +
                        result.ErrorMessage);
                }
            }

            Console.WriteLine(
                $"Knowledge chunks indexed: {searchDocuments.Count}");
        }
    }
}