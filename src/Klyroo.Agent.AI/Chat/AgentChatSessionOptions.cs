using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace Klyroo.Agent.AI;

/// <summary>Options of an <see cref="AgentChatSession"/>. Every property has a default, so <c>new AgentChatSessionOptions()</c> is a working chat.</summary>
public sealed class AgentChatSessionOptions
{
    /// <summary>The default of <see cref="MaxMessages"/>.</summary>
    public const int DefaultMaxMessages = 100;

    private readonly int _maxMessages = DefaultMaxMessages;
    private readonly TimeSpan _updateInterval = TimeSpan.FromMilliseconds(50);

    /// <summary>Creates the options with their defaults.</summary>
    public AgentChatSessionOptions()
    {
    }

    /// <summary>
    /// Instructions sent first, as a <c>system</c> message, with every request. They are not part of <see cref="AgentChatSession.Messages"/>,
    /// do not count in <see cref="MaxMessages"/> and a <see cref="Reducer"/> never sees them. <see langword="null"/> sends none.
    /// You can change it later with <see cref="AgentChatSession.SystemPrompt"/>.
    /// </summary>
    public string? SystemPrompt { get; init; }

    /// <summary>
    /// The options of each request (model, temperature, tools). The session copies them for each request and adds <see cref="Tools"/> and the
    /// tools of <see cref="AgentChatSession.UseBridge"/>. <see langword="null"/> uses the defaults of the client.
    /// </summary>
    public ChatOptions? ChatOptions { get; init; }

    /// <summary>Tools the model may call, added to those of <see cref="ChatOptions"/>.</summary>
    public IReadOnlyList<AITool>? Tools { get; init; }

    /// <summary>
    /// The most messages the session keeps (user messages and answers, 100 by default). When a message is sent or a turn ends above it, the oldest messages are dropped,
    /// a whole turn at a time, so the history sent to the model never starts with an answer or a tool result without its call. It bounds the memory of a long
    /// conversation and what each request sends; for a token budget or a summary, add a <see cref="Reducer"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 2.</exception>
    public int MaxMessages
    {
        get => _maxMessages;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 2);
            _maxMessages = value;
        }
    }

    /// <summary>
    /// Shrinks the history before each request, for example to a token budget or with a summary (any <see cref="IChatReducer"/>, such as the
    /// <c>MessageCountingChatReducer</c> or <c>SummarizingChatReducer</c> of <c>Microsoft.Extensions.AI</c>). It receives the history without the
    /// system prompt and changes only what is sent: <see cref="AgentChatSession.Messages"/> keeps everything up to <see cref="MaxMessages"/>.
    /// </summary>
    public IChatReducer? Reducer { get; init; }

    /// <summary>
    /// How often <see cref="AgentChatSession.Changed"/> is raised at most while an answer streams (50 ms by default): tokens that arrive in between
    /// are shown together. A change of status, a tool call and the end of the answer are raised at once. <see cref="TimeSpan.Zero"/> raises it for every update.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public TimeSpan UpdateInterval
    {
        get => _updateInterval;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
            _updateInterval = value;
        }
    }

    /// <summary>
    /// Wraps the client in a <see cref="FunctionInvokingChatClient"/> unless it already has one (<c>client.GetService&lt;FunctionInvokingChatClient&gt;()</c>),
    /// so the tool calls of the model run and their approvals reach <see cref="AgentChatSession.PendingApprovals"/>. <see langword="true"/> by default.
    /// The wrapper leaves <see cref="FunctionInvokingChatClient.AllowConcurrentInvocation"/> at <see langword="false"/>: the bridge is not thread safe.
    /// </summary>
    public bool InvokeFunctions { get; init; } = true;

    /// <summary>
    /// Decides the <see cref="AgentChatErrorKind"/> of an exception of the provider before the built-in rules (HTTP status, socket and timeout exceptions,
    /// <c>content_filter</c> in the message). Return <see langword="null"/> to let the built-in rules decide.
    /// </summary>
    public Func<Exception, AgentChatErrorKind?>? ClassifyError { get; init; }

    /// <summary>Receives a warning, with the exception, for each failed request. <see langword="null"/> logs nothing.</summary>
    public ILogger? Logger { get; init; }

    /// <summary>The clock of <see cref="UpdateInterval"/> and of <see cref="AgentChatMessage.CreatedAt"/>. <see cref="TimeProvider.System"/> by default.</summary>
    public TimeProvider TimeProvider { get; init; } = TimeProvider.System;
}
