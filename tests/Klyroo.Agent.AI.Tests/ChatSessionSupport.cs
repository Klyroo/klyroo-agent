using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Extensions.AI;

namespace Klyroo.Agent.AI.Tests;

/// <summary>
/// A fake streaming model: each request pops the next scripted turn, which receives the conversation as sent and the token of the request.
/// Every request is recorded, with its token, so a test can check what reached the model and that a stop cancelled it.
/// </summary>
internal sealed class FakeStreamingClient(params FakeStreamingClient.Turn[] script) : IChatClient
{
    public delegate IAsyncEnumerable<ChatResponseUpdate> Turn(IReadOnlyList<ChatMessage> messages, CancellationToken token);

    private readonly Queue<Turn> _script = new(script);

    public List<IReadOnlyList<ChatMessage>> Requests { get; } = [];

    public List<ChatOptions?> Options { get; } = [];

    public List<CancellationToken> RequestTokens { get; } = [];

    public void Enqueue(Turn turn) => _script.Enqueue(turn);

    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        GetStreamingResponseAsync(messages, options, cancellationToken).ToChatResponseAsync(cancellationToken);

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var list = messages.ToList();
        Requests.Add(list);
        Options.Add(options);
        RequestTokens.Add(cancellationToken);
        if (_script.Count == 0)
        {
            throw new InvalidOperationException("The fake model has no scripted turn left.");
        }
        return _script.Dequeue()(list, cancellationToken);
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }

    /// <summary>An answer streamed in the given chunks.</summary>
    public static Turn Text(params string[] chunks) => (_, token) => Stream(chunks, token);

    /// <summary>An answer of <paramref name="count"/> tokens; <paramref name="beforeEach"/> runs before each one (a clock that advances, a delay).</summary>
    public static Turn Tokens(int count, Func<int, Task>? beforeEach = null) => (_, token) => Many(count, beforeEach, token);

    /// <summary>A tool call.</summary>
    public static Turn Call(string id, string tool, string json = "{}") => (_, token) => One(new ChatResponseUpdate(ChatRole.Assistant,
        [new FunctionCallContent(id, tool, JsonSerializer.Deserialize<Dictionary<string, object?>>(json, AIJsonUtilities.DefaultOptions))])
    { MessageId = "call-" + id }, token);

    /// <summary>Several turns streamed one after the other as one answer: text, then a tool call.</summary>
    public static Turn Then(params Turn[] turns) => (messages, token) => Concat(turns, messages, token);

    /// <summary>Some text, then a failure of the provider.</summary>
    public static Turn Fails(Exception exception, params string[] before) => (_, token) => Throwing(before, exception, token);

    /// <summary>Some text, then nothing until the request is cancelled.</summary>
    public static Turn Hangs(params string[] before) => (_, token) => Hanging(before, token);

    /// <summary>An answer the content filter cut.</summary>
    public static Turn Filtered(string text) => (_, token) => One(new ChatResponseUpdate(ChatRole.Assistant, text) { FinishReason = ChatFinishReason.ContentFilter }, token);

    private static async IAsyncEnumerable<ChatResponseUpdate> Concat(Turn[] turns, IReadOnlyList<ChatMessage> messages, [EnumeratorCancellation] CancellationToken token)
    {
        foreach (var turn in turns)
        {
            await foreach (var update in turn(messages, token))
            {
                yield return update;
            }
        }
    }

    private static async IAsyncEnumerable<ChatResponseUpdate> Stream(string[] chunks, [EnumeratorCancellation] CancellationToken token)
    {
        foreach (var chunk in chunks)
        {
            await Task.Yield();
            token.ThrowIfCancellationRequested();
            yield return new ChatResponseUpdate(ChatRole.Assistant, chunk) { MessageId = "answer" };
        }
    }

    private static async IAsyncEnumerable<ChatResponseUpdate> Many(int count, Func<int, Task>? beforeEach, [EnumeratorCancellation] CancellationToken token)
    {
        for (var i = 0; i < count; i++)
        {
            if (beforeEach is not null)
            {
                await beforeEach(i);
            }
            token.ThrowIfCancellationRequested();
            yield return new ChatResponseUpdate(ChatRole.Assistant, "t" + i + " ") { MessageId = "answer" };
        }
    }

    private static async IAsyncEnumerable<ChatResponseUpdate> One(ChatResponseUpdate update, [EnumeratorCancellation] CancellationToken token)
    {
        await Task.Yield();
        token.ThrowIfCancellationRequested();
        yield return update;
    }

    private static async IAsyncEnumerable<ChatResponseUpdate> Throwing(string[] before, Exception exception, [EnumeratorCancellation] CancellationToken token)
    {
        foreach (var chunk in before)
        {
            await Task.Yield();
            yield return new ChatResponseUpdate(ChatRole.Assistant, chunk) { MessageId = "answer" };
        }
        await Task.Yield();
        token.ThrowIfCancellationRequested();
        throw exception;
    }

    private static async IAsyncEnumerable<ChatResponseUpdate> Hanging(string[] before, [EnumeratorCancellation] CancellationToken token)
    {
        foreach (var chunk in before)
        {
            await Task.Yield();
            yield return new ChatResponseUpdate(ChatRole.Assistant, chunk) { MessageId = "answer" };
        }
        await Task.Delay(Timeout.Infinite, token);
        yield break;
    }
}

/// <summary>A clock that moves only when the test says so; its timers fire, in order, as it passes them.</summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    private readonly object _gate = new();
    private readonly List<ManualTimer> _timers = [];
    private long _ticks = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero).UtcTicks;

    public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref _ticks), TimeSpan.Zero);

    public override long GetTimestamp() => Interlocked.Read(ref _ticks);

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(this, callback, state);
        timer.Change(dueTime, period);
        return timer;
    }

    public void Advance(TimeSpan by)
    {
        var target = GetTimestamp() + by.Ticks;
        while (true)
        {
            ManualTimer? due;
            lock (_gate)
            {
                due = _timers.Where(t => t.Due <= target).OrderBy(t => t.Due).FirstOrDefault();
                if (due is not null)
                {
                    _timers.Remove(due);
                    Interlocked.Exchange(ref _ticks, Math.Max(GetTimestamp(), due.Due));
                }
            }
            if (due is null)
            {
                break;
            }
            due.Fire();
        }
        Interlocked.Exchange(ref _ticks, target);
    }

    private sealed class ManualTimer(ManualTimeProvider owner, TimerCallback callback, object? state) : ITimer
    {
        public long Due { get; private set; }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            lock (owner._gate)
            {
                owner._timers.Remove(this);
                if (dueTime != Timeout.InfiniteTimeSpan)
                {
                    Due = owner.GetTimestamp() + dueTime.Ticks;
                    owner._timers.Add(this);
                }
            }
            return true;
        }

        public void Fire() => callback(state);

        public void Dispose()
        {
            lock (owner._gate)
            {
                owner._timers.Remove(this);
            }
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
