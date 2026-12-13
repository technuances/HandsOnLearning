using System.Text.Json;

namespace Lab1BasicAgentExecutionLoop
{
    /// <summary>
    /// Exercises the actual agent runtime and diagnostic tools using scripted
    /// model responses. Checks orchestration, arguments, message feedback and
    /// execution limits without requiring Azure or evaluating model reasoning.
    /// </summary>
    public static class SelfTests
    {
        private const string Objective =
            "Investigate checkout latency on 2026-12-12 from 10:00 to 10:30 UTC.";
        private const string FinalSummary =
            "Connection acquisition delays suggest database connection contention.";

        private const string MetricsArguments = """
            {"service":"checkout-service","metric":"request_latency_ms",
             "start_time":"2026-12-12T10:10:00Z","end_time":"2026-12-12T10:20:00Z"}
            """;
        private const string LogsArguments = """
            {"service":"checkout-service","start_time":"2026-12-12T10:15:00Z",
             "end_time":"2026-12-12T10:20:00Z"}
            """;
        private const string DependencyArguments = """
            {"service":"checkout-service","dependency":"checkout-db",
             "metric":"connection_acquisition_duration_ms",
             "start_time":"2026-12-12T10:10:00Z","end_time":"2026-12-12T10:20:00Z"}
            """;

        public static async Task RunAsync(ToolRegistry registry)
        {
            await TestNormalExecution(registry);
            await TestToolErrorFeedback(registry);
            await TestExecutionLimits(registry);
            TestQueryValidation(registry);
            Console.WriteLine("\nALL SELF-TESTS PASSED");
        }

        private static async Task TestNormalExecution(ToolRegistry registry)
        {
            // Setup: simulate a model that chooses successive diagnostic queries.
            // Each response checks the actual context received on that invocation.
            var model = Script(
                messages =>
                {
                    Assert(messages.GetArrayLength() == 2, "Expected initial context.");
                    Assert(messages[0].GetProperty("role").GetString() == "system" &&
                           messages[1].GetProperty("content").GetString() == Objective,
                           "Initial instructions/objective missing.");
                    return ToolResponse("get_application_metrics", "call_1", MetricsArguments);
                },
                messages =>
                {
                    var result = ReadToolResult(messages, 2, "call_1",
                        "get_application_metrics", MetricsArguments);
                    var points = result.GetProperty("data")[0].GetProperty("points");
                    Assert(points.GetArrayLength() == 2 &&
                        points[0].GetProperty("value").GetInt32() == 850 &&
                        points[1].GetProperty("value").GetInt32() == 1450,
                        "Metric range or values are incorrect.");
                    return ToolResponse("search_application_logs", "call_2", LogsArguments);
                },
                messages =>
                {
                    var result = ReadToolResult(messages, 4, "call_2",
                        "search_application_logs", LogsArguments);
                    var logs = result.GetProperty("data");
                    Assert(logs.GetArrayLength() == 2 &&
                        logs[0].GetProperty("message").GetString() == "Database connection pool timeout" &&
                        logs[0].GetProperty("trace_id").GetString() == logs[1].GetProperty("trace_id").GetString(),
                        "Log range or trace data is incorrect.");
                    return ToolResponse("get_dependency_metrics", "call_3", DependencyArguments);
                },
                messages =>
                {
                    var result = ReadToolResult(messages, 6, "call_3",
                        "get_dependency_metrics", DependencyArguments);
                    var series = result.GetProperty("data")[0];
                    Assert(series.GetProperty("dependency").GetString() == "checkout-db" &&
                        series.GetProperty("points")[1].GetProperty("value").GetInt32() == 1220,
                        "Dependency query did not return the expected samples.");
                    return FinalResponse(FinalSummary);
                });

            // Orchestration: substitute the model invocation, not the runtime.
            var runtime = new AgentRuntime(model, registry);
            var run = await runtime.RunAsync(Objective);

            // Assertions: verify that the loop completed and preserved the reply.
            Assert(run.Status == AgentRunStatus.Completed, run.Message);
            Assert(run.State.ModelInvocations == 4 && run.State.ToolCalls == 3,
                "Unexpected invocation counts.");
            Assert(run.Report == FinalSummary && run.State.Messages.Count == 9,
                "Final response or conversation history was lost.");
            Console.WriteLine("PASS: Query arguments, tool results and message feedback");
        }

        private static async Task TestToolErrorFeedback(ToolRegistry registry)
        {
            var runtime = new AgentRuntime(Script(
                _ => ToolResponse("restart_production_service", "call_1", "{}"),
                messages =>
                {
                    var result = ReadToolResult(messages, 2, "call_1",
                        "restart_production_service", "{}", "error");
                    Assert(result.GetProperty("error_code").GetString() == "UNKNOWN_TOOL",
                        "Unregistered tool was not rejected.");
                    return ToolResponse("get_application_metrics", "call_2", "{}");
                },
                messages =>
                {
                    var result = ReadToolResult(messages, 4, "call_2",
                        "get_application_metrics", "{}", "error");
                    Assert(result.GetProperty("error_code").GetString() == "INVALID_ARGUMENTS",
                        "Missing arguments were not rejected.");
                    return ToolResponse("get_application_metrics", "call_3", MetricsArguments);
                },
                messages =>
                {
                    ReadToolResult(messages, 6, "call_3", "get_application_metrics", MetricsArguments);
                    return FinalResponse("Latency increased; more investigation is needed.");
                }), registry);

            var run = await runtime.RunAsync(Objective);
            Assert(run.Status == AgentRunStatus.Completed && run.State.ToolCalls == 3,
                "Tool errors should be returned to the model and count against its budget.");
            Console.WriteLine("PASS: Unknown/invalid tool requests and subsequent recovery");
        }

