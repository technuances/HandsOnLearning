// Design note:
// A. Embedding generation is conditional
// The embedding model is invoked only when the retrieval strategy involves vector search.
// Lexical retrieval does not require a model invocation, which makes it less expensive from an embedding-token consumption perspective.
///
// B. Candidate count versus result count
// We have two different configuration values:
// Size = request.Top
// and:
// KNearestNeighborsCount = Math.Max(request.Top, 10)
//  Parameter	            Purpose
//  KNearestNeighborsCount	Number of nearest vector candidates requested
//  Size	                Number of final search results returned
//  For example, hybrid search can combine ten vector candidates with the lexical ranking and return the five highest-ranked results.
///
//  C. Hybrid search is a single request to Azure AI Search
// We don't execute lexical search and vector search as two independent search API calls and merge their results ourselves.

// Instead, the search request carries both representations, and Azure AI Search performs the fusion.
//
using Azure.Search.Documents;
using Azure.Search.Documents.Models;
using Shared.ModelIntegration;
using System.Net;
using System.Reflection.Metadata;
using Fields = Shared.Retrieval.KnowledgeIndexContract;

namespace InvestigationAgent.Retrieval
{
    /// <summary>
    /// Implements lexical, vector and hybrid knowledge retrieval
    /// against Azure AI Search.
    ///
    /// Translates application-level retrieval requests into
    /// provider-specific queries and normalizes the results.
    /// </summary>
    public sealed class AzureKnowledgeSearch : IKnowledgeSearch
    {
        private readonly SearchClient _searchClient;
        private readonly IEmbeddingClient _embeddingClient;

        public AzureKnowledgeSearch(
            SearchClient searchClient,
            IEmbeddingClient embeddingClient)
        {
            _searchClient = searchClient;
            _embeddingClient = embeddingClient;
        }

        public async Task<IReadOnlyList<KnowledgeSearchResult>>
            SearchAsync(
                KnowledgeSearchRequest request,
                CancellationToken cancellationToken)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(
                request.Query);

            if (request.Top is < 1 or > 50)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(request.Top));
            }

            if (!Enum.IsDefined(request.Mode))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(request.Mode));
            }

            // Azure AI Search supports more advanced configurations involving pure vector retrieval and semantic reranking,
            // but we will restrict this lab to lexical and hybrid retrieval for simplicity.
            if (request.UseSemanticReranking && request.Mode == SearchMode.Vector)
            {
                throw new ArgumentException(
                    "This lab supports semantic reranking with " +
                    "lexical and hybrid search.");
            }

            // Retrieve only the information needed for
            // reasoning and source attribution.
            var options = new SearchOptions
            {
                Size = request.Top,

                // Select = Output: Controls which fields are returned to our application in the response.
                Select =
                {
                    Fields.ChunkId,
                    Fields.DocumentId,
                    Fields.Title,
                    Fields.Section,
                    Fields.Content,
                    Fields.DocumentType,
                    Fields.Service,
                    Fields.Environment,
                    Fields.Revision,
                    Fields.UpdatedAtUtc
                }
            };

            // Restrict retrieval to knowledge applicable to the
            // operational service and environment under investigation.
            // The resulting OData filter expression will look like this: service eq 'CheckoutService' and environment eq 'Production'
            if (request.Scope is not null)
            {
                options.Filter = SearchFilter.Create(
                    $"service eq {request.Scope.Service} and environment eq {request.Scope.Environment}");
            }

            // In Azure AI Search, options.SearchFields specifies which text fields the keyword search engine should inspect when matching the user's query text (acting like the WHERE target columns for full-text search).
            if (request.Mode is SearchMode.Lexical
                or SearchMode.Hybrid)
            {
                options.SearchFields.Add(Fields.Title);
                options.SearchFields.Add(Fields.Section);
                options.SearchFields.Add(Fields.Content);
            }

            if (request.Mode is SearchMode.Vector
                or SearchMode.Hybrid)
            {
                // Represent the search query in the same
                // embedding space as the indexed knowledge chunks.
                float[][] embeddings =
                    await _embeddingClient.GenerateAsync(
                        [request.Query],
                        cancellationToken);

                float[] queryVector = embeddings[0];

                // Design note:
                // With pre-filtering, the engine restricts eligible candidates to the applicable scope during vector search.
                // With post-filtering, relevant candidates may be selected first and subsequently eliminated by the metadata filter, potentially leaving fewer results.

                // For our investigation scenario, pre-filtering is more appropriate because we want relevant knowledge from the correct environment.
                // Later, when we integrate the retrieval tool, the scope will be derived from the actual incident context instead of being arbitrarily selected by the model.
                // Metadata filtering establishes retrieval relevance boundaries in this lab; it is not a substitute for authorization or document - level access control.
                options.VectorSearch = new VectorSearchOptions
                {
                    FilterMode = VectorFilterMode.PreFilter,

                    Queries =
                    {
                        new VectorizedQuery(queryVector)
                        {
                            KNearestNeighborsCount =
                                request.UseSemanticReranking
                                    ? 50
                                    : Math.Max(request.Top, 10),

                            Fields =
                            {
                                Fields.ContentVector
                            }
                        }
                    }
                };
            }

            // Apply semantic ranking to refine the initial
            // lexical or hybrid retrieval results.
            if (request.UseSemanticReranking)
            {
                options.QueryType = SearchQueryType.Semantic;

                options.SemanticSearch = new SemanticSearchOptions
                {
                    SemanticConfigurationName =
                        Fields.SemanticConfiguration
                };
            }

            // Vector-only retrieval sends no lexical query.
            // Hybrid retrieval sends both text and vector
            // query representations in the same request.
            var response =
                request.Mode == SearchMode.Vector
                    ? await _searchClient.SearchAsync<SearchDocument>(
                        options,
                        cancellationToken)
                    : await _searchClient.SearchAsync<SearchDocument>(
                        request.Query,
                        options,
                        cancellationToken);

            var results = new List<KnowledgeSearchResult>();

            // Preserve the provider's ranking order while
            // converting results into application-level records.
            await foreach (var result in response.Value
                               .GetResultsAsync()
                               .WithCancellation(cancellationToken))
            {
                SearchDocument document = result.Document;

                results.Add(new KnowledgeSearchResult(
                    GetRequiredString(document, Fields.ChunkId),
                    GetRequiredString(document, Fields.DocumentId),
                    GetRequiredString(document, Fields.Title),
                    GetRequiredString(document, Fields.Section),
                    GetRequiredString(document, Fields.Content),
                    GetRequiredString(document, Fields.DocumentType),
                    GetRequiredString(document, Fields.Service),
                    GetRequiredString(document, Fields.Environment),

                    document.GetInt32(Fields.Revision)
                        ?? throw new InvalidOperationException(
                            "Missing document revision."),

                    document.GetDateTimeOffset(Fields.UpdatedAtUtc)
                        ?? throw new InvalidOperationException(
                            "Missing document timestamp."),

                    result.Score,
                    result.SemanticSearch?.RerankerScore));
            }

            return results;
        }

        private static string GetRequiredString(
            SearchDocument document,
            string fieldName)
        {
            return document.GetString(fieldName)
                ?? throw new InvalidOperationException(
                    $"Missing indexed field: {fieldName}");
        }
    }
}