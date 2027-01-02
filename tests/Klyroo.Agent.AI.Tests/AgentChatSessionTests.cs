using System.Net;
using System.Net.Http;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Klyroo.Agent.AI.Tests;

public sealed class AgentChatSessionTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static AgentChatSession Session(IChatClient client, AgentChatSessionOptions? options = null) =>
        new(client, options ?? new AgentChatSessionOptions { UpdateInterval = TimeSpan.Zero });

    private static (AgentBridgeService Bridge, DynamicFormController Form, int[] Submits) Refund()
    {
        var submits = new int[1];
        var form = new DynamicFormController(new DynamicFormSchema
        {
            FormKey = "refund",
            Title = "Refund",
            Fields = [new DynamicFieldSchema { Key = "amount", Label = "Amount", Kind = FormFieldKind.Number }],
            OnSubmit = (_, _) =>
            {
                submits[0]++;
                return Task.CompletedTask;
            },
        });
        var bridge = new AgentBridgeService();
        bridge.RegisterForm(form, confirmSubmit: true);
        return (bridge, form, submits);
    }

    private static string Texts(IReadOnlyList<ChatMessage> messages) =>
        string.Join(" | ", messages.Select(m => $"{m.Role}:{string.Join(",", m.Contents.Select(Describe))}"));

    private static string Describe(AIContent content) => content switch
    {
        TextContent text => text.Text,
        FunctionCallContent call => "call " + call.Name,
        FunctionResultContent result => "result" + (result.Result is null ? "" : " " + result.Result),
        ToolApprovalRequestContent => "approval?",
        ToolApprovalResponseContent response => response.Approved ? "approved" : "denied",
        _ => content.GetType().Name,
    };

    // Streaming and status

    [Fact]
    public async Task An_answer_streams_into_one_message_and_the_status_follows_the_request()
    {
        var model = new FakeStreamingClient(FakeStreamingClient.Text("Hel", "lo ", "**world**"));
        using var session = Session(model, new AgentChatSessionOptions { UpdateInterval = TimeSpan.Zero, SystemPrompt = "Be brief." });
        var seen = new List<(AgentChatStatus Status, bool Streaming, string Text)>();
        session.Changed += () => seen.Add((session.Status, session.Messages.LastOrDefault()?.IsStreaming ?? false, session.Messages.LastOrDefault()?.Text ?? ""));

        await session.SendAsync("Hi", Ct);

        Assert.Equal(AgentChatStatus.Idle, session.Status);
        Assert.False(session.IsBusy);
        Assert.Collection(session.Messages,
            user => Assert.Equal((AgentChatRole.User, "Hi"), (user.Role, user.Text)),
            answer =>
            {
                Assert.Equal(AgentChatRole.Assistant, answer.Role);
                Assert.Equal("Hello **world**", answer.Text);
                Assert.False(answer.IsStreaming);
                Assert.False(answer.IsStopped);
                Assert.IsType<AgentChatTextPart>(Assert.Single(answer.Parts));
            });
        Assert.Equal(AgentChatStatus.Submitted, seen[0].Status);
        Assert.Contains(seen, s => s.Status == AgentChatStatus.Streaming && s.Streaming && s.Text == "Hel");
        Assert.Equal((AgentChatStatus.Idle, false, "Hello **world**"), seen[^1]);
        // The system prompt goes first and is not a message of the chat.
        var request = Assert.Single(model.Requests);
        Assert.Equal("system:Be brief. | user:Hi", Texts(request));
    }

    [Fact]
    public async Task Changed_is_raised_about_once_per_interval_while_1000_tokens_stream()
    {
        var time = new ManualTimeProvider();
        // One token per simulated millisecond: 1,000 ms of streaming.
        var model = new FakeStreamingClient(FakeStreamingClient.Tokens(1000, _ =>
        {
            time.Advance(TimeSpan.FromMilliseconds(1));
            return Task.CompletedTask;
        }));
        using var session = new AgentChatSession(model, new AgentChatSessionOptions { TimeProvider = time, UpdateInterval = TimeSpan.FromMilliseconds(50) });
        var changes = 0;
        session.Changed += () => changes++;

        await session.SendAsync("Count", Ct);

        Assert.EndsWith("t999 ", session.Messages[^1].Text);
        Assert.StartsWith("t0 t1 t2 ", session.Messages[^1].Text);
        // 1,000 ms at one change per 50 ms is 20, plus the changes of status (submitted, first token, done).
        Assert.InRange(changes, 18, 26);
    }

    [Fact]
    public async Task With_a_zero_interval_every_update_raises_Changed()
    {
        var model = new FakeStreamingClient(FakeStreamingClient.Tokens(30));
        using var session = Session(model);
        var changes = 0;
        session.Changed += () => changes++;

        await session.SendAsync("Count", Ct);

        Assert.InRange(changes, 31, 33);
    }

    [Fact]
    public async Task Tokens_held_back_by_the_interval_are_shown_when_the_stream_pauses()
    {
        var time = new ManualTimeProvider();
        var pause = new TaskCompletionSource();
        var shown = new List<string>();
        var model = new FakeStreamingClient(FakeStreamingClient.Tokens(4, async i =>
        {
            if (i == 3)
            {
                // Two tokens arrived inside the interval; then the model pauses for a second.
                time.Advance(TimeSpan.FromSeconds(1));
                await pause.Task;
            }
        }));
        using var session = new AgentChatSession(model, new AgentChatSessionOptions { TimeProvider = time, UpdateInterval = TimeSpan.FromMilliseconds(50) });
        session.Changed += () =>
        {
            shown.Add(session.Messages.LastOrDefault()?.Text ?? "");
            if (shown[^1] == "t0 t1 t2 ")
            {
                pause.TrySetResult();
            }
        };

        await session.SendAsync("Count", Ct);

        // The timer of the interval showed t1 and t2 during the pause, before t3 arrived.
        Assert.Contains("t0 t1 t2 ", shown);
        Assert.Equal("t0 t1 t2 t3 ", shown[^1]);
    }

    [Fact]
    public async Task A_handler_that_throws_is_logged_and_the_chat_goes_on()
    {
        var logger = new ListLogger();
        var model = new FakeStreamingClient(FakeStreamingClient.Text("ok"));
        using var session = new AgentChatSession(model, new AgentChatSessionOptions { UpdateInterval = TimeSpan.Zero, Logger = logger });
        session.Changed += () => throw new InvalidOperationException("boom");

        await session.SendAsync("Hi", Ct);

        Assert.Equal("ok", session.Messages[^1].Text);
        Assert.Equal(AgentChatStatus.Idle, session.Status);
        Assert.Contains(logger.Entries, e => e.Exception is InvalidOperationException);
    }

    [Fact]
    public async Task Commands_refuse_blank_text_and_a_second_request_while_one_runs()
    {
        var model = new FakeStreamingClient(FakeStreamingClient.Hangs("..."));
        using var session = Session(model);

        await Assert.ThrowsAsync<ArgumentException>(() => session.SendAsync("  ", Ct));
        var running = session.SendAsync("Hi", Ct);
        await WaitFor(() => session.Status == AgentChatStatus.Streaming);

        await Assert.ThrowsAsync<InvalidOperationException>(() => session.SendAsync("Again", Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() => session.RegenerateAsync(Ct));
        session.Stop();
        await running;
        Assert.Throws<ArgumentNullException>(() => new AgentChatSession(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AgentChatSessionOptions { MaxMessages = 1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new AgentChatSessionOptions { UpdateInterval = TimeSpan.FromMilliseconds(-1) });
    }

    // Stop and cancellation

    [Fact]
    public async Task Stop_cancels_the_request_keeps_the_text_and_sends_it_with_the_next_message()
    {
        var model = new FakeStreamingClient(FakeStreamingClient.Hangs("Partial ", "answer"), FakeStreamingClient.Text("Next"));
        using var session = Session(model);

        var running = session.SendAsync("Hi", Ct);
        await WaitFor(() => session.Messages[^1].Text == "Partial answer");
        session.Stop();
        await running;

        Assert.True(model.RequestTokens[0].IsCancellationRequested);
        Assert.Equal(AgentChatStatus.Idle, session.Status);
        Assert.Null(session.Error);
        var stopped = session.Messages[^1];
        Assert.True(stopped.IsStopped);
        Assert.False(stopped.IsStreaming);
        Assert.Equal("Partial answer", stopped.Text);

        await session.SendAsync("Go on", Ct);
        Assert.Equal("user:Hi | assistant:Partial answer | user:Go on", Texts(model.Requests[1]));
    }

    [Fact]
    public async Task Stop_cancels_a_tool_that_runs_and_leaves_no_call_without_its_result_in_the_history()
    {
        var toolToken = new TaskCompletionSource<CancellationToken>();
        var slow = AIFunctionFactory.Create(async (CancellationToken token) =>
        {
            toolToken.TrySetResult(token);
            await Task.Delay(Timeout.Infinite, token);
            return "never";
        }, "slow");
        var model = new FakeStreamingClient(FakeStreamingClient.Call("1", "slow"), FakeStreamingClient.Text("Fine."));
        using var session = Session(model, new AgentChatSessionOptions { UpdateInterval = TimeSpan.Zero, Tools = [slow] });

        var running = session.SendAsync("Run it", Ct);
        var token = await toolToken.Task.WaitAsync(Ct);
        Assert.Equal(AgentChatToolState.Running, Assert.IsType<AgentChatToolPart>(Assert.Single(session.Messages[^1].Parts)).State);
        session.Stop();
        await running;

        Assert.True(token.IsCancellationRequested);
        var tool = Assert.IsType<AgentChatToolPart>(Assert.Single(session.Messages[^1].Parts));
        Assert.Equal(AgentChatToolState.Cancelled, tool.State);
        await session.SendAsync("Never mind", Ct);
        Assert.Equal("user:Run it | user:Never mind", Texts(model.Requests[1]));
    }

    [Fact]
    public async Task Dispose_and_the_token_of_the_command_cancel_the_request()
    {
        var model = new FakeStreamingClient(FakeStreamingClient.Hangs("a"), FakeStreamingClient.Hangs("b"));
        var session = Session(model);
        using var leave = CancellationTokenSource.CreateLinkedTokenSource(Ct);

        var first = session.SendAsync("Hi", leave.Token);
        await WaitFor(() => session.Status == AgentChatStatus.Streaming);
        leave.Cancel();
        await first;
        Assert.True(model.RequestTokens[0].IsCancellationRequested);
        Assert.True(session.Messages[^1].IsStopped);

        var second = session.SendAsync("Again", Ct);
        await WaitFor(() => session.Status == AgentChatStatus.Streaming);
        session.Dispose();
        await second;
        Assert.True(model.RequestTokens[1].IsCancellationRequested);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => session.SendAsync("After", Ct));
    }

    // Errors, retry, regenerate, edit

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, AgentChatErrorKind.RateLimited)]
    [InlineData(HttpStatusCode.ServiceUnavailable, AgentChatErrorKind.Unavailable)]
    [InlineData(HttpStatusCode.GatewayTimeout, AgentChatErrorKind.Timeout)]
    [InlineData(HttpStatusCode.BadRequest, AgentChatErrorKind.Unknown)]
    public async Task A_provider_failure_becomes_an_error_of_its_kind(HttpStatusCode status, AgentChatErrorKind kind)
    {
        var failure = new HttpRequestException("secret request id 123", null, status);
        var model = new FakeStreamingClient(FakeStreamingClient.Fails(failure, "cut "));
        using var session = Session(model);

        await session.SendAsync("Hi", Ct);

        Assert.Equal(AgentChatStatus.Error, session.Status);
        Assert.Equal(kind, session.Error!.Kind);
        Assert.Same(failure, session.Error.Exception);
        Assert.True(session.CanRetry);
        Assert.False(session.IsBusy);
    }

    [Fact]
    public async Task A_content_filter_that_ends_the_answer_is_an_error_without_exception()
    {
        var model = new FakeStreamingClient(FakeStreamingClient.Filtered("I cannot"));
        using var session = Session(model);

        await session.SendAsync("Hi", Ct);

        Assert.Equal(AgentChatStatus.Error, session.Status);
        Assert.Equal(new AgentChatError(AgentChatErrorKind.ContentFiltered, null), session.Error);
    }

    [Fact]
    public async Task ClassifyError_decides_before_the_built_in_rules_and_the_failure_is_logged()
    {
        var logger = new ListLogger();
        var model = new FakeStreamingClient(FakeStreamingClient.Fails(new InvalidOperationException("custom")));
        using var session = new AgentChatSession(model, new AgentChatSessionOptions
        {
            ClassifyError = e => e.Message == "custom" ? AgentChatErrorKind.RateLimited : null,
            Logger = logger,
        });

        await session.SendAsync("Hi", Ct);

        Assert.Equal(AgentChatErrorKind.RateLimited, session.Error!.Kind);
        var entry = Assert.Single(logger.Entries, e => e.Level == LogLevel.Warning && e.Exception is InvalidOperationException);
        Assert.DoesNotContain("custom", entry.Message);
    }

    [Fact]
    public async Task Retry_runs_the_failed_request_again_without_the_cut_text()
    {
        var model = new FakeStreamingClient(
            FakeStreamingClient.Fails(new HttpRequestException("down"), "Half an "),
            FakeStreamingClient.Text("Whole answer"));
        using var session = Session(model);
        await session.SendAsync("Hi", Ct);
        Assert.Equal("Half an ", session.Messages[^1].Text);

        await session.RetryAsync(Ct);

        Assert.Equal(AgentChatStatus.Idle, session.Status);
        Assert.Null(session.Error);
        Assert.Equal(2, session.Messages.Count);
        Assert.Equal("Whole answer", session.Messages[^1].Text);
        Assert.Equal("user:Hi", Texts(model.Requests[1]));
        await Assert.ThrowsAsync<InvalidOperationException>(() => session.RetryAsync(Ct));
    }

    [Fact]
    public async Task Retry_keeps_the_tool_calls_that_returned_so_they_do_not_run_twice()
    {
        var runs = 0;
        var tool = AIFunctionFactory.Create(() => ++runs, "count");
        var model = new FakeStreamingClient(
            FakeStreamingClient.Call("1", "count"),
            FakeStreamingClient.Fails(new HttpRequestException("reset")),
            FakeStreamingClient.Text("Counted."));
        using var session = Session(model, new AgentChatSessionOptions { UpdateInterval = TimeSpan.Zero, Tools = [tool] });

        await session.SendAsync("Count", Ct);
        Assert.Equal(AgentChatErrorKind.Network, session.Error!.Kind);
        await session.RetryAsync(Ct);

        Assert.Equal(1, runs);
        Assert.Equal("user:Count | assistant:call count | tool:result 1", Texts(model.Requests[2]));
        var answer = session.Messages[^1];
        Assert.Collection(answer.Parts,
            part => Assert.Equal(AgentChatToolState.Completed, Assert.IsType<AgentChatToolPart>(part).State),
            part => Assert.Equal("Counted.", Assert.IsType<AgentChatTextPart>(part).Text));
    }

    [Fact]
    public async Task Regenerate_drops_the_last_answer_and_asks_again()
    {
        var model = new FakeStreamingClient(FakeStreamingClient.Text("First"), FakeStreamingClient.Text("Second"));
        using var session = Session(model);
        await session.SendAsync("Hi", Ct);
        var oldAnswer = session.Messages[^1];

        await session.RegenerateAsync(Ct);

        Assert.Equal(2, session.Messages.Count);
        Assert.NotSame(oldAnswer, session.Messages[^1]);
        Assert.Equal("Second", session.Messages[^1].Text);
        Assert.Equal("user:Hi", Texts(model.Requests[1]));
    }

    [Fact]
    public async Task Editing_the_last_message_replaces_it_and_drops_what_followed()
    {
        var model = new FakeStreamingClient(FakeStreamingClient.Text("A1"), FakeStreamingClient.Text("A2"), FakeStreamingClient.Text("A2 edited"));
        using var session = Session(model);
        await session.SendAsync("Q1", Ct);
        await session.SendAsync("Q2 with a typo", Ct);

        await session.EditLastUserMessageAsync("Q2", Ct);

        Assert.Equal(["Q1", "A1", "Q2", "A2 edited"], session.Messages.Select(m => m.Text));
        Assert.Equal("user:Q1 | assistant:A1 | user:Q2", Texts(model.Requests[2]));
        Assert.Equal("Q2", session.LastUserMessage!.Text);
    }

    [Fact]
    public async Task Regenerate_and_edit_need_a_message_of_the_user()
    {
        using var session = Session(new FakeStreamingClient());

        Assert.False(session.CanRegenerate);
        await Assert.ThrowsAsync<InvalidOperationException>(() => session.RegenerateAsync(Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() => session.EditLastUserMessageAsync("x", Ct));
    }

    // History

    [Fact]
    public async Task MaxMessages_drops_the_oldest_turns_and_never_keeps_an_answer_without_its_question()
    {
        var model = new FakeStreamingClient(FakeStreamingClient.Text("A1"), FakeStreamingClient.Text("A2"), FakeStreamingClient.Text("A3"));
        using var session = Session(model, new AgentChatSessionOptions { UpdateInterval = TimeSpan.Zero, MaxMessages = 3 });

        await session.SendAsync("Q1", Ct);
        await session.SendAsync("Q2", Ct);
        Assert.Equal(["Q2", "A2"], session.Messages.Select(m => m.Text));
        await session.SendAsync("Q3", Ct);

        Assert.Equal(["Q3", "A3"], session.Messages.Select(m => m.Text));
        Assert.Equal("user:Q2 | assistant:A2 | user:Q3", Texts(model.Requests[2]));
    }

    [Fact]
    public async Task MaxMessages_also_bounds_what_a_request_sends()
    {
        var model = new FakeStreamingClient(FakeStreamingClient.Text("A1"), FakeStreamingClient.Text("A2"), FakeStreamingClient.Text("A3"));
        using var session = Session(model, new AgentChatSessionOptions { UpdateInterval = TimeSpan.Zero, MaxMessages = 4 });

        await session.SendAsync("Q1", Ct);
        await session.SendAsync("Q2", Ct);
        await session.SendAsync("Q3", Ct);

        // Q1 A1 Q2 A2 Q3 is five: the oldest turn goes before the request, not after it.
        Assert.Equal("user:Q2 | assistant:A2 | user:Q3", Texts(model.Requests[2]));
        Assert.Equal(["Q2", "A2", "Q3", "A3"], session.Messages.Select(m => m.Text));
    }

    [Fact]
    public async Task An_approval_the_bridge_asks_outside_of_a_request_leaves_the_session_idle()
    {
        using var session = Session(new FakeStreamingClient());

        var asking = session.ApprovalPolicy(new AgentActStep("e1", "submit"), true, Ct);
        Assert.Equal(AgentChatStatus.AwaitingApproval, session.Status);
        await session.ApproveAsync(session.PendingApprovals[0], Ct);

        Assert.True(await asking);
        Assert.Equal(AgentChatStatus.Idle, session.Status);
    }

    [Fact]
    public async Task A_reducer_shrinks_what_is_sent_and_never_sees_the_system_prompt()
    {
        var reducer = new LastMessagesReducer(1);
        var model = new FakeStreamingClient(FakeStreamingClient.Text("A1"), FakeStreamingClient.Text("A2"));
        using var session = Session(model, new AgentChatSessionOptions { UpdateInterval = TimeSpan.Zero, Reducer = reducer, SystemPrompt = "Rules" });

        await session.SendAsync("Q1", Ct);
        session.SystemPrompt = "New rules";
        await session.SendAsync("Q2", Ct);

        Assert.Equal("system:New rules | user:Q2", Texts(model.Requests[1]));
        Assert.Equal("user:Q1 | assistant:A1 | user:Q2", Texts(reducer.Seen[^1]));
        Assert.Equal(4, session.Messages.Count);
    }

    [Fact]
    public async Task Clear_removes_every_message()
    {
        var model = new FakeStreamingClient(FakeStreamingClient.Text("A1"));
        using var session = Session(model);
        await session.SendAsync("Q1", Ct);

        session.Clear();

        Assert.Empty(session.Messages);
        Assert.Equal(AgentChatStatus.Idle, session.Status);
    }

    // Tool calls and approvals

    [Fact]
    public async Task Tool_calls_and_their_results_are_parts_of_the_answer_in_order()
    {
        var (bridge, form, _) = Refund();
        var model = new FakeStreamingClient(
            FakeStreamingClient.Then(
                FakeStreamingClient.Text("Let me ", "set it. "),
                FakeStreamingClient.Call("1", "act", """{ "steps": [ { "ref": "Amount", "action": "setValue", "args": [30] } ] }""")),
            FakeStreamingClient.Text("Done."));
        using var session = Session(model);
        using var _ = session.UseBridge(bridge);
        await session.SendAsync("Set 30", Ct);

        Assert.Equal(30.0, form.GetValue("amount"));
        var answer = session.Messages[^1];
        Assert.Collection(answer.Parts,
            part => Assert.Equal("Let me set it. ", Assert.IsType<AgentChatTextPart>(part).Text),
            part =>
            {
                var tool = Assert.IsType<AgentChatToolPart>(part);
                Assert.Equal(("1", "act", AgentChatToolState.Completed), (tool.CallId, tool.Name, tool.State));
                Assert.True(tool.Arguments!.ContainsKey("steps"));
                Assert.Contains("\"ok\":true", tool.Result!.ToString());
            },
            part => Assert.Equal("Done.", Assert.IsType<AgentChatTextPart>(part).Text));
        Assert.Equal("Let me set it. \n\nDone.", answer.Text);
        Assert.Equal(["snapshot", "query", "act", "act_with_approval"], model.Options[^1]!.Tools!.Select(t => t.Name));
    }

    [Fact]
    public async Task An_act_with_approval_call_waits_for_the_user_and_runs_once_approved()
    {
        var (bridge, _, submits) = Refund();
        var model = new FakeStreamingClient(
            FakeStreamingClient.Call("1", "act_with_approval", """{ "steps": [ { "ref": "Refund", "action": "submit" } ] }"""),
            FakeStreamingClient.Text("Submitted."));
        using var session = Session(model);
        using var _ = session.UseBridge(bridge);

        await session.SendAsync("Submit it", Ct);

        Assert.Equal(AgentChatStatus.AwaitingApproval, session.Status);
        Assert.False(session.IsBusy);
        var approval = Assert.Single(session.PendingApprovals);
        Assert.Equal("act_with_approval", approval.ToolName);
        var step = Assert.Single(approval.Steps);
        Assert.Equal(("Refund", "submit"), (step.Ref, step.Action));
        var tool = Assert.IsType<AgentChatToolPart>(Assert.Single(session.Messages[^1].Parts));
        Assert.Equal(AgentChatToolState.AwaitingApproval, tool.State);
        Assert.Same(approval, tool.Approval);
        Assert.Equal(0, submits[0]);

        await session.ApproveAsync(approval, Ct);

        Assert.Equal(1, submits[0]);
        Assert.Equal(AgentChatStatus.Idle, session.Status);
        Assert.Empty(session.PendingApprovals);
        Assert.Equal(AgentChatApprovalState.Approved, approval.State);
        Assert.Equal(AgentChatToolState.Completed, tool.State);
        Assert.Equal("Submitted.", session.Messages[^1].Text);
        // The function invocation turned the approval into the call and its result before the model saw it.
        Assert.Matches("assistant:call act_with_approval \\| tool:result \\{.*\"ok\":true", Texts(model.Requests[1]));
        await Assert.ThrowsAsync<InvalidOperationException>(() => session.ApproveAsync(approval, Ct));
    }

    [Fact]
    public async Task A_denied_call_does_not_run_and_the_model_is_told()
    {
        var (bridge, _, submits) = Refund();
        var model = new FakeStreamingClient(
            FakeStreamingClient.Call("1", "act_with_approval", """{ "steps": [ { "ref": "Refund", "action": "submit" } ] }"""),
            FakeStreamingClient.Text("OK, I did not submit."));
        using var session = Session(model);
        using var _ = session.UseBridge(bridge);
        await session.SendAsync("Submit it", Ct);

        await session.DenyAsync(session.PendingApprovals[0], "not now", Ct);

        Assert.Equal(0, submits[0]);
        var tool = Assert.IsType<AgentChatToolPart>(session.Messages[^1].Parts[0]);
        Assert.Equal(AgentChatToolState.Denied, tool.State);
        Assert.Equal(AgentChatApprovalState.Denied, tool.Approval!.State);
        Assert.Matches("assistant:call act_with_approval \\| tool:result .*not now", Texts(model.Requests[1]));
        Assert.Equal("OK, I did not submit.", session.Messages[^1].Text);
    }

    [Fact]
    public async Task Sending_a_message_while_an_approval_waits_denies_it()
    {
        var (bridge, _, submits) = Refund();
        var model = new FakeStreamingClient(
            FakeStreamingClient.Call("1", "act_with_approval", """{ "steps": [ { "ref": "Refund", "action": "submit" } ] }"""),
            FakeStreamingClient.Text("Sure."));
        using var session = Session(model);
        using var _ = session.UseBridge(bridge);
        await session.SendAsync("Submit it", Ct);
        var approval = session.PendingApprovals[0];

        await session.SendAsync("Actually, change the amount first", Ct);

        Assert.Equal(0, submits[0]);
        Assert.Equal(AgentChatApprovalState.Denied, approval.State);
        Assert.Empty(session.PendingApprovals);
        Assert.Matches("assistant:call act_with_approval \\| tool:result .*new message.* \\| user:Actually, change the amount first$", Texts(model.Requests[1]));
    }

    [Fact]
    public async Task Stop_while_an_approval_waits_cancels_it()
    {
        var (bridge, _, _) = Refund();
        var model = new FakeStreamingClient(FakeStreamingClient.Call("1", "act_with_approval", """{ "steps": [ { "ref": "Refund", "action": "submit" } ] }"""));
        using var session = Session(model);
        using var _ = session.UseBridge(bridge);
        await session.SendAsync("Submit it", Ct);
        var approval = session.PendingApprovals[0];

        session.Stop();

        Assert.Equal(AgentChatStatus.Idle, session.Status);
        Assert.Equal(AgentChatApprovalState.Cancelled, approval.State);
        Assert.Equal(AgentChatToolState.Cancelled, Assert.IsType<AgentChatToolPart>(session.Messages[^1].Parts[0]).State);
    }

    [Fact]
    public async Task With_the_bridge_policy_a_flagged_step_waits_in_the_chat_and_runs_once_approved()
    {
        var (bridge, _, submits) = Refund();
        var model = new FakeStreamingClient(
            FakeStreamingClient.Call("1", "act", """{ "steps": [ { "ref": "Amount", "action": "setValue", "args": [12] }, { "ref": "Refund", "action": "submit" } ] }"""),
            FakeStreamingClient.Text("Submitted."));
        using var session = Session(model);
        using var _ = session.UseBridge(bridge, new AgentAIFunctionOptions { Confirmation = AgentConfirmationMode.UseBridgePolicy });
        Assert.Equal(session.ApprovalPolicy, bridge.AllowPolicyAsync);

        var running = session.SendAsync("Refund 12 and submit", Ct);
        await WaitFor(() => session.PendingApprovals.Count == 1);

        Assert.Equal(AgentChatStatus.AwaitingApproval, session.Status);
        Assert.True(session.IsBusy);
        var approval = session.PendingApprovals[0];
        Assert.Equal(("Refund", "submit"), (approval.Steps[0].Ref, approval.Steps[0].Action));
        var tool = Assert.IsType<AgentChatToolPart>(session.Messages[^1].Parts[0]);
        Assert.Equal(AgentChatToolState.AwaitingApproval, tool.State);
        Assert.Equal(0, submits[0]);

        await session.ApproveAsync(approval, Ct);
        await running;

        Assert.Equal(1, submits[0]);
        Assert.Equal(AgentChatToolState.Completed, tool.State);
        Assert.Equal(AgentChatApprovalState.Approved, tool.Approval!.State);
        Assert.Equal("Submitted.", session.Messages[^1].Text);
        Assert.Equal(AgentChatStatus.Idle, session.Status);
    }

    [Fact]
    public async Task With_the_bridge_policy_Stop_cancels_the_waiting_step_and_it_never_runs()
    {
        var (bridge, _, submits) = Refund();
        var model = new FakeStreamingClient(FakeStreamingClient.Call("1", "act", """{ "steps": [ { "ref": "Refund", "action": "submit" } ] }"""));
        using var session = Session(model);
        using var _ = session.UseBridge(bridge, new AgentAIFunctionOptions { Confirmation = AgentConfirmationMode.UseBridgePolicy });

        var running = session.SendAsync("Submit", Ct);
        await WaitFor(() => session.PendingApprovals.Count == 1);
        var approval = session.PendingApprovals[0];
        session.Stop();
        await running;

        Assert.Equal(0, submits[0]);
        Assert.Equal(AgentChatApprovalState.Cancelled, approval.State);
        Assert.Empty(session.PendingApprovals);
        Assert.Equal(AgentChatToolState.Cancelled, Assert.IsType<AgentChatToolPart>(session.Messages[^1].Parts[0]).State);
        Assert.Equal(AgentChatStatus.Idle, session.Status);
        Assert.True(session.Messages[^1].IsStopped);
    }

    [Fact]
    public async Task With_the_bridge_policy_a_denied_step_is_refused_and_the_model_reads_the_refusal()
    {
        var (bridge, _, submits) = Refund();
        var model = new FakeStreamingClient(
            FakeStreamingClient.Call("1", "act", """{ "steps": [ { "ref": "Refund", "action": "submit" } ] }"""),
            FakeStreamingClient.Text("Not submitted."));
        using var session = Session(model);
        using var _ = session.UseBridge(bridge, new AgentAIFunctionOptions { Confirmation = AgentConfirmationMode.UseBridgePolicy });

        var running = session.SendAsync("Submit", Ct);
        await WaitFor(() => session.PendingApprovals.Count == 1);
        await session.DenyAsync(session.PendingApprovals[0], cancellationToken: Ct);
        await running;

        Assert.Equal(0, submits[0]);
        var tool = Assert.IsType<AgentChatToolPart>(session.Messages[^1].Parts[0]);
        Assert.Contains("refused by policy", tool.Result!.ToString());
        Assert.Equal(AgentChatApprovalState.Denied, tool.Approval!.State);
    }

    [Fact]
    public async Task Disposing_the_bridge_handle_removes_the_tools_and_restores_the_previous_policy()
    {
        var (bridge, _, _) = Refund();
        Func<AgentActStep, bool, CancellationToken, Task<bool>> mine = (_, _, _) => Task.FromResult(true);
        bridge.AllowPolicyAsync = mine;
        var model = new FakeStreamingClient(FakeStreamingClient.Text("a"));
        using var session = Session(model);

        var handle = session.UseBridge(bridge, new AgentAIFunctionOptions { Confirmation = AgentConfirmationMode.UseBridgePolicy });
        Assert.Equal(session.ApprovalPolicy, bridge.AllowPolicyAsync);
        handle.Dispose();
        handle.Dispose();

        Assert.Same(mine, bridge.AllowPolicyAsync);
        await session.SendAsync("Hi", Ct);
        Assert.Null(model.Options[0]?.Tools);
    }

    [Fact]
    public async Task A_step_that_needs_no_confirmation_never_asks_the_user()
    {
        using var session = Session(new FakeStreamingClient());

        Assert.True(await session.ApprovalPolicy(new AgentActStep("Amount", "setValue", [1]), false, Ct));
        Assert.Empty(session.PendingApprovals);
    }

    [Fact]
    public async Task The_session_keeps_ChatOptions_and_adds_its_tools_to_them()
    {
        var mine = AIFunctionFactory.Create(() => 1, "mine");
        var extra = AIFunctionFactory.Create(() => 2, "extra");
        var model = new FakeStreamingClient(FakeStreamingClient.Text("a"));
        var options = new ChatOptions { Temperature = 0.2f, Tools = [mine] };
        using var session = Session(model, new AgentChatSessionOptions { UpdateInterval = TimeSpan.Zero, ChatOptions = options, Tools = [extra] });

        await session.SendAsync("Hi", Ct);

        var sent = model.Options[0]!;
        Assert.NotSame(options, sent);
        Assert.Equal(0.2f, sent.Temperature);
        Assert.Equal(["mine", "extra"], sent.Tools!.Select(t => t.Name));
        Assert.Single(options.Tools);
    }

    [Theory]
    [InlineData("HTTP 429 (Too Many Requests)", AgentChatErrorKind.RateLimited)]
    [InlineData("Rate limit reached for gpt", AgentChatErrorKind.RateLimited)]
    [InlineData("The response was filtered due to the prompt triggering Azure OpenAI's content management policy.", AgentChatErrorKind.ContentFiltered)]
    [InlineData("finish_reason: content_filter", AgentChatErrorKind.ContentFiltered)]
    [InlineData("HTTP 503 (Service Unavailable)", AgentChatErrorKind.Unavailable)]
    [InlineData("Overloaded", AgentChatErrorKind.Unavailable)]
    [InlineData("Order 14290 not found", AgentChatErrorKind.Unknown)]
    [InlineData("max_tokens must be below 5030", AgentChatErrorKind.Unknown)]
    public void Classify_reads_the_message_of_an_exception_it_does_not_know(string message, AgentChatErrorKind kind)
    {
        Assert.Equal(kind, AgentChatErrors.Classify(new InvalidOperationException(message)));
    }

    [Fact]
    public void Classify_reads_status_codes_and_network_failures_and_their_inner_exceptions()
    {
        Assert.Equal(AgentChatErrorKind.Network, AgentChatErrors.Classify(new HttpRequestException("no route")));
        Assert.Equal(AgentChatErrorKind.Network, AgentChatErrors.Classify(new HttpRequestException("x", new System.Net.Sockets.SocketException())));
        Assert.Equal(AgentChatErrorKind.Timeout, AgentChatErrors.Classify(new TaskCanceledException("x", new TimeoutException())));
        Assert.Equal(AgentChatErrorKind.RateLimited, AgentChatErrors.Classify(new InvalidOperationException("wrapper", new HttpRequestException("x", null, HttpStatusCode.TooManyRequests))));
        Assert.Equal(AgentChatErrorKind.Unknown, AgentChatErrors.Classify(new FormatException("bad")));
        Assert.Throws<ArgumentNullException>(() => AgentChatErrors.Classify(null!));
    }

    private static async Task WaitFor(Func<bool> condition)
    {
        for (var i = 0; i < 500 && !condition(); i++)
        {
            await Task.Delay(10, Ct);
        }
        Assert.True(condition(), "The condition did not become true in time.");
    }

    private sealed class LastMessagesReducer(int keep) : IChatReducer
    {
        public List<IReadOnlyList<ChatMessage>> Seen { get; } = [];

        public Task<IEnumerable<ChatMessage>> ReduceAsync(IEnumerable<ChatMessage> messages, CancellationToken cancellationToken)
        {
            var list = messages.ToList();
            Seen.Add(list);
            return Task.FromResult<IEnumerable<ChatMessage>>(list.TakeLast(keep).ToList());
        }
    }
}

internal sealed class ListLogger : ILogger
{
    public List<(LogLevel Level, string Message, Exception? Exception)> Entries { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        lock (Entries)
        {
            Entries.Add((logLevel, formatter(state, exception), exception));
        }
    }
}
