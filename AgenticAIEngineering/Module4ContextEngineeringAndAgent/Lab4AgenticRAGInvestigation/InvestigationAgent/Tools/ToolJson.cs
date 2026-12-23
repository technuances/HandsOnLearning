using System.Text.Json;

namespace InvestigationAgent.Tools
{
    /// <summary>
    /// Provides consistent JSON serialization and common
    /// argument schemas for investigation tools.
    /// </summary>
    internal static class ToolJson
    {
        private static readonly JsonSerializerOptions Options =
            new(JsonSerializerDefaults.Web);

        public static JsonElement EmptyArgumentSchema { get; } =
            JsonSerializer.SerializeToElement(new
            {
                type = "object",
                properties = new Dictionary<string, object>(),
                additionalProperties = false
            });

        public static string Serialize<T>(T value)
        {
            return JsonSerializer.Serialize(value, Options);
        }
    }
}