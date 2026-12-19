
using OnboardingAgent.Models;
using System;
using System.Data;
using System.Reflection.Emit;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace OnboardingAgent.ModelIntegration
{
    //    Understand the protocol differences
    //  Concern                 OpenAI Chat Completions             Claude Messages
    //Agent instructions        system role message                 Top-level system property
    //Tool argument schema      function.parameters                 input_schema
    //Tool request              tool_calls array                    tool_use content block
    //Tool arguments            JSON-encoded string                 JSON object
    //Tool result               Message with tool role              tool_result block in a user message
    //Correlation identifier    tool_call_id                        tool_use_id
    //Completion reason         finish_reason                       stop_reason
    //Parallel tool requests    parallel_tool_calls                 tool_choice.disable_parallel_tool_use

    //These are differences in provider protocols, not in the responsibilities of the agent runtime.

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
