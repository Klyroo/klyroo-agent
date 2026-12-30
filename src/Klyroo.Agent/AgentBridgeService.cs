using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Klyroo.Agent;

/// <summary>
/// Exposes Klyroo.Form, Klyroo.Dashboard and Klyroo.Spreadsheet controllers to an AI agent through three
/// operations: <see cref="Snapshot"/> lists what is registered, <see cref="Query"/> lists the choices of a
/// select or filter, and <see cref="ActAsync(IReadOnlyList{AgentActStep}, Func{AgentActStep, bool, Task{bool}})"/> runs named actions. Register the controllers you want to expose,
/// then call these methods from your tool handlers. The service works on the controllers, not on rendered markup,
/// so it needs no JavaScript interop and behaves the same in every render mode. It is not thread safe: use one
/// instance per user session, which is what <c>AddKlyrooAgent</c> provides.
/// </summary>
public sealed partial class AgentBridgeService
{
    /// <summary>The text that replaces the value of password and one-time-code fields in snapshots, results and observed changes.</summary>
    public const string RedactedValue = "[redacted]";

    /// <summary>The outcome of one action: whether it worked and, when it did not, why, so the model can correct itself.</summary>
    private readonly record struct StepResult(bool Ok, string? Reason = null)
    {
        public static implicit operator StepResult(bool ok) => new(ok);
        public static StepResult Fail(string reason) => new(false, reason);
    }

    /// <summary>One page of a collection and the size of the whole filtered collection.</summary>
    private sealed record RecordPage(IReadOnlyList<AgentRecord> Records, int Total);

    private sealed class BoundTarget
    {
        public required string Ref { get; init; }
        public required string Component { get; init; }
        public required string Label { get; init; }
        public required Func<AgentValue?> GetValue { get; init; }
        public required IReadOnlyList<string> Actions { get; init; }
        public required Func<IReadOnlyList<AgentChoiceItem>> GetChoices { get; init; }
        public required Func<string, IReadOnlyList<JsonElement>, Task<StepResult>> ExecuteAction { get; init; }
        public Func<bool>? IsDisabled { get; init; }
        /// <summary>In effect but not shown now, such as a field of another step. Listed only when the caller asks for off-page components.</summary>
        public Func<bool>? IsOffPage { get; init; }
        /// <summary>Not in effect: the field is hidden by a condition, a hidden container, section or tab, or a skipped step. It is neither readable nor writable.</summary>
        public Func<bool>? IsHidden { get; init; }
        public bool Sensitive { get; init; }
        /// <summary>Says why an action is refused before it runs (the value is never part of the reason), or <see langword="null"/> when it may run.</summary>
        public Func<string, string?>? RefuseAction { get; init; }
        public bool ConfirmRequired { get; init; }
        /// <summary>The actions that need confirmation even when <see cref="ConfirmRequired"/> is false.</summary>
        public IReadOnlyList<string> ConfirmActions { get; init; } = [];
        /// <summary>Pages through a named collection of records, or <see langword="null"/> when the component has none.</summary>
        public Func<AgentQueryRequest, RecordPage?>? QueryRecords { get; init; }

        public bool NeedsConfirmation(string action) => ConfirmRequired || ConfirmActions.Contains(action, StringComparer.Ordinal);
        /// <summary>The row an action step addresses, for tabular components; reported as <see cref="ObservedChange.Row"/>.</summary>
        public Func<string, IReadOnlyList<JsonElement>, string?>? RowOf { get; init; }
    }

    /// <summary>Removes the components added by one Register call.</summary>
    private sealed class Registration(List<BoundTarget> owner, List<BoundTarget> added) : IDisposable
    {
        public void Dispose()
        {
            foreach (var target in added) owner.Remove(target);
            added.Clear();
        }
    }

    // Adds the components of one Register call and returns the handle that removes them.
    private IDisposable AddTargets(List<BoundTarget> targets)
    {
        _targets.AddRange(targets);
        return new Registration(_targets, targets);
    }

