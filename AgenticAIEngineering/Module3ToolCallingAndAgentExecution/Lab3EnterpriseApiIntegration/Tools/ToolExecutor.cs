using System.Text.Json;
using OnboardingAgent.Models;

namespace OnboardingAgent.Tools
{
    /// <summary>
    /// Executes model-requested tools subject to
    /// application-defined execution policies,
    /// concurrency limits and side-effect restrictions.
    /// </summary>
    public sealed class ToolExecutor
    {
        private readonly ToolRegistry _registry;
        private readonly ToolExecutionPolicy _policy;

        public ToolExecutor(
            ToolRegistry registry,
            ToolExecutionPolicy policy)
        {
            _registry = registry;
            _policy = policy;

            if (policy.MaxParallelReadCalls < 1)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(policy));
            }
        }

        public async Task<IReadOnlyList<ToolInvocationResult>> ExecuteBatchAsync(
                IReadOnlyList<ModelToolCall> calls,
                ToolExecutionContext context,
                CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Tool call identifiers must be unique within
            // the response to support reliable correlation.
            if (calls.Any(call =>
                    string.IsNullOrWhiteSpace(call.CallId)) ||
                calls.Select(call => call.CallId)
                    .Distinct(StringComparer.Ordinal)
                    .Count() != calls.Count)
            {
                throw new InvalidDataException(
                    "Invalid or duplicate tool call identifiers.");
            }

            bool containsWrite = calls.Any(call =>
                _registry.Find(call.ToolName)?.SideEffect ==
                ToolSideEffect.StateChanging);

            if (containsWrite)
            {
                if (!_policy.AllowStateChangingOperations)
                {
                    return RejectBatch(
                        calls,
                        "State-changing operations are not permitted.");
                }

                // Never combine a state-changing operation
                // with other operations in the same batch.
                if (calls.Count != 1)
                {
                    return RejectBatch(
                        calls,
                        "Request state-changing operations separately.");
                }

                return
                [
                    await ExecuteSingleAsync(
                        calls[0], context, cancellationToken)
                ];
            }

            var results = new List<ToolInvocationResult>();

            // Read-only tools in this lab are independent.
            // Process them in bounded concurrent batches.
            foreach (var batch in
                     calls.Chunk(_policy.MaxParallelReadCalls))
            {
                cancellationToken.ThrowIfCancellationRequested();

                var tasks = batch.Select(call =>
                    ExecuteSingleAsync(
                        call, context, cancellationToken));

                var batchResults = await Task.WhenAll(tasks);

                results.AddRange(batchResults);
            }

            return results;
        }

        private async Task<ToolInvocationResult> ExecuteSingleAsync(
            ModelToolCall call,
            ToolExecutionContext context,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            RegisteredTool? tool =
                _registry.Find(call.ToolName);

            if (tool is null)
            {
                return CreateResult(
                    call,
                    ToolOutcome.Rejected,
                    "The requested tool is not registered.");
            }

            JsonDocument document;

            try
            {
                document = JsonDocument.Parse(call.ArgumentsJson);
            }
            catch (JsonException)
            {
                return CreateResult(
                    call,
                    ToolOutcome.Rejected,
                    "Tool arguments contain invalid JSON.");
            }

            using (document)
            {
                if (document.RootElement.ValueKind !=
                    JsonValueKind.Object)
                {
                    return CreateResult(
                        call,
                        ToolOutcome.Rejected,
                        "Tool arguments must be a JSON object.");
                }

                try
                {
                    Console.WriteLine(
                        $"[Tool Started] {call.ToolName}");

                    ToolExecutionResult result =
                        await tool.ExecuteAsync(
                            document.RootElement,
                            context,
                            cancellationToken);

                    Console.WriteLine(
                        $"[Tool Finished] {call.ToolName}: " +
                        $"{result.Outcome}");

                    return new ToolInvocationResult(
                        call.CallId,
                        call.ToolName,
                        result);
                }
                catch (ToolArgumentException ex)
                {
                    return CreateResult(
                        call,
                        ToolOutcome.Rejected,
                        ex.Message);
                }
                catch (OperationCanceledException)
                    when (cancellationToken.IsCancellationRequested &&
                          tool.SideEffect == ToolSideEffect.ReadOnly)
                {
                    throw;
                }
                catch (Exception ex) when (
                    ex is HttpRequestException or
                          OperationCanceledException or
                          JsonException or IOException)
                {
                    // A transport failure does not establish
                    // that a state-changing operation failed.
                    ToolOutcome outcome =
                        tool.SideEffect == ToolSideEffect.StateChanging
                            ? ToolOutcome.UnknownOutcome
                            : ToolOutcome.Failed;

                    return CreateResult(
                        call,
                        outcome,
                        $"Tool execution encountered " +
                        $"{ex.GetType().Name}.");
                }
            }
        }

        private static IReadOnlyList<ToolInvocationResult>
            RejectBatch(
                IReadOnlyList<ModelToolCall> calls,
                string reason)
        {
            // Return one result per requested tool call,
            // preserving the provider's correlation contract.
            return calls.Select(call =>
                CreateResult(
                    call,
                    ToolOutcome.Rejected,
                    reason))
                .ToArray();
        }

        private static ToolInvocationResult CreateResult(
            ModelToolCall call,
            ToolOutcome outcome,
            string message)
        {
            string content = JsonSerializer.Serialize(new
            {
                status = outcome.ToString(),
                message
            });

            return new ToolInvocationResult(
                call.CallId,
                call.ToolName,
                new ToolExecutionResult(outcome, content));
        }
    }
}