using Azure.Core;
using Azure.Identity;
using Azure.Search.Documents;
using InvestigationAgent.Agents;
using InvestigationAgent.Evaluation;
using InvestigationAgent.ModelIntegration;
using InvestigationAgent.OperationalData;
using InvestigationAgent.Retrieval;
using InvestigationAgent.Retrieval.QueryProcessing;
using InvestigationAgent.Runtime;
using InvestigationAgent.Tools;
using Microsoft.Extensions.Configuration;
using Shared.ModelIntegration;

namespace InvestigationAgent
{
    /// <summary>
    /// Serves as the application entry point for the
    /// investigation agent.
    ///
    /// Initially provides a retrieval test harness to
    /// evaluate knowledge retrieval independently of
    /// generative inference and agent execution.
    /// </summary>
    internal class Program
    {
        static async Task Main(string[] args)
        {
            if (args is ["--inspect-incident", var incidentId])
            {
                await InspectIncidentAsync(incidentId);
                return;
            }

            if (args is ["--test-tools", var testIncidentId, var testQuery])
            {
                await TestToolsAsync(testIncidentId, testQuery);
                return;
            }

            if (args is ["--investigate", var evaluationIncidentId, "--evaluate"])
            {
                await RunInvestigationAsync(
                    evaluationIncidentId,
                    evaluate: true);

                return;
            }

            if (args is ["--investigate", var investigationIncidentId])
            {
                await RunInvestigationAsync(investigationIncidentId);
                return;
            }

            if (args.Length < 3 || args[0] != "--search")
            {
                Console.WriteLine(
                                    "Usage: InvestigationAgent --search " +
                                    "<lexical|vector|hybrid|all> \"<query>\" " +
                                    "[--rewrite] [--scope <service> <environment>] " +
                                    "[--semantic]");

                return;
            }

            

            SearchMode[] modes = args[1].ToLowerInvariant() switch
            {
                "lexical" => [SearchMode.Lexical],
                "vector" => [SearchMode.Vector],
                "hybrid" => [SearchMode.Hybrid],

                "all" =>
                [
                    SearchMode.Lexical,
                    SearchMode.Vector,
                    SearchMode.Hybrid
                ],

                _ => []
            };

            if (modes.Length == 0)
            {
                Console.WriteLine("Unsupported search mode.");
                return;
            }

            string query = args[2];
            bool rewriteQuery = false;
            bool useSemanticReranking = false;

            KnowledgeScope? scope = null;

            for (int i = 3; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--rewrite":
                        rewriteQuery = true;
                        break;

                    case "--semantic":
                        useSemanticReranking = true;
                        break;

                    case "--scope" when i + 2 < args.Length:
                        scope = new KnowledgeScope(
                            args[++i],
                            args[++i]);
                        break;

                    default:
                        Console.WriteLine(
                            $"Invalid search option: {args[i]}");
                        return;
                }
            }

            if (useSemanticReranking &&
                modes.Contains(SearchMode.Vector))
            {
                Console.WriteLine(
                    "Select lexical or hybrid mode when " +
                    "using semantic reranking.");
                return;
            }

            IConfiguration configuration =
                new ConfigurationBuilder()
                    .SetBasePath(AppContext.BaseDirectory)
                    .AddJsonFile("appsettings.json")
                    .AddEnvironmentVariables()
                    .Build();

            var credential = new AzureCliCredential();

            using var httpClient = new HttpClient();


            // assemble the retrieval orchestration component:
            var retrievalService = CreateKnowledgeRetrievalService(configuration,
                                                                    credential,
                                                                    httpClient);

            Console.WriteLine($"Query: {query}");

            foreach (SearchMode mode in modes)
            {
                var request = new KnowledgeSearchRequest(
                    Query: query,
                    Mode: mode,
                    Top: 5,
                    Scope: scope,
                    UseSemanticReranking: useSemanticReranking);

                var retrieval = await retrievalService.RetrieveAsync(
                    request,
                    rewriteQuery,
                    CancellationToken.None);

                Console.WriteLine();
                Console.WriteLine(
                    $"Effective query: {retrieval.Query.RewrittenQuery}");

                Console.WriteLine(
                    $"Query expansions: " +
                    string.Join(", ", retrieval.Query.AppliedExpansions));

                Console.WriteLine(
                    $"Scope: {scope?.Service ?? "All"} / " +
                    $"{scope?.Environment ?? "All"}");

                Console.WriteLine(
                    $"Semantic reranking: {useSemanticReranking}");

                DisplayResults(mode, retrieval.Results);
            }
        }