    /// <summary>Creates an empty bridge with no registered components and no <see cref="AllowPolicy"/>.</summary>
    public AgentBridgeService()
    {
    }

    /// <summary>
    /// Where the bridge logs an action that threw. The text of such an exception can hold a path or a connection string, so
    /// <see cref="ActAsync(IReadOnlyList{AgentActStep}, Func{AgentActStep, bool, Task{bool}})"/> does not give it to the model: the model reads a generic message, and the exception goes here.
    /// <see langword="null"/> logs nothing.
    /// </summary>
    public ILogger? Logger { get; set; }

    /// <summary>The most steps one <see cref="ActAsync(IReadOnlyList{AgentActStep}, Func{AgentActStep, bool, Task{bool}})"/> call accepts. A longer list is refused before any step runs, so a runaway model cannot queue unbounded work.</summary>
    public const int MaxStepsPerAct = 50;

    private readonly List<BoundTarget> _targets = [];
    private readonly List<Action<ObservedChange>> _observers = [];
    private int _refCounter;

    /// <summary>
    /// The gate called before every <see cref="ActAsync(IReadOnlyList{AgentActStep}, Func{AgentActStep, bool, Task{bool}})"/> step with the step and whether it needs confirmation, because
    /// its component was registered as confirmation-required or the action is one that always is (<c>submit</c> and
    /// <c>clearFile</c> on a spreadsheet). Return <see langword="false"/> to refuse the step.
    /// </summary>
    /// <remarks>
    /// When this is <see langword="null"/> and <see cref="ActAsync(IReadOnlyList{AgentActStep}, Func{AgentActStep, bool, Task{bool}})"/> gets no <c>allow</c> argument either, steps that
    /// need confirmation are refused, and every other step runs. Set a policy to allow them, for example
    /// <c>agent.AllowPolicy = async (step, confirm) =&gt; !confirm || await AskUserAsync(step);</c>, or
    /// <c>(_, _) =&gt; Task.FromResult(true)</c> to approve everything, which is only reasonable when a person drives the agent.
    /// </remarks>
    public Func<AgentActStep, bool, Task<bool>>? AllowPolicy { get; set; }

    /// <summary>
    /// The same gate as <see cref="AllowPolicy"/>, with the cancellation token of the run, so a confirmation the policy is waiting
    /// for (a dialog the user has not answered) is cancelled when the chat turn is: when the user stops the chat or leaves the page.
    /// </summary>
    /// <remarks>
    /// It is called after <see cref="AllowPolicy"/> when both are set, and a step runs only when both allow it; set one of them.
    /// Like <see cref="AllowPolicy"/>, it counts as the policy that steps needing confirmation require. The token is the one passed to
    /// <see cref="ActAsync(IReadOnlyList{AgentActStep}, Func{AgentActStep, bool, Task{bool}}, CancellationToken)"/> or
    /// <see cref="InvokeToolAsync(string, System.Text.Json.JsonElement, Func{AgentActStep, bool, Task{bool}}, CancellationToken)"/>, which the functions
    /// of <c>Klyroo.Agent.AI</c> receive from the chat client; it is <see cref="CancellationToken.None"/> for the overloads without a token.
    /// Example: <c>agent.AllowPolicyAsync = async (step, confirm, token) =&gt; !confirm || await dialog.AskAsync(step, token);</c>.
    /// </remarks>
    public Func<AgentActStep, bool, CancellationToken, Task<bool>>? AllowPolicyAsync { get; set; }

    /// <summary>
    /// Subscribes to the changes made through <see cref="ActAsync(IReadOnlyList{AgentActStep}, Func{AgentActStep, bool, Task{bool}})"/>. The callback runs synchronously after each
    /// successful step. Changes a user makes directly in the UI are not reported. An exception thrown by the callback
    /// is logged to <see cref="Logger"/> as a warning: the step is already applied, so the run goes on and the other subscribers are still called.
    /// </summary>
    /// <param name="callback">Called with one <see cref="ObservedChange"/> per successful step.</param>
    /// <returns>A handle that removes the subscription when disposed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="callback"/> is <see langword="null"/>.</exception>
    public IDisposable Observe(Action<ObservedChange> callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        _observers.Add(callback);
        return new ObserverSubscription(_observers, callback);
    }

