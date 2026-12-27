using System.Net;
using System.Net.Http;
using System.Net.Sockets;

namespace Klyroo.Agent.AI;

/// <summary>The built-in rules that turn an exception of a provider into an <see cref="AgentChatErrorKind"/>.</summary>
public static partial class AgentChatErrors
{
    /// <summary>
    /// Classifies an exception of a provider, looking at it and at its inner exceptions: an <see cref="HttpRequestException"/> by its status code (429 is
    /// <see cref="AgentChatErrorKind.RateLimited"/>, 408 and 504 <see cref="AgentChatErrorKind.Timeout"/>, other 5xx <see cref="AgentChatErrorKind.Unavailable"/>, no status
    /// <see cref="AgentChatErrorKind.Network"/>), a <see cref="SocketException"/> or <see cref="IOException"/> as a network failure, a <see cref="TimeoutException"/> or a
    /// cancellation that the chat did not ask for as a timeout. Provider SDKs that throw their own exception type are recognized by the words of the message
    /// (<c>content_filter</c>, <c>rate limit</c>, <c>429</c>, <c>503</c>...).
    /// </summary>
    /// <param name="exception">The exception the client threw.</param>
    /// <returns>The kind; <see cref="AgentChatErrorKind.Unknown"/> when no rule applies.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="exception"/> is <see langword="null"/>.</exception>
    public static AgentChatErrorKind Classify(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        // An aggregate of the same failure, as some SDKs throw: its inner exceptions decide.
        var depth = 0;
        for (var current = exception; current is not null && depth < 8; current = current.InnerException, depth++)
        {
            switch (current)
            {
                case HttpRequestException { StatusCode: { } status }:
                    return FromStatus((int)status);
                case HttpRequestException http when http.InnerException is null:
                    return AgentChatErrorKind.Network;
                case SocketException:
                case IOException:
                    return AgentChatErrorKind.Network;
                case TimeoutException:
                case OperationCanceledException:
                    return AgentChatErrorKind.Timeout;
            }
            if (FromMessage(current.Message) is { } kind)
            {
                return kind;
            }
        }
        return exception is HttpRequestException ? AgentChatErrorKind.Network : AgentChatErrorKind.Unknown;
    }

    private static AgentChatErrorKind FromStatus(int status) => status switch
    {
        429 => AgentChatErrorKind.RateLimited,
        (int)HttpStatusCode.RequestTimeout or (int)HttpStatusCode.GatewayTimeout => AgentChatErrorKind.Timeout,
        >= 500 => AgentChatErrorKind.Unavailable,
        _ => AgentChatErrorKind.Unknown,
    };

    // The exception types of provider SDKs (OpenAI's ClientResultException, Azure's RequestFailedException...) are not referenced here; their messages
    // carry the status and the error code.
    private static AgentChatErrorKind? FromMessage(string message)
    {
        if (string.IsNullOrEmpty(message))
        {
            return null;
        }
        if (Contains(message, "content_filter") || Contains(message, "content filter") || Contains(message, "content management policy")
            || Contains(message, "ResponsibleAIPolicyViolation") || Contains(message, "safety system"))
        {
            return AgentChatErrorKind.ContentFiltered;
        }
        if (HasStatus(message, "429") || Contains(message, "rate limit") || Contains(message, "rate_limit") || Contains(message, "too many requests")
            || Contains(message, "quota"))
        {
            return AgentChatErrorKind.RateLimited;
        }
        if (HasStatus(message, "502") || HasStatus(message, "503") || HasStatus(message, "529")
            || Contains(message, "overloaded") || Contains(message, "service unavailable") || Contains(message, "bad gateway"))
        {
            return AgentChatErrorKind.Unavailable;
        }
        return null;
    }

    // A status code as a word of its own ("HTTP 429 (Too Many Requests)"), not a digit run inside a number or an id.
    [System.Text.RegularExpressions.GeneratedRegex(@"(?<![\w.])(?:429|502|503|529)(?![\w.])")]
    private static partial System.Text.RegularExpressions.Regex Status();

    private static bool HasStatus(string message, string code)
    {
        foreach (System.Text.RegularExpressions.Match match in Status().Matches(message))
        {
            if (match.Value == code)
            {
                return true;
            }
        }
        return false;
    }

    private static bool Contains(string message, string value) => message.Contains(value, StringComparison.OrdinalIgnoreCase);
}
