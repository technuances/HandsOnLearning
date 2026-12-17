// Describes a tool's behaviour and its parameter contract to the model
// Design decision: This is essentially the ToolDefinition record that we had already implemented within ToolRegistry.cs in Lab 1.
// We are moving it into the model abstraction layer rather than introducing a duplicate definition.
// Parameters represents the JSON Schema describing the arguments accepted by the tool.

using System.Text.Json;

namespace Lab2ModelIntegrationAndAbstraction.Models
{
    /// <summary>
    /// Describes an application-provided tool and its
    /// parameter schema for model-assisted tool selection.
    /// Does not contain the tool's implementation.
    /// </summary>
    public sealed record ModelToolDefinition(
        string Name,
        string Description,
        JsonElement Parameters);
}
