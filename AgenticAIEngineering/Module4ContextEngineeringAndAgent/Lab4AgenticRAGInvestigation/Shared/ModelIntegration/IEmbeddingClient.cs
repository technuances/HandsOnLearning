// Design note:
// Both applications will use this abstraction:
//-KnowledgeIngestion generates embeddings for document chunks.
//- InvestigationAgent generates embeddings for search queries.
//It is important that both applications use the same embedding model and dimensions so that their vectors occupy a compatible embedding space.
namespace Shared.ModelIntegration
{
    /// <summary>
    /// Defines a provider-independent contract for generating
    /// numerical representations of text.
    /// </summary>
    public interface IEmbeddingClient
    {
        int Dimensions { get; }

        Task<float[][]> GenerateAsync(
            IReadOnlyList<string> inputs,
            CancellationToken cancellationToken);
    }
}