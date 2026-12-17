// The same ModelRequest object can be interpreted differently by different adapters.

// For example:
// Property:        Chat Completions mapping:	            Responses API mapping:
// Instructions	    System or developer message	            instructions
// Messages	        messages	                            input
// Tools	        Provider-specific tool definitions      Provider-specific tool definitions
// MaxOutputTokens	max_completion_tokens                   max_output_tokens

// Notice that we are not including the model provider, endpoint, credentials or deployment name in this contract.
// Those concerns belong to the model integration and configuration layer.

namespace Lab2ModelIntegrationAndAbstraction.Models
{

    /// <summary>
    /// Encapsulates the instructions, interaction history,
    /// available tools and generation constraints for a
    /// model invocation.
    /// </summary>
    public sealed record ModelRequest(
        string Instructions,
        IReadOnlyList<ModelMessage> Messages,
        IReadOnlyList<ModelToolDefinition> Tools,
        int MaxOutputTokens = 4096);

}