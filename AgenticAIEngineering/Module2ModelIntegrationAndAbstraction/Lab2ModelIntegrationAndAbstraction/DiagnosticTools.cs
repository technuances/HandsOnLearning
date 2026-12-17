using System.Text.Json;

namespace Lab2ModelIntegrationAndAbstraction
{
    /// <summary>
    /// Exposes read-only monitoring operations to the agent. In production,
    /// these operations would call monitoring clients; this lab uses a local
    /// data store to keep the investigation reproducible.
    /// </summary>
    public sealed class DiagnosticTools
    {
        private readonly IncidentDataStore _dataStore;

        public DiagnosticTools(IncidentDataStore dataStore)
        {
            _dataStore = dataStore;
        }

        public JsonElement GetApplicationMetrics(QueryWindow window, string metric)
            => _dataStore.QueryMetrics(window, metric);

        public JsonElement SearchApplicationLogs(QueryWindow window)
            => _dataStore.SearchLogs(window);

        public JsonElement GetDependencyMetrics(
            QueryWindow window, string dependency, string metric)
            => _dataStore.QueryMetrics(window, metric, dependency);
    }
}
