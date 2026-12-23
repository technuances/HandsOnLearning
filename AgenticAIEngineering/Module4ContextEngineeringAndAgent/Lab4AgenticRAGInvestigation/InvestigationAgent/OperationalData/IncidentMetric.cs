namespace InvestigationAgent.OperationalData
{
    /// <summary>
    /// Represents an operational measurement across
    /// the baseline and incident observation windows.
    /// </summary>
    public sealed record IncidentMetric(
        string MetricName,
        string Aggregation,
        string Unit,
        IReadOnlyDictionary<string, string> Dimensions,
        double BaselineValue,
        double IncidentValue);
}