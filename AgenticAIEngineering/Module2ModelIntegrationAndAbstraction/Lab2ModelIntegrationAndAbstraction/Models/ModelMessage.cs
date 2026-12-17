
// Design decision: We are using a small object hierarchy instead of representing messages using anonymous objects
// containing role and content properties, as we did in Lab 1.
namespace Lab2ModelIntegrationAndAbstraction.Models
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
    /// Represents the result of a tool execution, correlated
    /// with the original model-generated tool request.
    /// </summary>
    public sealed record ToolResultModelMessage(
        string CallId,
        string Content) : ModelMessage;
}