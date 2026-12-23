using InvestigationAgent.ModelIntegration;
using InvestigationAgent.OperationalData;
using System.Text.Json;

namespace InvestigationAgent.Tools
{
    /// <summary>
    /// Retrieves application log events and trace identifiers
    /// relevant to the current incident investigation.
    /// </summary>
    public sealed class GetIncidentLogsTool
        : IInvestigationTool
    {
        private readonly IIncidentDataProvider _dataProvider;
        private readonly IncidentContext _incident;

        public ModelToolDefinition Definition { get; } =
            new(
                "get_incident_logs",
                "Retrieves application log events during the incident, " +
                "including error and warning messages, event codes, " +
                "timestamps, dependency information and trace IDs. " +
                "Use these observations to identify and correlate " +
                "specific failure symptoms.",
                ToolJson.EmptyArgumentSchema);

        public GetIncidentLogsTool(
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

            var logs = await _dataProvider.GetLogsAsync(
                _incident,
                cancellationToken);

            return ToolJson.Serialize(new
            {
                status = "Succeeded",
                incidentId = _incident.IncidentId,
                service = _incident.Service,
                environment = _incident.Environment,
                incidentWindow = _incident.IncidentWindow,
                logs
            });
        }
    }
}