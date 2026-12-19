// Design Decision:
// State-changing operations are disabled by default. The application must explicitly enable them.
// In our case, this permission allows the agent to create a request for approval, not grant access itself.

namespace OnboardingAgent.Tools
{
    /// <summary>
    /// Defines the permitted execution behaviour
    /// for tools within an agent run.
    /// </summary>
    public sealed record ToolExecutionPolicy(
        int MaxParallelReadCalls = 3,
        bool AllowStateChangingOperations = false);
}