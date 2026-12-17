using Lab2ModelIntegrationAndAbstraction.Models;
using Lab2ModelIntegrationAndAbstraction.ModelIntegration;

namespace Lab2ModelIntegrationAndAbstraction
{
    /// <summary>
    /// Represents the termination status of an agent run,
    /// independently of the model's generation status.
    /// </summary>
    public enum AgentRunStatus
    {
        Completed,
        LimitReached,
        Failed,
        Cancelled
    }

    /// <summary>
    /// Represents the outcome of an agent run, including
    /// its execution state and final report, if available.
    /// </summary>
    public sealed record AgentRunResult(
        AgentRunStatus Status,
        string Message,
        AgentExecutionState State,
        string? Report = null);

    /// <summary>
    /// Orchestrates the model and tool execution loop.
    /// Enforces execution boundaries and maintains interaction
    /// state without depending on a provider-specific model API.
    /// </summary>
    public sealed class AgentRuntime
    {
        private readonly IModelClient _modelClient;
        private readonly ToolRegistry _toolRegistry;
        private readonly string _instructions;

        private readonly int _maxModelInvocations;
        private readonly int _maxToolCalls;

        public AgentRuntime(
            IModelClient modelClient,
            ToolRegistry toolRegistry,
            string instructions,
            int maxModelInvocations = 8,
            int maxToolCalls = 6)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
                maxModelInvocations);

            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
                maxToolCalls);

            _modelClient = modelClient;
            _toolRegistry = toolRegistry;
            _instructions = instructions;

            _maxModelInvocations = maxModelInvocations;
            _maxToolCalls = maxToolCalls;
        }

        public async Task<AgentRunResult> RunAsync(
            string objective,
            CancellationToken cancellationToken = default)
        {
            var state = new AgentExecutionState(objective);

            var tools = _toolRegistry.GetDefinitions();

            try
            {
                while (state.ModelInvocations < _maxModelInvocations)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    state.RecordModelInvocation();

                    Console.WriteLine(
                        $"[Model Invocation {state.ModelInvocations}]");

                    // Construct the request using application-level
                    // contracts rather than provider-specific JSON.
                    var request = new ModelRequest(
                        _instructions,
                        state.Messages,
                        tools);

                    ModelResponse response =
                        await _modelClient.InvokeAsync(
                            request,
                            cancellationToken);

                    state.RecordTokenUsage(response.Usage);

                    cancellationToken.ThrowIfCancellationRequested();

                    Console.WriteLine(
                        $"[Model Response] {response.Status}");

                    if (response.Status ==
                        ModelCompletionStatus.ToolCallsRequested)
                    {
                        if (state.ToolCalls >= _maxToolCalls)
                        {
                            return new(
                                AgentRunStatus.LimitReached,
                                "Maximum tool calls reached.",
                                state);
                        }

                        // Sequential execution remains a runtime policy,
                        // regardless of the model provider's capabilities.
                        if (response.Message == null ||
                            response.Message.ToolCalls.Count != 1)
                        {
                            return new(
                                AgentRunStatus.Failed,
                                "Expected exactly one tool call.",
                                state);
                        }

                        cancellationToken.ThrowIfCancellationRequested();

                        ExecuteToolCall(response.Message, state);

                        continue;
                    }

                    if (response.Status ==
                        ModelCompletionStatus.Completed)
                    {
                        var message = response.Message;

                        if (message == null ||
                            string.IsNullOrWhiteSpace(message.Content) ||
                            message.ToolCalls.Count != 0)
                        {
                            return new(
                                AgentRunStatus.Failed,
                                "The model returned no valid final response.",
                                state);
                        }

                        state.AddMessage(message);

                        return new(
                            AgentRunStatus.Completed,
                            "Model returned a final response.",
                            state,
                            message.Content);
                    }

                    // Refused, filtered, incomplete or unknown model
                    // outcomes must not be treated as successful runs.
                    return new(
                        AgentRunStatus.Failed,
                        $"Model generation status: {response.Status}.",
                        state);
                }

                return new(
                    AgentRunStatus.LimitReached,
                    "Maximum model invocations reached.",
                    state);
            }
            catch (OperationCanceledException)
            {
                return new(
                    cancellationToken.IsCancellationRequested
                        ? AgentRunStatus.Cancelled
                        : AgentRunStatus.Failed,
                    "Execution cancelled or timed out.",
                    state);
            }
            catch (HttpRequestException ex)
            {
                return new(
                    AgentRunStatus.Failed,
                    ex.StatusCode.HasValue
                        ? $"Model HTTP failure: {(int)ex.StatusCode.Value}."
                        : "Model HTTP request failed.",
                    state);
            }
            catch (Exception ex)
            {
                return new(
                    AgentRunStatus.Failed,
                    $"Execution failed: {ex.GetType().Name}",
                    state);
            }
        }

        private void ExecuteToolCall(
            AssistantModelMessage message,
            AgentExecutionState state)
        {
            ModelToolCall call = message.ToolCalls[0];

            // The call identifier is required to correlate
            // the model's request with the tool result.
            if (string.IsNullOrWhiteSpace(call.CallId) ||
                string.IsNullOrWhiteSpace(call.ToolName))
            {
                throw new InvalidDataException(
                    "Invalid tool request.");
            }

            // Preserve the model's original request before
            // appending the corresponding execution result.
            state.AddMessage(message);

            Console.WriteLine(
                $"[Tool Requested] {call.ToolName}");

            state.RecordToolCall();

            var result = _toolRegistry.Execute(
                call.ToolName,
                call.ArgumentsJson);

            Console.WriteLine("[Tool Result Received]");

            // Both successful and unsuccessful tool results
            // become input for the next model invocation.
            state.AddMessage(
                new ToolResultModelMessage(
                    call.CallId,
                    result.GetRawText()));
        }
    }
}