    /// <summary>
    /// Registers a dashboard. Each non-headless filter becomes a <c>select</c> component, and the dashboard itself
    /// accepts <c>setView</c>, <c>resetFilters</c> and <c>refresh</c>. On a filter, <c>setValue</c> replaces the
    /// selection with the given value, or with every value of a list for a multiple filter; <c>toggle</c> adds or
    /// removes one value of a multiple filter; <c>clear</c> (multiple filters only) empties the selection; and
    /// <c>reset</c> restores the default values. A value that is not one of the filter's options fails the step, and the error lists the options.
    /// </summary>
    /// <param name="dashboard">The dashboard to expose.</param>
    /// <returns>A handle that removes the dashboard's components when disposed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="dashboard"/> is <see langword="null"/>.</exception>
    public IDisposable RegisterDashboard(DashboardController dashboard)
    {
        ArgumentNullException.ThrowIfNull(dashboard);
        var added = new List<BoundTarget>();
        foreach (var filter in dashboard.Controls)
        {
            if (filter.Headless) continue;
            added.Add(new BoundTarget
            {
                Ref = NextRef(),
                Component = "select",
                Label = filter.Label,
                IsDisabled = () => !filter.Enabled,
                GetValue = () => filter.Multiple ? AgentValue.From(filter.Values) : filter.Value is { } selected ? AgentValue.From(selected) : null,
                Actions = filter.Multiple ? ["setValue", "toggle", "clear", "reset"] : ["setValue", "reset"],
                GetChoices = () => filter.Items
                    .Select(i => new AgentChoiceItem(i.Value, i.Label, filter.IsSelected(i.Value), i.Disabled))
                    .ToList(),
                ExecuteAction = (action, args) => Task.FromResult<StepResult>(action switch
                {
                    "setValue" => SetFilterSelection(filter, args.Count > 0 ? args[0] : null),
                    "toggle" => ToggleFilterValue(filter, args.Count > 0 && args[0].ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined) ? AgentArgs.ScalarText(args[0]) : null),
                    "clear" => SetFilterValues(filter, []),
                    "reset" => ResetFilter(filter),
                    _ => false,
                }),
            });
        }

