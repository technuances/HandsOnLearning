
using Lab2ModelIntegrationAndAbstraction.Models;

namespace Lab2ModelIntegrationAndAbstraction.ModelIntegration
{
    /// <summary>
    /// Defines the provider-independent contract through which
    /// the agent runtime invokes a model.
    /// Implementations encapsulate provider-specific protocols
    /// and response transformations.
    /// </summary>
    public interface IModelClient
    {
        Task<ModelResponse> InvokeAsync(
            ModelRequest request,
            CancellationToken cancellationToken = default);
    }
}
