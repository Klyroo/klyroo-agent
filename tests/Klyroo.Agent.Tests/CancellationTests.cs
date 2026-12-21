using System.Text.Json;
using Xunit;

namespace Klyroo.Agent.Tests;

/// <summary>A run stops at the next step once the caller cancels, for example when the user stops the chat or leaves the page.</summary>
public sealed class CancellationTests
{
    private static (AgentBridgeService Agent, DynamicFormController Form, int[] Submits) Form()
    {
        var submits = new int[1];
        var form = new DynamicFormController(new DynamicFormSchema
        {
            FormKey = "pay",
            Title = "Payment",
            Fields =
            [
                new DynamicFieldSchema { Key = "amount", Label = "Amount", Kind = FormFieldKind.Number },
                new DynamicFieldSchema { Key = "note", Label = "Note", Kind = FormFieldKind.Text },
            ],
            OnSubmit = _ =>
            {
                submits[0]++;
                return Task.CompletedTask;
            },
        });
        var agent = new AgentBridgeService();
        agent.RegisterForm(form, confirmSubmit: true);
        return (agent, form, submits);
    }

    [Fact]
    public async Task A_token_cancelled_after_a_step_stops_the_run_before_the_next_one()
    {
        var (agent, form, _) = Form();
        using var cts = new CancellationTokenSource();
        using var subscription = agent.Observe(_ => cts.Cancel());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => agent.ActAsync(
            [new AgentActStep("Amount", "setValue", [12]), new AgentActStep("Note", "setValue", ["late"])],
            allow: null,
            cts.Token));

        Assert.Equal(12.0, form.GetValue("amount"));
        Assert.True(string.IsNullOrEmpty(form.GetValue("note") as string));
    }

    [Fact]
    public async Task A_token_cancelled_while_the_policy_asks_stops_the_step_it_was_asked_about()
    {
        var (agent, _, submits) = Form();
        using var cts = new CancellationTokenSource();
        // The person closed the page while the approval dialog was open: the dialog answers, but nobody is there any more.
        agent.AllowPolicy = (_, _) =>
        {
            cts.Cancel();
            return Task.FromResult(true);
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => agent.ActAsync([new AgentActStep("Payment", "submit")], null, cts.Token));

        Assert.Equal(0, submits[0]);
    }

    [Fact]
    public async Task An_already_cancelled_tool_call_runs_nothing()
    {
        var (agent, form, _) = Form();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        using var document = JsonDocument.Parse("""{ "steps": [ { "ref": "Amount", "action": "setValue", "args": [5] } ] }""");

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => agent.InvokeToolAsync("act", document.RootElement, null, cts.Token));

        Assert.Null(form.GetValue("amount"));
    }

    [Fact]
    public async Task Without_a_token_the_run_is_unchanged()
    {
        var (agent, form, _) = Form();

        var result = await agent.ActAsync([new AgentActStep("Amount", "setValue", [7])]);

        Assert.True(result.Ok, result.Error);
        Assert.Equal(7.0, form.GetValue("amount"));
    }
}