        added.Add(new BoundTarget
        {
            Ref = NextRef(),
            Component = "dashboard",
            Label = dashboard.Key,
            GetValue = () => AgentValue.From(dashboard.CurrentView ?? "default"),
            Actions = ["setView", "resetFilters", "refresh"],
            GetChoices = () => dashboard.Views
                .Select(v => new AgentChoiceItem(v.Key, v.Label, Selected: dashboard.CurrentView == v.Key))
                .ToList(),
            ExecuteAction = async (action, args) =>
            {
                switch (action)
                {
                    case "setView":
                        {
                            var key = AgentArgs.Text(args, 0);
                            if (string.IsNullOrEmpty(key)) return StepResult.Fail("give the key of the view.");
                            var wanted = dashboard.Views.FirstOrDefault(v => string.Equals(v.Key, key, StringComparison.Ordinal));
                            if (wanted is null) return StepResult.Fail($"\"{key}\" is not an enabled view. Use query on the dashboard to list them.");
                            dashboard.CurrentView = key;
                            // The controller decides what can become current, so the result is read back instead of assumed.
                            return string.Equals(dashboard.CurrentView, key, StringComparison.Ordinal)
                                ? true
                                : StepResult.Fail($"the view \"{key}\" could not be selected.");
                        }
                    case "resetFilters":
                        dashboard.ResetFilters();
                        return true;
                    case "refresh":
                        await dashboard.RefreshAsync();
                        return true;
                    default:
                        return false;
                }
            },
        });
        return AddTargets(added);
    }

    private static bool ResetFilter(DashboardFilterControl filter)
    {
        filter.Reset();
        return true;
    }

    // Why a value cannot be selected, or null when it can. The model gets the options in the answer, so it can correct itself without another call.
    private static string? RefuseOption(DashboardFilterControl filter, string? value)
    {
        const int shown = 20;
        var option = filter.Items.FirstOrDefault(i => string.Equals(i.Value, value, StringComparison.Ordinal));
        if (option is not null) return option.Disabled ? $"the option \"{value}\" is disabled." : null;
        var open = filter.Items.Where(i => !i.Disabled).ToList();
        if (open.Count == 0) return $"\"{value}\" cannot be selected: the filter has no option to choose from.";
        var names = open.Take(shown).Select(i => string.Equals(i.Value, i.Label, StringComparison.Ordinal) ? $"\"{i.Value}\"" : $"\"{i.Value}\" ({i.Label})");
        var more = open.Count > shown ? $", and {(open.Count - shown).ToString(CultureInfo.InvariantCulture)} more. Use query on the filter to list them." : ".";
        return $"\"{value}\" is not one of the options: {string.Join(", ", names)}{more}";
    }

    // setValue: a string replaces the selection with that value; a list (multiple filters) replaces it with the list.
    private static StepResult SetFilterSelection(DashboardFilterControl filter, JsonElement? arg)
    {
        IReadOnlyList<string> wanted = arg switch
        {
            null => [],
            { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined } => [],
            { ValueKind: JsonValueKind.Array } list => list.EnumerateArray().Select(AgentArgs.ScalarText).ToList(),
            { } scalar => [AgentArgs.ScalarText(scalar)],
        };
        if (wanted.Count == 0) return StepResult.Fail($"give the value of an option. Use {(filter.Multiple ? "clear to empty the filter, or reset" : "reset")} to restore the default selection.");
        if (filter.Multiple) return SetFilterValues(filter, wanted);
        if (wanted.Count != 1) return StepResult.Fail($"the filter takes one value, and {wanted.Count.ToString(CultureInfo.InvariantCulture)} were given.");
        if (RefuseOption(filter, wanted[0]) is { } reason) return StepResult.Fail(reason);
        filter.Value = wanted[0];
        return string.Equals(filter.Value, wanted[0], StringComparison.Ordinal) ? true : NotKept;
    }

    // Brings a multiple filter to exactly `wanted`, through Toggle so the filter's own rules apply. Fails without
    // changing anything when a value is unknown or the list exceeds Max.
    private static StepResult SetFilterValues(DashboardFilterControl filter, IReadOnlyList<string> wanted)
    {
        var distinct = wanted.Distinct(StringComparer.Ordinal).ToList();
        foreach (var value in distinct)
        {
            if (RefuseOption(filter, value) is { } reason) return StepResult.Fail(reason);
        }
        if (filter.Max is { } max && distinct.Count > max)
        {
            return StepResult.Fail($"the filter takes at most {CountOf(max)}, and {distinct.Count.ToString(CultureInfo.InvariantCulture)} were given.");
        }
        foreach (var value in filter.Values.Where(v => !distinct.Contains(v, StringComparer.Ordinal)).ToList())
        {
            filter.Toggle(value);
        }
        foreach (var value in distinct.Where(v => !filter.IsSelected(v)))
        {
            filter.Toggle(value);
        }
        return filter.Values.Count == distinct.Count && distinct.All(filter.IsSelected) ? true : NotKept;
    }

    // toggle: adds or removes one value of a multiple filter. Fails when the value is unknown or Max blocks the add.
    private static StepResult ToggleFilterValue(DashboardFilterControl filter, string? value)
    {
        if (value is null) return StepResult.Fail("give the value of the option to add or remove.");
        if (RefuseOption(filter, value) is { } reason) return StepResult.Fail(reason);
        var wasSelected = filter.IsSelected(value);
        if (!wasSelected && filter.Max is { } max && filter.Values.Count >= max)
        {
            return StepResult.Fail($"the filter takes at most {CountOf(max)} and has that many: remove one first, or use setValue with the whole list.");
        }
        filter.Toggle(value);
        return filter.IsSelected(value) != wasSelected ? true : NotKept;
    }

    private static string CountOf(int values) => values == 1 ? "one value" : $"{values.ToString(CultureInfo.InvariantCulture)} values";

    // The application can change a filter in reaction to a change, so the result is read back instead of assumed.
    private static StepResult NotKept => StepResult.Fail("the application did not keep the value.");

    /// <summary>Lists the registered components in registration order, with their current value and available actions. At most 100 are returned.</summary>
    /// <param name="includeOffPage">When <see langword="false"/>, components that are not rendered, such as conditional form fields whose condition is false, are left out.</param>
    /// <returns>One <see cref="AgentComponentSnapshot"/> per component.</returns>
    public IReadOnlyList<AgentComponentSnapshot> Snapshot(bool includeOffPage = true) => SnapshotWithTotal(includeOffPage, out _);

    // The snapshot and how many components it would hold without its limit, which the snapshot tool reports.
    private List<AgentComponentSnapshot> SnapshotWithTotal(bool includeOffPage, out int total)
    {
        var results = new List<AgentComponentSnapshot>();
        total = 0;
        foreach (var t in _targets)
        {
            if (t.IsHidden?.Invoke() == true) continue;
            var offPage = t.IsOffPage?.Invoke() ?? false;
            if (!includeOffPage && offPage) continue;
            total++;
            if (results.Count >= 100) continue;
            var val = ValueOf(t);
            results.Add(new AgentComponentSnapshot(
                t.Ref,
                t.Component,
                t.Label,
                val,
                t.Actions,
                Disabled: t.IsDisabled?.Invoke() ?? false,
                OffPage: offPage,
                ConfirmRequired: t.ConfirmRequired,
                ConfirmActions: t.ConfirmActions));
        }
        return results;
    }

    /// <summary>
    /// Finds components by label, kind or choice text, or lists the choices of one component, without opening any
    /// popup. Matching ignores case and accents.
    /// </summary>
    /// <param name="request">The filters, or <see langword="null"/> to match every component.</param>
    /// <returns>The matching components, each with at most 50 matching choices.</returns>
    public IReadOnlyList<AgentQueryMatch> Query(AgentQueryRequest? request = null)
    {
        var req = request ?? new AgentQueryRequest();
        var normWithin = Normalize(req.Within);
        var normText = Normalize(req.Text);
        var normKind = Normalize(req.Kind);

        if (!string.IsNullOrEmpty(normWithin))
        {
            var target = Resolve(req.Within!).FirstOrDefault();
            if (target is null || IsUnreachable(target)) return [];

            if (!string.IsNullOrWhiteSpace(req.Collection))
            {
                var page = target.QueryRecords?.Invoke(req) ?? new RecordPage([], 0);
                return
                [
                    new AgentQueryMatch(target.Ref, target.Component, target.Label, [], 0, page.Records, page.Total, Math.Max(0, req.Offset)),
                ];
            }

            var allChoices = target.GetChoices();
            var filtered = string.IsNullOrEmpty(normText)
                ? allChoices
                : allChoices.Where(c => Normalize(c.Label).Contains(normText, StringComparison.Ordinal)
                                        || Normalize(c.Value).Contains(normText, StringComparison.Ordinal)).ToList();
            return
            [
                new AgentQueryMatch(
                    target.Ref,
                    target.Component,
                    target.Label,
                    filtered.Take(50).ToList(),
                    Math.Max(0, filtered.Count - 50))
            ];
        }

        var matches = new List<AgentQueryMatch>();
        foreach (var t in _targets)
        {
            if (IsUnreachable(t)) continue;
            if (!string.IsNullOrEmpty(normKind) && Normalize(t.Component) != normKind) continue;
            var choices = t.GetChoices();
            var matchedChoices = string.IsNullOrEmpty(normText)
                ? choices
                : choices.Where(c => Normalize(c.Label).Contains(normText, StringComparison.Ordinal)
                                     || Normalize(c.Value).Contains(normText, StringComparison.Ordinal)).ToList();
            var labelMatch = string.IsNullOrEmpty(normText) || Normalize(t.Label).Contains(normText, StringComparison.Ordinal);
            if (labelMatch || matchedChoices.Count > 0)
            {
                matches.Add(new AgentQueryMatch(
                    t.Ref,
                    t.Component,
                    t.Label,
                    matchedChoices.Take(50).ToList(),
                    Math.Max(0, matchedChoices.Count - 50)));
            }
        }
        return matches;
    }

    /// <summary>
    /// Runs the steps in order. A step is resolved by reference or by label (case and accent insensitive), then
    /// checked for existence, ambiguity, disabled state, visibility (a component that is not displayed, such as a
    /// conditional field whose condition is false, is refused), supported action and the component's own refusals (a write to
    /// a sensitive form field that was not opted in, a write to a field of another step), then passed to
    /// <see cref="AllowPolicy"/> and <paramref name="allow"/>. The first failing step stops the run; steps that
    /// already ran are not rolled back. Each successful step raises one <see cref="ObservedChange"/>. Failures,
    /// including an exception thrown while the action runs, are reported in <see cref="AgentActResult.Error"/>
    /// rather than thrown; the text of such an exception goes to <see cref="Logger"/>, never to the model.
    /// </summary>
    /// <param name="steps">The steps to run, at most <see cref="MaxStepsPerAct"/>; more fail the call before any step runs.</param>
    /// <param name="allow">An extra gate for this call only, called with the same arguments before <see cref="AllowPolicy"/>, so a refusal here never prompts whoever <see cref="AllowPolicy"/> asks. It also counts as a policy for steps that need confirmation.</param>
    /// <returns>The outcome of the run.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="steps"/> is <see langword="null"/>.</exception>
    public Task<AgentActResult> ActAsync(
        IReadOnlyList<AgentActStep> steps,
        Func<AgentActStep, bool, Task<bool>>? allow = null) => ActAsync(steps, allow, CancellationToken.None);

    /// <summary>
    /// Runs the steps in order, like <see cref="ActAsync(IReadOnlyList{AgentActStep}, Func{AgentActStep, bool, Task{bool}})"/>, and stops when
    /// <paramref name="cancellationToken"/> is cancelled, for example because the user stopped the chat or left the page. The token is checked
    /// before each step and again after the policies answered, right before the action runs, so an approval that arrives after the
    /// cancellation runs nothing.
    /// </summary>
    /// <param name="steps">The steps to run, at most <see cref="MaxStepsPerAct"/>; more fail the call before any step runs.</param>
    /// <param name="allow">An extra gate for this call only, called before <see cref="AllowPolicy"/>; see the other overload.</param>
    /// <param name="cancellationToken">Stops the run at the next step. The steps that already ran are not rolled back.</param>
    /// <returns>The outcome of the run.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="steps"/> is <see langword="null"/>.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled before the run ended.</exception>
    public async Task<AgentActResult> ActAsync(
        IReadOnlyList<AgentActStep> steps,
        Func<AgentActStep, bool, Task<bool>>? allow,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(steps);
        var outcomes = new List<AgentActStepOutcome>();
        var values = new Dictionary<string, AgentValue?>(StringComparer.Ordinal);
        if (steps.Count > MaxStepsPerAct)
        {
            return new AgentActResult(false, outcomes, values, $"Too many steps: {steps.Count} given, at most {MaxStepsPerAct} per call. Nothing ran; send fewer steps.");
        }

        for (var i = 0; i < steps.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var step = steps[i];
            if (string.IsNullOrWhiteSpace(step.Ref))
            {
                // An empty label would otherwise match a component that has none.
                return new AgentActResult(false, outcomes, values, $"Step {i + 1}: a step needs a ref or a label; take one from the snapshot.");
            }
            var matches = Resolve(step.Ref);

            if (matches.Count == 0)
            {
                return new AgentActResult(false, outcomes, values, $"Step {i + 1}: component \"{step.Ref}\" not found.");
            }
            if (matches.Count > 1)
            {
                var refs = string.Join(", ", matches.Select(m => m.Ref));
                return new AgentActResult(false, outcomes, values, $"Step {i + 1}: ambiguous label \"{step.Ref}\" matched {matches.Count} components ({refs}). Use a specific ref.");
            }

            var target = matches[0];
            if (target.IsDisabled?.Invoke() == true)
            {
                return new AgentActResult(false, outcomes, values, $"Step {i + 1}: component \"{target.Label}\" ({target.Ref}) is disabled.");
            }
            if (target.IsHidden?.Invoke() == true)
            {
                return new AgentActResult(false, outcomes, values, $"Step {i + 1}: component \"{target.Label}\" ({target.Ref}) is not displayed right now.");
            }
            if (!target.Actions.Contains(step.Action, StringComparer.Ordinal))
            {
                return new AgentActResult(false, outcomes, values, $"Step {i + 1}: action \"{step.Action}\" is not supported by \"{target.Label}\" ({target.Ref}).");
            }

            // Before the policy: a person must not be asked about a step that is going to be refused anyway.
            var refusal = target.RefuseAction?.Invoke(step.Action);
            if (refusal is not null)
            {
                return new AgentActResult(false, outcomes, values, $"Step {i + 1}: action \"{step.Action}\" on \"{target.Label}\" ({target.Ref}) was refused: {refusal}");
            }

            var needsConfirmation = target.NeedsConfirmation(step.Action);
            if (needsConfirmation && AllowPolicy is null && AllowPolicyAsync is null && allow is null)
            {
                return new AgentActResult(false, outcomes, values, $"Step {i + 1}: action \"{step.Action}\" on \"{target.Label}\" needs confirmation and no AllowPolicy is set.");
            }
            // The per-call gate runs first: it is the cheap veto of the host (act refuses confirmation steps there), and
            // AllowPolicy may ask a person, who must not be asked about a step that is going to be refused anyway.
            if (allow is not null && !await allow(step, needsConfirmation))
            {
                return new AgentActResult(false, outcomes, values, $"Step {i + 1}: action \"{step.Action}\" on \"{target.Label}\" was refused by caller policy.");
            }
            if (AllowPolicy is not null && !await AllowPolicy(step, needsConfirmation))
            {
                return new AgentActResult(false, outcomes, values, $"Step {i + 1}: action \"{step.Action}\" on \"{target.Label}\" was refused by policy.");
            }
            if (AllowPolicyAsync is not null && !await AllowPolicyAsync(step, needsConfirmation, cancellationToken))
            {
                return new AgentActResult(false, outcomes, values, $"Step {i + 1}: action \"{step.Action}\" on \"{target.Label}\" was refused by policy.");
            }

            var stepArgs = new List<JsonElement>();
            foreach (var arg in step.Args ?? [])
            {
                var json = arg.Json;
                if (AgentArgs.ContainsObject(json))
                {
                    return new AgentActResult(false, outcomes, values, $"Step {i + 1}: action \"{step.Action}\" on \"{target.Label}\" was rejected: An object is not a valid value.");
                }
                stepArgs.Add(json);
            }

            // A policy may have waited for a person: nothing runs once the caller gave up.
            cancellationToken.ThrowIfCancellationRequested();
            var previousValue = ValueOf(target);
            StepResult result;
            try
            {
                result = await target.ExecuteAction(step.Action, stepArgs);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Failures are values: a step that throws (a controller hook, a bad argument) fails the run. The text of
                // the exception stays with the host: it can hold a path, a query or a connection string.
                AgentLog.ActionFailed(Logger ?? NullLogger.Instance, target.Ref, step.Action, ex);
                values[target.Ref] = ValueOf(target);
                return new AgentActResult(false, outcomes, values, $"Step {i + 1}: action \"{step.Action}\" on \"{target.Label}\" failed: the application reported an error.");
            }
            var currentValue = ValueOf(target);
            values[target.Ref] = currentValue;

            if (!result.Ok)
            {
                var why = result.Reason is null ? "returned false" : $"was rejected: {result.Reason}";
                return new AgentActResult(false, outcomes, values, $"Step {i + 1}: action \"{step.Action}\" on \"{target.Label}\" {why}{(why[^1] is '.' or '!' or '?' ? "" : ".")}");
            }

            outcomes.Add(new AgentActStepOutcome(target.Ref, step.Action, true, currentValue));
            EmitObservedChange(new ObservedChange(
                target.Component,
                target.Ref,
                target.Label,
                "value",
                previousValue,
                currentValue,
                step.Action,
                AgentChangeSource.Agent,
                target.RowOf?.Invoke(step.Action, stepArgs)));
        }

        return new AgentActResult(true, outcomes, values);
    }

    /// <summary>
    /// The components a step or a <c>within</c> names, by the one rule <see cref="ActAsync(IReadOnlyList{AgentActStep}, Func{AgentActStep, bool, Task{bool}}, CancellationToken)"/>
    /// and <see cref="Query"/> share: an exact ref (case-sensitive, as refs are written by the bridge) wins; otherwise every
    /// component whose label matches, ignoring case and accents, and among them only the shown ones when some are shown, so a field
    /// in a closed group does not make the label of a shown one ambiguous.
    /// </summary>
    private List<BoundTarget> Resolve(string reference)
    {
        var byRef = _targets.Where(t => string.Equals(t.Ref, reference, StringComparison.Ordinal)).ToList();
        if (byRef.Count == 1) return byRef;
        var normalized = Normalize(reference);
        var byLabel = _targets.Where(t => Normalize(t.Label) == normalized).ToList();
        var shown = byLabel.Where(t => t.IsHidden?.Invoke() != true).ToList();
        return shown.Count > 0 ? shown : byLabel;
    }

    // A sensitive component never reports its value.
    private static AgentValue? ValueOf(BoundTarget target) => target.Sensitive ? AgentValue.From(RedactedValue) : target.GetValue();

    // Query has no includeOffPage flag, so it only describes components that are in effect and shown.
    private static bool IsUnreachable(BoundTarget t) => t.IsHidden?.Invoke() == true || t.IsOffPage?.Invoke() == true;

    private void EmitObservedChange(ObservedChange change)
    {
        foreach (var obs in _observers.ToList())
        {
            try
            {
                obs(change);
            }
            catch (Exception ex)
            {
                // The step is already applied: a failing subscriber must not abort the run or starve the others, but it must not go unseen.
                AgentLog.ObserverFailed(Logger ?? NullLogger.Instance, change.Ref, change.Reason, ex);
            }
        }
    }

    private string NextRef() => $"c{++_refCounter}";

    internal static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var formD = text.Trim().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(formD.Length);
        var prevSpace = false;
        foreach (var ch in formD)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsWhiteSpace(ch))
            {
                if (!prevSpace && sb.Length > 0)
                {
                    sb.Append(' ');
                    prevSpace = true;
                }
            }
            else
            {
                sb.Append(char.ToLowerInvariant(ch));
                prevSpace = false;
            }
        }
        return sb.ToString().Trim();
    }

    private sealed class ObserverSubscription(List<Action<ObservedChange>> list, Action<ObservedChange> callback) : IDisposable
    {
        public void Dispose() => list.Remove(callback);
    }
}
