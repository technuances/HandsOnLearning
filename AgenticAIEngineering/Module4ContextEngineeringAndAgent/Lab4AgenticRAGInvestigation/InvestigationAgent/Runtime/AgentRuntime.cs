// Design notes:
// Important architectural considerations
//1.The model adapter remains provider-independent from the runtime's perspective.
// The runtime depends on IModelClient. It does not interpret the OpenAI-specific finish_reason, message structure or tool calling protocol.

//2. The context grows during the investigation.
//   Every successful tool result is appended to the interaction history. Subsequent inference cycles can therefore correlate operational evidence with retrieved knowledge.

//3. Query decomposition emerges through tool selection.
//   If the model identifies several independent knowledge requirements, it can request multiple search_knowledge calls in a single inference response. The runtime can execute them concurrently.

//4. Completion is not the same as correctness.
//   Checking successful tool execution ensures minimum retrieval coverage. It does not prove that the retrieved documents were relevant or that the investigation conclusions were accurate. We will address that distinction during evaluation.

//5. Execution is bounded.
//   We are limiting model invocations, tool calls, parallelism and per-invocation output tokens. A separate wall-clock deadline and comprehensive retry policy are outside this step's scope.

using Azure;
using Azure.Identity;
using InvestigationAgent.Agents;
using InvestigationAgent.ModelIntegration;
using InvestigationAgent.Tools;
using System.Text.Json;

namespace InvestigationAgent.Runtime
{
    /// <summary>
    /// Executes the agent's model-driven investigation loop.
    ///
    /// Maintains interaction history, dispatches model-requested
    /// tools, enforces execution boundaries and returns the
    /// terminal execution outcome.
    /// </summary>
    public sealed class AgentRuntime
    {
        private readonly IModelClient _modelClient;

        private readonly InvestigationToolRegistry
            _toolRegistry;

        public AgentRuntime(
            IModelClient modelClient,
            InvestigationToolRegistry toolRegistry)
        {
            _modelClient = modelClient;
            _toolRegistry = toolRegistry;
        }

