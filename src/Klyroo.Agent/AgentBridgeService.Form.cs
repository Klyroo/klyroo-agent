using System.Buffers;
using System.Globalization;
using System.Text.Json;

namespace Klyroo.Agent;

public sealed partial class AgentBridgeService
{
    /// <summary>
    /// Registers every stateful field of a form, plus the form itself. <paramref name="form"/> is the form seen through
    /// <see cref="IFormRuntime"/>, so a typed <c>FormController&lt;TModel&gt;</c> and a <c>DynamicFormController</c> are exposed the same
    /// way. Fields become <c>input</c>, <c>select</c>, <c>checkbox</c> or <c>number</c> components; the form accepts
    /// <c>submit</c>, <c>reset</c> and, for stepped forms, <c>nextStep</c> and <c>previousStep</c>. Password and
    /// one-time-code fields (any <see cref="IFormFieldAccess.Sensitive"/> field) are never readable, and ActAsync refuses every
    /// write to them unless <paramref name="allowSensitiveWrites"/> names the field. Hidden inputs are never exposed. A field that is not in effect, because
    /// of its condition, a hidden container, section or tab, or a skipped step (<see cref="IFormFieldAccess.IsHidden"/>),
    /// is left out of <see cref="Snapshot"/> and <see cref="Query"/> and refuses every step. A field that is disabled
    /// refuses every step too, because the form itself would write to it. A field of another step that is in effect
    /// is listed only when <see cref="Snapshot"/> is asked for off-page components, and refuses every write too: the model moves
    /// to the step with <c>nextStep</c>, which validates the current step like a user would, then writes.
    /// Registering the same form twice creates duplicate labels, which <see cref="ActAsync(IReadOnlyList{AgentActStep}, Func{AgentActStep, bool, Task{bool}})"/> rejects as ambiguous.
    /// </summary>
    /// <param name="form">The form to expose: a <c>FormController&lt;TModel&gt;</c> or a <c>DynamicFormController</c>.</param>
    /// <param name="confirmSubmit">
    /// Marks <c>submit</c> and <c>reset</c> (which sends the form, or throws away what was typed) as confirmation-required:
    /// they are passed to <see cref="AllowPolicy"/> with the flag set, and refused when no policy is set. Moving between
    /// steps never needs confirmation. It is <see langword="true"/> by default, so a form is not submitted by an agent
    /// until a policy approves it; pass <see langword="false"/> to let an agent submit freely.
    /// </param>
    /// <param name="allowSensitiveWrites">
    /// The <see cref="IFormFieldAccess.Key"/> of the sensitive fields the model may write (compared case-sensitively), for
    /// this form only. By default the model can neither read nor write a sensitive field. The opt-in allows writes only:
    /// the value stays redacted in snapshots, results and observed changes. A key that names no sensitive field of the form is ignored.
    /// </param>
    /// <returns>A handle that removes the form's components when disposed, for example when the form closes.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="form"/> is <see langword="null"/>.</exception>
    public IDisposable RegisterForm(IFormRuntime form, bool confirmSubmit = true, IReadOnlyCollection<string>? allowSensitiveWrites = null)
    {
        ArgumentNullException.ThrowIfNull(form);
        var added = new List<BoundTarget>();
        foreach (var field in form.Fields)
        {
            var isPassword = field.Sensitive;
            var mayWriteSensitive = allowSensitiveWrites?.Contains(field.Key, StringComparer.Ordinal) == true;
            var componentKind = field.Kind switch
            {
                FormFieldKind.Select or FormFieldKind.AutoComplete or FormFieldKind.Radio => "select",
                FormFieldKind.Checkbox or FormFieldKind.Switch => "checkbox",
                FormFieldKind.Number or FormFieldKind.Slider => "number",
                _ => "input",
            };
            var actions = componentKind switch
            {
                "select" => new[] { "setValue", "clear", "reset" },
                "checkbox" => new[] { "toggle", "setValue", "clear", "reset" },
                _ => new[] { "setValue", "clear", "reset" },
            };

            added.Add(new BoundTarget
            {
                Ref = NextRef(),
                Component = componentKind,
                Label = field.Label,
                Sensitive = isPassword,
                // The form writes to a disabled field when asked, so the refusal is the bridge's.
                IsDisabled = () => field.IsDisabled,
                IsHidden = () => field.IsHidden,
                IsOffPage = () => field.IsOffPage,
                RefuseAction = _ =>
                    isPassword && !mayWriteSensitive
                        ? "the field is sensitive and the application does not let the AI model change it."
                        : field.IsOffPage
                            ? "the field belongs to another step of the form; move there with the form's nextStep action, which validates the current step like a user, then write it."
                            : null,
                GetValue = () => isPassword ? AgentValue.From(RedactedValue) : ReadValue(field),
                Actions = actions,
                GetChoices = () =>
                {
                    var current = ReadValue(field);
                    return field.Options
                        .Select(o => new AgentChoiceItem(o.Value, o.Label, Selected: IsChosen(current, o.Value), Disabled: o.Disabled))
                        .ToList();
                },
                ExecuteAction = (action, args) =>
                {
                    switch (action)
                    {
                        case "setValue":
                            // The codec of the field reads the JSON and checks it against the type of the value, or says why not.
                            return Task.FromResult(ToStepResult(field.TrySet(args.Count > 0 ? args[0] : default)));
                        case "clear":
                            return Task.FromResult(ToStepResult(field.Clear()));
                        case "toggle":
                            return Task.FromResult(ToStepResult(field.Toggle()));
                        case "reset":
                            field.Reset();
                            return Task.FromResult<StepResult>(true);
                        default:
                            return Task.FromResult<StepResult>(false);
                    }
                },
            });
        }

        // Also register the form root for submit / reset / nextStep / previousStep
        added.Add(new BoundTarget
        {
            Ref = NextRef(),
            Component = "form",
            Label = form.Title ?? form.FormKey,
            ConfirmActions = confirmSubmit ? ["submit", "reset"] : [],
            GetValue = () => AgentValue.From(form.IsDirty ? "dirty" : "clean"),
            Actions = form.IsStepped ? ["submit", "reset", "nextStep", "previousStep"] : ["submit", "reset"],
            GetChoices = () => [],
            ExecuteAction = async (action, _) =>
            {
                switch (action)
                {
                    case "submit":
                        return await SubmitAsync(form, allowSensitiveWrites);
                    case "reset":
                        form.Reset();
                        return true;
                    case "nextStep":
                        return await NextStepAsync(form, allowSensitiveWrites);
                    case "previousStep":
                        return await PreviousStepAsync(form);
                    default:
                        return false;
                }
            },
        });
        return AddTargets(added);
    }

