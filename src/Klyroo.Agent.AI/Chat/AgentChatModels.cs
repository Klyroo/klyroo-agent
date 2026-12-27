using System.Text;
using Microsoft.Extensions.AI;

namespace Klyroo.Agent.AI;

/// <summary>Where an <see cref="AgentChatSession"/> is.</summary>
public enum AgentChatStatus
{
    /// <summary>Nothing is pending: a message can be sent.</summary>
    Idle,

    /// <summary>The request is sent and nothing has arrived yet.</summary>
    Submitted,

    /// <summary>The answer is arriving, or a tool is running.</summary>
    Streaming,

    /// <summary>
    /// The assistant waits for the user to approve or deny a tool call (<see cref="AgentChatSession.PendingApprovals"/>). When the approval
    /// comes from <see cref="AgentBridgeService.AllowPolicyAsync"/>, the request is still running (<see cref="AgentChatSession.IsBusy"/>).
    /// </summary>
    AwaitingApproval,

    /// <summary>The last request failed: see <see cref="AgentChatSession.Error"/> and <see cref="AgentChatSession.RetryAsync"/>.</summary>
    Error,
}

/// <summary>Who wrote an <see cref="AgentChatMessage"/>.</summary>
public enum AgentChatRole
{
    /// <summary>The person using the chat.</summary>
    User,

    /// <summary>The model, with the tool calls it made.</summary>
    Assistant,
}

/// <summary>What a provider failure was, so a UI can say it in the language of the user without showing the text of the exception.</summary>
public enum AgentChatErrorKind
{
    /// <summary>Anything the other kinds do not cover.</summary>
    Unknown,

    /// <summary>The provider could not be reached: no connection, a DNS failure, a connection reset.</summary>
    Network,

    /// <summary>The provider refused the request because too many were sent (HTTP 429).</summary>
    RateLimited,

    /// <summary>The content filter of the provider blocked the request or the answer.</summary>
    ContentFiltered,

    /// <summary>The provider did not answer in time.</summary>
    Timeout,

    /// <summary>The provider is overloaded or down (HTTP 5xx).</summary>
    Unavailable,
}

/// <summary>A failed request of an <see cref="AgentChatSession"/>.</summary>
/// <param name="Kind">What failed, for the message shown to the user.</param>
/// <param name="Exception">
/// The exception, for your logs; <see langword="null"/> when the provider ended the answer itself (a content filter). Do not show its text to the
/// user: a provider error can hold a request id, a URL or a part of the prompt.
/// </param>
public sealed record AgentChatError(AgentChatErrorKind Kind, Exception? Exception);

/// <summary>The state of a tool call in an <see cref="AgentChatToolPart"/>.</summary>
public enum AgentChatToolState
{
    /// <summary>The model asked for the call and it is running, or about to run.</summary>
    Running,

    /// <summary>The call waits for the user: see <see cref="AgentChatToolPart.Approval"/>.</summary>
    AwaitingApproval,

    /// <summary>The call returned: see <see cref="AgentChatToolPart.Result"/>.</summary>
    Completed,

    /// <summary>The call threw. The model received the error.</summary>
    Failed,

    /// <summary>The user denied the call, so it did not run.</summary>
    Denied,

    /// <summary>The request stopped before the call returned (Stop, an error, the page closed).</summary>
    Cancelled,
}

/// <summary>Where an <see cref="AgentChatApproval"/> is.</summary>
public enum AgentChatApprovalState
{
    /// <summary>Waiting for the user.</summary>
    Pending,

    /// <summary>The user approved.</summary>
    Approved,

    /// <summary>The user denied, or sent another message instead of answering.</summary>
    Denied,

    /// <summary>The request stopped while waiting: nothing ran.</summary>
    Cancelled,
}

/// <summary>One message of an <see cref="AgentChatSession"/>, as a UI shows it: its text, reasoning and tool calls, in order.</summary>
/// <remarks>
/// The session changes a message while it streams, on the thread that runs the request, and raises <see cref="AgentChatSession.Changed"/> afterwards. Read it
/// from that thread (the Blazor renderer, the MAUI main thread), as you read the rest of the session.
/// </remarks>
public sealed class AgentChatMessage
{
    private readonly List<AgentChatPart> _parts = [];

    internal AgentChatMessage(string id, AgentChatRole role, DateTimeOffset createdAt)
    {
        Id = id;
        Role = role;
        CreatedAt = createdAt;
    }

    /// <summary>An identifier, unique in its session. Stable while the message lives: use it as the <c>@key</c> of a list.</summary>
    public string Id { get; }

    /// <summary>Who wrote it.</summary>
    public AgentChatRole Role { get; }

    /// <summary>When the message started.</summary>
    public DateTimeOffset CreatedAt { get; }

    /// <summary>What the message holds, in the order it arrived: <see cref="AgentChatTextPart"/>, <see cref="AgentChatReasoningPart"/> and <see cref="AgentChatToolPart"/> items.</summary>
    public IReadOnlyList<AgentChatPart> Parts => _parts;

    /// <summary>The text parts, joined: what the user wrote, or the answer without its reasoning and tool calls.</summary>
    public string Text
    {
        get
        {
            var builder = new StringBuilder();
            foreach (var part in _parts)
            {
                if (part is AgentChatTextPart text)
                {
                    if (builder.Length > 0)
                    {
                        builder.Append("\n\n");
                    }
                    builder.Append(text.Text);
                }
            }
            return builder.ToString();
        }
    }

