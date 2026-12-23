using InvestigationAgent.ModelIntegration;
using InvestigationAgent.OperationalData;
using System.Text.Json;

namespace InvestigationAgent.Tools
{
    /// <summary>
    /// Retrieves operational measurements for the incident
    /// assigned to the current investigation.
    /// </summary>
    public sealed class GetIncidentMetricsTool
        : IInvestigationTool
    {
        private readonly IIncidentDataProvider _dataProvider;
        private readonly IncidentContext _incident;

        public ModelToolDefinition Definition { get; } =
            new(
                "get_incident_metrics",
                "Retrieves baseline and incident measurements, " +
                "including service latency, error rates, database " +
                "connection pool metrics and payment dependency " +
                "metrics. Use these measurements to identify " +
                "operational changes and affected dependencies.",
                ToolJson.EmptyArgumentSchema);

        public GetIncidentMetricsTool(
            IIncidentDataProvider dataProvider,
            IncidentContext incident)
        {
            _dataProvider = dataProvider;
            _incident = incident;
        }

        public async Task<string> ExecuteAsync(
            JsonElement arguments,
            CancellationToken cancellationToken)
        {
            ToolArguments.RequireEmpty(arguments);

            var metrics = await _dataProvider.GetMetricsAsync(
                _incident,
                cancellationToken);

            return ToolJson.Serialize(new
            {
                status = "Succeeded",
                incidentId = _incident.IncidentId,
                service = _incident.Service,
                environment = _incident.Environment,
                baselineWindow = _incident.BaselineWindow,
                incidentWindow = _incident.IncidentWindow,
                metrics
            });
        }
    }
}