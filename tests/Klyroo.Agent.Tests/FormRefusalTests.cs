using Klyroo.Form.Dynamic;
using Xunit;

namespace Klyroo.Agent.Tests;

/// <summary>A form that refuses to be submitted or to change step tells the model what to correct, with the messages a person sees.</summary>
public sealed class FormRefusalTests
{
    private static (AgentBridgeService Agent, DynamicFormController Form) Setup(DynamicFormSchema schema, IReadOnlyCollection<string>? allowSensitiveWrites = null)
    {
        var form = new DynamicFormController(schema);
        var agent = new AgentBridgeService();
        agent.RegisterForm(form, confirmSubmit: false, allowSensitiveWrites: allowSensitiveWrites);
        return (agent, form);
    }

    private static async Task<string> Refused(AgentBridgeService agent, string action)
    {
        var result = await agent.ActAsync([new AgentActStep("Order", action)]);
        Assert.False(result.Ok);
        var start = $"Step 1: action \"{action}\" on \"Order\" was rejected: ";
        Assert.StartsWith(start, result.Error);
        Assert.DoesNotContain("..", result.Error);
        return result.Error![start.Length..];
    }

    private static DynamicFieldSchema Required(string key, string label, FormFieldKind kind = FormFieldKind.Text) => new() { Key = key, Label = label, Required = true, Kind = kind };

    private static DynamicFormSchema Wizard(Func<int, bool>? mayLeave = null) => new()
    {
        FormKey = "order",
        Title = "Order",
        Steps =
        [
            new() { Key = "one", Title = "One", Fields = [Required("name", "Full name")] },
            new() { Key = "two", Title = "Two", Fields = [Required("city", "City")] },
        ],
        OnBeforeNext = mayLeave is null ? null : (_, step, _) => Task.FromResult(mayLeave(step)),
    };

    [Fact]
    public async Task Submit_lists_the_fields_with_an_error_and_works_once_they_are_filled()
    {
        var (agent, form) = Setup(new() { FormKey = "order", Title = "Order", Fields = [Required("name", "Full name"), Required("city", "City"), new() { Key = "note", Label = "Note" }] });

        var reason = await Refused(agent, "submit");

        Assert.Equal($"the form has errors. \"Full name\": {form.GetError("name")!.TrimEnd('.')}; \"City\": {form.GetError("city")!.TrimEnd('.')}.", reason);
        var fixedNow = await agent.ActAsync([new AgentActStep("Full name", "setValue", ["Ada"]), new AgentActStep("City", "setValue", ["Paris"]), new AgentActStep("Order", "submit")]);
        Assert.True(fixedNow.Ok, fixedNow.Error);
    }

    [Fact]
    public async Task Next_step_lists_the_errors_of_its_step_and_the_ends_of_the_form_are_named()
    {
        var (agent, form) = Setup(Wizard());
        Assert.Equal("this is the first step.", await Refused(agent, "previousStep"));
        var reason = await Refused(agent, "nextStep");
        Assert.Contains("\"Full name\": ", reason);
        Assert.DoesNotContain("City", reason);

        form.SetValue("name", "Ada");
        Assert.True((await agent.ActAsync([new AgentActStep("Order", "nextStep")])).Ok);
        Assert.Equal("this is the last step; use submit.", await Refused(agent, "nextStep"));
    }

    [Fact]
    public async Task An_error_on_another_step_says_so()
    {
        var (agent, _) = Setup(Wizard());
        var reason = await Refused(agent, "submit");
        Assert.Contains("\"City\" (on another step): ", reason);
        Assert.Contains("\"Full name\": ", reason);
    }

    [Fact]
    public async Task The_message_of_a_sensitive_field_stays_out()
    {
        DynamicFormSchema Schema() => new() { FormKey = "order", Title = "Order", Fields = [new() { Key = "pw", Label = "Password", Kind = FormFieldKind.Password }] };
        var (agent, form) = Setup(Schema());
        form.SetError("pw", "hunter2 is too weak", blocking: true);
        Assert.Equal("the form has errors. \"Password\": the user has to fill it in.", await Refused(agent, "submit"));

        (agent, form) = Setup(Schema(), allowSensitiveWrites: ["pw"]);
        form.SetError("pw", "hunter2 is too weak", blocking: true);
        Assert.Equal("the form has errors. \"Password\": the value is not accepted.", await Refused(agent, "submit"));
    }

    [Fact]
    public async Task A_refusal_of_the_application_gives_its_message_or_says_that_there_is_none()
    {
        var schema = new DynamicFormSchema { FormKey = "order", Title = "Order", Fields = [new() { Key = "note", Label = "Note" }], OnBeforeSubmit = (_, _) => Task.FromResult(false) };
        Assert.Equal("the application did not accept the submission, and no field has an error.", await Refused(Setup(schema).Agent, "submit"));

        var closed = new DynamicFormSchema
        {
            FormKey = "order",
            Title = "Order",
            Fields = [new() { Key = "note", Label = "Note" }],
            OnBeforeSubmit = (f, _) =>
            {
                f.SetFormError("The order is closed.");
                return Task.FromResult(false);
            },
        };
        var (agent, form) = Setup(closed);
        Assert.Equal("the form has errors. The order is closed.", await Refused(agent, "submit"));

        (agent, form) = Setup(Wizard(_ => false));
        form.SetValue("name", "Ada");
        Assert.StartsWith("the application did not let the form leave this step", await Refused(agent, "nextStep"));
    }

    [Fact]
    public async Task A_submission_that_still_runs_is_named()
    {
        var gate = new TaskCompletionSource();
        var (agent, form) = Setup(new() { FormKey = "order", Title = "Order", Fields = [new() { Key = "note", Label = "Note" }], OnSubmit = (_, _) => gate.Task });
        var running = form.SubmitAsync();
        Assert.Equal("the form is being submitted; wait until it ends.", await Refused(agent, "submit"));
        gate.SetResult();
        Assert.True(await running);
    }

    [Fact]
    public async Task A_long_list_of_errors_is_cut()
    {
        var (agent, _) = Setup(new() { FormKey = "order", Title = "Order", Fields = [.. Enumerable.Range(1, 13).Select(i => Required($"f{i}", $"F{i}"))] });
        var reason = await Refused(agent, "submit");
        Assert.EndsWith("; and 3 more.", reason);
        Assert.DoesNotContain("\"F11\"", reason);
    }
}
