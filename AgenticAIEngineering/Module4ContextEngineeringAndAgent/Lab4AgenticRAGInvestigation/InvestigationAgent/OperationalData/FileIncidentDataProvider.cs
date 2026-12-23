// Design note:


using System.Text.Json;
using System.Text.RegularExpressions;

namespace InvestigationAgent.OperationalData
{
    /// <summary>
    /// Simulates an enterprise operational data integration
    /// using prepared incident datasets.
    ///
    /// Exposes incident context, metrics and logs through
    /// the same contract that a live telemetry provider
    /// could implement.
    /// </summary>
    public sealed class FileIncidentDataProvider
        : IIncidentDataProvider
    {
        private readonly string _dataDirectory;

        private static readonly JsonSerializerOptions JsonOptions =
            new(JsonSerializerDefaults.Web);

        public FileIncidentDataProvider(string dataDirectory)
        {
            _dataDirectory = dataDirectory;
        }

        public async Task<IncidentContext> GetIncidentAsync(
            string incidentId,
            CancellationToken cancellationToken)
        {
            var snapshot = await LoadSnapshotAsync(
                incidentId,
                cancellationToken);

            return snapshot.GetContext();
        }

        public async Task<IReadOnlyList<IncidentMetric>>
            GetMetricsAsync(
                IncidentContext incident,
                CancellationToken cancellationToken)
        {
            var snapshot = await LoadSnapshotAsync(
                incident.IncidentId,
                cancellationToken);

            EnsureMatchingContext(
                incident,
                snapshot.GetContext());

            return snapshot.Metrics;
        }

        public async Task<IReadOnlyList<IncidentLog>>
            GetLogsAsync(
                IncidentContext incident,
                CancellationToken cancellationToken)
        {
            var snapshot = await LoadSnapshotAsync(
                incident.IncidentId,
                cancellationToken);

            EnsureMatchingContext(
                incident,
                snapshot.GetContext());

            return snapshot.Logs;
        }

        private async Task<IncidentSnapshot> LoadSnapshotAsync(
            string incidentId,
            CancellationToken cancellationToken)
        {
            // Restrict identifiers to the fixture naming scheme
            // before using them to construct a file path.
            if (!Regex.IsMatch(incidentId, @"\AINC-[0-9]+\z"))
            {
                throw new ArgumentException(
                    "Invalid incident identifier.",
                    nameof(incidentId));
            }

            string filePath = Path.Combine(
                _dataDirectory,
                $"{incidentId}.json");

            if (!File.Exists(filePath))
            {
                throw new FileNotFoundException(
                    $"Operational data not found for {incidentId}.",
                    filePath);
            }

            using var stream = File.OpenRead(filePath);

            var snapshot =
                await JsonSerializer.DeserializeAsync<IncidentSnapshot>(
                    stream,
                    JsonOptions,
                    cancellationToken)
                ?? throw new InvalidOperationException(
                    $"Invalid incident dataset: {incidentId}.");

            if (snapshot.IncidentId != incidentId)
            {
                throw new InvalidOperationException(
                    "Incident identifier does not match " +
                    "the dataset contents.");
            }

            return snapshot;
        }

        private static void EnsureMatchingContext(
            IncidentContext expected,
            IncidentContext actual)
        {
            // Prevent operational information from being
            // associated with a different investigation context.
            if (expected != actual)
            {
                throw new InvalidOperationException(
                    "Incident context does not match " +
                    "the operational dataset.");
            }
        }

        /// <summary>
        /// Represents the complete persisted fixture.
        /// Its storage representation is internal to this provider.
        /// </summary>
        private sealed record IncidentSnapshot(
            string IncidentId,
            string Service,
            string Environment,
            string Description,
            IncidentTimeWindow BaselineWindow,
            IncidentTimeWindow IncidentWindow,
            IReadOnlyList<IncidentMetric> Metrics,
            IReadOnlyList<IncidentLog> Logs)
        {
            public IncidentContext GetContext()
            {
                return new IncidentContext(
                    IncidentId,
                    Service,
                    Environment,
                    Description,
                    BaselineWindow,
                    IncidentWindow);
            }
        }
    }
}