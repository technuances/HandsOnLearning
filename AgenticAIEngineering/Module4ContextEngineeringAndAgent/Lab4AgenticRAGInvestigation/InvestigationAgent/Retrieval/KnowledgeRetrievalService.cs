// Design note:
// This component establishes a clear architectural distinction:
//  Component                   Responsibility
//  IQueryRewriter	            Optimize the search query
//  IKnowledgeSearch	        Execute a retrieval request
//  KnowledgeRetrievalService	Coordinate the retrieval workflow

using InvestigationAgent.Retrieval.QueryProcessing;

namespace InvestigationAgent.Retrieval
{
    /// <summary>
    /// Coordinates application-level query processing and
    /// provider-independent knowledge retrieval.
    /// </summary>
    public sealed class KnowledgeRetrievalService
    {
        private readonly IQueryRewriter _queryRewriter;
        private readonly IKnowledgeSearch _knowledgeSearch;

        public KnowledgeRetrievalService(
            IQueryRewriter queryRewriter,
            IKnowledgeSearch knowledgeSearch)
        {
            _queryRewriter = queryRewriter;
            _knowledgeSearch = knowledgeSearch;
        }

        public async Task<KnowledgeRetrievalResult> RetrieveAsync(
            KnowledgeSearchRequest request,
            bool rewriteQuery,
            CancellationToken cancellationToken)
        {
            QueryRewriteResult processedQuery = rewriteQuery
                ? await _queryRewriter.RewriteAsync(
                    request.Query,
                    cancellationToken)
                : new QueryRewriteResult(
                    request.Query,
                    request.Query,
                    []);

            // Preserve the requested retrieval strategy, scope
            // and ranking options while replacing the query.
            var effectiveRequest = request with
            {
                Query = processedQuery.RewrittenQuery
            };

            var results = await _knowledgeSearch.SearchAsync(
                effectiveRequest,
                cancellationToken);

            return new KnowledgeRetrievalResult(
                processedQuery,
                results);
        }
    }
}