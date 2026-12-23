// Design notes:
// An important architectural distinction
// The model controls the information requirement, expressed through the search query.

// The application controls the retrieval strategy.
// Decision	                                    Responsibility
// What information to search for	            Model
// When to search	                            Model
// Whether another search is necessary	        Model
// Query rewriting	                            Query-processing component
// Search mode	                                Tool configuration
// Maximum returned chunks	                    Tool configuration
// Service and environment scope	            Incident context
// Semantic reranking	                        Tool configuration and search provider


//We are deliberately not exposing SearchMode, Top, Scope or UseSemanticReranking as model arguments.
//These are engineering configuration decisions rather than investigation intelligence requirements for this particular lab.

using InvestigationAgent.ModelIntegration;
using InvestigationAgent.OperationalData;
using InvestigationAgent.Retrieval;
using System.Text.Json;

namespace InvestigationAgent.Tools
{
    /// <summary>
    /// Retrieves knowledge relevant to a model-generated
    /// information requirement within the current incident scope.
    ///
    /// Delegates query processing, hybrid retrieval and
    /// semantic reranking to the knowledge retrieval service.
    /// </summary>
    public sealed class SearchKnowledgeTool
        : IInvestigationTool
    {
        private readonly KnowledgeRetrievalService
            _retrievalService;

        private readonly IncidentContext _incident;

        public ModelToolDefinition Definition { get; } =
            new(
                "search_knowledge",
                "Searches architecture documentation, operational " +
                "runbooks and historical incident reports for " +
                "information relevant to the investigation. " +
                "Use focused search queries derived from operational " +
                "observations or unresolved investigation questions. " +
                "The tool may be called multiple times with different " +
                "queries as the investigation progresses. " +
                "Historical incidents do not establish the cause " +
                "of the current incident.",
                JsonSerializer.SerializeToElement(new
                {
                    type = "object",
                    properties = new
                    {
                        query = new
                        {
                            type = "string",
                            description =
                                "A focused knowledge search query."
                        }
                    },
                    required = new[] { "query" },
                    additionalProperties = false
                }));

        public SearchKnowledgeTool(
            KnowledgeRetrievalService retrievalService,
            IncidentContext incident)
        {
            _retrievalService = retrievalService;
            _incident = incident;
        }

        public async Task<string> ExecuteAsync(
            JsonElement arguments,
            CancellationToken cancellationToken)
        {
            string query =
                ToolArguments.GetRequiredQuery(arguments);

            // Derive the retrieval scope from the established
            // incident context, not from model-generated arguments.
            var scope = new KnowledgeScope(
                _incident.Service,
                _incident.Environment);

            var request = new KnowledgeSearchRequest(
                Query: query,
                Mode: SearchMode.Hybrid,
                Top: 5,
                Scope: scope,
                UseSemanticReranking: true);

            var retrieval =
                await _retrievalService.RetrieveAsync(
                    request,
                    rewriteQuery: true,
                    cancellationToken: cancellationToken);

            return ToolJson.Serialize(new
            {
                status = "Succeeded",
                incidentId = _incident.IncidentId,
                scope,
                query = retrieval.Query,
                results = retrieval.Results
            });
        }
    }
}