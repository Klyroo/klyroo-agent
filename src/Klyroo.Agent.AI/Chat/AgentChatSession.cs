using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace Klyroo.Agent.AI;

/// <summary>
/// The state of a chat with a model, without any UI: the messages, the answer that streams, the tool calls and their approvals, the errors of the
/// provider, and the commands of a chat (send, stop, retry, regenerate, edit). <c>KlyAgentChat</c> of <c>Klyroo.Agent.Chat</c> renders it in Blazor; a .NET MAUI
/// page or a test drives it directly.
/// </summary>
/// <remarks>
/// <para>
/// Streams with <see cref="IChatClient.GetStreamingResponseAsync"/>. Each command returns once the turn is over and never throws for a failure of the
/// provider: the failure goes to <see cref="Error"/>, with <see cref="Status"/> <see cref="AgentChatStatus.Error"/>.
/// <see cref="Stop"/>, <see cref="Dispose"/> and the token of a command cancel the request and the tool calls that run, including a step of the bridge that waits
/// in <see cref="AgentBridgeService.AllowPolicyAsync"/>.
/// </para>
/// <para>
/// The session is not thread safe. Call it, and read it, from one thread at a time: in Blazor the renderer of the component, in MAUI the main thread.
/// It runs the request on the synchronization context of the command that started it, so the tool calls and <see cref="Changed"/> stay on that thread.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// using var session = new AgentChatSession(chatClient, new AgentChatSessionOptions { SystemPrompt = "You help with the refund form." });
/// using var bridge = session.UseBridge(agent);
/// session.Changed += () => Render(session.Messages);
/// await session.SendAsync("Refund 30 euros, the parcel was late.");
/// if (session.PendingApprovals.FirstOrDefault() is { } approval) await session.ApproveAsync(approval);
/// </code>
/// </example>
public sealed class AgentChatSession : IDisposable
{
    private readonly IChatClient _client;
    private readonly AgentChatSessionOptions _options;
    private readonly TimeProvider _time;
    private readonly List<AgentChatMessage> _messages = [];
    private readonly List<AgentChatApproval> _pending = [];
    private readonly List<AITool> _bridgeTools = [];
    private readonly object _notifyGate = new();

    private CancellationTokenSource? _run;
    private AgentChatMessage? _active;
    private Checkpoint? _failed;
    private long _ids;
    private bool _disposed;

    private long _lastNotify;
    private bool _dirty;
    private ITimer? _timer;
    private SynchronizationContext? _context;

    /// <summary>Creates a session over a chat client.</summary>
    /// <param name="client">The client of the provider. The session does not dispose it.</param>
    /// <param name="options">The options; <see langword="null"/> uses the defaults.</param>
    /// <exception cref="ArgumentNullException"><paramref name="client"/> is <see langword="null"/>.</exception>
    public AgentChatSession(IChatClient client, AgentChatSessionOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(client);
        _options = options ?? new AgentChatSessionOptions();
        _time = _options.TimeProvider ?? TimeProvider.System;
        _client = _options.InvokeFunctions && client.GetService<FunctionInvokingChatClient>() is null
            ? new FunctionInvokingChatClient(client)
            : client;
        SystemPrompt = _options.SystemPrompt;
        ApprovalPolicy = RequestApprovalAsync;
        Messages = new ReadOnlyCollection<AgentChatMessage>(_messages);
        PendingApprovals = new ReadOnlyCollection<AgentChatApproval>(_pending);
    }

    /// <summary>
    /// Raised after the session changed: a message, a part, the status, an approval. While an answer streams it is raised at most once per
    /// <see cref="AgentChatSessionOptions.UpdateInterval"/>, so a UI renders a few times per second instead of once per token. It is raised on the
    /// thread of the command that started the request when that thread has a synchronization context. An exception of a handler is logged to
    /// <see cref="AgentChatSessionOptions.Logger"/> and does not stop the chat.
    /// </summary>
    public event Action? Changed;

    /// <summary>The messages, oldest first, at most <see cref="AgentChatSessionOptions.MaxMessages"/>.</summary>
    public IReadOnlyList<AgentChatMessage> Messages { get; }

    /// <summary>Where the session is.</summary>
    public AgentChatStatus Status { get; private set; }

