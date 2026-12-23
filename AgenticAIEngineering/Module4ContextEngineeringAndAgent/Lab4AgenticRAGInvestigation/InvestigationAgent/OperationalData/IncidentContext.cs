// Design note:
//The incident context will play an important role when we integrate the agent.

//It establishes:
//-Which incident is being investigated.
//-Which application or service is affected.
//- Which environment is applicable.
//- Which time intervals should be used for operational comparison.
//- Which metadata filters should be applied during knowledge retrieval.
namespace InvestigationAgent.OperationalData
{
    /// <summary>
    /// Represents the time boundary of an operational
    /// measurement or investigation period.
    /// </summary>
    public sealed record IncidentTimeWindow(
        DateTimeOffset StartUtc,
        DateTimeOffset EndUtc);

    /// <summary>
    /// Establishes the service, environment and temporal
    /// boundaries of an incident investigation.
    /// </summary>
    public sealed record IncidentContext(
        string IncidentId,
        string Service,
        string Environment,
        string Description,
        IncidentTimeWindow BaselineWindow,
        IncidentTimeWindow IncidentWindow);
}