using InvestigationAgent.ModelIntegration;
using System.Text.Json;

namespace InvestigationAgent.Tools
{
    /// <summary>
    /// Represents an independently executable investigation
    /// capability with a model-facing tool definition.
    /// </summary>
    public interface IInvestigationTool
    {
        ModelToolDefinition Definition { get; }

        Task<string> ExecuteAsync(
            JsonElement arguments,
            CancellationToken cancellationToken);
    }
}