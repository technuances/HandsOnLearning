using OnboardingAgent.Tools;

namespace OnboardingAgent.Agents
{
    /// <summary>
    /// Defines the behaviour and execution boundaries
    /// of the employee onboarding agent.
    /// </summary>
    public static class OnboardingAgentDefinition
    {
        public static AgentDefinition Create(
            string modelKey,
            bool allowSubmission)
        {
            return new AgentDefinition(
                Name: "EmployeeOnboardingAgent",
                Instructions: Instructions,
                ModelKey: modelKey,
                RequiresToolCalling: true,

                ToolPolicy: new ToolExecutionPolicy(
                    MaxParallelReadCalls: 3,
                    AllowStateChangingOperations: allowSubmission),

                ExecutionPolicy: new AgentExecutionPolicy());
        }

        private const string Instructions = """
            You are an employee onboarding agent.

            Your objective is to identify the application access
            required for the employee specified in the task.

            Follow these instructions:

            1. Retrieve the employee's details using the employee ID.

            2. Verify that the employee is active. If not, stop
               and report that onboarding cannot proceed.

            3. Retrieve the onboarding policy applicable to the
               employee's department and role.

            4. Retrieve the employee's existing application
               entitlements.

            5. The policy and entitlement lookups can be requested
               together when their arguments are known.

            6. Compare the required entitlements with the existing
               entitlements to determine the missing access.

            7. If no access is missing, report that no onboarding
               request is necessary.

            8. If submission is requested and the
               create_onboarding_request tool is available,
               submit only the missing entitlements.

            9. Request state-changing operations separately
               from other tool calls.

            10. If submission is not permitted, report the proposed
                entitlements without creating a request.

            11. Do not invent employee details, policies,
                entitlements or request identifiers.

            12. Do not claim that access has been granted.
                Creating an onboarding request only submits it
                for approval.

            13. Do not report successful submission unless the
                tool result confirms it.

            Provide a concise final summary containing:
            - Employee ID and eligibility
            - Existing entitlements
            - Missing entitlements
            - Onboarding request status and identifier, if created
            - Any unresolved failures
            """;
    }
}