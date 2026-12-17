
namespace Lab2ModelIntegrationAndAbstraction.Models
{
    /// <summary>
    /// Represents token consumption reported for
    /// an individual model invocation.
    /// </summary>
    public sealed record ModelTokenUsage(
        long InputTokens,
        long OutputTokens,
        long TotalTokens);
}
