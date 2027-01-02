using Xunit;

namespace Klyroo.Agent.Tests;

/// <summary>How a step or a <c>within</c> finds its component: one rule for refs and labels in <c>ActAsync</c> and <c>Query</c>.</summary>
public sealed class RefResolutionTests
{
    private static (AgentBridgeService Agent, DynamicFormController Form) Notes()
    {
        var form = new DynamicFormController(new DynamicFormSchema
        {
            FormKey = "f",
            Title = "F",
            Fields =
            [
                // Two fields with the same label: the first is in a group that is not shown.
                new DynamicFieldSchema
                {
                    Key = "g", Kind = FormFieldKind.Group, VisibleWhen = _ => false,
                    Fields = [new DynamicFieldSchema { Key = "oldNotes", Label = "Notes", Kind = FormFieldKind.Select, Options = [new("a", "Archived")] }],
                },
                new DynamicFieldSchema { Key = "notes", Label = "Notes", Kind = FormFieldKind.Select, Options = [new("u", "Urgent"), new("l", "Later")] },
                new DynamicFieldSchema { Key = "blank", Label = "" },
            ],
        });
        var agent = new AgentBridgeService();
        agent.RegisterForm(form, confirmSubmit: false);
        return (agent, form);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task An_empty_ref_is_refused_and_does_not_reach_a_component_without_a_label(string reference)
    {
        var (agent, form) = Notes();

        var result = await agent.ActAsync([new AgentActStep(reference, "setValue", ["x"])]);

        Assert.False(result.Ok);
        Assert.Contains("Step 1: a step needs a ref", result.Error);
        Assert.True(string.IsNullOrEmpty(form.GetValue("blank") as string));
    }

    [Fact]
    public async Task A_label_shared_with_a_component_that_is_not_shown_addresses_the_shown_one()
    {
        var (agent, form) = Notes();

        var result = await agent.ActAsync([new AgentActStep("Notes", "setValue", ["u"])]);

        Assert.True(result.Ok, result.Error);
        Assert.Equal("u", form.GetValue("notes"));
        var match = Assert.Single(agent.Query(new AgentQueryRequest { Within = "Notes" }));
        Assert.Equal(["u", "l"], match.Items.Select(i => i.Value));
    }

    [Fact]
    public async Task Query_within_and_act_compare_refs_the_same_way()
    {
        var (agent, _) = Notes();
        var reference = agent.Snapshot().Single(c => c.Label == "Notes").Ref;
        var upper = reference.ToUpperInvariant();

        // An exact ref finds the component in both.
        Assert.Single(agent.Query(new AgentQueryRequest { Within = reference }));
        Assert.True((await agent.ActAsync([new AgentActStep(reference, "setValue", ["l"])])).Ok);

        // A ref in another case is no ref in either: act did not find it, query listed its choices.
        Assert.False((await agent.ActAsync([new AgentActStep(upper, "setValue", ["u"])])).Ok);
        Assert.Empty(agent.Query(new AgentQueryRequest { Within = upper }));
    }
}
