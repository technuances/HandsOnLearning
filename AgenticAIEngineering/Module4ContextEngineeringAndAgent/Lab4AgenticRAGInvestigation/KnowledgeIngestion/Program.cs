
using Azure.Identity;
using Azure.Search.Documents.Indexes;
using KnowledgeIngestion.Indexing;
using Microsoft.Extensions.Configuration;
using Shared.ModelIntegration;

namespace KnowledgeIngestion
{
    internal class Program
    {
        static async Task Main(string[] args)
        {
            IConfiguration configuration =
                new ConfigurationBuilder()
                    .SetBasePath(AppContext.BaseDirectory)
                    .AddJsonFile("appsettings.json")
                    .AddEnvironmentVariables()
                    .Build();

            // Use the developer's authenticated Azure CLI
            // identity for local execution.
            var credential = new AzureCliCredential();

            using var httpClient = new HttpClient();

            // Generate vector representations of document chunks
            // for subsequent similarity-based knowledge retrieval.
            IEmbeddingClient embeddingClient =
                new AzureOpenAIEmbeddingClient(
                    httpClient,
                    credential,
                    GetRequiredSetting(
                        configuration,
                        "Models:AzureOpenAI:Endpoint"),
                    GetRequiredSetting(
                        configuration,
                        "Models:AzureOpenAI:EmbeddingDeployment"),
                    int.Parse(GetRequiredSetting(
                        configuration,
                        "Models:AzureOpenAI:EmbeddingDimensions")));

            var indexClient = new SearchIndexClient(
                new Uri(GetRequiredSetting(
                    configuration, "Search:Endpoint")),
                credential);

            var ingestor = new KnowledgeIngestor(
                indexClient,
                embeddingClient,
                GetRequiredSetting(
                    configuration, "Search:IndexName"));

            string knowledgeDirectory = Path.Combine(
                AppContext.BaseDirectory,
                "Data",
                "Knowledge");

            await ingestor.IngestAsync(
                knowledgeDirectory,
                CancellationToken.None);

            Console.WriteLine(
                "Knowledge ingestion completed.");
        }

        private static string GetRequiredSetting(
            IConfiguration configuration,
            string key)
        {
            return configuration[key]
                ?? throw new InvalidOperationException(
                    $"Missing configuration: {key}");
        }
    }
}