// Design note:
// For this lab, we will implement a lightweight, rule-based query rewriter.
// We do not need an additional generative model invocation to demonstrate the concept.
// We are defining an asynchronous contract so that a future implementation can use a language model or an external vocabulary service without changing its consuming components.
namespace InvestigationAgent.Retrieval.QueryProcessing
{
    /// <summary>
    /// Transforms an existing search query into a representation
    /// intended to improve retrieval relevance while preserving
    /// the original information objective.
    /// </summary>
    public interface IQueryRewriter
    {
        Task<QueryRewriteResult> RewriteAsync(
            string query,
            CancellationToken cancellationToken);
    }
}