        public async Task<AgentRunResult> RunAsync(
            AgentDefinition agent,
            string userRequest,
            CancellationToken cancellationToken)
        {
            ExecutionPolicy policy = agent.Policy;

            var messages = new List<ModelMessage>
            {
                new UserModelMessage(userRequest)
            };

            var toolExecutions =
                new List<AgentToolExecution>();

            var seenCallIds =
                new HashSet<string>(StringComparer.Ordinal);

            int modelInvocations = 0;
            int toolCalls = 0;
            long totalTokens = 0;

            AgentRunResult Finish(
                AgentRunStatus status,
                string description,
                string? finalResponse = null)
            {
                return new AgentRunResult(
                    status,
                    description,
                    finalResponse,
                    modelInvocations,
                    toolCalls,
                    totalTokens,
                    toolExecutions.ToArray());
            }

            while (modelInvocations < policy.MaxModelInvocations)
            {
                cancellationToken.ThrowIfCancellationRequested();

                modelInvocations++;

                Console.WriteLine();
                Console.WriteLine(
                    $"[Model Invocation {modelInvocations}]");

                // Every inference receives the accumulated interaction
                // history, including previous operational observations
                // and retrieved knowledge.
                var request = new ModelRequest(
                    agent.Instructions,
                    messages.ToArray(),
                    _toolRegistry.Definitions,
                    policy.MaxOutputTokens,
                    true);

                ModelResponse response;

                try
                {
                    response = await _modelClient.InvokeAsync(
                        request,
                        cancellationToken);
                }
                catch (Exception exception)
                    when (IsUpstreamFailure(
                        exception, cancellationToken))
                {
                    return Finish(
                        AgentRunStatus.Failed,
                        $"Model invocation failed: " +
                        exception.GetType().Name);
                }

                if (response.Usage is not null)
                {
                    totalTokens += response.Usage.TotalTokens;
                }

                Console.WriteLine(
                    $"[Model Response] {response.Status}");

                var message = response.Message;

                if (message is null)
                {
                    return Finish(
                        AgentRunStatus.Incomplete,
                        $"Model returned no usable message: " +
                        response.Status);
                }

                if (response.Status ==
                    ModelCompletionStatus.Completed)
                {
                    // A completed inference does not necessarily
                    // indicate sufficient investigation coverage.
                    var successfulTools = toolExecutions
                        .Where(execution => !execution.Result.IsError)
                        .Select(execution => execution.Call.ToolName)
                        .ToHashSet(StringComparer.Ordinal);

                    string[] missingTools =
                        agent.RequiredSuccessfulTools
                            .Where(tool => !successfulTools.Contains(tool))
                            .ToArray();

                    if (string.IsNullOrWhiteSpace(message.Content))
                    {
                        return Finish(
                            AgentRunStatus.Incomplete,
                            "Model returned an empty final response.");
                    }

                    if (missingTools.Length > 0)
                    {
                        return Finish(
                            AgentRunStatus.Incomplete,
                            "Required retrieval capabilities were " +
                            "not successfully executed: " +
                            string.Join(", ", missingTools),
                            message.Content);
                    }

                    return Finish(
                        AgentRunStatus.Completed,
                        "Model returned a final investigation response.",
                        message.Content);
                }

                if (response.Status !=
                    ModelCompletionStatus.ToolCallsRequested)
                {
                    return Finish(
                        AgentRunStatus.Incomplete,
                        $"Model stopped with status: {response.Status}",
                        message.Content);
                }

                var calls = message.ToolCalls;

                if (calls.Count == 0)
                {
                    return Finish(
                        AgentRunStatus.Failed,
                        "Model requested tool execution without tool calls.");
                }

                if (toolCalls + calls.Count > policy.MaxToolCalls)
                {
                    return Finish(
                        AgentRunStatus.LimitReached,
                        "Tool call limit would be exceeded.");
                }

                // Do not initiate another batch when no further
                // inference cycle is available to process its results.
                if (modelInvocations >= policy.MaxModelInvocations)
                {
                    return Finish(
                        AgentRunStatus.LimitReached,
                        "Model invocation limit reached.");
                }

                foreach (var call in calls)
                {
                    if (string.IsNullOrWhiteSpace(call.CallId) ||
                        !seenCallIds.Add(call.CallId))
                    {
                        return Finish(
                            AgentRunStatus.Failed,
                            "Invalid or duplicate tool call identifier.");
                    }
                }

                // Preserve the assistant's tool requests before
                // appending the corresponding tool result messages.
                messages.Add(message);

                toolCalls += calls.Count;

                // All registered tools in this lab are read-only.
                // Execute independent requests in bounded concurrent
                // batches while preserving their result ordering.
                foreach (var batch in
                         calls.Chunk(policy.MaxParallelToolCalls))
                {
                    var tasks = batch.Select(
                        call => ExecuteToolAsync(
                            call,
                            cancellationToken));

                    ToolResultModelMessage[] results =
                        await Task.WhenAll(tasks);

                    for (int i = 0; i < batch.Length; i++)
                    {
                        messages.Add(results[i]);

                        toolExecutions.Add(
                            new AgentToolExecution(
                                modelInvocations,
                                batch[i],
                                results[i]));
                    }
                }
            }

            return Finish(
                AgentRunStatus.LimitReached,
                "Model invocation limit reached.");
        }

        private async Task<ToolResultModelMessage> ExecuteToolAsync(
            ModelToolCall call,
            CancellationToken cancellationToken)
        {
            Console.WriteLine(
                $"[Tool Started] {call.ToolName}");

            Console.WriteLine(
                $"[Tool Arguments] {call.ArgumentsJson}");

            try
            {
                var result = await _toolRegistry.ExecuteAsync(
                    call,
                    cancellationToken);

                Console.WriteLine(
                    $"[Tool Finished] {call.ToolName}: " +
                    $"{(result.IsError ? "Rejected" : "Succeeded")}");

                return result;
            }
            catch (Exception exception)
                when (IsUpstreamFailure(
                    exception, cancellationToken))
            {
                Console.WriteLine(
                    $"[Tool Failed] {call.ToolName}: " +
                    exception.GetType().Name);

                // Report the failure as a tool observation so
                // the model can account for unavailable information.
                return new ToolResultModelMessage(
                    call.CallId,
                    ToolJson.Serialize(new
                    {
                        status = "Failed",
                        message =
                            $"Tool execution encountered " +
                            $"{exception.GetType().Name}."
                    }),
                    true);
            }
        }

        private static bool IsUpstreamFailure(
            Exception exception,
            CancellationToken cancellationToken)
        {
            return exception is HttpRequestException
                or RequestFailedException
                or AuthenticationFailedException
                or IOException
                or JsonException
                or TimeoutException
                || (exception is OperationCanceledException &&
                    !cancellationToken.IsCancellationRequested);
        }
    }
}