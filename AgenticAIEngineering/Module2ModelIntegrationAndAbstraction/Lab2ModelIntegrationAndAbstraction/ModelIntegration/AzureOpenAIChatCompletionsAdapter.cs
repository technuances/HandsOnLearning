using System.Text.Json;
using Lab2ModelIntegrationAndAbstraction.Models;

namespace Lab2ModelIntegrationAndAbstraction.ModelIntegration
{
    /// <summary>
    /// Implements the application-level model interface
    /// using the Azure OpenAI Chat Completions API.
    /// Transforms requests and normalizes inference results.
    /// </summary>
    public sealed class AzureOpenAIChatCompletionsAdapter
        : IModelClient
    {
        private readonly AzureOpenAIClient _client;
        private readonly string _deployment;

        public AzureOpenAIChatCompletionsAdapter(
            AzureOpenAIClient client,
            string deployment)
        {
            _client = client;
            _deployment = deployment;
        }

        public async Task<ModelResponse> InvokeAsync(
            ModelRequest request,
            CancellationToken cancellationToken = default)
        {
            var requestBody = BuildRequestBody(request);

            JsonElement response = await _client.InvokeAsync(
                requestBody,
                cancellationToken);

            return MapResponse(response);
        }

        private object BuildRequestBody(ModelRequest request)
        {
            var messages = new List<object>
            {
                new
                {
                    role = "system",
                    content = request.Instructions
                }
            };

            // Reconstruct the provider-specific interaction
            // history from application-level message objects.
            foreach (ModelMessage message in request.Messages)
            {
                messages.Add(MapMessage(message));
            }

            var body = new Dictionary<string, object>
            {
                ["model"] = _deployment,
                ["messages"] = messages,
                ["max_completion_tokens"] = request.MaxOutputTokens
            };

            if (request.Tools.Count > 0)
            {
                body["tools"] = request.Tools.Select(
                    tool => new
                    {
                        type = "function",
                        function = new
                        {
                            name = tool.Name,
                            description = tool.Description,
                            parameters = tool.Parameters
                        }
                    }).ToArray();

                body["tool_choice"] = "auto";

                // Preserve sequential tool execution
                // for the current lab.
                body["parallel_tool_calls"] = false;
            }

            return body;
        }

        private static object MapMessage(ModelMessage message)
        {
            return message switch
            {
                UserModelMessage user => new
                {
                    role = "user",
                    content = user.Content
                },

                AssistantModelMessage assistant
                    when assistant.ToolCalls.Count > 0 => new
                    {
                        role = "assistant",
                        content = assistant.Content,

                        tool_calls = assistant.ToolCalls.Select(
                        call => new
                        {
                            id = call.CallId,
                            type = "function",
                            function = new
                            {
                                name = call.ToolName,
                                arguments = call.ArgumentsJson
                            }
                        }).ToArray()
                    },

                AssistantModelMessage assistant => new
                {
                    role = "assistant",
                    content = assistant.Content
                },

                ToolResultModelMessage result => new
                {
                    role = "tool",
                    tool_call_id = result.CallId,
                    content = result.Content
                },

                _ => throw new NotSupportedException(
                    "Unsupported model message.")
            };
        }

        private static ModelResponse MapResponse(
            JsonElement response)
        {
            ModelTokenUsage? usage = MapTokenUsage(response);

            JsonElement choice =
                response.GetProperty("choices")[0];

            string? finishReason =
                choice.GetProperty("finish_reason").GetString();

            ModelCompletionStatus status = finishReason switch
            {
                "stop" => ModelCompletionStatus.Completed,

                "tool_calls" =>
                    ModelCompletionStatus.ToolCallsRequested,

                "length" => ModelCompletionStatus.Incomplete,

                "content_filter" =>
                    ModelCompletionStatus.ContentFiltered,

                _ => ModelCompletionStatus.Unknown
            };

            // Do not expose incomplete or filtered tool
            // requests as executable operations.
            if (status != ModelCompletionStatus.Completed &&
                status != ModelCompletionStatus.ToolCallsRequested)
            {
                return new ModelResponse(status, null, usage);
            }

            JsonElement message = choice.GetProperty("message");

            if (message.TryGetProperty("refusal", out var refusal) &&
                refusal.ValueKind == JsonValueKind.String &&
                !string.IsNullOrWhiteSpace(refusal.GetString()))
            {
                return new ModelResponse(
                    ModelCompletionStatus.Refused,
                    null,
                    usage);
            }

            string? content =
                message.TryGetProperty("content", out var text) &&
                text.ValueKind == JsonValueKind.String
                    ? text.GetString()
                    : null;

            var toolCalls = new List<ModelToolCall>();

            if (status == ModelCompletionStatus.ToolCallsRequested)
            {
                JsonElement calls =
                    message.GetProperty("tool_calls");

                foreach (JsonElement call in calls.EnumerateArray())
                {
                    if (call.GetProperty("type").GetString()
                        != "function")
                    {
                        throw new NotSupportedException(
                            "Unsupported tool call type.");
                    }

                    JsonElement function =
                        call.GetProperty("function");

                    // Preserve the original call identifier
                    // and arguments for execution and correlation.
                    toolCalls.Add(new ModelToolCall(
                        call.GetProperty("id").GetString()!,
                        function.GetProperty("name").GetString()!,
                        function.GetProperty("arguments").GetString()!
                    ));
                }

                if (toolCalls.Count == 0)
                {
                    throw new InvalidDataException(
                        "The model requested tools but returned no calls.");
                }
            }

            var assistantMessage = new AssistantModelMessage(
                content,
                toolCalls);

            return new ModelResponse(
                status,
                assistantMessage,
                usage);
        }

        private static ModelTokenUsage? MapTokenUsage(
            JsonElement response)
        {
            if (!response.TryGetProperty("usage", out var usage) ||
                usage.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            return new ModelTokenUsage(
                usage.GetProperty("prompt_tokens").GetInt64(),
                usage.GetProperty("completion_tokens").GetInt64(),
                usage.GetProperty("total_tokens").GetInt64());
        }
    }
}