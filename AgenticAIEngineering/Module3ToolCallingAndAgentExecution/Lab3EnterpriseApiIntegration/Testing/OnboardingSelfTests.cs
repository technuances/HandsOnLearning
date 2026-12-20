using System.Text.Json;
using OnboardingAgent.Agents;
using OnboardingAgent.EnterpriseIntegration;
using OnboardingAgent.Models;
using OnboardingAgent.Runtime;
using OnboardingAgent.Tools;

namespace OnboardingAgent.Testing
{
    /// <summary>
    /// Verifies the onboarding runtime and tool execution
    /// behaviour using deterministic model responses
    /// and real calls to the simulated enterprise APIs.
    /// </summary>
    public static class OnboardingSelfTests
    {
        public static async Task RunAsync(
            Uri baseAddress,
            TimeSpan timeout)
        {
            using var httpClient = new HttpClient
            {
                BaseAddress = baseAddress,
                Timeout = timeout
            };

            var client = new EnterpriseApiClient(httpClient);

            await VerifyNormalOnboardingAsync(client);

            await VerifyReadOnlyPolicyAsync(client);

            Guid reconciledRequestId = await VerifyTimeoutAsync(
                client, baseAddress, timeout,
                failReconciliation: false);

            Guid unknownRequestId = await VerifyTimeoutAsync(
                client, baseAddress, timeout,
                failReconciliation: true);

            Require(
                reconciledRequestId == unknownRequestId,
                "Business-level duplicate prevention");

            Console.WriteLine();
            Console.WriteLine("All onboarding self-tests passed.");
        }

        private static async Task VerifyNormalOnboardingAsync(
            EnterpriseApiClient client)
        {
            var context = new ToolExecutionContext(
                "EMP-1042", Guid.NewGuid());

            AgentRunResult result = await RunScenarioAsync(
                client,
                context,
                true,

                RequestTools(
                    new ModelToolCall(
                        "call-1",
                        "get_employee",
                        """
                        {"employeeId":"EMP-1042"}
                        """)),

                RequestTools(
                    new ModelToolCall(
                        "call-2",
                        "get_onboarding_policy",
                        """
                        {
                            "department":"Engineering",
                            "role":"Software Engineer"
                        }
                        """),

                    new ModelToolCall(
                        "call-3",
                        "get_existing_entitlements",
                        """
                        {"employeeId":"EMP-1042"}
                        """)),

                RequestTools(
                    CreateRequestCall(context.EmployeeId)),

                Complete());

            Require(
                result.Status == AgentRunStatus.Completed &&
                result.State.ModelInvocations == 4 &&
                result.State.ToolCalls == 4 &&
                result.State.ToolResults.All(
                    tool => tool.Result.Outcome ==
                        ToolOutcome.Succeeded),
                "Complete scripted onboarding execution");

            var lookup = await client.GetByOperationAsync(
                context.OnboardingOperationId);

            Require(
                lookup.StatusCode == 200 &&
                lookup.Body.GetProperty("status").GetString() ==
                    "PendingApproval",
                "Onboarding request submitted for approval");
        }

        private static async Task VerifyReadOnlyPolicyAsync(
            EnterpriseApiClient client)
        {
            var context = new ToolExecutionContext(
                "EMP-1042", Guid.NewGuid());

            // Deliberately request a write even though the
            // execution policy does not permit submission.
            AgentRunResult result = await RunScenarioAsync(
                client,
                context,
                false,
                RequestTools(
                    CreateRequestCall(context.EmployeeId)),
                Complete());

            Require(
                result.Status == AgentRunStatus.Completed &&
                result.State.ToolResults.Single()
                    .Result.Outcome == ToolOutcome.Rejected,
                "State-changing operation rejected in read-only mode");

            var lookup = await client.GetByOperationAsync(
                context.OnboardingOperationId);

            Require(
                lookup.StatusCode == 404,
                "No operation recorded for rejected submission");
        }

