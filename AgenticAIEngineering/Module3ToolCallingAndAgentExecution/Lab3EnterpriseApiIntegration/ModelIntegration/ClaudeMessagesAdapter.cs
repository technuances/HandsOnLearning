using OnboardingAgent.Models;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using static System.Reflection.Metadata.BlobBuilder;

namespace OnboardingAgent.ModelIntegration
{
    /// <summary>
    /// Translates between the application's provider-independent
    /// model contracts and the Claude Messages API protocol.
    /// </summary>
    public sealed class ClaudeMessagesAdapter : IModelClient
    {
        private readonly FoundryClaudeClient _client;
        private readonly string _deployment;

        public ClaudeMessagesAdapter(
            FoundryClaudeClient client,
            string deployment)
        {
            _client = client;
            _deployment = deployment;
        }

        public async Task<ModelResponse> InvokeAsync(
            ModelRequest request,
            CancellationToken cancellationToken = default)
        {
            object requestBody = BuildRequestBody(request);

            JsonElement response = await _client.InvokeAsync(
                requestBody, cancellationToken);

            return MapResponse(response);
        }

        private object BuildRequestBody(ModelRequest request)
        {
            var body = new Dictionary<string, object>
            {
                ["model"] = _deployment,
                ["system"] = request.Instructions,
                ["messages"] = BuildMessages(request.Messages),
                ["max_tokens"] = request.MaxOutputTokens,
                // Limit this lab to text and client-side tool calling,
                // without provider-specific thinking blocks.
                ["thinking"] = new { type = "disabled" }
            };

            if (request.Tools.Count > 0)
            {
                body["tools"] = request.Tools.Select(tool => new
                {
                    name = tool.Name,
                    description = tool.Description,
                    input_schema = tool.Parameters
                }).ToArray();

                body["tool_choice"] = new
                {
                    type = "auto",
                    disable_parallel_tool_use =
                        !request.AllowParallelToolCalls
                };
            }

            return body;
        }

        // The BuildMessages method is particularly interesting from an architectural perspective.
        // Imagine that the runtime has executed two tools requested by the model.
        // Provider-independent interaction history
        // AssistantModelMessage — two tool calls

        // ToolResultModelMessage — policy result

        // ToolResultModelMessage — entitlement result
        //                                   |
        //                  ----------------------------------------
        //                  ↓                                       ↓
        //          OpenAI adapter                              Claude adapter
        //
        //          assistant                                   assistant
        //          tool_calls[2]                               Two tool_use blocks
        //
        //          tool                                        user
        //          Policy result                               tool_result: Policy
        //                                                      tool_result: Entitlements
        //          tool
        //          Entitlement result
        //
        //          Three messages                              Two messages

        //OpenAI represents each tool result as a separate message.Claude requires the results from a batch of tool calls to be grouped into the subsequent user message.
        static IReadOnlyList<object> BuildMessages(
            IReadOnlyList<ModelMessage> messages)
        {
            var providerMessages = new List<object>();

            int index = 0;

            while (index < messages.Count)
            {
                switch (messages[index])
                {
                    case UserModelMessage user:
                        {
                            providerMessages.Add(new
                            {
                                role = "user",
                                content = user.Content
                            });

                            index++;
                            break;
                        }

                    case AssistantModelMessage assistant:
                        {
                            var blocks = new List<object>();

                            if (!string.IsNullOrEmpty(assistant.Content))
                            {
                                blocks.Add(new
                                {
                                    type = "text",
                                    text = assistant.Content
                                });
                            }

                            foreach (ModelToolCall call in assistant.ToolCalls)
                            {
                                blocks.Add(new
                                {
                                    type = "tool_use",
                                    id = call.CallId,
                                    name = call.ToolName,

                                    // Claude expects a JSON object,
                                    // not a JSON-encoded string.
                                    input = JsonSerializer
                                        .Deserialize<JsonElement>(
                                            call.ArgumentsJson)
                                });
                            }

                            providerMessages.Add(new
                            {
                                role = "assistant",
                                content = blocks
                            });

                            index++;
                            break;
                        }

                    case ToolResultModelMessage:
                        {
                            var blocks = new List<object>();

                            // Claude expects all tool results belonging
                            // to an assistant turn in one user message.
                            while (index < messages.Count &&
                                   messages[index] is ToolResultModelMessage result)
                            {
                                blocks.Add(new
                                {
                                    type = "tool_result",
                                    tool_use_id = result.CallId,
                                    content = result.Content,
                                    is_error = result.IsError
                                });

                                index++;
                            }

                            providerMessages.Add(new
                            {
                                role = "user",
                                content = blocks
                            });

                            break;
                        }

                    default:
                        throw new NotSupportedException(
                            "Unsupported model message type.");
                }
            }

            return providerMessages;
        }

