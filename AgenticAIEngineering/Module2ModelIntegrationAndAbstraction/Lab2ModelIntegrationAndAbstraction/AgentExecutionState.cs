using Lab2ModelIntegrationAndAbstraction.Models;

namespace Lab2ModelIntegrationAndAbstraction
{
    /// <summary>
    /// Maintains provider-independent interaction history,
    /// execution counters and reported token consumption
    /// for an individual agent run.
    /// </summary>
    public sealed class AgentExecutionState
    {
        private readonly List<ModelMessage> _messages = [];

        public IReadOnlyList<ModelMessage> Messages => _messages;

        public int ModelInvocations { get; private set; }
        public int ToolCalls { get; private set; }

        public long InputTokens { get; private set; }
        public long OutputTokens { get; private set; }
        public long TotalTokens { get; private set; }

        public AgentExecutionState(string objective)
        {
            _messages.Add(new UserModelMessage(objective));
        }

        public void AddMessage(ModelMessage message)
            => _messages.Add(message);

        public void RecordModelInvocation()
            => ModelInvocations++;

        public void RecordToolCall()
            => ToolCalls++;

        public void RecordTokenUsage(ModelTokenUsage? usage)
        {
            // Token usage may not be reported for every invocation.
            if (usage is null)
                return;

            InputTokens += usage.InputTokens;
            OutputTokens += usage.OutputTokens;
            TotalTokens += usage.TotalTokens;
        }
    }
}