        private static void DisplayResults(
            SearchMode mode,
            IReadOnlyList<KnowledgeSearchResult> results)
        {
            Console.WriteLine();
            Console.WriteLine($"===== {mode} Search =====");
            Console.WriteLine($"Results: {results.Count}");

            for (int i = 0; i < results.Count; i++)
            {
                var result = results[i];

                Console.WriteLine();
                Console.WriteLine(
                    $"Rank: {i + 1}");

                Console.WriteLine(
                    $"Score: {result.Score?.ToString("F6") ?? "N/A"}");

                if (result.RerankerScore.HasValue)
                {
                    Console.WriteLine(
                        $"Semantic reranker score: " +
                        $"{result.RerankerScore.Value:F6}");
                }

                Console.WriteLine(
                    $"Chunk ID: {result.ChunkId}");

                Console.WriteLine(
                    $"Document: {result.Title}");

                Console.WriteLine(
                    $"Section: {result.Section}");

                Console.WriteLine(
                    $"Scope: {result.Service} / {result.Environment}");

                Console.WriteLine(
                    $"Revision: {result.Revision}");

                Console.WriteLine(
                    $"Content: {result.Content}");
            }
        }

        /// <summary>
        /// Verifies tool registration, argument handling and
        /// integration with operational and knowledge data sources
        /// before introducing model-driven tool selection.
        /// </summary>
        private static async Task TestToolsAsync(
            string incidentId,
            string query)
        {
            IConfiguration configuration =
                new ConfigurationBuilder()
                    .SetBasePath(AppContext.BaseDirectory)
                    .AddJsonFile("appsettings.json")
                    .AddEnvironmentVariables()
                    .Build();

            var credential = new AzureCliCredential();

            using var httpClient = new HttpClient();

            var retrievalService =
                CreateKnowledgeRetrievalService(
                    configuration,
                    credential,
                    httpClient);

            IIncidentDataProvider dataProvider =
                new FileIncidentDataProvider(
                    Path.Combine(
                        AppContext.BaseDirectory,
                        "Data",
                        "Operational"));

            IncidentContext incident =
                await dataProvider.GetIncidentAsync(
                    incidentId,
                    CancellationToken.None);

            // All registered capabilities operate within the same
            // established investigation context.
            var toolRegistry = new InvestigationToolRegistry(
            [
                new GetIncidentMetricsTool(dataProvider, incident),
                new GetIncidentLogsTool(dataProvider, incident),
                new SearchKnowledgeTool(retrievalService, incident)
            ]);

            Console.WriteLine("===== Registered Tools =====");

            foreach (var definition in toolRegistry.Definitions)
            {
                Console.WriteLine(definition.Name);
            }

            // Simulate the normalized tool calls that a model
            // adapter would ordinarily produce.
            ModelToolCall[] calls =
            [
                new(
                    "test-call-1",
                    "get_incident_metrics",
                    "{}"),

                new(
                    "test-call-2",
                    "get_incident_logs",
                    "{}"),

                new(
                    "test-call-3",
                    "search_knowledge",
                    ToolJson.Serialize(new { query }))
            ];

            foreach (var call in calls)
            {
                Console.WriteLine();
                Console.WriteLine($"===== {call.ToolName} =====");

                ToolResultModelMessage result =
                    await toolRegistry.ExecuteAsync(
                        call,
                        CancellationToken.None);

                Console.WriteLine(result.Content);
            }
        }

