using InvestigationAgent.ModelIntegration;
using System.Text.Json;

namespace InvestigationAgent.Tools
{
    /// <summary>
    /// Maintains the investigation capabilities exposed
    /// to the model and dispatches requested tool calls
    /// to their corresponding implementations.
    /// </summary>
    public sealed class InvestigationToolRegistry
    {
        private readonly Dictionary<string, IInvestigationTool>
            _tools;

        public IReadOnlyList<ModelToolDefinition> Definitions
        {
            get;
        }

        public InvestigationToolRegistry(
            IEnumerable<IInvestigationTool> tools)
        {
            _tools = tools.ToDictionary(
                tool => tool.Definition.Name,
                StringComparer.Ordinal);

            Definitions = _tools.Values
                .Select(tool => tool.Definition)
                .ToArray();
        }

        public async Task<ToolResultModelMessage> ExecuteAsync(
                                                                ModelToolCall call,
                                                                CancellationToken cancellationToken)
        {
            if (!_tools.TryGetValue(
                    call.ToolName, out var tool))
            {
                return CreateRejectedResult(
                    call,
                    "The requested tool is not registered.");
            }

            JsonDocument arguments;

            try
            {
                arguments = JsonDocument.Parse(call.ArgumentsJson);
            }
            catch (JsonException)
            {
                return CreateRejectedResult(
                    call,
                    "The supplied tool arguments are not valid JSON.");
            }

            using (arguments)
            {
                try
                {
                    string content = await tool.ExecuteAsync(
                        arguments.RootElement,
                        cancellationToken);

                    return new ToolResultModelMessage(
                        call.CallId,
                        content,
                        false);
                }
                catch (ToolArgumentException exception)
                {
                    return CreateRejectedResult(
                        call,
                        exception.Message);
                }
            }
        }

        private static ToolResultModelMessage CreateRejectedResult(
            ModelToolCall call,
            string message)
        {
            return new ToolResultModelMessage(
                call.CallId,
                ToolJson.Serialize(new
                {
                    status = "Rejected",
                    message
                }),
                true);
        }
    }
}