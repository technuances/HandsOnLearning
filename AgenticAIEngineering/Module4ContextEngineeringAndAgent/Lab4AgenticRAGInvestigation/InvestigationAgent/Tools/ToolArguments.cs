using System.Text.Json;

namespace InvestigationAgent.Tools
{
    /// <summary>
    /// Validates model-generated arguments against the
    /// constraints of the investigation capabilities.
    /// </summary>
    internal static class ToolArguments
    {
        public static void RequireEmpty(JsonElement arguments)
        {
            if (arguments.ValueKind != JsonValueKind.Object ||
                arguments.EnumerateObject().Any())
            {
                throw new ToolArgumentException(
                    "This tool does not accept arguments.");
            }
        }

        public static string GetRequiredQuery(
            JsonElement arguments)
        {
            if (arguments.ValueKind != JsonValueKind.Object ||
                arguments.EnumerateObject().Count() != 1 ||
                !arguments.TryGetProperty(
                    "query", out var queryElement) ||
                queryElement.ValueKind != JsonValueKind.String)
            {
                throw new ToolArgumentException(
                    "The tool requires a query string.");
            }

            string? query = queryElement.GetString();

            if (string.IsNullOrWhiteSpace(query) ||
                query.Length > 500)
            {
                throw new ToolArgumentException(
                    "Query must contain between 1 and 500 characters.");
            }

            return query.Trim();
        }
    }
}