        /// <summary>
        /// Assembles the knowledge retrieval pipeline used by
        /// both standalone retrieval tests and agent tools.
        /// </summary>
        private static KnowledgeRetrievalService
            CreateKnowledgeRetrievalService(
                IConfiguration configuration,
                TokenCredential credential,
                HttpClient httpClient)
        {
            // Generate query embeddings compatible with the
            // document embeddings produced during ingestion.
            IEmbeddingClient embeddingClient =
                new AzureOpenAIEmbeddingClient(
                    httpClient,
                    credential,
                    GetRequiredSetting(
                        configuration,
                        "Models:AzureOpenAI:Endpoint"),
                    GetRequiredSetting(
                        configuration,
                        "Models:AzureOpenAI:EmbeddingDeployment"),
                    int.Parse(GetRequiredSetting(
                        configuration,
                        "Models:AzureOpenAI:EmbeddingDimensions")));

            // The agent consumes an existing knowledge index.
            // It does not provision or populate the index.
            var searchClient = new SearchClient(
                new Uri(GetRequiredSetting(
                    configuration, "Search:Endpoint")),
                GetRequiredSetting(
                    configuration, "Search:IndexName"),
                credential);

            IKnowledgeSearch knowledgeSearch =
                new AzureKnowledgeSearch(
                    searchClient,
                    embeddingClient);

            IQueryRewriter queryRewriter = new DomainQueryRewriter();
            
            // assemble the retrieval orchestration component:
            return new KnowledgeRetrievalService(
                queryRewriter,
                knowledgeSearch);
        }

        private static string GetRequiredSetting(
            IConfiguration configuration,
            string key)
        {
            return configuration[key]
                ?? throw new InvalidOperationException(
                    $"Missing configuration: {key}");
        }

        /// <summary>
        /// Assembles and executes an investigation agent for the
        /// specified incident, establishing its trusted context
        /// and required upstream integrations.
        /// </summary>
        private static async Task RunInvestigationAsync(string incidentId, bool evaluate = false)
        {
            IConfiguration configuration =
                new ConfigurationBuilder()
                    .SetBasePath(AppContext.BaseDirectory)
                    .AddJsonFile("appsettings.json")
                    .AddEnvironmentVariables()
                    .Build();

            var credential = new AzureCliCredential();

            using var modelHttpClient = new HttpClient();
            using var embeddingHttpClient = new HttpClient();

            IIncidentDataProvider dataProvider =
                new FileIncidentDataProvider(
                    Path.Combine(
                        AppContext.BaseDirectory,
                        "Data",
                        "Operational"));

            IncidentContext incident =
                await dataProvider.GetIncidentAsync(
                    incidentId,
                    CancellationToken.None);

            var retrievalService =
                CreateKnowledgeRetrievalService(
                    configuration,
                    credential,
                    embeddingHttpClient);

            var toolRegistry = new InvestigationToolRegistry(
            [
                new GetIncidentMetricsTool(
            dataProvider, incident),

        new GetIncidentLogsTool(
            dataProvider, incident),

        new SearchKnowledgeTool(
            retrievalService, incident)
            ]);

            // Initialize the generative model independently of
            // the embedding model used by knowledge retrieval.
            var azureOpenAIClient = new AzureOpenAIClient(
                modelHttpClient,
                credential,
                GetRequiredSetting(
                    configuration,
                    "Models:AzureOpenAI:ChatEndpoint"));

            IModelClient modelClient =
                new AzureOpenAIChatCompletionsAdapter(
                    azureOpenAIClient,
                    GetRequiredSetting(
                        configuration,
                        "Models:AzureOpenAI:ChatDeployment"));

            AgentDefinition agent =
                IncidentInvestigationAgentDefinition.Create();

            var runtime = new AgentRuntime(
                modelClient,
                toolRegistry);

            // Supply only incident metadata initially. Operational
            // measurements, logs and knowledge are acquired through tools.
            string userRequest =
                "Investigate the following production incident.\n" +
                ToolJson.Serialize(incident);

            Console.WriteLine($"Agent: {agent.Name}");
            Console.WriteLine($"Incident: {incident.IncidentId}");
            Console.WriteLine($"Service: {incident.Service}");
            Console.WriteLine($"Environment: {incident.Environment}");

            AgentRunResult result = await runtime.RunAsync(
                agent,
                userRequest,
                CancellationToken.None);

            Console.WriteLine();
            Console.WriteLine("===== Investigation Outcome =====");

            Console.WriteLine($"Status: {result.Status}");
            Console.WriteLine($"Description: {result.Description}");

            Console.WriteLine(
                $"Model invocations: {result.ModelInvocations}");

            Console.WriteLine(
                $"Tool calls: {result.ToolCalls}");

            Console.WriteLine(
                $"Reported total tokens: {result.ReportedTotalTokens}");

            Console.WriteLine();
            Console.WriteLine("===== Knowledge Retrieval Queries =====");

            foreach (var execution in result.ToolExecutions.Where(
                         item => item.Call.ToolName == "search_knowledge"))
            {
                Console.WriteLine(
                    $"Invocation {execution.ModelInvocation}: " +
                    execution.Call.ArgumentsJson);
            }

            Console.WriteLine();
            Console.WriteLine("===== Investigation Report =====");

            Console.WriteLine(
                result.FinalResponse ?? "No final report was produced.");

            if (evaluate)
            {
                bool passed = InvestigationEvaluator.Evaluate(
                    incidentId,
                    result);

                Console.WriteLine();
                Console.WriteLine(
                    $"Evaluation status: {(passed ? "Passed" : "Failed")}");

                Environment.ExitCode = passed ? 0 : 1;
            }
        }

