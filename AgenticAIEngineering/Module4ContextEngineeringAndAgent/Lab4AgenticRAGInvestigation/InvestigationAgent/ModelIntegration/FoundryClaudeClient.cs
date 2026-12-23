using Azure.Core;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace InvestigationAgent.ModelIntegration
{
    /// <summary>
    /// Handles authenticated HTTP communication with Claude's
    /// Messages API hosted through Microsoft Foundry.
    /// </summary>
    public sealed class FoundryClaudeClient
    {
        private readonly HttpClient _httpClient;
        private readonly TokenCredential _credential;
        private readonly Uri _endpoint;

        private static readonly TokenRequestContext TokenContext =
            new(
            [
                "https://ai.azure.com/.default"
            ]);

        public FoundryClaudeClient(
            HttpClient httpClient,
            TokenCredential credential,
            string endpoint)
        {
            _httpClient = httpClient;
            _credential = credential;
            _endpoint = new Uri(endpoint, UriKind.Absolute);

            if (_endpoint.Scheme != Uri.UriSchemeHttps)
            {
                throw new ArgumentException(
                    "The Claude endpoint must use HTTPS.",
                    nameof(endpoint));
            }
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
                _endpoint);

            request.Headers.Authorization =
                new AuthenticationHeaderValue(
                    "Bearer", token.Token);

            // Identifies the Anthropic Messages API contract version.
            request.Headers.Add(
                "anthropic-version", "2023-06-01");

            // Serialize the payload upfront because the Claude endpoint
            // requires content length to be known before transmission.
            byte[] payload = JsonSerializer.SerializeToUtf8Bytes(requestBody);

            request.Content = new ByteArrayContent(payload);

            request.Content.Headers.ContentType =
                new MediaTypeHeaderValue("application/json");

            request.Content.Headers.ContentLength = payload.Length;

            using HttpResponseMessage response =
                await _httpClient.SendAsync(
                    request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                string errorBody = await response.Content
                    .ReadAsStringAsync(cancellationToken);

                // Temporary diagnostic for local development.
                Console.WriteLine(errorBody);
            }


            response.EnsureSuccessStatusCode();

            using var stream =
                await response.Content.ReadAsStreamAsync(
                    cancellationToken);

            using var document = await JsonDocument.ParseAsync(
                stream,
                cancellationToken: cancellationToken);

            return document.RootElement.Clone();
        }
    }
}