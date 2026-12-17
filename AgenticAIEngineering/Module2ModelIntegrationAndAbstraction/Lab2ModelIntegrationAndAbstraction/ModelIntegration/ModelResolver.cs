using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Lab2ModelIntegrationAndAbstraction.ModelIntegration
{
    /// <summary>
    /// Resolves application-defined model identifiers to
    /// registered model clients and verifies their suitability
    /// for the requested agent capabilities.
    /// </summary>
    public sealed class ModelResolver
    {
        private readonly Dictionary<string, ModelRegistration>
            _registrations;

        public ModelResolver(
            IEnumerable<ModelRegistration> registrations)
        {
            _registrations = registrations.ToDictionary(
                registration => registration.Key,
                StringComparer.Ordinal);
        }

        public IModelClient Resolve(
            string modelKey,
            bool requiresToolCalling)
        {
            if (!_registrations.TryGetValue(
                modelKey, out var registration))
            {
                throw new InvalidOperationException(
                    $"Model '{modelKey}' is not registered.");
            }

            // Reject incompatible configurations before
            // starting the agent execution loop.
            if (requiresToolCalling &&
                !registration.Capabilities.SupportsToolCalling)
            {
                throw new InvalidOperationException(
                    $"Model '{modelKey}' does not support tool calling.");
            }

            return registration.Client;
        }
    }
}