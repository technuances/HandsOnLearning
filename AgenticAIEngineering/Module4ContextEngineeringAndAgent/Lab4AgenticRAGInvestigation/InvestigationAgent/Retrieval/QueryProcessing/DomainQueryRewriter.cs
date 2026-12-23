// Design note:
// For this lab, we will implement a lightweight, rule-based query rewriter.
// We do not need an additional generative model invocation to demonstrate the concept.

// What is the intelligence here?
// The component maintains knowledge of equivalent domain terminology.

// Consider the following input:
// Original queryRequests are waiting too long for an available database connection
// Domain vocabulary expansion

// Rewritten query:
// Requests are waiting too long for an available database connection database connection acquisition

// The rewriter has added terminology that is more likely to occur in operational runbooks, without replacing the original information requirement.
// This is one specific form of query rewriting, known as query expansion.

//A more sophisticated implementation could use:
//-Enterprise terminology and synonym dictionaries.
//- A domain-specific language model.
//- A dedicated query optimization service.
//- Feedback from previous retrieval results.
//The current rule set is deliberately small and does not guarantee improved retrieval in every case. Its purpose is to demonstrate an explicit, independently replaceable query-processing stage.

namespace InvestigationAgent.Retrieval.QueryProcessing
{
    /// <summary>
    /// Expands search queries using known operational terminology.
    ///
    /// Preserves the original query while introducing equivalent
    /// domain vocabulary to improve retrieval opportunities.
    /// </summary>
    public sealed class DomainQueryRewriter : IQueryRewriter
    {
        private static readonly
            (string Phrase, string Expansion)[] Rules =
        [
            (
                "available database connection",
                "database connection acquisition"
            ),
            (
                "DB_CONN_ACQUIRE_TIMEOUT",
                "database connection acquisition timeout"
            ),
            (
                "pool ran out of connections",
                "connection pool exhaustion"
            ),
            (
                "PAYMENT_REQUEST_TIMEOUT",
                "payment request timeout"
            )
        ];

        public Task<QueryRewriteResult> RewriteAsync(
            string query,
            CancellationToken cancellationToken)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(query);

            cancellationToken.ThrowIfCancellationRequested();

            string rewrittenQuery = query.Trim();

            var appliedExpansions = new List<string>();

            foreach (var rule in Rules)
            {
                // Expand only recognized terminology.
                // Do not introduce unsupported failure hypotheses.
                if (query.Contains(
                        rule.Phrase,
                        StringComparison.OrdinalIgnoreCase) &&
                    !rewrittenQuery.Contains(
                        rule.Expansion,
                        StringComparison.OrdinalIgnoreCase))
                {
                    rewrittenQuery += $" {rule.Expansion}";

                    appliedExpansions.Add(rule.Expansion);
                }
            }

            return Task.FromResult(new QueryRewriteResult(
                query,
                rewrittenQuery,
                appliedExpansions));
        }
    }
}