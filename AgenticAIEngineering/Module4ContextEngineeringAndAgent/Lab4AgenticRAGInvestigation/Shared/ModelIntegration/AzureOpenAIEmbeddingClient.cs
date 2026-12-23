// Design note:
// We are using the Azure OpenAI v1 embeddings API with Microsoft Entra authentication.
// The API supports generating embeddings for multiple text inputs in a single request.

using Azure.Core;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Shared.ModelIntegration
{
    /// <summary>
    /// Generates text embeddings using the Azure OpenAI
    /// embeddings API.
    /// </summary>
    public sealed class AzureOpenAIEmbeddingClient : IEmbeddingClient
    {
        private readonly HttpClient _httpClient;
        private readonly TokenCredential _credential;
        private readonly string _requestUri;
        private readonly string _deployment;

        private static readonly TokenRequestContext TokenContext =
            new(
            [
                "https://cognitiveservices.azure.com/.default"
            ]);

        public int Dimensions { get; }

        public AzureOpenAIEmbeddingClient(
            HttpClient httpClient,
            TokenCredential credential,
            string endpoint,
            string deployment,
            int dimensions)
        {
            _httpClient = httpClient;
            _credential = credential;
            _deployment = deployment;

            _requestUri =
                $"{endpoint.TrimEnd('/')}/openai/v1/embeddings";

            Dimensions = dimensions;
        }

        public async Task<float[][]> GenerateAsync(
            IReadOnlyList<string> inputs,
            CancellationToken cancellationToken)
        {
            if (inputs.Count == 0)
            {
                return [];
            }

            AccessToken token =
                await _credential.GetTokenAsync(
                    TokenContext, cancellationToken);

            using var request = new HttpRequestMessage(
                HttpMethod.Post, _requestUri);

            request.Headers.Authorization =
                new AuthenticationHeaderValue(
                    "Bearer", token.Token);

            request.Content = JsonContent.Create(new
            {
                model = _deployment,
                input = inputs,
                dimensions = Dimensions,
                encoding_format = "float"
            });

            using var response = await _httpClient.SendAsync(
                request, cancellationToken);

            response.EnsureSuccessStatusCode();

            using var stream =
                await response.Content.ReadAsStreamAsync(
                    cancellationToken);

            using var document = await JsonDocument.ParseAsync(
                stream,
                cancellationToken: cancellationToken);

            var embeddings = new float[inputs.Count][];

            // Correlate every embedding with its original input.
            // Do not depend on the order of response array items.
            foreach (var item in document.RootElement
                         .GetProperty("data").EnumerateArray())
            {
                int index = item.GetProperty("index").GetInt32();

                if (index < 0 ||
                    index >= inputs.Count ||
                    embeddings[index] is not null)
                {
                    throw new InvalidOperationException(
                        $"Unexpected embedding index: {index}.");
                }

                float[] vector = item
                    .GetProperty("embedding")
                    .EnumerateArray()
                    .Select(value => value.GetSingle())
                    .ToArray();

                if (vector.Length != Dimensions)
                {
                    throw new InvalidOperationException(
                        $"Expected {Dimensions} dimensions, " +
                        $"received {vector.Length}.");
                }

                embeddings[index] = vector;
            }

            if (embeddings.Any(vector => vector is null))
            {
                throw new InvalidOperationException(
                    "The embedding response is incomplete.");
            }

            return embeddings;
        }
    }
}