    /// <summary>The failure of the last request while <see cref="Status"/> is <see cref="AgentChatStatus.Error"/>; <see langword="null"/> otherwise.</summary>
    public AgentChatError? Error { get; private set; }

    /// <summary><see langword="true"/> while a request runs: the answer streams, a tool runs, or a step of the bridge waits for its approval.</summary>
    public bool IsBusy => _run is not null;

    /// <summary>The tool calls that wait for the user, in the order they were asked.</summary>
    public IReadOnlyList<AgentChatApproval> PendingApprovals { get; }

    /// <summary>The instructions sent first with every request. Starts as <see cref="AgentChatSessionOptions.SystemPrompt"/>; a change applies to the next request.</summary>
    public string? SystemPrompt { get; set; }

    /// <summary>The last message of the user, which <see cref="EditLastUserMessageAsync"/> replaces; <see langword="null"/> before the first one.</summary>
    public AgentChatMessage? LastUserMessage => _messages.LastOrDefault(m => m.Role == AgentChatRole.User);

    /// <summary><see langword="true"/> when <see cref="RegenerateAsync"/> can run: nothing runs and the user has sent a message.</summary>
    public bool CanRegenerate => !_disposed && !IsBusy && LastUserMessage is not null;

    /// <summary><see langword="true"/> when <see cref="RetryAsync"/> can run: the last request failed and nothing runs.</summary>
    public bool CanRetry => !_disposed && !IsBusy && Status == AgentChatStatus.Error;

    /// <summary>
    /// A policy for <see cref="AgentBridgeService.AllowPolicyAsync"/> that asks the user in the chat: a step that needs confirmation becomes a pending
    /// <see cref="AgentChatApproval"/> on the tool call that runs it, and the step waits for <see cref="ApproveAsync"/> or <see cref="DenyAsync"/>. A step that
    /// needs none is allowed at once. When the request stops, the question is cancelled and the step does not run. <see cref="UseBridge"/> sets it
    /// for you with <see cref="AgentConfirmationMode.UseBridgePolicy"/>.
    /// </summary>
    public Func<AgentActStep, bool, CancellationToken, Task<bool>> ApprovalPolicy { get; }

    /// <summary>
    /// Gives the model the tools of a bridge (<see cref="AgentBridgeAIExtensions.AsAIFunctions"/>) and routes their approvals to the chat. With
    /// <see cref="AgentConfirmationMode.RequireApproval"/> (the default), <c>act_with_approval</c> calls become <see cref="PendingApprovals"/>. With
    /// <see cref="AgentConfirmationMode.UseBridgePolicy"/>, <see cref="AgentBridgeService.AllowPolicyAsync"/> is set to <see cref="ApprovalPolicy"/> until
    /// the returned handle is disposed, which also removes the tools and puts the previous policy back.
    /// </summary>
    /// <param name="bridge">The bridge of the page.</param>
    /// <param name="options">How to treat steps that need confirmation; <see langword="null"/> uses the defaults.</param>
    /// <returns>A handle that disconnects the bridge.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="bridge"/> is <see langword="null"/>.</exception>
    public IDisposable UseBridge(AgentBridgeService bridge, AgentAIFunctionOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(bridge);
        ObjectDisposedException.ThrowIf(_disposed, this);
        var functions = bridge.AsAIFunctions(options);
        _bridgeTools.AddRange(functions);
        var usePolicy = options?.Confirmation == AgentConfirmationMode.UseBridgePolicy;
        var previous = bridge.AllowPolicyAsync;
        if (usePolicy)
        {
            bridge.AllowPolicyAsync = ApprovalPolicy;
        }
        return new Disconnect(() =>
        {
            foreach (var function in functions)
            {
                _bridgeTools.Remove(function);
            }
            if (usePolicy && bridge.AllowPolicyAsync == ApprovalPolicy)
            {
                bridge.AllowPolicyAsync = previous;
            }
        });
    }

