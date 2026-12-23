// The same ModelRequest object can be interpreted differently by different adapters.

// For example:
// Property:        Chat Completions mapping:	            Responses API mapping:
// Instructions	    System or developer message	            instructions
// Messages	        messages	                            input
// Tools	        Provider-specific tool definitions      Provider-specific tool definitions
// MaxOutputTokens	max_completion_tokens                   max_output_tokens

// Notice that we are not including the model provider, endpoint, credentials or deployment name in this contract.
// Those concerns belong to the model integration and configuration layer.

namespace InvestigationAgent.ModelIntegration
{
    /// <summary>
    /// Represents a provider-independent inference request,
    /// including instructions, interaction history, available
    /// tools and invocation-level constraints.
    /// </summary>
    public sealed record ModelRequest(
        string Instructions,
        IReadOnlyList<ModelMessage> Messages,
        IReadOnlyList<ModelToolDefinition> Tools,
        int MaxOutputTokens = 4096,
        bool AllowParallelToolCalls = false);
}