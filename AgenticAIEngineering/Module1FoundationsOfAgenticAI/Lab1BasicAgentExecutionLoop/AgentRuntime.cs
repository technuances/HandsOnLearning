using System.ComponentModel.DataAnnotations;
using System.Text.Json;

namespace Lab1BasicAgentExecutionLoop
{
    /// <summary>Technical termination status, not a diagnosis quality score.</summary>
    public enum AgentRunStatus { Completed, LimitReached, Failed, Cancelled }

    /// <summary>Returns the final model text, if any, and the run's state.</summary>
    public sealed record AgentRunResult(
        AgentRunStatus Status, string Message, AgentExecutionState State,
        string? Report = null);

    // Substitute scripted responses during offline tests without changing the loop.
    public delegate Task<JsonElement> ModelInvoker(
        IReadOnlyList<object> messages,
        IReadOnlyList<ToolDefinition>? tools,
        CancellationToken cancellationToken);

    /// <summary>
    /// Runs the model/tool feedback loop. The model chooses tools and arguments;
    /// the application controls execution, message correlation and termination.
    /// Does not prescribe a diagnostic sequence or validate factual conclusions.
    /// </summary>
    public sealed class AgentRuntime
    {
        private readonly ModelInvoker _invokeModel;
        private readonly ToolRegistry _toolRegistry;
        private readonly int _maxModelInvocations;
        private readonly int _maxToolCalls;

        public AgentRuntime(ModelInvoker invokeModel, ToolRegistry toolRegistry,
            int maxModelInvocations = 8, int maxToolCalls = 6)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxModelInvocations);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxToolCalls);
            _invokeModel = invokeModel;
            _toolRegistry = toolRegistry;
            _maxModelInvocations = maxModelInvocations;
            _maxToolCalls = maxToolCalls;
        }


        public async Task<AgentRunResult> RunAsync(
            string objective, CancellationToken cancellationToken = default)
        {
            var state = new AgentExecutionState(AgentInstructions.SystemPrompt, objective);
            var tools = _toolRegistry.GetDefinitions();

            try
            {
                while (state.ModelInvocations < _maxModelInvocations)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    state.RecordModelInvocation();
                    Console.WriteLine($"[Model Invocation {state.ModelInvocations}]");

                    // Chat Completions requires the relevant conversation on
                    // every request, including prior tool requests and results.
                    JsonElement response = await _invokeModel(
                        state.Messages, tools, cancellationToken);
                    state.RecordTokenUsage(response);
                    cancellationToken.ThrowIfCancellationRequested();

                    JsonElement choice = response.GetProperty("choices")[0];
                    JsonElement message = choice.GetProperty("message");
                    string? finishReason = choice.GetProperty("finish_reason").GetString();
                    Console.WriteLine($"[Model Response] {finishReason}");

                    if (message.TryGetProperty("refusal", out var refusal) &&
                        refusal.ValueKind == JsonValueKind.String &&
                        !string.IsNullOrWhiteSpace(refusal.GetString()))
                        return new(AgentRunStatus.Failed, "The model refused the request.", state);

                    if (finishReason == "tool_calls")
                    {
                        // Count unsuccessful calls too; the model cannot bypass
                        // its budget by repeatedly requesting invalid operations.
                        if (state.ToolCalls >= _maxToolCalls)
                            return new(AgentRunStatus.LimitReached, "Maximum tool calls reached.", state);

                        JsonElement calls = message.GetProperty("tool_calls");
                        if (calls.ValueKind != JsonValueKind.Array || calls.GetArrayLength() != 1)
                            return new(AgentRunStatus.Failed, "Expected exactly one tool call.", state);

                        cancellationToken.ThrowIfCancellationRequested();
                        ExecuteToolCall(message, calls[0], state);
                        continue;
                    }

                    if (finishReason == "stop")
                    {
                        string? content = message.TryGetProperty("content", out var text) &&
                            text.ValueKind == JsonValueKind.String ? text.GetString() : null;
                        if (string.IsNullOrWhiteSpace(content))
                            return new(AgentRunStatus.Failed, "The model returned no final response.", state);

                        state.AddMessage(new { role = "assistant", content });
                        // Completion means the loop returned a final response,
                        // not that its diagnosis was verified as correct.
                        return new(AgentRunStatus.Completed, "Model returned a final response.", state, content);
                    }

                    // Never present a truncated or filtered reply as a completed run.
                    return new(AgentRunStatus.Failed, $"Unsupported completion status: {finishReason}", state);
                }

                return new(AgentRunStatus.LimitReached, "Maximum model invocations reached.", state);
            }
            catch (OperationCanceledException)
            {
                return new(cancellationToken.IsCancellationRequested
                    ? AgentRunStatus.Cancelled : AgentRunStatus.Failed,
                    "Execution cancelled or timed out.", state);
            }
            catch (HttpRequestException ex)
            {
                return new(AgentRunStatus.Failed,
                    ex.StatusCode.HasValue ? $"Model HTTP failure: {(int)ex.StatusCode.Value}." : "Model HTTP request failed.", state);
            }
            catch (Exception ex)
            {
                // Keep message history for debugging without logging tokens
                // or potentially sensitive provider error bodies.
                return new(AgentRunStatus.Failed, $"Execution failed: {ex.GetType().Name}", state);
            }
        }

        private void ExecuteToolCall(JsonElement message, JsonElement call, AgentExecutionState state)
        {
            string? callId = call.GetProperty("id").GetString();
            if (string.IsNullOrWhiteSpace(callId) || call.GetProperty("type").GetString() != "function")
                throw new InvalidDataException("Invalid tool call identifier or type.");

            JsonElement function = call.GetProperty("function");
            string toolName = function.GetProperty("name").GetString() ?? string.Empty;
            string arguments = function.GetProperty("arguments").GetString() ?? string.Empty;

            // Preserve the provider's original request so the next tool-role
            // message can be correlated by tool_call_id.
            state.AddMessage(new
            {
                role = "assistant",
                content = message.TryGetProperty("content", out var content)
                    ? content.GetString() : null,
                tool_calls = message.GetProperty("tool_calls").Clone()
            });

            Console.WriteLine($"[Tool Requested] {toolName}");
            state.RecordToolCall();
            JsonElement result = _toolRegistry.Execute(toolName, arguments);
            Console.WriteLine($"[Tool Result] {result.GetProperty("status").GetString()}");

            // Both success and failure are observations for the next model call.
            // The call ID is protocol metadata, not a log or metric identifier.
            state.AddMessage(new
            {
                role = "tool", tool_call_id = callId, content = result.GetRawText()
            });
        }
    }
}
