using Lab2ModelIntegrationAndAbstraction.Models;
using Lab2ModelIntegrationAndAbstraction.ModelIntegration;

namespace Lab2ModelIntegrationAndAbstraction.Testing
{
    /// <summary>
    /// Provides predetermined model responses for deterministic
    /// testing of agent execution without invoking a live model.
    /// Records requests for subsequent verification.
    /// </summary>
    public sealed class ScriptedModelClient : IModelClient
    {
        private readonly Queue<ModelResponse> _responses;

        private readonly List<ModelRequest> _requests = [];

        public IReadOnlyList<ModelRequest> Requests => _requests;

        public ScriptedModelClient(
            IEnumerable<ModelResponse> responses)
        {
            _responses = new Queue<ModelResponse>(responses);
        }

        public Task<ModelResponse> InvokeAsync(
            ModelRequest request,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Capture a snapshot because the runtime's message
            // history grows during subsequent invocations.
            _requests.Add(request with
            {
                Messages = [.. request.Messages],
                Tools = [.. request.Tools]
            });

            if (!_responses.TryDequeue(out var response))
            {
                throw new InvalidOperationException(
                    "No scripted model responses remain.");
            }

            return Task.FromResult(response);
        }
    }
}