        /// <summary>
        /// Verifies operational data retrieval independently
        /// of the agent runtime and cloud model services.
        /// </summary>
        private static async Task InspectIncidentAsync(
            string incidentId)
        {
            string operationalDirectory = Path.Combine(
                AppContext.BaseDirectory,
                "Data",
                "Operational");

            IIncidentDataProvider dataProvider =
                new FileIncidentDataProvider(
                    operationalDirectory);

            // Establish the investigation boundaries before
            // requesting operational measurements and log events.
            IncidentContext incident =
                await dataProvider.GetIncidentAsync(
                    incidentId,
                    CancellationToken.None);

            Console.WriteLine(
                $"Incident: {incident.IncidentId}");

            Console.WriteLine(
                $"Service: {incident.Service}");

            Console.WriteLine(
                $"Environment: {incident.Environment}");

            Console.WriteLine(
                $"Description: {incident.Description}");

            Console.WriteLine(
                $"Baseline window: " +
                $"{incident.BaselineWindow.StartUtc:u} - " +
                $"{incident.BaselineWindow.EndUtc:u}");

            Console.WriteLine(
                $"Incident window: " +
                $"{incident.IncidentWindow.StartUtc:u} - " +
                $"{incident.IncidentWindow.EndUtc:u}");

            // Metric and log retrieval are independent once the
            // incident context has been established.
            var metricsTask = dataProvider.GetMetricsAsync(
                incident,
                CancellationToken.None);

            var logsTask = dataProvider.GetLogsAsync(
                incident,
                CancellationToken.None);

            await Task.WhenAll(metricsTask, logsTask);

            var metrics = await metricsTask;
            var logs = await logsTask;

            Console.WriteLine();
            Console.WriteLine("===== Operational Metrics =====");

            foreach (var metric in metrics)
            {
                Console.WriteLine();

                Console.WriteLine(
                    $"{metric.MetricName} ({metric.Aggregation})");

                Console.WriteLine(
                    $"Dimensions: " +
                    string.Join(", ", metric.Dimensions.Select(
                        dimension =>
                            $"{dimension.Key}={dimension.Value}")));

                Console.WriteLine(
                    $"Baseline: {metric.BaselineValue} {metric.Unit}");

                Console.WriteLine(
                    $"Incident: {metric.IncidentValue} {metric.Unit}");
            }

            Console.WriteLine();
            Console.WriteLine("===== Application Logs =====");

            foreach (var log in logs.OrderBy(
                         item => item.TimestampUtc))
            {
                Console.WriteLine();

                Console.WriteLine(
                    $"[{log.TimestampUtc:u}] [{log.Level}]");

                Console.WriteLine(
                    $"Event: {log.EventCode}");

                Console.WriteLine(
                    $"Trace ID: {log.TraceId}");

                Console.WriteLine(
                    $"Message: {log.Message}");
            }
        }
    }
}