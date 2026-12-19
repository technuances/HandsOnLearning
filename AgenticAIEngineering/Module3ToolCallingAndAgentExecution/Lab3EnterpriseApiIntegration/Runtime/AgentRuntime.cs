// Design note:
// The important change from our earlier runtime in lab 2:
// We no longer execute a single model-requested tool directly.
// Instead, the runtime delegates the entire collection to ToolExecutor.
// The runtime retains responsibility for the lifecycle and execution budget,
// while the executor determines scheduling and enforces the tool execution policy.

using OnboardingAgent.Agents;
using OnboardingAgent.ModelIntegration;
using OnboardingAgent.Models;
using OnboardingAgent.Tools;

namespace OnboardingAgent.Runtime
{
    /// <summary>
    /// Orchestrates the model and tool execution lifecycle
    /// within the boundaries defined by an agent definition.
    /// </summary>
    public sealed class AgentRuntime
    {
        private readonly IModelClient _modelClient;
        private readonly ToolRegistry _toolRegistry;
        private readonly ToolExecutor _toolExecutor;

        public AgentRuntime(
            IModelClient modelClient,
            ToolRegistry toolRegistry,
            ToolExecutor toolExecutor)
        {
            _modelClient = modelClient;
            _toolRegistry = toolRegistry;
            _toolExecutor = toolExecutor;
        }

        public async Task<AgentRunResult> RunAsync(
            AgentDefinition agent,
            string task,
            ToolExecutionContext context,
            CancellationToken cancellationToken = default)
        {
            var state = new AgentExecutionState(context);

            state.AddMessage(new UserModelMessage(task));

            AgentExecutionPolicy policy =
                agent.ExecutionPolicy;

            // Do not expose state-changing capabilities
            // when the application has not permitted them.
            var tools = _toolRegistry.Definitions
                .Where(definition =>
                    agent.ToolPolicy.AllowStateChangingOperations ||
                    _toolRegistry.Find(definition.Name)?.SideEffect ==
                        ToolSideEffect.ReadOnly)
                .ToArray();

            try
            {
                while (state.ModelInvocations <
                       policy.MaxModelInvocations)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    state.RecordModelInvocation();

                    Console.WriteLine(
                        $"[Model Invocation {state.ModelInvocations}]");

                    var request = new ModelRequest(
                        agent.Instructions,
                        state.Messages,
                        tools,
                        policy.MaxOutputTokens,
                        policy.AllowParallelToolCalls);

                    ModelResponse response =
                        await _modelClient.InvokeAsync(
                            request, cancellationToken);

                    state.RecordTokenUsage(response.Usage);

                    Console.WriteLine(
                        $"[Model Response] {response.Status}");

                    if (response.Status ==
                        ModelCompletionStatus.Completed)
                    {
                        if (response.Message is null ||
                            string.IsNullOrWhiteSpace(
                                response.Message.Content) ||
                            response.Message.ToolCalls.Count > 0)
                        {
                            return new AgentRunResult(
                                AgentRunStatus.Failed,
                                "Invalid final model response.",
                                state);
                        }

                        state.AddMessage(response.Message);

                        return new AgentRunResult(
                            AgentRunStatus.Completed,
                            "Model returned a final response.",
                            state,
                            response.Message.Content);
                    }

                    if (response.Status !=
                        ModelCompletionStatus.ToolCallsRequested)
                    {
                        return new AgentRunResult(
                            AgentRunStatus.Failed,
                            $"Model execution ended with " +
                            $"{response.Status}.",
                            state);
                    }

                    AssistantModelMessage? message =
                        response.Message;

                    if (message is null ||
                        message.ToolCalls.Count == 0)
                    {
                        return new AgentRunResult(
                            AgentRunStatus.Failed,
                            "Model did not provide valid tool calls.",
                            state);
                    }

                    // Evaluate the entire batch against the
                    // remaining budget before executing any call.
                    if (message.ToolCalls.Count >
                        policy.MaxToolCalls - state.ToolCalls)
                    {
                        return new AgentRunResult(
                            AgentRunStatus.LimitReached,
                            "Tool call budget exhausted.",
                            state);
                    }

                    state.AddMessage(message);

                    // Include rejected or unsuccessful tool calls
                    // in the execution budget.
                    state.RecordToolCalls(
                        message.ToolCalls.Count);

                    IReadOnlyList<ToolInvocationResult> results =
                        await _toolExecutor.ExecuteBatchAsync(
                            message.ToolCalls,
                            context,
                            cancellationToken);

                    foreach (var result in results)
                    {
                        state.AddToolResult(result);
                    }

                    // Never continue autonomous execution
                    // with an unresolved write outcome.
                    if (results.Any(result =>
                            result.Result.Outcome ==
                            ToolOutcome.UnknownOutcome))
                    {
                        return new AgentRunResult(
                            AgentRunStatus.UnknownOutcome,
                            "A state-changing operation requires " +
                            "further reconciliation.",
                            state);
                    }
                }

                return new AgentRunResult(
                    AgentRunStatus.LimitReached,
                    "Model invocation budget exhausted.",
                    state);
            }
            catch (OperationCanceledException)
            {
                return new AgentRunResult(
                    cancellationToken.IsCancellationRequested
                        ? AgentRunStatus.Cancelled
                        : AgentRunStatus.Failed,
                    "Execution cancelled or timed out.",
                    state);
            }
            catch (Exception ex)
            {
                return new AgentRunResult(
                    AgentRunStatus.Failed,
                    $"Execution failed: {ex.GetType().Name}",
                    state);
            }
        }
    }
}