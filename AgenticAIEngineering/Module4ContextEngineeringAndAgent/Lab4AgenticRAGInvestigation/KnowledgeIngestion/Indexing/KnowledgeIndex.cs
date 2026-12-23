// Design notes:

// This is where several concepts covered in Module 4 come together.
//  Index configuration	        Purpose
//  Searchable text fields	    Lexical or keyword search
//  Vector field	            Embedding-based similarity search
//  Filterable metadata	        Restrict retrieval by service, environment or document type
//  Sortable timestamp	        Support recency-based ordering where required
//  Semantic configuration	    Identify the text fields used for semantic reranking
//  Unique chunk identifier	    Document identity and source attribution

//  The vector profile uses HNSW (Hierarchical Navigable Small World), an approximate nearest-neighbor search algorithm, with cosine similarity as the configured metric. Source: https://learn.microsoft.com/en-us/dotnet/api/azure.search.documents.indexes.models.hnswalgorithmconfiguration?view=azure-dotnet
//  For our dataset of limited chunks, the performance benefits of approximate nearest-neighbor search will be negligible. We are configuring it to demonstrate an approach that also applies to larger knowledge collections.

//  Notice that the vector field has IsHidden = true. We need the vectors for similarity search, but we do not need to return their numerical values to the agent.

using Azure.Search.Documents.Indexes.Models;
using Fields = Shared.Retrieval.KnowledgeIndexContract;

namespace KnowledgeIngestion.Indexing
{
    /// <summary>
    /// Defines the Azure AI Search index schema for
    /// lexical, vector and semantic retrieval.
    /// </summary>
    internal static class KnowledgeIndex
    {
        private const string VectorProfile =
            "knowledge-vector-profile";

        private const string VectorAlgorithm =
            "knowledge-hnsw";

        public static SearchIndex Create(
            string indexName,
            int dimensions)
        {
            return new SearchIndex(indexName)
            {
                Fields =
                {
                    new SimpleField(
                        Fields.ChunkId,
                        SearchFieldDataType.String)
                    {
                        IsKey = true
                    },

                    new SimpleField(
                        Fields.DocumentId,
                        SearchFieldDataType.String)
                    {
                        IsFilterable = true
                    },

                    new SearchableField(Fields.Title),

                    new SearchableField(Fields.Section),

                    new SearchableField(Fields.Content),

                    new SimpleField(
                        Fields.DocumentType,
                        SearchFieldDataType.String)
                    {
                        IsFilterable = true
                    },

                    new SimpleField(
                        Fields.Service,
                        SearchFieldDataType.String)
                    {
                        IsFilterable = true
                    },

                    new SimpleField(
                        Fields.Environment,
                        SearchFieldDataType.String)
                    {
                        IsFilterable = true
                    },

                    new SimpleField(
                        Fields.Revision,
                        SearchFieldDataType.Int32)
                    {
                        IsFilterable = true
                    },

                    new SimpleField(
                        Fields.UpdatedAtUtc,
                        SearchFieldDataType.DateTimeOffset)
                    {
                        IsFilterable = true,
                        IsSortable = true
                    },

                    new VectorSearchField(
                        Fields.ContentVector,
                        dimensions,
                        VectorProfile)
                    {
                        IsHidden = true
                    }
                },

                VectorSearch = new VectorSearch
                {
                    Algorithms =
                    {
                        new HnswAlgorithmConfiguration(
                            VectorAlgorithm)
                        {
                            Parameters = new HnswParameters
                            {
                                Metric =
                                    VectorSearchAlgorithmMetric.Cosine
                            }
                        }
                    },

                    Profiles =
                    {
                        new VectorSearchProfile(
                            VectorProfile,
                            VectorAlgorithm)
                    }
                },

                SemanticSearch = new SemanticSearch
                {
                    Configurations =
                    {
                        new SemanticConfiguration(
                            Fields.SemanticConfiguration,
                            new SemanticPrioritizedFields
                            {
                                TitleField =
                                    new SemanticField(Fields.Title),

                                ContentFields =
                                {
                                    new SemanticField(Fields.Content)
                                }
                            })
                    }
                }
            };
        }
    }
}