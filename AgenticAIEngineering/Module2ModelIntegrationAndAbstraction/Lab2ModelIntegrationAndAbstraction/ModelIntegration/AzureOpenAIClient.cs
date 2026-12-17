using Azure.Core;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Lab2ModelIntegrationAndAbstraction.ModelIntegration
{
    /// <summary>
    /// Handles authenticated HTTP communication with the
    /// Azure OpenAI Chat Completions endpoint.
    /// Does not interpret model responses or execute tools.
    /// </summary>
    public sealed class AzureOpenAIClient
    {
        private readonly HttpClient _httpClient;
        private readonly TokenCredential _credential;
        private readonly string _requestUri;

        private static readonly TokenRequestContext TokenContext =
            new(
            [
                "https://cognitiveservices.azure.com/.default"
            ]);

        public AzureOpenAIClient(
            HttpClient httpClient,
            TokenCredential credential,
            string endpoint)
        {
            _httpClient = httpClient;
            _credential = credential;

            _requestUri = endpoint.TrimEnd('/') +
                "/openai/v1/chat/completions";
        }

        public async Task<JsonElement> InvokeAsync(
            object requestBody,
            CancellationToken cancellationToken = default)
        {
            AccessToken token = await _credential.GetTokenAsync(
                TokenContext,
                cancellationToken);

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

            if (!response.IsSuccessStatusCode)
            {
                // Avoid exposing potentially sensitive
                // provider error bodies in application logs.
                throw new HttpRequestException(
                    $"Model invocation failed. HTTP status: " +
                    $"{(int)response.StatusCode}.",
                    null,
                    response.StatusCode);
            }

            string responseBody =
                await response.Content.ReadAsStringAsync(
                    cancellationToken);

            using var document = JsonDocument.Parse(responseBody);

            return document.RootElement.Clone();
        }
    }
}