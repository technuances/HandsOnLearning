using System;
using System.Collections.Generic;
using System.Text;

namespace InvestigationAgent.Retrieval.QueryProcessing
{
    /// <summary>
    /// Captures the original search query, its rewritten
    /// representation and the vocabulary expansions applied.
    /// </summary>
    public sealed record QueryRewriteResult(
        string OriginalQuery,
        string RewrittenQuery,
        IReadOnlyList<string> AppliedExpansions);
}