    /// <summary><see langword="true"/> while the answer is arriving.</summary>
    public bool IsStreaming { get; internal set; }

    /// <summary><see langword="true"/> when the user stopped the answer, or the page closed, before it was complete.</summary>
    public bool IsStopped { get; internal set; }

    /// <summary>The messages of the model this message stands for: the user message, or the assistant messages, tool results and approval answers of one turn.</summary>
    internal List<ChatMessage> ModelMessages { get; } = [];

    internal List<AgentChatPart> MutableParts => _parts;
}

/// <summary>
/// A part of an <see cref="AgentChatMessage"/>: <see cref="AgentChatTextPart"/>, <see cref="AgentChatReasoningPart"/> or <see cref="AgentChatToolPart"/>.
/// Match on the subtype.
/// </summary>
public closed class AgentChatPart
{
    private protected AgentChatPart(string id) => Id = id;

    /// <summary>An identifier, unique in its session: use it as the <c>@key</c> of a list.</summary>
    public string Id { get; }
}

/// <summary>Text of a message. For an answer it is Markdown written by the model: render it as untrusted input.</summary>
public sealed class AgentChatTextPart : AgentChatPart
{
    private readonly StringBuilder _text = new();
    private string? _cached;

    internal AgentChatTextPart(string id, string text = "") : base(id) => _text.Append(text);

    /// <summary>The text so far.</summary>
    public string Text => _cached ??= _text.ToString();

    internal void Append(string text)
    {
        if (text.Length == 0)
        {
            return;
        }
        _text.Append(text);
        _cached = null;
    }
}

/// <summary>The reasoning a model reports before its answer (<see cref="TextReasoningContent"/>), when the provider sends it.</summary>
public sealed class AgentChatReasoningPart : AgentChatPart
{
    private readonly StringBuilder _text = new();
    private string? _cached;

    internal AgentChatReasoningPart(string id) : base(id)
    {
    }

    /// <summary>The reasoning so far.</summary>
    public string Text => _cached ??= _text.ToString();

    internal void Append(string text)
    {
        if (text.Length == 0)
        {
            return;
        }
        _text.Append(text);
        _cached = null;
    }
}

/// <summary>A tool call of the model and, once it returned, its result.</summary>
public sealed class AgentChatToolPart : AgentChatPart
{
    internal AgentChatToolPart(string id, string callId, string name) : base(id)
    {
        CallId = callId;
        Name = name;
    }

    /// <summary>The identifier the model gave the call.</summary>
    public string CallId { get; }

    /// <summary>The name of the tool, such as <c>act</c>.</summary>
    public string Name { get; }

    /// <summary>The arguments the model sent, as <c>Microsoft.Extensions.AI</c> parsed them (usually <see cref="System.Text.Json.JsonElement"/> values).</summary>
    public IReadOnlyDictionary<string, object?>? Arguments { get; internal set; }

    /// <summary>What the tool returned, once <see cref="State"/> is <see cref="AgentChatToolState.Completed"/>. For the bridge functions, a <see cref="System.Text.Json.JsonElement"/>.</summary>
    public object? Result { get; internal set; }

    /// <summary>Where the call is.</summary>
    public AgentChatToolState State { get; internal set; }

    /// <summary>The question to the user while <see cref="State"/> is <see cref="AgentChatToolState.AwaitingApproval"/>, and the answer afterwards.</summary>
    public AgentChatApproval? Approval { get; internal set; }
}

/// <summary>
/// A tool call that waits for the user: a <see cref="ToolApprovalRequestContent"/> of a function wrapped in <see cref="ApprovalRequiredAIFunction"/>
/// (<c>act_with_approval</c>), or a step that asked <see cref="AgentBridgeService.AllowPolicyAsync"/> while
/// <see cref="AgentChatSession.ApprovalPolicy"/> is that policy. Answer with <see cref="AgentChatSession.ApproveAsync"/> or <see cref="AgentChatSession.DenyAsync"/>.
/// </summary>
public sealed class AgentChatApproval
{
    internal AgentChatApproval(string id, string toolName, IReadOnlyDictionary<string, object?>? arguments, IReadOnlyList<AgentActStep> steps)
    {
        Id = id;
        ToolName = toolName;
        Arguments = arguments;
        Steps = steps;
    }

    /// <summary>An identifier, unique in its session.</summary>
    public string Id { get; }

    /// <summary>The tool the approval is for, such as <c>act_with_approval</c> or <c>act</c>.</summary>
    public string ToolName { get; }

    /// <summary>The arguments of the call, as the model sent them.</summary>
    public IReadOnlyDictionary<string, object?>? Arguments { get; }

    /// <summary>
    /// The steps of the bridge the approval decides: every step of an <c>act_with_approval</c> call, or the one step that asked
    /// <see cref="AgentBridgeService.AllowPolicyAsync"/>. Empty for another tool.
    /// </summary>
    public IReadOnlyList<AgentActStep> Steps { get; }

    /// <summary>Where the approval is.</summary>
    public AgentChatApprovalState State { get; internal set; }

    internal ToolApprovalRequestContent? Request { get; init; }

    internal TaskCompletionSource<bool>? Completion { get; init; }

    // Why the user denied it, for the model.
    internal string? Reason { get; set; }

    // The answer went back to the model: a continuation does not send it twice.
    internal bool Answered { get; set; }
}
