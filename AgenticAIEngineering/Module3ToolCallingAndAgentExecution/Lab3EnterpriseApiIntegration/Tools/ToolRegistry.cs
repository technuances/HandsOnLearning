using OnboardingAgent.Models;

namespace OnboardingAgent.Tools
{
    /// <summary>
    /// Maintains the association between model-facing
    /// tool names and their registered implementations.
    /// </summary>
    public sealed class ToolRegistry
    {
        private readonly Dictionary<string, RegisteredTool> _tools;

        public ToolRegistry(IEnumerable<RegisteredTool> tools)
        {
            _tools = tools.ToDictionary(
                tool => tool.Definition.Name,
                StringComparer.Ordinal);
        }

        public IReadOnlyList<ModelToolDefinition> Definitions =>
            _tools.Values
                .Select(tool => tool.Definition)
                .ToArray();

        public RegisteredTool? Find(string toolName)
        {
            return _tools.TryGetValue(toolName, out var tool)
                ? tool
                : null;
        }
    }
}