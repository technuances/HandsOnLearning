using System.Text.Json;
using Lab2ModelIntegrationAndAbstraction.Models;
using Lab2ModelIntegrationAndAbstraction.ModelIntegration;

namespace Lab2ModelIntegrationAndAbstraction.Testing
{
    /// <summary>
    /// Verifies provider-independent agent execution using
    /// deterministic model responses and simulated operational data.
    /// </summary>
    public static class SelfTests
    {
        public static async Task RunAsync(ToolRegistry toolRegistry)
        {
            await VerifyToolCallingAsync(toolRegistry);
            await VerifyIncompleteResponseAsync(toolRegistry);

            Console.WriteLine("All self-tests passed.");
        }

        private static async Task VerifyToolCallingAsync(
            ToolRegistry toolRegistry)
        {
            // Stage 1: Test setup.
            const string callId = "scripted-call-001";

            const string arguments = """
                {
                    "service": "checkout-service",
                    "metric": "request_latency_ms",
                    "start_time": "2026-12-12T10:00:00Z",
                    "end_time": "2026-12-12T10:30:00Z"
                }
                """;

            const string report = "The metric query completed.";

            var scriptedModel = new ScriptedModelClient(
            [
                // First model invocation requests a tool.
                new ModelResponse(
                    ModelCompletionStatus.ToolCallsRequested,
                    new AssistantModelMessage(
                        null,
                        [
                            new ModelToolCall(
                                callId,
                                "get_application_metrics",
                                arguments)
                        ]),
                    new ModelTokenUsage(20, 10, 30)),

                // Second model invocation returns final content.
                new ModelResponse(
                    ModelCompletionStatus.Completed,
                    new AssistantModelMessage(report, []),
                    new ModelTokenUsage(40, 5, 45))
            ]);

            var agentDefinition = new AgentDefinition(
                Name: "Test Investigation Agent",
                Instructions: AgentInstructions.SystemPrompt,
                ModelKey: "scripted-investigation",
                RequiresToolCalling: true);

            // Stage 2: Resolve and compose the agent.
            var resolver = new ModelResolver(
            [
                new ModelRegistration(
                    "scripted-investigation",
                    scriptedModel,
                    new ModelCapabilities(
                        SupportsToolCalling: true))
            ]);

            IModelClient model = resolver.Resolve(
                agentDefinition.ModelKey,
                agentDefinition.RequiresToolCalling);

            var runtime = new AgentRuntime(
                model,
                toolRegistry,
                agentDefinition.Instructions,
                agentDefinition.MaxModelInvocations,
                agentDefinition.MaxToolCalls);

            // Stage 3: Execute and verify the agent run.
            AgentRunResult result = await runtime.RunAsync(
                "Investigate increased checkout latency.");

            Require(
                result.Status == AgentRunStatus.Completed,
                $"Expected a completed run: {result.Message}");

            Require(
                result.State.ModelInvocations == 2,
                "Expected two model invocations.");

            Require(
                result.State.ToolCalls == 1,
                "Expected one tool execution.");

            Require(
                result.State.TotalTokens == 75,
                "Unexpected total token consumption.");

            Require(
                result.Report == report,
                "Unexpected final report.");

            // Verify the second invocation received the original
            // tool request and its correlated execution result.
            Require(
                scriptedModel.Requests.Count == 2,
                "Expected two recorded requests.");

            var messages = scriptedModel.Requests[1].Messages;

            Require(
                messages.Count == 3,
                "Expected user, assistant and tool-result messages.");

            Require(
                messages[0] is UserModelMessage,
                "Expected a user message.");

            Require(
                messages[1] is AssistantModelMessage assistant &&
                assistant.ToolCalls.Count == 1 &&
                assistant.ToolCalls[0].CallId == callId,
                "Expected the original model tool request.");

            if (messages[2] is not ToolResultModelMessage toolResult)
            {
                throw new InvalidOperationException(
                    "Expected a tool-result message.");
            }

            Require(
                toolResult.CallId == callId,
                "Tool-call correlation failed.");

            using var document = JsonDocument.Parse(
                toolResult.Content);

            Require(
                document.RootElement.GetProperty("status")
                    .GetString() == "success",
                "The diagnostic query did not succeed.");

            Console.WriteLine("[PASS] Tool-calling interaction");
        }

        private static async Task VerifyIncompleteResponseAsync(
            ToolRegistry toolRegistry)
        {
            var scriptedModel = new ScriptedModelClient(
            [
                new ModelResponse(
                    ModelCompletionStatus.Incomplete,
                    null,
                    null)
            ]);

            var runtime = new AgentRuntime(
                scriptedModel,
                toolRegistry,
                AgentInstructions.SystemPrompt);

            AgentRunResult result = await runtime.RunAsync(
                "Investigate checkout latency.");

            Require(
                result.Status == AgentRunStatus.Failed,
                "Incomplete generation must not complete an agent run.");

            Require(
                result.State.ToolCalls == 0,
                "No tool should have been executed.");

            Require(
                result.Report == null,
                "An incomplete response must not produce a final report.");

            Console.WriteLine("[PASS] Incomplete model response");
        }

        private static void Require(
            bool condition,
            string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }
    }
}