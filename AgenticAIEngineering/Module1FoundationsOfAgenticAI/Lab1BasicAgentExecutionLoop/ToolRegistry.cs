using System.Globalization;
using System.Text.Json;

namespace Lab1BasicAgentExecutionLoop
{
    /// <summary>
    /// Describes a callable tool and its model-facing argument schema.
    /// </summary>
    public sealed record ToolDefinition(
        string Name, string Description, JsonElement Parameters);

    /// <summary>
    /// Registers permitted diagnostic capabilities, exposes their schemas to
    /// the model, and validates model-generated arguments before dispatch.
    /// Tool results contain operational data, not agent-specific domain IDs.
    /// </summary>
    public sealed class ToolRegistry
    {
        private static readonly string[] ApplicationMetrics =
            { "request_latency_ms", "cpu_percent", "error_rate_percent" };
        private static readonly string[] DependencyMetrics =
            { "connection_acquisition_duration_ms", "query_duration_ms" };

        private sealed record RegisteredTool(
            ToolDefinition Definition,
            Func<QueryWindow, JsonElement, JsonElement> Handler);

        private readonly Dictionary<string, RegisteredTool> _tools =
            new(StringComparer.Ordinal);

        public ToolRegistry(DiagnosticTools diagnosticTools)
        {
            Register(
                "get_application_metrics",
                "Returns five-minute aggregates of checkout request latency " +
                "(p95), CPU (average), or error rate for a service and UTC range.",
                (window, args) => diagnosticTools.GetApplicationMetrics(
                    window, args.GetProperty("metric").GetString()!),
                ApplicationMetrics);

            Register(
                "search_application_logs",
                "Returns timestamped application logs for a service and UTC range.",
                (window, _) => diagnosticTools.SearchApplicationLogs(window));

            Register(
                "get_dependency_metrics",
                "Returns five-minute p95 database connection acquisition or query " +
                "duration for a service, dependency and UTC range.",
                (window, args) => diagnosticTools.GetDependencyMetrics(
                    window, args.GetProperty("dependency").GetString()!,
                    args.GetProperty("metric").GetString()!),
                DependencyMetrics, requiresDependency: true);
        }

        private void Register(
            string name, string description,
            Func<QueryWindow, JsonElement, JsonElement> handler,
            string[]? metricNames = null, bool requiresDependency = false)
        {
            var properties = new Dictionary<string, object>
            {
                ["service"] = new { type = "string", description = "Service name, e.g. checkout-service." },
                ["start_time"] = new { type = "string", description = "Inclusive UTC start in ISO 8601, e.g. 2026-12-12T10:00:00Z." },
                ["end_time"] = new { type = "string", description = "Exclusive UTC end in ISO 8601." }
            };

            if (metricNames != null)
                properties["metric"] = new { type = "string", @enum = metricNames };

            if (requiresDependency)
                properties["dependency"] = new { type = "string", description = "Dependency name, e.g. checkout-db." };

            var schema = JsonSerializer.SerializeToElement(new
            {
                type = "object",
                properties,
                required = properties.Keys.ToArray(),
                additionalProperties = false
            });

            _tools.Add(name, new RegisteredTool(
                new ToolDefinition(name, description, schema), handler));
        }

        public IReadOnlyList<ToolDefinition> GetDefinitions()
            => _tools.Values.Select(tool => tool.Definition).ToArray();

        public JsonElement Execute(string toolName, string argumentsJson)
        {
            if (!_tools.TryGetValue(toolName, out var tool))
                return Error("UNKNOWN_TOOL", "The requested tool is not registered.");

            try
            {
                using var document = JsonDocument.Parse(argumentsJson);
                JsonElement args = document.RootElement;

                // A model-facing schema guides generation but is not a trust
                // boundary. Enforce this lab's string/enum contracts locally.
                if (!ArgumentsMatchSchema(args, tool.Definition.Parameters))
                    return Error("INVALID_ARGUMENTS", "Supply all required string arguments using the tool schema; no additional arguments.");

                if (!TryReadUtc(args.GetProperty("start_time").GetString()!, out var start) ||
                    !TryReadUtc(args.GetProperty("end_time").GetString()!, out var end) ||
                    start >= end)
                    return Error("INVALID_ARGUMENTS", "Use UTC ISO 8601 timestamps with start_time before end_time.");

                var window = new QueryWindow(
                    args.GetProperty("service").GetString()!, start, end);
                JsonElement data = tool.Handler(window, args);

                // Empty query results are valid, not fabricated observations.
                return JsonSerializer.SerializeToElement(new { status = "success", data });
            }
            catch (JsonException)
            {
                return Error("INVALID_ARGUMENTS", "Tool arguments must be valid JSON.");
            }
            catch (InvalidOperationException)
            {
                return Error("TOOL_EXECUTION_FAILED", "Operational data is unavailable.");
            }
            catch (KeyNotFoundException)
            {
                return Error("TOOL_EXECUTION_FAILED", "The monitoring dataset is incomplete.");
            }
            catch (FormatException)
            {
                return Error("TOOL_EXECUTION_FAILED", "The monitoring dataset has an invalid value.");
            }
        }

        // This is deliberately limited to the flat, required string arguments
        // used by these three tools; it is not a general JSON Schema engine.
        private static bool ArgumentsMatchSchema(JsonElement args, JsonElement schema)
        {
            if (args.ValueKind != JsonValueKind.Object)
                return false;

            JsonElement properties = schema.GetProperty("properties");
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var argument in args.EnumerateObject())
            {
                if (!seen.Add(argument.Name) ||
                    !properties.TryGetProperty(argument.Name, out var definition) ||
                    argument.Value.ValueKind != JsonValueKind.String ||
                    string.IsNullOrWhiteSpace(argument.Value.GetString()))
                    return false;

                if (definition.TryGetProperty("enum", out var allowed) &&
                    !allowed.EnumerateArray().Any(value =>
                        value.GetString() == argument.Value.GetString()))
                    return false;
            }

            return schema.GetProperty("required").EnumerateArray()
                .All(property => seen.Contains(property.GetString()!));
        }

        private static bool TryReadUtc(string value, out DateTimeOffset timestamp)
        {
            // Explicit UTC avoids machine-local timezone assumptions.
            string[] formats =
            {
                "yyyy-MM-dd'T'HH:mm:ss'Z'", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'",
                "yyyy-MM-dd'T'HH:mm:sszzz", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz"
            };
            return DateTimeOffset.TryParseExact(value, formats,
                CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal,
                out timestamp) && timestamp.Offset == TimeSpan.Zero;
        }

        private static JsonElement Error(string code, string message)
            => JsonSerializer.SerializeToElement(new
            {
                status = "error", error_code = code, message
            });
    }
}
