
// Design decision: We are using a small object hierarchy instead of representing messages using anonymous objects
// containing role and content properties, as we did in Lab 1.
namespace InvestigationAgent.ModelIntegration
{
    /// <summary>
    /// Base representation of a message exchanged during
    /// an interaction with a model.
    /// </summary>
    public abstract record ModelMessage;

    /// <summary>
    /// Represents a task, question or additional input
    /// supplied to the model.
    /// </summary>
    public sealed record UserModelMessage(
        string Content) : ModelMessage;

    /// <summary>
    /// Represents model-generated content and any requested
    /// tool invocations.
    /// </summary>
    public sealed record AssistantModelMessage(
        string? Content,
        IReadOnlyList<ModelToolCall> ToolCalls) : ModelMessage;

    /// <summary>
    /// Represents the outcome of an application-executed tool,
    /// correlated with the model's original tool request.
    /// </summary>
    public sealed record ToolResultModelMessage(
        string CallId,
        string Content,
        bool IsError = false) : ModelMessage;
}