using OnboardingAgent.Models;

namespace OnboardingAgent.ModelIntegration
{
    /// <summary>
    /// Associates an application-defined model key with
    /// a configured model client and its capabilities.
    /// </summary>
    public sealed record ModelRegistration(
        string Key,
        IModelClient Client,
        ModelCapabilities Capabilities);
}