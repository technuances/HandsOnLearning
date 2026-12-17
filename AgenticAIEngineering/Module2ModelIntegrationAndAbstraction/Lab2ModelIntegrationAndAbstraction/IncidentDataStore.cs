using System.Text.Json;

namespace Lab2ModelIntegrationAndAbstraction
{
    /// <summary>
    /// Defines a service query over an explicit half-open UTC time range.
    /// </summary>
    public sealed record QueryWindow(
        string Service, DateTimeOffset Start, DateTimeOffset End);

    /// <summary>
    /// Simulates a monitoring data source using timestamped metric series
    /// and application logs. Performs actual filtering over the local dataset;
    /// it has no knowledge of model messages or tool invocation identifiers.
    /// </summary>
    public sealed class IncidentDataStore
    {
        private readonly JsonElement _data;

        public IncidentDataStore(string filePath)
        {
            using var document = JsonDocument.Parse(File.ReadAllText(filePath));
            _data = document.RootElement.Clone();
        }

        public JsonElement QueryMetrics(
            QueryWindow window, string metric, string? dependency = null)
        {
            // The dataset already contains five-minute aggregates. Select
            // samples by bucket-start timestamp rather than recomputing p95.
            var series = _data.GetProperty("metrics").EnumerateArray()
                .Where(item =>
                    item.GetProperty("service").GetString() == window.Service &&
                    item.GetProperty("metric").GetString() == metric &&
                    (item.TryGetProperty("dependency", out var dimension)
                        ? dimension.GetString() : null) == dependency)
                .Select(item => new
                {
                    service = window.Service,
                    metric,
                    dependency,
                    aggregation = item.GetProperty("aggregation"),
                    unit = item.GetProperty("unit"),
                    interval_minutes = item.GetProperty("interval_minutes"),
                    points = item.GetProperty("points").EnumerateArray()
                        .Where(point => InWindow(point, window))
                        .ToArray()
                })
                .ToArray();

            return JsonSerializer.SerializeToElement(series);
        }

        public JsonElement SearchLogs(QueryWindow window)
        {
            var logs = _data.GetProperty("logs").EnumerateArray()
                .Where(item =>
                    item.GetProperty("service").GetString() == window.Service &&
                    InWindow(item, window))
                .ToArray();

            return JsonSerializer.SerializeToElement(logs);
        }

        private static bool InWindow(JsonElement item, QueryWindow window)
        {
            DateTimeOffset timestamp = item.GetProperty("timestamp")
                .GetDateTimeOffset();
            return timestamp >= window.Start && timestamp < window.End;
        }
    }
}