        private static async Task TestExecutionLimits(ToolRegistry registry)
        {
            var runtime = new AgentRuntime(Script(
                _ => ToolResponse("get_application_metrics", "call_1", MetricsArguments)),
                registry, maxModelInvocations: 1);
            var run = await runtime.RunAsync(Objective);
            Assert(run.Status == AgentRunStatus.LimitReached &&
                run.State.ModelInvocations == 1 && run.State.ToolCalls == 1,
                "Model invocation limit failed.");

            runtime = new AgentRuntime(Script(
                _ => ToolResponse("get_application_metrics", "call_1", MetricsArguments),
                _ => ToolResponse("search_application_logs", "call_2", LogsArguments)),
                registry, maxToolCalls: 1);
            run = await runtime.RunAsync(Objective);
            Assert(run.Status == AgentRunStatus.LimitReached &&
                run.State.ModelInvocations == 2 && run.State.ToolCalls == 1 &&
                run.State.Messages.Count == 4, "Tool call limit failed.");
            Console.WriteLine("PASS: Model and tool execution limits");
        }

        private static void TestQueryValidation(ToolRegistry registry)
        {
            var invalidRange = MetricsArguments.Replace("10:20:00Z", "10:00:00Z");
            var invalidMetric = MetricsArguments.Replace("request_latency_ms", "unknown_metric");
            foreach (var arguments in new[] { invalidRange, invalidMetric, "not JSON",
                MetricsArguments.Replace("{", "{\"extra\":\"x\",", StringComparison.Ordinal) })
            {
                var result = registry.Execute("get_application_metrics", arguments);
                Assert(result.GetProperty("error_code").GetString() == "INVALID_ARGUMENTS",
                    "Invalid query arguments were accepted.");
            }

            // No matching records is a valid result, distinct from a tool failure.
            var empty = registry.Execute("search_application_logs",
                LogsArguments.Replace("checkout-service", "other-service"));
            Assert(empty.GetProperty("status").GetString() == "success" &&
                empty.GetProperty("data").GetArrayLength() == 0, "Empty query handling failed.");
            Console.WriteLine("PASS: Invalid query arguments and empty results");
        }

        // The scripted model examines the actual messages passed to each call.
        private static ModelInvoker Script(params Func<JsonElement, JsonElement>[] steps)
        {
            var queue = new Queue<Func<JsonElement, JsonElement>>(steps);
            return (messages, tools, cancellationToken) =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                Assert(tools?.Count == 3, "Expected three diagnostic tools.");
                return Task.FromResult(queue.Dequeue()(JsonSerializer.SerializeToElement(messages)));
            };
        }

        private static JsonElement ReadToolResult(JsonElement messages, int requestIndex,
            string callId, string toolName, string arguments, string status = "success")
        {
            var request = messages[requestIndex];
            var call = request.GetProperty("tool_calls")[0];
            var function = call.GetProperty("function");
            var reply = messages[requestIndex + 1];
            Assert(request.GetProperty("role").GetString() == "assistant" &&
                call.GetProperty("id").GetString() == callId &&
                function.GetProperty("name").GetString() == toolName &&
                function.GetProperty("arguments").GetString() == arguments &&
                reply.GetProperty("role").GetString() == "tool" &&
                reply.GetProperty("tool_call_id").GetString() == callId,
                "Tool request/result correlation or argument propagation failed.");

            using var document = JsonDocument.Parse(reply.GetProperty("content").GetString()!);
            var result = document.RootElement.Clone();
            Assert(result.GetProperty("status").GetString() == status, "Unexpected tool status.");
            return result;
        }

        private static JsonElement ToolResponse(string toolName, string callId, string arguments)
            => JsonSerializer.SerializeToElement(new
            {
                choices = new[] { new {
                    finish_reason = "tool_calls",
                    message = new {
                        role = "assistant", content = (string?)null,
                        tool_calls = new[] { new {
                            id = callId, type = "function",
                            function = new { name = toolName, arguments }
                        } }
                    }
                } }
            });

        private static JsonElement FinalResponse(string content)
            => JsonSerializer.SerializeToElement(new
            {
                choices = new[] { new {
                    finish_reason = "stop", message = new { role = "assistant", content }
                } }
            });

        private static void Assert(bool condition, string message)
        {
            if (!condition)
            {
                // The runtime intentionally converts exceptions into failed runs;
                // print the assertion so a failed scripted call is diagnosable.
                Console.Error.WriteLine($"SELF-TEST ASSERTION: {message}");
                throw new InvalidOperationException(message);
            }
        }
    }
}
