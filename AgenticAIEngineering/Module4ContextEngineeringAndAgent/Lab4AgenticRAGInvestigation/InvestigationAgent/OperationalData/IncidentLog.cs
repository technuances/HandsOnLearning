namespace InvestigationAgent.OperationalData
{
    /// <summary>
    /// Represents an application log event that can be
    /// correlated with operational metrics and request traces.
    /// </summary>
    public sealed record IncidentLog(
        DateTimeOffset TimestampUtc,
        string Service,
        string Level,
        string EventCode,
        string TraceId,
        string Message,
        string? Dependency = null);
}