    private const string Submitting = "the form is being submitted; wait until it ends.";

    private static async Task<StepResult> SubmitAsync(IFormRuntime form, IReadOnlyCollection<string>? writable)
    {
        if (form.IsSubmitting) return StepResult.Fail(Submitting);
        if (await form.SubmitAsync()) return true;
        return StepResult.Fail(ErrorsOf(form, writable) ?? "the application did not accept the submission, and no field has an error.");
    }

    private static async Task<StepResult> NextStepAsync(IFormRuntime form, IReadOnlyCollection<string>? writable)
    {
        if (form.IsSubmitting) return StepResult.Fail(Submitting);
        if (form.IsLastStep) return StepResult.Fail("this is the last step; use submit.");
        if (await form.NextStepAsync()) return true;
        return StepResult.Fail(ErrorsOf(form, writable) ?? "the application did not let the form leave this step, or no later step applies, and no field has an error.");
    }

    private static async Task<StepResult> PreviousStepAsync(IFormRuntime form)
    {
        if (form.IsSubmitting) return StepResult.Fail(Submitting);
        if (form.IsFirstStep) return StepResult.Fail("this is the first step.");
        return await form.PreviousStepAsync() ? true : StepResult.Fail("the application did not let the form go back, or no earlier step applies.");
    }

    // The errors a person would see on the form, or null when it shows none. The message of a sensitive field stays out: it could repeat what was typed.
    private static string? ErrorsOf(IFormRuntime form, IReadOnlyCollection<string>? writable)
    {
        const int shown = 10;
        var entries = form.GetErrorEntries();
        if (entries.Count == 0) return null;
        var fields = form.Fields.ToLookup(f => f.Key, StringComparer.Ordinal);
        var texts = entries.Take(shown).Select(entry =>
        {
            var message = entry.Message.Trim().TrimEnd('.');
            if (entry.FieldKey is not { } key) return message;
            var field = fields[key].FirstOrDefault();
            if (field?.Sensitive == true) message = writable?.Contains(key, StringComparer.Ordinal) == true ? "the value is not accepted" : "the user has to fill it in";
            var cell = entry.RowIndex is { } row ? $" row {(row + 1).ToString(CultureInfo.InvariantCulture)}, {entry.ChildKey}" : "";
            var step = field?.IsOffPage == true ? " (on another step)" : "";
            return $"\"{field?.Label ?? key}\"{cell}{step}: {message}";
        });
        var more = entries.Count > shown ? $"; and {(entries.Count - shown).ToString(CultureInfo.InvariantCulture)} more" : "";
        return $"the form has errors. {string.Join("; ", texts)}{more}.";
    }

    private static StepResult ToStepResult(FormWriteResult result) =>
        result.Ok ? true : StepResult.Fail(result.Error ?? "the value does not fit the field.");

    // The value of a field as the JSON the form writes for it (a sensitive field writes null).
    private static AgentValue? ReadValue(IFormFieldAccess field)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            field.WriteValue(writer);
        }
        using var document = JsonDocument.Parse(buffer.WrittenMemory);
        return AgentValue.FromJson(document.RootElement);
    }

    // An option is chosen when the value is that text, or a list that holds it.
    private static bool IsChosen(AgentValue? current, string option) => current switch
    {
        AgentTextValue text => string.Equals(text.Text, option, StringComparison.Ordinal),
        AgentNumberValue number => string.Equals(number.Text, option, StringComparison.Ordinal),
        AgentBooleanValue flag => string.Equals(flag.Flag ? "true" : "false", option, StringComparison.Ordinal),
        AgentListValue list => list.Items.Any(i => IsChosen(i, option)),
        _ => false,
    };
}
