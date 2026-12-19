// design note:
// Each onboarding execution gets its own execution state.
// This prevents interaction history, token consumption and tool-call counters from being shared between independent employee onboarding tasks.
using OnboardingAgent.Models;
using OnboardingAgent.Tools;

namespace OnboardingAgent.Runtime
{
    /// <summary>
    /// Maintains the interaction history, resource usage
    /// and tool execution results for one agent run.
    /// </summary>
    public sealed class AgentExecutionState
    {
        private readonly List<ModelMessage> _messages = [];
        private readonly List<ToolInvocationResult> _toolResults = [];

        public ToolExecutionContext Context { get; }

        public IReadOnlyList<ModelMessage> Messages => _messages;

        public IReadOnlyList<ToolInvocationResult> ToolResults =>
            _toolResults;

        public int ModelInvocations { get; private set; }

        public int ToolCalls { get; private set; }

        public long InputTokens { get; private set; }

        public long OutputTokens { get; private set; }

        public long TotalTokens => InputTokens + OutputTokens;

        public AgentExecutionState(ToolExecutionContext context)
        {
            Context = context;
        }

        public void AddMessage(ModelMessage message)
        {
            _messages.Add(message);
        }

        public void RecordModelInvocation()
        {
            ModelInvocations++;
        }

        public void RecordTokenUsage(ModelTokenUsage? usage)
        {
            if (usage is null)
            {
                return;
            }

            InputTokens += usage.InputTokens;
            OutputTokens += usage.OutputTokens;
        }

        public void RecordToolCalls(int count)
        {
            ToolCalls += count;
        }

        public void AddToolResult(ToolInvocationResult result)
        {
            _toolResults.Add(result);

            // Preserve correlation between the model's original
            // tool request and the corresponding execution result.
            _messages.Add(new ToolResultModelMessage(
                result.CallId,
                result.Result.Content,
                result.Result.IsError));
        }
    }
}