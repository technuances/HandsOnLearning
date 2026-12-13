using Azure.Core;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Lab1BasicAgentExecutionLoop
{
    /// <summary>
    /// Invokes the Azure OpenAI Chat Completions API using an injected Entra
    /// credential. Maps tool definitions to the provider contract without
    /// owning the agent loop or executing tools.
    /// </summary>
    public sealed class AzureOpenAIClient
    {
        private readonly HttpClient _httpClient;
        private readonly TokenCredential _credential;
        private readonly string _requestUri;
        private readonly string _deployment;

        private static readonly TokenRequestContext TokenContext =
            new(new[]
            {
                "https://cognitiveservices.azure.com/.default"
            });

        public AzureOpenAIClient(
            HttpClient httpClient,
            TokenCredential credential,
            string endpoint,
            string deployment)
        {
            _httpClient = httpClient;
            _credential = credential;
            _deployment = deployment;

            _requestUri = endpoint.TrimEnd('/') +
                "/openai/v1/chat/completions";
        }

        public async Task<JsonElement> InvokeAsync(
            IReadOnlyList<object> messages,
            IReadOnlyList<ToolDefinition>? tools = null,
            CancellationToken cancellationToken = default)
        {
            AccessToken token = await _credential.GetTokenAsync(
                TokenContext,
                cancellationToken);

            var requestBody = new Dictionary<string, object>
            {
                ["model"] = _deployment,
                ["messages"] = messages,
                ["max_completion_tokens"] = 4096
            };

            if (tools is { Count: > 0 })
            {
                requestBody["tools"] = tools.Select(tool => new
                {
                    type = "function",
                    function = new
                    {
                        name = tool.Name,
                        description = tool.Description,
                        parameters = tool.Parameters
                    }
                }).ToArray();

                // The model selects the next action; the runtime executes it.
                requestBody["tool_choice"] = "auto";
                // Keep feedback sequential in this introductory lab.
                requestBody["parallel_tool_calls"] = false;
            }

            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                _requestUri);

            request.Headers.Authorization =
                new AuthenticationHeaderValue(
                    "Bearer",
                    token.Token);

            request.Content = JsonContent.Create(requestBody);

            using var response = await _httpClient.SendAsync(
                request,
                cancellationToken);

            string responseBody =
                await response.Content.ReadAsStringAsync(
                    cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                // Avoid writing complete provider error bodies into logs.
                // They may contain sensitive request information.
                throw new HttpRequestException(
                    $"Model invocation failed. HTTP status: " +
                    $"{(int)response.StatusCode}.",
                    null,
                    response.StatusCode);
            }

            using var document =
                JsonDocument.Parse(responseBody);

            return document.RootElement.Clone();
        }
    }
}
