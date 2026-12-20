// Design note:
// The separation of responsibilities is:
// Component                Responsibility
// AgentDefinition	        Declarative agent behaviour and execution policies
// AgentRuntime	            Model invocation and tool execution lifecycle
// AgentExecutionState	    State maintained during an individual execution
// ToolExecutor	            Tool scheduling and execution controls
// ModelResolver	        Resolving the configured model implementation

using Azure.Identity;
using Microsoft.Extensions.Configuration;
using OnboardingAgent.Agents;
using OnboardingAgent.EnterpriseIntegration;
using OnboardingAgent.ModelIntegration;
using OnboardingAgent.Models;
using OnboardingAgent.Runtime;
using OnboardingAgent.Testing;
using OnboardingAgent.Tools;

namespace OnboardingAgent
{
    /// <summary>
    /// Application entry point and composition root
    /// for the employee onboarding agent.
    /// </summary>
    internal class Program
    {
        static async Task Main(string[] args)
        {
            IConfiguration configuration =
                new ConfigurationBuilder()
                    .SetBasePath(AppContext.BaseDirectory)
                    .AddJsonFile("appsettings.json")
                    .AddEnvironmentVariables()
                    .Build();

            string baseUrl = GetRequiredSetting(
                configuration, "EnterpriseApi:BaseUrl");

            int timeoutSeconds = int.Parse(
                configuration["EnterpriseApi:TimeoutSeconds"] ?? "5");

            // Self-tests exercise the agent runtime and enterprise APIs
            // without invoking live models or authenticating with providers.
            if (args is ["--self-test"])
            {
                await OnboardingSelfTests.RunAsync(
                    new Uri(baseUrl),
                    TimeSpan.FromSeconds(timeoutSeconds));

                return;
            }

            if (args.Length < 1 ||
                args.Length > 2 ||
                (args.Length == 2 && args[1] != "--submit"))
            {
                Console.WriteLine(
                    "Usage: OnboardingAgent <employeeId> [--submit]");

                return;
            }

            string employeeId = args[0];

            bool allowSubmission =
                args.Length == 2 && args[1] == "--submit";

            string modelKey =
                GetRequiredSetting(
                    configuration, "Models:Provider")
                    .ToLowerInvariant();

            // Create the declarative agent definition.
            AgentDefinition agent =
                OnboardingAgentDefinition.Create(
                    modelKey, allowSubmission);

            // Local development authentication.
            var credential = new AzureCliCredential();

            using var openAIHttpClient = new HttpClient();
            using var claudeHttpClient = new HttpClient();

            var openAIClient = new AzureOpenAIClient(
                openAIHttpClient,
                credential,
                GetRequiredSetting(
                    configuration,
                    "Models:AzureOpenAI:Endpoint"));

            var claudeClient = new FoundryClaudeClient(
                claudeHttpClient,
                credential,
                GetRequiredSetting(
                    configuration,
                    "Models:Claude:Endpoint"));

            // Model selection remains outside the agent runtime.
            var modelResolver = new ModelResolver(
            [
                new ModelRegistration(
                    "openai",
                    new AzureOpenAIChatCompletionsAdapter(
                        openAIClient,
                        GetRequiredSetting(
                            configuration,
                            "Models:AzureOpenAI:Deployment")),
                    new ModelCapabilities(true)),

                new ModelRegistration(
                    "claude",
                    new ClaudeMessagesAdapter(
                        claudeClient,
                        GetRequiredSetting(
                            configuration,
                            "Models:Claude:Deployment")),
                    new ModelCapabilities(true))
            ]);

            IModelClient modelClient =
                modelResolver.Resolve(
                    agent.ModelKey,
                    agent.RequiresToolCalling);

            // Enterprise API communication is independent
            // of the selected model provider.
            string enterpriseApiBaseUrl =
                GetRequiredSetting(
                    configuration,
                    "EnterpriseApi:BaseUrl");

            timeoutSeconds = int.Parse(
                configuration["EnterpriseApi:TimeoutSeconds"]
                ?? "5");

            using var enterpriseHttpClient = new HttpClient
            {
                BaseAddress = new Uri(enterpriseApiBaseUrl),
                Timeout = TimeSpan.FromSeconds(timeoutSeconds)
            };

            var enterpriseClient =
                new EnterpriseApiClient(enterpriseHttpClient);

            ToolRegistry toolRegistry =
                OnboardingTools.Create(enterpriseClient);

            var toolExecutor = new ToolExecutor(
                toolRegistry,
                agent.ToolPolicy);

            var runtime = new AgentRuntime(
                modelClient,
                toolRegistry,
                toolExecutor);

            // One application-controlled operation identifier
            // is retained throughout this onboarding execution.
            var context = new ToolExecutionContext(
                employeeId,
                Guid.NewGuid());

            string task = allowSubmission
                ? $"Investigate onboarding requirements for " +
                  $"employee {employeeId} and submit a request " +
                  $"for missing entitlements if necessary."
                : $"Investigate onboarding requirements for " +
                  $"employee {employeeId} and report the missing " +
                  $"entitlements without submitting a request.";

            using var cancellationSource =
                new CancellationTokenSource();

            Console.CancelKeyPress += (_, eventArgs) =>
            {
                eventArgs.Cancel = true;
                cancellationSource.Cancel();
            };

            Console.WriteLine($"Agent: {agent.Name}");
            Console.WriteLine($"Model: {agent.ModelKey}");
            Console.WriteLine($"Employee: {employeeId}");
            Console.WriteLine($"Submission permitted: {allowSubmission}");
            Console.WriteLine(
                $"Operation ID: {context.OnboardingOperationId}");

            AgentRunResult result = await runtime.RunAsync(
                agent,
                task,
                context,
                cancellationSource.Token);

            PrintResult(result);
        }

        private static string GetRequiredSetting(
            IConfiguration configuration,
            string key)
        {
            return configuration[key]
                ?? throw new InvalidOperationException(
                    $"Configuration '{key}' is missing.");
        }

        private static void PrintResult(AgentRunResult result)
        {
            Console.WriteLine();
            Console.WriteLine($"Run status: {result.Status}");
            Console.WriteLine(result.Description);

            Console.WriteLine(
                $"Model invocations: {result.State.ModelInvocations}");

            Console.WriteLine(
                $"Tool calls: {result.State.ToolCalls}");

            Console.WriteLine(
                $"Total tokens: {result.State.TotalTokens}");

            if (!string.IsNullOrWhiteSpace(result.FinalResponse))
            {
                Console.WriteLine();
                Console.WriteLine("Agent response:");
                Console.WriteLine(result.FinalResponse);
            }

            // Display the actual state-changing tool outcome,
            // independently of the model-generated summary.
            foreach (var invocation in result.State.ToolResults)
            {
                if (invocation.ToolName ==
                    "create_onboarding_request")
                {
                    Console.WriteLine();
                    Console.WriteLine("Onboarding operation result:");
                    Console.WriteLine(invocation.Result.Content);
                }
            }
        }
    }
}