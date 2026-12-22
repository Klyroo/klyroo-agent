using Bunit;
using Klyroo.Agent.AI.Tests;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Klyroo.Agent.Chat.Tests;

public sealed class ToolAndApprovalTests : ChatKit
{
    private static AgentChatTexts En => AgentChatLocales.En;

    private static FakeStreamingClient.Turn CallThenNothing(string id, string tool, string json) => FakeStreamingClient.Call(id, tool, json);

    [Fact]
    public void A_tool_call_shows_its_input_its_result_and_the_text_around_it()
    {
        var lookup = AIFunctionFactory.Create((int id) => new { id, name = "Ada" }, "lookup");
        var client = new FakeStreamingClient(
            FakeStreamingClient.Then(FakeStreamingClient.Text("Let me check."), CallThenNothing("c1", "lookup", """{"id":3}""")),
            FakeStreamingClient.Text("It is Ada."));
        var cut = Chat(client, p => p.Add(c => c.Tools, [lookup]));

        Send(cut, "who is 3?");
        WaitForIdle(cut);

        var assistant = cut.Find("[data-kly-agent-message=assistant]");
        var tool = assistant.QuerySelector("[data-kly-agent-tool]")!;
        Assert.Equal("completed", tool.GetAttribute("data-tool-state"));
        Assert.Contains("lookup", tool.TextContent);
        Assert.Contains(En.ToolCompleted, tool.TextContent);
        Assert.Contains("\"id\": 3", tool.TextContent);
        Assert.Contains("Ada", tool.TextContent);
        // Text, tool, text: in the order they arrived.
        var text = assistant.TextContent;
        Assert.True(text.IndexOf("Let me check.", StringComparison.Ordinal) < text.IndexOf("lookup", StringComparison.Ordinal));
        Assert.True(text.IndexOf("lookup", StringComparison.Ordinal) < text.IndexOf("It is Ada.", StringComparison.Ordinal));
    }

    [Fact]
    public void A_failing_tool_is_marked_failed()
    {
        var broken = AIFunctionFactory.Create(string () => throw new InvalidOperationException("db down"), "broken");
        var client = new FakeStreamingClient(CallThenNothing("c1", "broken", "{}"), FakeStreamingClient.Text("Sorry."));
        var cut = Chat(client, p => p.Add(c => c.Tools, [broken]));

        Send(cut, "go");
        WaitForIdle(cut);

        Assert.Equal("failed", cut.Find("[data-kly-agent-tool]").GetAttribute("data-tool-state"));
    }

    [Fact]
    public void A_call_to_an_unknown_tool_shows_the_error_the_model_receives_and_the_answer_goes_on()
    {
        var client = new FakeStreamingClient(CallThenNothing("c1", "missing", "{}"), FakeStreamingClient.Text("I cannot do that."));
        var cut = Chat(client);

        Send(cut, "go");
        WaitForIdle(cut);

        var tool = cut.Find("[data-kly-agent-tool]");
        Assert.Contains("not found", tool.QuerySelector("[data-kly-agent-tool-output]")!.TextContent);
        Assert.Contains("I cannot do that.", cut.Find("[data-kly-agent-message=assistant]").TextContent);
    }

    [Fact]
    public void A_tool_template_draws_the_call()
    {
        var lookup = AIFunctionFactory.Create((int id) => "Ada", "lookup");
        var client = new FakeStreamingClient(CallThenNothing("c1", "lookup", """{"id":3}"""), FakeStreamingClient.Text("Done."));
        RenderFragment<AgentChatToolPart> template = part => b =>
        {
            b.OpenElement(0, "output");
            b.AddAttribute(1, "id", "custom");
            b.AddContent(2, part.Name + ":" + part.Result);
            b.CloseElement();
        };
        var cut = Chat(client, p => p.Add(c => c.Tools, [lookup]).Add(c => c.ToolTemplate, template).Add(c => c.ToolTitle, part => "Looking up #" + part.Arguments?["id"]));

        Send(cut, "go");
        WaitForIdle(cut);

        Assert.Contains("lookup:", cut.Find("#custom").TextContent);
        Assert.Contains("Looking up #3", cut.Find("[data-kly-agent-tool]").TextContent);
    }

    [Fact]
    public void The_tools_of_the_bridge_get_readable_names()
    {
        var snapshot = AIFunctionFactory.Create(() => "{}", "snapshot");
        var client = new FakeStreamingClient(CallThenNothing("c1", "snapshot", "{}"), FakeStreamingClient.Text("Done."));
        var cut = Chat(client, p => p.Add(c => c.Tools, [snapshot]));

        Send(cut, "look");
        WaitForIdle(cut);

        Assert.Contains(En.ToolSnapshot, cut.Find("[data-kly-agent-tool]").TextContent);
    }

    [Fact]
    public void A_tool_that_needs_approval_waits_and_runs_once_approved()
    {
        var deleted = new List<int>();
        var delete = new ApprovalRequiredAIFunction(AIFunctionFactory.Create((int id) => { deleted.Add(id); return "deleted"; }, "delete_order"));
        var client = new FakeStreamingClient(CallThenNothing("c1", "delete_order", """{"id":7}"""), FakeStreamingClient.Text("Order 7 is deleted."));
        var cut = Chat(client, p => p.Add(c => c.Tools, [delete]));

        Send(cut, "delete order 7");
        WaitForStatus(cut, "awaiting-approval");

        var tool = cut.Find("[data-kly-agent-tool]");
        Assert.Equal("awaiting-approval", tool.GetAttribute("data-tool-state"));
        Assert.Contains(En.ApprovalQuestion, tool.TextContent);
        Assert.Equal(string.Format(En.ApprovalAnnouncement, "delete_order"), cut.Find("[data-kly-agent-announcer]").TextContent);
        Assert.Empty(deleted);

        cut.Find("[data-kly-agent-approve]").Click();

        WaitForIdle(cut);
        Assert.Equal([7], deleted);
        Assert.Equal("completed", cut.Find("[data-kly-agent-tool]").GetAttribute("data-tool-state"));
        Assert.Contains("Order 7 is deleted.", cut.Find("[data-kly-agent-message=assistant]").TextContent);
        Assert.Empty(cut.FindAll("[data-kly-agent-approve]"));
    }

