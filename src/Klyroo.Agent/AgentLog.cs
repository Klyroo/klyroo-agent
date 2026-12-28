using Microsoft.Extensions.Logging;

namespace Klyroo.Agent;

internal static partial class AgentLog
{
    [LoggerMessage(EventId = 1, Level = LogLevel.Warning,
        Message = "Agent bridge: the action {Action} on {Reference} threw. The run stopped and the model read a generic message; the exception follows.")]
    public static partial void ActionFailed(ILogger logger, string reference, string action, Exception exception);

    [LoggerMessage(EventId = 2, Level = LogLevel.Warning,
        Message = "Agent bridge: an Observe callback threw after the action {Action} on {Reference}. The step stays applied and the other callbacks still ran; the exception follows.")]
    public static partial void ObserverFailed(ILogger logger, string reference, string action, Exception exception);
}
