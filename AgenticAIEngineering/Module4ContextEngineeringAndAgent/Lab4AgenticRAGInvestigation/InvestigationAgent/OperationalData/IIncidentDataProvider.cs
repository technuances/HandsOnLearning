// Design note:
// The interface defines the operational data provider abstraction

// There is an important architectural decision here.
//We have exposed three independent operations rather than a single operation returning the entire dataset.
//This will allow the agent to retrieve metrics and logs independently, based on its investigation requirements. It also permits independent and parallel execution of those operations.
//Passing IncidentContext to the metric and log retrieval operations establishes the investigation boundaries within which the provider should operate.
//A future Azure Monitor implementation could use those boundaries to construct appropriate telemetry queries.
namespace InvestigationAgent.OperationalData
{
    /// <summary>
    /// Defines the operational information retrieval
    /// capabilities required during incident investigation.
    ///
    /// Implementations may retrieve data from local fixtures,
    /// monitoring platforms or enterprise telemetry APIs.
    /// </summary>
    public interface IIncidentDataProvider
    {
        Task<IncidentContext> GetIncidentAsync(
            string incidentId,
            CancellationToken cancellationToken);

        Task<IReadOnlyList<IncidentMetric>> GetMetricsAsync(
            IncidentContext incident,
            CancellationToken cancellationToken);

        Task<IReadOnlyList<IncidentLog>> GetLogsAsync(
            IncidentContext incident,
            CancellationToken cancellationToken);
    }
}
