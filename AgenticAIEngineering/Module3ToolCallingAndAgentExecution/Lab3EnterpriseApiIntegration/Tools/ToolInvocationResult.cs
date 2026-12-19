namespace OnboardingAgent.Tools
{
    /// <summary>
    /// Associates a tool execution result with the
    /// original model-generated tool call.
    /// </summary>
    public sealed record ToolInvocationResult(
        string CallId,
        string ToolName,
        ToolExecutionResult Result);
}