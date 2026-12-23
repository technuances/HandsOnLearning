namespace InvestigationAgent.Tools
{
    /// <summary>
    /// Identifies a violation of a tool's argument contract.
    /// </summary>
    internal sealed class ToolArgumentException
        : ArgumentException
    {
        public ToolArgumentException(string message)
            : base(message)
        {
        }
    }
}