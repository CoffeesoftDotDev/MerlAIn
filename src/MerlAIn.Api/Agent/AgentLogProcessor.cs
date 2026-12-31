using OpenTelemetry;
using OpenTelemetry.Logs;

namespace MerlAIn.Api.Agent;

/// <summary>
/// Exported conversation logs keep only the exception type: provider and tool messages may echo the conversation.
/// </summary>
public sealed class AgentLogProcessor : BaseProcessor<LogRecord>
{
    // The exception handler is included: it logs whatever the conversation endpoints did not catch.
    private static readonly string[] Categories =
        ["MerlAIn.Api.Agent", "MerlAIn.Api.Answers", "ModelContextProtocol", "Microsoft.AspNetCore.Diagnostics"];

    public override void OnEnd(LogRecord record)
    {
        if (record.Exception is { } exception
            && Categories.Any(c => record.CategoryName?.StartsWith(c, StringComparison.Ordinal) == true))
        {
            record.Exception = null;
            record.Attributes = [.. record.Attributes ?? [], new("exception.type", exception.GetType().FullName)];
        }
    }
}