    /// <summary>
    /// Sends a message of the user and streams the answer. Approvals still pending are denied first: the model learns that the user moved on.
    /// </summary>
    /// <param name="text">The message.</param>
    /// <param name="cancellationToken">Cancels the request, like <see cref="Stop"/>.</param>
    /// <returns>A task that completes when the turn is over: answered, stopped, failed, or waiting for an approval.</returns>
    /// <exception cref="ArgumentException"><paramref name="text"/> is empty or white space.</exception>
    /// <exception cref="InvalidOperationException">A request is already running (<see cref="IsBusy"/>).</exception>
    /// <exception cref="ObjectDisposedException">The session is disposed.</exception>
    public Task SendAsync(string text, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ThrowIfBusy();
        var answer = DenyPendingApprovals(AgentChatApprovalState.Denied, "The user sent a new message instead of answering.");
        if (answer is not null)
        {
            _active?.ModelMessages.Add(answer);
        }
        AddUserMessage(text);
        Trim(); // so that the request too sends at most MaxMessages
        return RunNewTurnAsync(cancellationToken);
    }

    /// <summary>
    /// Stops the request that runs: the model call and the tool calls are cancelled, a step of the bridge that waits for approval does not run, and the
    /// text that arrived stays, marked <see cref="AgentChatMessage.IsStopped"/>. While approvals wait and nothing runs, they are cancelled. Otherwise it does nothing.
    /// </summary>
    public void Stop()
    {
        if (_run is { } run)
        {
            try
            {
                run.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // The request ended in the meantime.
            }
            return;
        }
        if (_pending.Count > 0)
        {
            var answer = DenyPendingApprovals(AgentChatApprovalState.Cancelled, "The user stopped the request.");
            if (answer is not null)
            {
                _active?.ModelMessages.Add(answer);
            }
            Status = AgentChatStatus.Idle;
            NotifyNow();
        }
    }

