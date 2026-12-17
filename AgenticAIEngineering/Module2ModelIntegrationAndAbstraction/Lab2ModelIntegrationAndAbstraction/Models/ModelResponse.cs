using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Lab2ModelIntegrationAndAbstraction.Models
{
    /// <summary>
    /// Represents the normalized outcome of model generation.
    /// Does not represent the overall outcome of an agent run.
    /// </summary>
    public enum ModelCompletionStatus
    {
        Completed,
        ToolCallsRequested,
        Incomplete,
        Refused,
        ContentFiltered,
        Unknown
    }

    /// <summary>
    /// Encapsulates the normalized model output, generation
    /// status and reported token consumption.
    /// </summary>
    public sealed record ModelResponse(
        ModelCompletionStatus Status,
        AssistantModelMessage? Message,
        ModelTokenUsage? Usage);
}
