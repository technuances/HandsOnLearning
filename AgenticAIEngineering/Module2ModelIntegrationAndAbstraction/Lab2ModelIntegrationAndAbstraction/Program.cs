using Azure.Core;
using Azure.Identity;
using Lab2ModelIntegrationAndAbstraction;
using Lab2ModelIntegrationAndAbstraction.ModelIntegration;
using Lab2ModelIntegrationAndAbstraction.Models;
using Lab2ModelIntegrationAndAbstraction.Testing;

namespace Lab2BasicAgentExecutionLoop
{
    /// <summary>
    /// Composes the lab components, selects local or Azure authentication,
    /// and runs offline tests or a live investigation.
    /// </summary>
    internal class Program
    {
        private const string DefaultObjective = """
            Investigate INC-1001: increased checkout-service latency on
            2026-12-12 between 10:00 and 10:30 UTC.
            Identify the likely cause and recommend next actions.
            """;

        static async Task<int> Main(string[] args)
        {
            try
            {
                string filePath = Path.Combine(
                    AppContext.BaseDirectory,
                    "Data",
                    "incident.json");

                var dataStore =
                    new IncidentDataStore(filePath);

                var diagnosticTools =
                    new DiagnosticTools(dataStore);

                var toolRegistry =
                    new ToolRegistry(diagnosticTools);

                // Offline tests do not require Azure credentials
                // or invoke a foundation model.
                if (args.Contains("--self-test"))
                {
                    await SelfTests.RunAsync(toolRegistry);
                    return 0;
                }

                string endpoint =
                    GetRequiredSetting("AZURE_OPENAI_ENDPOINT");

                string deployment =
                    GetRequiredSetting("AZURE_OPENAI_DEPLOYMENT");

                string authenticationMode =
                    Environment.GetEnvironmentVariable(
                        "AZURE_AUTH_MODE") ?? "AzureCli";

                // Select credentials explicitly so that the cloud
                // application never falls back to developer credentials.
                TokenCredential credential =
                    authenticationMode switch
                    {
                        "AzureCli" =>
                            new AzureCliCredential(),

                        "ManagedIdentity" =>
                            new ManagedIdentityCredential(
                                ManagedIdentityId.FromUserAssignedClientId(
                                    GetRequiredSetting("AZURE_CLIENT_ID"))),

                        _ => throw new InvalidOperationException(
                            "Unsupported authentication mode.")
                    };

                using var httpClient = new HttpClient();

                var client = new AzureOpenAIClient(
                    httpClient,
                    credential,
                    endpoint);

                IModelClient modelClient = new AzureOpenAIChatCompletionsAdapter(client, deployment);

                // Execution limits are configurable to support
                // learner experiments without changing the runtime.
                int maxModelInvocations = GetIntegerSetting(
                    "AGENT_MAX_MODEL_INVOCATIONS", 8);

                int maxToolCalls = GetIntegerSetting(
                    "AGENT_MAX_TOOL_CALLS", 6);

                var agentDefinition = new AgentDefinition(
                                                            Name: "Incident Investigation Agent",
                                                            Instructions: AgentInstructions.SystemPrompt,
                                                            ModelKey: "investigation-primary",
                                                            RequiresToolCalling: true,
                                                            MaxModelInvocations: maxModelInvocations,
                                                            MaxToolCalls: maxToolCalls);

                var modelResolver = new ModelResolver(
                [
                    new ModelRegistration(
                                            Key: "investigation-primary",
                                            Client: modelClient,
                                            Capabilities: new ModelCapabilities(
                                            SupportsToolCalling: true))
                ]);

                IModelClient resolvedModel = modelResolver.Resolve(
                    agentDefinition.ModelKey,
                    agentDefinition.RequiresToolCalling);

                var runtime = new AgentRuntime(
                    resolvedModel,
                    toolRegistry,
                    agentDefinition.Instructions,
                    agentDefinition.MaxModelInvocations,
                    agentDefinition.MaxToolCalls);

                string objective = args.Length > 0
                    ? string.Join(" ", args)
                    : DefaultObjective;

                // Keep the run bounded; the VS profile may allow more time
                // for stepping through the loop interactively.
                int executionTimeoutSeconds = GetIntegerSetting(
                    "AGENT_EXECUTION_TIMEOUT_SECONDS", 300);
                ArgumentOutOfRangeException.ThrowIfNegativeOrZero(executionTimeoutSeconds);
                using var cancellationSource = new CancellationTokenSource(
                    TimeSpan.FromSeconds(executionTimeoutSeconds));

                ConsoleCancelEventHandler cancelHandler = (_, eventArgs) =>
                {
                    eventArgs.Cancel = true;
                    cancellationSource.Cancel();
                };
                Console.CancelKeyPress += cancelHandler;

                Console.WriteLine("INCIDENT INVESTIGATION AGENT");
                Console.WriteLine("----------------------------");
                Console.WriteLine($"Authentication: {authenticationMode}");
                Console.WriteLine($"Model: {deployment}");
                Console.WriteLine($"Objective: {objective}");
                Console.WriteLine();

                AgentRunResult result;
                try
                {
                    result = await runtime.RunAsync(objective, cancellationSource.Token);
                }
                finally
                {
                    Console.CancelKeyPress -= cancelHandler;
                }

                Console.WriteLine();
                Console.WriteLine("EXECUTION SUMMARY");
                Console.WriteLine("-----------------");
                Console.WriteLine($"Status: {result.Status}");
                Console.WriteLine($"Message: {result.Message}");
                Console.WriteLine(
                    $"Model Invocations: {result.State.ModelInvocations}");
                Console.WriteLine(
                    $"Tool Calls: {result.State.ToolCalls}");
                Console.WriteLine(
                    $"Reported Total Tokens: {result.State.TotalTokens}");

                if (result.Report != null)
                {
                    Console.WriteLine();
                    Console.WriteLine("INVESTIGATION SUMMARY");
                    Console.WriteLine("---------------------");
                    Console.WriteLine(result.Report);
                }

                // A completed run is not a guarantee of a correct diagnosis.
                return result.Status switch
                {
                    AgentRunStatus.Completed => 0,
                    AgentRunStatus.LimitReached => 2,
                    AgentRunStatus.Cancelled => 3,
                    _ => 1
                };
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(
                    $"Application failed: {ex.GetType().Name}");

                return 1;
            }
        }

        private static string GetRequiredSetting(string name)
        {
            string? value =
                Environment.GetEnvironmentVariable(name);

            if (string.IsNullOrWhiteSpace(value))
            {
                throw new InvalidOperationException(
                    $"Required configuration '{name}' is missing.");
            }

            return value;
        }

        private static int GetIntegerSetting(
            string name,
            int defaultValue)
        {
            string? value =
                Environment.GetEnvironmentVariable(name);

            return value == null
                ? defaultValue
                : int.Parse(value);
        }
    }
}