    /// <summary>
    /// Runs the failed request again. The text of the failed answer is dropped; tool calls that had returned stay, so they do not run twice.
    /// </summary>
    /// <param name="cancellationToken">Cancels the request, like <see cref="Stop"/>.</param>
    /// <exception cref="InvalidOperationException">The last request did not fail, or a request runs.</exception>
    /// <exception cref="ObjectDisposedException">The session is disposed.</exception>
    public Task RetryAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfBusy();
        if (Status != AgentChatStatus.Error || _failed is not { } failed || !_messages.Contains(failed.Message))
        {
            throw new InvalidOperationException("There is no failed request to retry.");
        }
        var parts = failed.Message.MutableParts;
        for (var i = parts.Count - 1; i >= failed.PartCount; i--)
        {
            if (parts[i] is not AgentChatToolPart)
            {
                parts.RemoveAt(i);
            }
        }
        return RunAsync(failed.Message, cancellationToken);
    }

    /// <summary>Drops the answer to the last message of the user and asks again.</summary>
    /// <param name="cancellationToken">Cancels the request, like <see cref="Stop"/>.</param>
    /// <exception cref="InvalidOperationException">A request runs, or the user has sent no message.</exception>
    /// <exception cref="ObjectDisposedException">The session is disposed.</exception>
    public Task RegenerateAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfBusy();
        var last = LastUserMessage ?? throw new InvalidOperationException("There is no message to answer again.");
        DenyPendingApprovals(AgentChatApprovalState.Cancelled, null);
        _messages.RemoveRange(_messages.IndexOf(last) + 1, _messages.Count - _messages.IndexOf(last) - 1);
        return RunNewTurnAsync(cancellationToken);
    }

    /// <summary>Replaces the last message of the user with <paramref name="text"/>, drops what followed it, and asks again.</summary>
    /// <param name="text">The new text of the message.</param>
    /// <param name="cancellationToken">Cancels the request, like <see cref="Stop"/>.</param>
    /// <exception cref="ArgumentException"><paramref name="text"/> is empty or white space.</exception>
    /// <exception cref="InvalidOperationException">A request runs, or the user has sent no message.</exception>
    /// <exception cref="ObjectDisposedException">The session is disposed.</exception>
    public Task EditLastUserMessageAsync(string text, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ThrowIfBusy();
        var last = LastUserMessage ?? throw new InvalidOperationException("There is no message to edit.");
        DenyPendingApprovals(AgentChatApprovalState.Cancelled, null);
        _messages.RemoveRange(_messages.IndexOf(last), _messages.Count - _messages.IndexOf(last));
        AddUserMessage(text);
        return RunNewTurnAsync(cancellationToken);
    }

    /// <summary>Approves a pending tool call. Once no approval of the answer waits any more, the answer continues.</summary>
    /// <param name="approval">An item of <see cref="PendingApprovals"/>.</param>
    /// <param name="cancellationToken">Cancels the continuation of the answer, like <see cref="Stop"/>.</param>
    /// <returns>A task that completes when the answer that continues is over, or at once when other approvals still wait.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="approval"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="approval"/> is not pending.</exception>
    public Task ApproveAsync(AgentChatApproval approval, CancellationToken cancellationToken = default) => ResolveAsync(approval, true, null, cancellationToken);

    /// <summary>Denies a pending tool call: it does not run, and the model is told. Once no approval of the answer waits any more, the answer continues.</summary>
    /// <param name="approval">An item of <see cref="PendingApprovals"/>.</param>
    /// <param name="reason">Why, for the model. <see langword="null"/> sends none.</param>
    /// <param name="cancellationToken">Cancels the continuation of the answer, like <see cref="Stop"/>.</param>
    /// <returns>A task that completes when the answer that continues is over, or at once when other approvals still wait.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="approval"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="approval"/> is not pending.</exception>
    public Task DenyAsync(AgentChatApproval approval, string? reason = null, CancellationToken cancellationToken = default) => ResolveAsync(approval, false, reason, cancellationToken);

    /// <summary>Stops what runs and removes every message.</summary>
    public void Clear()
    {
        Stop();
        DenyPendingApprovals(AgentChatApprovalState.Cancelled, null);
        _messages.Clear();
        _active = null;
        _failed = null;
        Error = null;
        if (!IsBusy)
        {
            Status = AgentChatStatus.Idle;
        }
        NotifyNow();
    }

    /// <summary>Stops what runs, as <see cref="Stop"/> does. Commands then throw <see cref="ObjectDisposedException"/>.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        _run?.Cancel();
        foreach (var approval in _pending.ToList())
        {
            approval.State = AgentChatApprovalState.Cancelled;
            approval.Completion?.TrySetCanceled();
        }
        lock (_notifyGate)
        {
            _timer?.Dispose();
            _timer = null;
        }
    }

    private Task RunNewTurnAsync(CancellationToken cancellationToken)
    {
        var assistant = new AgentChatMessage(NextId("m"), AgentChatRole.Assistant, _time.GetUtcNow());
        _messages.Add(assistant);
        return RunAsync(assistant, cancellationToken);
    }

    private void AddUserMessage(string text)
    {
        var user = new AgentChatMessage(NextId("m"), AgentChatRole.User, _time.GetUtcNow());
        user.MutableParts.Add(new AgentChatTextPart(NextId("p"), text));
        user.ModelMessages.Add(new ChatMessage(ChatRole.User, text));
        _messages.Add(user);
        _failed = null;
    }

    private async Task RunAsync(AgentChatMessage assistant, CancellationToken cancellationToken)
    {
        using var run = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _run = run;
        _active = assistant;
        _context = SynchronizationContext.Current;
        var checkpoint = new Checkpoint(assistant, assistant.MutableParts.Count);
        var token = run.Token;
        var updates = new List<ChatResponseUpdate>();
        assistant.IsStreaming = true;
        assistant.IsStopped = false;
        Error = null;
        Status = AgentChatStatus.Submitted;
        NotifyNow();
        try
        {
            var history = await BuildHistoryAsync(token);
            await foreach (var update in _client.GetStreamingResponseAsync(history, BuildOptions(), token).WithCancellation(token))
            {
                updates.Add(update);
                var important = Apply(assistant, update);
                if (Status == AgentChatStatus.Submitted)
                {
                    Status = AgentChatStatus.Streaming;
                    important = true;
                }
                if (important)
                {
                    NotifyNow();
                }
                else
                {
                    NotifyThrottled();
                }
            }
            token.ThrowIfCancellationRequested();

            var response = updates.ToChatResponse();
            assistant.ModelMessages.AddRange(response.Messages);
            if (response.FinishReason == ChatFinishReason.ContentFilter)
            {
                Fail(checkpoint, AgentChatErrorKind.ContentFiltered, null);
            }
            else
            {
                Status = _pending.Count > 0 ? AgentChatStatus.AwaitingApproval : AgentChatStatus.Idle;
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // Stop, Dispose or the token of the command: what arrived stays, as the user saw it.
            Salvage(assistant, updates, keepText: true);
            EndToolCalls(assistant);
            assistant.IsStopped = true;
            Status = AgentChatStatus.Idle;
        }
        catch (Exception exception)
        {
            // A failure of the provider: the tool calls that returned stay in the history, so a retry does not run them twice; the cut text does not.
            Salvage(assistant, updates, keepText: false);
            EndToolCalls(assistant);
            var kind = _options.ClassifyError?.Invoke(exception) ?? AgentChatErrors.Classify(exception);
            Fail(checkpoint, kind, exception);
            if (_options.Logger is { } logger)
            {
                AgentChatLog.RequestFailed(logger, kind, exception);
            }
        }
        finally
        {
            assistant.IsStreaming = false;
            _run = null;
            if (Status != AgentChatStatus.AwaitingApproval)
            {
                Trim();
            }
            NotifyNow();
        }
    }

    private void Fail(Checkpoint checkpoint, AgentChatErrorKind kind, Exception? exception)
    {
        _failed = checkpoint;
        Error = new AgentChatError(kind, exception);
        Status = AgentChatStatus.Error;
    }

    private async Task<List<ChatMessage>> BuildHistoryAsync(CancellationToken token)
    {
        var history = new List<ChatMessage>();
        foreach (var message in _messages)
        {
            history.AddRange(message.ModelMessages);
        }
        IEnumerable<ChatMessage> reduced = _options.Reducer is { } reducer ? await reducer.ReduceAsync(history, token) : history;
        var sent = new List<ChatMessage>();
        if (!string.IsNullOrWhiteSpace(SystemPrompt))
        {
            sent.Add(new ChatMessage(ChatRole.System, SystemPrompt));
        }
        sent.AddRange(reduced);
        return sent;
    }

    private ChatOptions? BuildOptions()
    {
        if (_options.Tools is not { Count: > 0 } && _bridgeTools.Count == 0)
        {
            return _options.ChatOptions?.Clone();
        }
        var options = _options.ChatOptions?.Clone() ?? new ChatOptions();
        var tools = new List<AITool>(options.Tools ?? []);
        if (_options.Tools is { } extra)
        {
            tools.AddRange(extra);
        }
        tools.AddRange(_bridgeTools);
        options.Tools = tools;
        return options;
    }

    // Applies one update to the message; true when it changed something a user must see at once (a tool call, a result, an approval).
    private bool Apply(AgentChatMessage assistant, ChatResponseUpdate update)
    {
        var important = false;
        foreach (var content in update.Contents)
        {
            switch (content)
            {
                case TextContent text when update.Role != ChatRole.Tool:
                    AppendText(assistant, text.Text);
                    break;
                case TextReasoningContent reasoning:
                    AppendReasoning(assistant, reasoning.Text);
                    break;
                case FunctionCallContent call:
                    {
                        var part = ToolPart(assistant, call.CallId, call.Name);
                        part.Arguments = ReadOnly(call.Arguments);
                        important = true;
                        break;
                    }
                case FunctionResultContent result:
                    {
                        if (FindToolPart(assistant, result.CallId) is { } part)
                        {
                            part.Result = result.Result;
                            if (part.State is not AgentChatToolState.Denied)
                            {
                                part.State = result.Exception is null ? AgentChatToolState.Completed : AgentChatToolState.Failed;
                            }
                            important = true;
                        }
                        break;
                    }
                case ToolApprovalRequestContent request:
                    {
                        var call = request.ToolCall as FunctionCallContent;
                        var part = ToolPart(assistant, request.ToolCall.CallId, call?.Name ?? "tool");
                        if (call is not null)
                        {
                            part.Arguments = ReadOnly(call.Arguments);
                        }
                        var approval = new AgentChatApproval(NextId("a"), part.Name, part.Arguments, StepsOf(part.Name, part.Arguments)) { Request = request };
                        part.State = AgentChatToolState.AwaitingApproval;
                        part.Approval = approval;
                        _pending.Add(approval);
                        important = true;
                        break;
                    }
            }
        }
        return important;
    }

    private void AppendText(AgentChatMessage message, string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }
        if (message.MutableParts.LastOrDefault() is AgentChatTextPart last)
        {
            last.Append(text);
        }
        else
        {
            message.MutableParts.Add(new AgentChatTextPart(NextId("p"), text));
        }
    }

    private void AppendReasoning(AgentChatMessage message, string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }
        if (message.MutableParts.LastOrDefault() is not AgentChatReasoningPart last)
        {
            last = new AgentChatReasoningPart(NextId("p"));
            message.MutableParts.Add(last);
        }
        last.Append(text);
    }

    private AgentChatToolPart ToolPart(AgentChatMessage message, string callId, string name)
    {
        if (FindToolPart(message, callId) is { } existing)
        {
            return existing;
        }
        var part = new AgentChatToolPart(NextId("p"), callId, name);
        message.MutableParts.Add(part);
        return part;
    }

    private static AgentChatToolPart? FindToolPart(AgentChatMessage message, string callId)
    {
        for (var i = message.MutableParts.Count - 1; i >= 0; i--)
        {
            if (message.MutableParts[i] is AgentChatToolPart tool && tool.CallId == callId)
            {
                return tool;
            }
        }
        return null;
    }

    private static IReadOnlyDictionary<string, object?>? ReadOnly(IDictionary<string, object?>? arguments) =>
        arguments is null ? null : new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>(arguments));

    // The steps of an act or act_with_approval call, for a UI that lists what it is about to approve. A malformed call has none.
    private static IReadOnlyList<AgentActStep> StepsOf(string tool, IReadOnlyDictionary<string, object?>? arguments)
    {
        if (tool is not ("act" or AgentBridgeAIExtensions.ActWithApprovalName) || arguments is null || !arguments.TryGetValue("steps", out var value) || value is null)
        {
            return [];
        }
        try
        {
            var element = value is JsonElement json ? json : JsonSerializer.SerializeToElement(value, AIJsonUtilities.DefaultOptions.GetTypeInfo(value.GetType()));
            if (element.ValueKind != JsonValueKind.Array)
            {
                return [];
            }
            var steps = new List<AgentActStep>();
            foreach (var step in element.EnumerateArray())
            {
                if (step.ValueKind != JsonValueKind.Object
                    || !step.TryGetProperty("ref", out var reference) || reference.ValueKind != JsonValueKind.String
                    || !step.TryGetProperty("action", out var action) || action.ValueKind != JsonValueKind.String)
                {
                    continue;
                }
                List<AgentArgument>? args = null;
                if (step.TryGetProperty("args", out var list) && list.ValueKind == JsonValueKind.Array)
                {
                    args = [.. list.EnumerateArray().Select(a => new AgentArgument(a.Clone()))];
                }
                steps.Add(new AgentActStep(reference.GetString()!, action.GetString()!, args));
            }
            return steps;
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException or InvalidOperationException)
        {
            return [];
        }
    }

    // Keeps what a request that did not complete can leave in the history without breaking the next request: the calls that returned, with their
    // results, and the text when asked. A call without its result would make the next request fail at most providers.
    private static void Salvage(AgentChatMessage assistant, List<ChatResponseUpdate> updates, bool keepText)
    {
        if (updates.Count == 0)
        {
            return;
        }
        var response = updates.ToChatResponse();
        var returned = response.Messages.SelectMany(m => m.Contents).OfType<FunctionResultContent>().Select(r => r.CallId).ToHashSet(StringComparer.Ordinal);
        foreach (var message in response.Messages)
        {
            var kept = message.Contents.Where(content => content switch
            {
                FunctionCallContent call => returned.Contains(call.CallId),
                FunctionResultContent => true,
                TextContent => keepText && message.Role != ChatRole.Tool,
                _ => false,
            }).ToList();
            if (kept.Count > 0)
            {
                assistant.ModelMessages.Add(new ChatMessage(message.Role, kept));
            }
        }
    }

    // After a request that stopped: what was running did not finish, and an approval it asked for is moot.
    private void EndToolCalls(AgentChatMessage assistant)
    {
        foreach (var tool in assistant.MutableParts.OfType<AgentChatToolPart>())
        {
            if (tool.State is AgentChatToolState.Running or AgentChatToolState.AwaitingApproval)
            {
                tool.State = AgentChatToolState.Cancelled;
                if (tool.Approval is { State: AgentChatApprovalState.Pending } approval)
                {
                    approval.State = AgentChatApprovalState.Cancelled;
                    _pending.Remove(approval);
                }
            }
        }
    }

    private Task ResolveAsync(AgentChatApproval approval, bool approved, string? reason, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(approval);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (approval.State != AgentChatApprovalState.Pending || !_pending.Contains(approval))
        {
            throw new InvalidOperationException("The approval is not pending.");
        }
        approval.State = approved ? AgentChatApprovalState.Approved : AgentChatApprovalState.Denied;
        _pending.Remove(approval);

        if (approval.Completion is { } completion)
        {
            // A step of the bridge waits in AllowPolicyAsync inside the request that runs: answering lets it go on.
            completion.TrySetResult(approved);
            NotifyNow();
            return Task.CompletedTask;
        }

        var part = _active is null ? null : _active.MutableParts.OfType<AgentChatToolPart>().FirstOrDefault(p => p.Approval == approval);
        if (part is not null)
        {
            part.State = approved ? AgentChatToolState.Running : AgentChatToolState.Denied;
        }
        approval.Reason = reason;
        if (_pending.Any(p => p.Request is not null))
        {
            NotifyNow();
            return Task.CompletedTask;
        }
        ThrowIfBusy();
        // Every approval of the answer is decided: the answers go back in one message, and the function invocation runs the approved calls.
        var answers = (_active?.MutableParts ?? [])
            .OfType<AgentChatToolPart>()
            .Select(p => p.Approval)
            .Where(a => a is { Request: not null, Answered: false } && a.State is AgentChatApprovalState.Approved or AgentChatApprovalState.Denied)
            .Select(a => a!)
            .ToList();
        foreach (var answer in answers)
        {
            answer.Answered = true;
        }
        if (_active is null || answers.Count == 0)
        {
            Status = AgentChatStatus.Idle;
            NotifyNow();
            return Task.CompletedTask;
        }
        _active.ModelMessages.Add(new ChatMessage(ChatRole.User, [.. answers.Select(a => (AIContent)a.Request!.CreateResponse(a.State == AgentChatApprovalState.Approved, a.Reason))]));
        return RunAsync(_active, cancellationToken);
    }

    // Answers every approval that waits, for a message sent or a stop: the requests of the model get a refusal, so the history stays valid.
    private ChatMessage? DenyPendingApprovals(AgentChatApprovalState state, string? reason)
    {
        if (_pending.Count == 0)
        {
            return null;
        }
        var answers = new List<AIContent>();
        foreach (var approval in _pending.ToList())
        {
            approval.State = state;
            approval.Answered = true;
            approval.Completion?.TrySetResult(false);
            if (approval.Request is { } request)
            {
                answers.Add(request.CreateResponse(false, reason));
            }
            if (_active?.MutableParts.OfType<AgentChatToolPart>().FirstOrDefault(p => p.Approval == approval) is { } part)
            {
                part.State = state == AgentChatApprovalState.Denied ? AgentChatToolState.Denied : AgentChatToolState.Cancelled;
            }
        }
        _pending.Clear();
        if (Status == AgentChatStatus.AwaitingApproval && !IsBusy)
        {
            Status = AgentChatStatus.Idle;
        }
        return answers.Count == 0 ? null : new ChatMessage(ChatRole.User, answers);
    }

    private async Task<bool> RequestApprovalAsync(AgentActStep step, bool confirmRequired, CancellationToken cancellationToken)
    {
        if (!confirmRequired)
        {
            return true;
        }
        cancellationToken.ThrowIfCancellationRequested();
        ObjectDisposedException.ThrowIf(_disposed, this);
        var part = _active?.MutableParts.OfType<AgentChatToolPart>().LastOrDefault(p => p.State == AgentChatToolState.Running);
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var approval = new AgentChatApproval(NextId("a"), part?.Name ?? "act", part?.Arguments, [step]) { Completion = completion };
        _pending.Add(approval);
        if (part is not null)
        {
            part.State = AgentChatToolState.AwaitingApproval;
            part.Approval = approval;
        }
        var previous = Status;
        Status = AgentChatStatus.AwaitingApproval;
        NotifyNow();
        try
        {
            using (cancellationToken.Register(() => completion.TrySetCanceled(cancellationToken)))
            {
                return await completion.Task;
            }
        }
        catch (OperationCanceledException)
        {
            approval.State = AgentChatApprovalState.Cancelled;
            throw;
        }
        finally
        {
            _pending.Remove(approval);
            if (part is { State: AgentChatToolState.AwaitingApproval })
            {
                part.State = approval.State == AgentChatApprovalState.Approved ? AgentChatToolState.Running
                    : approval.State == AgentChatApprovalState.Denied ? AgentChatToolState.Running // the step is refused; the call goes on and returns the refusal
                    : AgentChatToolState.Cancelled;
            }
            if (Status == AgentChatStatus.AwaitingApproval && _pending.Count == 0)
            {
                // Back to where the chat was: streaming within a request, idle when the bridge asked outside of one.
                Status = previous != AgentChatStatus.AwaitingApproval ? previous : IsBusy ? AgentChatStatus.Streaming : AgentChatStatus.Idle;
            }
            NotifyNow();
        }
    }

    private void Trim()
    {
        var max = _options.MaxMessages;
        if (_messages.Count <= max)
        {
            return;
        }
        var drop = _messages.Count - max;
        // A turn starts with a message of the user: never keep an answer without its question.
        while (drop < _messages.Count - 1 && _messages[drop].Role != AgentChatRole.User)
        {
            drop++;
        }
        _messages.RemoveRange(0, drop);
    }

    private void ThrowIfBusy()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (IsBusy)
        {
            throw new InvalidOperationException("A request is already running. Stop it first, or wait for it to end.");
        }
    }

    private string NextId(string prefix) => prefix + (++_ids).ToString(CultureInfo.InvariantCulture);

    private void NotifyThrottled()
    {
        var interval = _options.UpdateInterval;
        if (interval <= TimeSpan.Zero)
        {
            NotifyNow();
            return;
        }
        lock (_notifyGate)
        {
            var elapsed = _time.GetElapsedTime(_lastNotify);
            if (elapsed < interval)
            {
                _dirty = true;
                _timer ??= _time.CreateTimer(static state => ((AgentChatSession)state!).OnTimer(), this, interval - elapsed, Timeout.InfiniteTimeSpan);
                return;
            }
        }
        NotifyNow();
    }

    private void OnTimer()
    {
        if (_context is { } context)
        {
            context.Post(static state => ((AgentChatSession)state!).FlushTimer(), this);
        }
        else
        {
            FlushTimer();
        }
    }

    private void FlushTimer()
    {
        lock (_notifyGate)
        {
            _timer?.Dispose();
            _timer = null;
            if (!_dirty || _disposed)
            {
                return;
            }
        }
        NotifyNow();
    }

    private void NotifyNow()
    {
        lock (_notifyGate)
        {
            _dirty = false;
            _timer?.Dispose();
            _timer = null;
            _lastNotify = _time.GetTimestamp();
        }
        if (Changed is not { } changed)
        {
            return;
        }
        foreach (var handler in changed.GetInvocationList().Cast<Action>())
        {
            try
            {
                handler();
            }
            catch (Exception exception)
            {
                if (_options.Logger is { } logger)
                {
                    AgentChatLog.HandlerFailed(logger, exception);
                }
            }
        }
    }

    private sealed record Checkpoint(AgentChatMessage Message, int PartCount);

    private sealed class Disconnect(Action action) : IDisposable
    {
        private Action? _action = action;

        public void Dispose() => Interlocked.Exchange(ref _action, null)?.Invoke();
    }
}

internal static partial class AgentChatLog
{
    [LoggerMessage(EventId = 10, Level = LogLevel.Warning, Message = "The chat request failed ({Kind}).")]
    public static partial void RequestFailed(ILogger logger, AgentChatErrorKind kind, Exception exception);

    [LoggerMessage(EventId = 11, Level = LogLevel.Warning, Message = "A handler of AgentChatSession.Changed threw.")]
    public static partial void HandlerFailed(ILogger logger, Exception exception);
}