        private static ModelResponse MapResponse(
            JsonElement response)
        {
            string? stopReason =
                response.GetProperty("stop_reason").GetString();

            ModelTokenUsage? usage = ReadUsage(response);

            ModelCompletionStatus status = stopReason switch
            {
                "end_turn" => ModelCompletionStatus.Completed,

                "tool_use" =>
                    ModelCompletionStatus.ToolCallsRequested,

                "max_tokens" or "model_context_window_exceeded" =>
                    ModelCompletionStatus.Incomplete,

                "refusal" => ModelCompletionStatus.Refused,

                _ => ModelCompletionStatus.Unknown
            };

            // Incomplete, refused or unsupported responses must
            // not result in tool execution.
            if (status != ModelCompletionStatus.Completed &&
                status != ModelCompletionStatus.ToolCallsRequested)
            {
                return new ModelResponse(status, null, usage);
            }

            var textParts = new List<string>();
            var toolCalls = new List<ModelToolCall>();

            foreach (JsonElement block in
                     response.GetProperty("content").EnumerateArray())
            {
                switch (block.GetProperty("type").GetString())
                {
                    case "text":
                        textParts.Add(
                            block.GetProperty("text").GetString()
                            ?? string.Empty);
                        break;

                    case "tool_use":
                        toolCalls.Add(new ModelToolCall(
                            block.GetProperty("id").GetString()!,
                            block.GetProperty("name").GetString()!,
                            block.GetProperty("input").GetRawText()));
                        break;

                    default:
                        // This lab supports text and application-
                        // executed tools, not arbitrary content blocks.
                        throw new NotSupportedException(
                            "Unsupported Claude content block.");
                }
            }

            if (status == ModelCompletionStatus.ToolCallsRequested &&
                toolCalls.Count == 0)
            {
                throw new InvalidDataException(
                    "Claude requested tools without providing tool calls.");
            }

            if (status == ModelCompletionStatus.Completed &&
                toolCalls.Count > 0)
            {
                throw new InvalidDataException(
                    "Unexpected tool calls in a completed response.");
            }

            var message = new AssistantModelMessage(
                textParts.Count > 0
                    ? string.Concat(textParts)
                    : null,
                toolCalls);

            return new ModelResponse(status, message, usage);
        }

        private static ModelTokenUsage? ReadUsage(
            JsonElement response)
        {
            if (!response.TryGetProperty("usage", out var usage))
            {
                return null;
            }

            // Claude can report cached input separately.
            long inputTokens =
                ReadTokenCount(usage, "input_tokens") +
                ReadTokenCount(usage, "cache_creation_input_tokens") +
                ReadTokenCount(usage, "cache_read_input_tokens");

            long outputTokens =
                ReadTokenCount(usage, "output_tokens");

            return new ModelTokenUsage(
                inputTokens,
                outputTokens,
                inputTokens + outputTokens);
        }

        private static long ReadTokenCount(
            JsonElement usage,
            string propertyName)
        {
            return usage.TryGetProperty(propertyName, out var value)
                ? value.GetInt64()
                : 0;
        }
    }
}