        private static async Task<Guid> VerifyTimeoutAsync(
            EnterpriseApiClient verificationClient,
            Uri baseAddress,
            TimeSpan timeout,
            bool failReconciliation)
        {
            var handler = new PostCommitTimeoutHandler(
                failReconciliation);

            using var httpClient = new HttpClient(handler)
            {
                BaseAddress = baseAddress,
                Timeout = timeout
            };

            var client = new EnterpriseApiClient(httpClient);

            var context = new ToolExecutionContext(
                "EMP-1046", Guid.NewGuid());

            // Isolate the state-changing operation for this test.
            // The enterprise API independently validates the request.
            AgentRunResult result = await RunScenarioAsync(
                client,
                context,
                true,
                RequestTools(
                    CreateRequestCall(context.EmployeeId)),
                Complete());

            Require(
                handler.TimeoutInjected,
                "Timeout injected after successful HTTP submission");

            if (failReconciliation)
            {
                Require(
                    result.Status == AgentRunStatus.UnknownOutcome &&
                    result.State.ModelInvocations == 1 &&
                    result.State.ToolResults.Single()
                        .Result.Outcome == ToolOutcome.UnknownOutcome,
                    "Runtime stops when write outcome is unknown");
            }
            else
            {
                Require(
                    result.Status == AgentRunStatus.Completed &&
                    result.State.ToolResults.Single()
                        .Result.Outcome == ToolOutcome.Succeeded,
                    "Successful reconciliation after timeout");

                using var content = JsonDocument.Parse(
                    result.State.ToolResults.Single()
                        .Result.Content);

                Require(
                    content.RootElement
                        .GetProperty("reconciled")
                        .GetBoolean(),
                    "Tool explicitly reports reconciled outcome");
            }

            // Use a separate client, unaffected by injected faults,
            // to verify the actual upstream operation state.
            var lookup =
                await verificationClient.GetByOperationAsync(
                    context.OnboardingOperationId);

            Require(
                lookup.StatusCode == 200,
                "Upstream operation exists despite client timeout");

            return lookup.Body
                .GetProperty("requestId")
                .GetGuid();
        }

        private static Task<AgentRunResult> RunScenarioAsync(
            EnterpriseApiClient client,
            ToolExecutionContext context,
            bool allowSubmission,
            params ModelResponse[] responses)
        {
            // Replace live inference with deterministic responses.
            // All other runtime components remain unchanged.
            var modelClient = new ScriptedModelClient(responses);

            AgentDefinition agent =
                OnboardingAgentDefinition.Create(
                    "scripted", allowSubmission);

            ToolRegistry registry =
                OnboardingTools.Create(client);

            var executor = new ToolExecutor(
                registry, agent.ToolPolicy);

            var runtime = new AgentRuntime(
                modelClient, registry, executor);

            return runtime.RunAsync(
                agent,
                $"Process onboarding for {context.EmployeeId}.",
                context);
        }

        private static ModelToolCall CreateRequestCall(
            string employeeId)
        {
            var entitlements = new List<object>
            {
                new
                {
                    application = "SourceControl",
                    accessLevel = "Contributor"
                },
                new
                {
                    application = "IssueTracker",
                    accessLevel = "Contributor"
                }
            };

            // EMP-1046 has no existing entitlements.
            // These values represent known test fixture data.
            if (employeeId == "EMP-1046")
            {
                entitlements.Add(new
                {
                    application = "EngineeringWiki",
                    accessLevel = "Reader"
                });
            }

            return new ModelToolCall(
                "call-create",
                "create_onboarding_request",
                JsonSerializer.Serialize(new
                {
                    employeeId,
                    requestedEntitlements = entitlements
                }));
        }

        private static ModelResponse RequestTools(
            params ModelToolCall[] calls)
        {
            return new ModelResponse(
                ModelCompletionStatus.ToolCallsRequested,
                new AssistantModelMessage(null, calls),
                null);
        }

        private static ModelResponse Complete()
        {
            return new ModelResponse(
                ModelCompletionStatus.Completed,
                new AssistantModelMessage(
                    "Scripted execution finished.", []),
                null);
        }

        private static void Require(
            bool condition,
            string testName)
        {
            if (!condition)
            {
                throw new InvalidOperationException(
                    $"[FAIL] {testName}");
            }

            Console.WriteLine($"[PASS] {testName}");
        }
    }
}