    [Fact]
    public void A_denied_tool_does_not_run_and_the_model_is_told()
    {
        var deleted = new List<int>();
        var delete = new ApprovalRequiredAIFunction(AIFunctionFactory.Create((int id) => { deleted.Add(id); return "deleted"; }, "delete_order"));
        var client = new FakeStreamingClient(CallThenNothing("c1", "delete_order", """{"id":7}"""), FakeStreamingClient.Text("Kept."));
        var cut = Chat(client, p => p.Add(c => c.Tools, [delete]));

        Send(cut, "delete order 7");
        WaitForStatus(cut, "awaiting-approval");
        cut.Find("[data-kly-agent-deny]").Click();

        WaitForIdle(cut);
        Assert.Empty(deleted);
        Assert.Equal("denied", cut.Find("[data-kly-agent-tool]").GetAttribute("data-tool-state"));
        Assert.Equal(2, client.Requests.Count);
    }

    [Fact]
    public void Escape_cancels_an_approval_that_waits()
    {
        var delete = new ApprovalRequiredAIFunction(AIFunctionFactory.Create((int id) => "deleted", "delete_order"));
        var client = new FakeStreamingClient(CallThenNothing("c1", "delete_order", """{"id":7}"""));
        var cut = Chat(client, p => p.Add(c => c.Tools, [delete]));

        Send(cut, "delete order 7");
        WaitForStatus(cut, "awaiting-approval");
        cut.Find("[data-kly-agent-chat]").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        WaitForIdle(cut);
        Assert.Empty(cut.FindAll("[data-kly-agent-approve]"));
        Assert.Single(client.Requests);
    }

    [Fact]
    public async Task With_the_bridge_policy_a_flagged_step_asks_in_the_chat()
    {
        var bridge = Services.GetRequiredService<AgentBridgeService>();
        var cut = Chat(new FakeStreamingClient(), p => p.Add(c => c.Bridge, bridge).Add(c => c.Confirmation, AgentConfirmationMode.UseBridgePolicy));
        Assert.NotNull(bridge.AllowPolicyAsync);

        Task<bool> allowed = null!;
        await cut.InvokeAsync(() => { allowed = bridge.AllowPolicyAsync!(new AgentActStep("e12", "submit"), true, Token); });

        WaitForStatus(cut, "awaiting-approval");
        var approval = cut.Find("[data-kly-agent-approval]");
        Assert.Contains(string.Format(En.ApprovalStep, "submit", "e12"), approval.TextContent);
        Assert.False(allowed.IsCompleted);
        cut.Find("[data-kly-agent-approve]").Click();

        Assert.True(await allowed.WaitAsync(Wait, Token));
        WaitForIdle(cut);
        Assert.Empty(cut.FindAll("[data-kly-agent-approval]"));
    }

    [Fact]
    public async Task With_the_bridge_policy_deny_refuses_the_step_and_a_step_without_confirmation_passes()
    {
        var bridge = Services.GetRequiredService<AgentBridgeService>();
        var cut = Chat(new FakeStreamingClient(), p => p.Add(c => c.Bridge, bridge).Add(c => c.Confirmation, AgentConfirmationMode.UseBridgePolicy));

        Task<bool> plain = null!;
        await cut.InvokeAsync(() => { plain = bridge.AllowPolicyAsync!(new AgentActStep("e1", "click"), false, Token); });
        Assert.True(await plain);

        Task<bool> flagged = null!;
        await cut.InvokeAsync(() => { flagged = bridge.AllowPolicyAsync!(new AgentActStep("e2", "submit"), true, Token); });
        WaitForStatus(cut, "awaiting-approval");
        cut.Find("[data-kly-agent-deny]").Click();

        Assert.False(await flagged.WaitAsync(Wait, Token));
    }

    [Fact]
    public async Task The_bridge_policy_is_given_back_when_the_chat_goes_away()
    {
        var bridge = Services.GetRequiredService<AgentBridgeService>();
        Func<AgentActStep, bool, CancellationToken, Task<bool>> before = (_, _, _) => Task.FromResult(true);
        bridge.AllowPolicyAsync = before;
        _ = Chat(new FakeStreamingClient(), p => p.Add(c => c.Bridge, bridge).Add(c => c.Confirmation, AgentConfirmationMode.UseBridgePolicy));
        Assert.NotSame(before, bridge.AllowPolicyAsync);

        await DisposeComponentsAsync();

        Assert.Same(before, bridge.AllowPolicyAsync);
    }

    [Fact]
    public void The_bridge_tools_are_given_to_the_model()
    {
        var bridge = Services.GetRequiredService<AgentBridgeService>();
        var client = new FakeStreamingClient(FakeStreamingClient.Text("ok"));
        var cut = Chat(client, p => p.Add(c => c.Bridge, bridge));

        Send(cut, "hi");
        WaitForIdle(cut);

        var names = client.Options[0]!.Tools!.Select(t => t.Name).ToList();
        Assert.Contains("snapshot", names);
        Assert.Contains("query", names);
        Assert.Contains("act", names);
        Assert.Contains("act_with_approval", names);
    }
}
