using System.Text.Json;

namespace Lab1BasicAgentExecutionLoop
{
    /// <summary>
    /// Holds conversation history and execution counters for one agent run.
    /// Tool results stay in the message history; no separate evidence model
    /// or persistent workflow state is required for this lab.
    /// </summary>
    public sealed class AgentExecutionState
    {
        private readonly List<object> _messages = new();
        public IReadOnlyList<object> Messages => _messages;
        public int ModelInvocations { get; private set; }
        public int ToolCalls { get; private set; }
        public long TotalTokens { get; private set; }

        public AgentExecutionState(string instructions, string objective)
        {
            _messages.Add(new { role = "system", content = instructions });
            _messages.Add(new { role = "user", content = objective });
        }

        public void RecordModelInvocation() => ModelInvocations++;
        public void RecordToolCall() => ToolCalls++;
        public void AddMessage(object message) => _messages.Add(message);

        public void RecordTokenUsage(JsonElement response)
        {
            if (response.TryGetProperty("usage", out var usage) &&
                usage.ValueKind == JsonValueKind.Object &&
                usage.TryGetProperty("total_tokens", out var tokens) &&
                tokens.TryGetInt64(out long count))
                TotalTokens += count;
        }
    }
}
