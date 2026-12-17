namespace Lab2ModelIntegrationAndAbstraction.Models
{

    /// <summary>
    /// Represents a tool invocation requested by a model,
    /// independently of the provider's response format.
    /// </summary>
    /// <param name="CallId">
    /// Correlates the tool request with its execution result.
    /// </param>
    /// <param name="ToolName">
    /// Identifies the tool to be invoked.
    /// </param>
    /// <param name="ArgumentsJson">
    /// Model-generated arguments to be validated before tool execution.
    /// </param>
    public sealed record ModelToolCall(
        string CallId,
        string ToolName,
        string ArgumentsJson);
}