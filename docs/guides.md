# Guides

Task-oriented recipes. Each one assumes the bridge is registered as shown in [Getting started](getting-started.md).
Samples use `agent` for an `AgentBridgeService` and `form` for a `FormController<TModel>` (or a `DynamicFormController`) that is already registered.

- [Require approval before consequential actions](#require-approval-before-consequential-actions)
- [Drive a multi-step wizard](#drive-a-multi-step-wizard)
- [Control a dashboard](#control-a-dashboard)
- [Import a spreadsheet through the agent](#import-a-spreadsheet-through-the-agent)
- [Expose the operations as LLM tools](#expose-the-operations-as-llm-tools)
- [Use the bridge with Microsoft.Extensions.AI](#use-the-bridge-with-microsoftextensionsai)
- [Add an in-page chat in the same Blazor circuit](#add-an-in-page-chat-in-the-same-blazor-circuit) (or use [KlyAgentChat](chat.md))
- [Log what the agent changed](#log-what-the-agent-changed)
- [Use the browser runtime and WebMCP](#use-the-browser-runtime-and-webmcp)
- [Keep an undo history](#keep-an-undo-history)
- [Test your integration](#test-your-integration)

## Require approval before consequential actions

Goal: let an agent fill a form but not submit it without a human decision.

Forms are registered with `confirmSubmit: true` by default (pass `false` to opt out), so set an `AllowPolicy`. The
policy runs before every step and receives the step and whether its target was flagged:

```csharp
var approved = false; // set to true when the user clicks "Approve" in your UI

agent.AllowPolicy = (step, confirmRequired) => Task.FromResult(!confirmRequired || approved);
agent.RegisterForm(form, confirmSubmit: true);

var result = await agent.ActAsync([new AgentActStep("Project settings", "submit")]);
// result.Ok is false, result.Error: Step 1: action "submit" on "Project settings" was refused by policy.
```

With no `AllowPolicy` and no `allow` argument, a flagged step is refused (`needs confirmation and no AllowPolicy is
set`) and every other step runs, so a missing policy fails closed. Earlier previews ran flagged steps without a policy;
to keep that behavior, set `agent.AllowPolicy = (_, _) => Task.FromResult(true)`, which is only reasonable when a person
drives the agent. The flag is set on the form component, so it also covers `reset`, `nextStep` and `previousStep`, not
only `submit`. A spreadsheet `submit` and `clearFile` are flagged by the bridge itself, whatever you register.

For a decision that belongs to one call, such as a request that carries its own user, pass a callback to
`ActAsync`. It runs before `AllowPolicy` (a step it refuses never prompts whoever `AllowPolicy` asks), both must return `true`, and passing it counts as having a policy for flagged steps:

```csharp
var result = await agent.ActAsync(
    steps,
    allow: (step, confirmRequired) => Task.FromResult(!confirmRequired || userConfirmedThisRequest));
```

## Drive a multi-step wizard

Goal: let an agent fill a stepped form and move between its steps.

A form built from `Steps` exposes `nextStep` and `previousStep` on the form component. Fields of the current step
are listed; fields of another step that is in effect appear only with `Snapshot(includeOffPage: true)`, flagged `OffPage`,
and refuse every write (`setValue`, `toggle`, `clear`, `reset`) with a reason that points to `nextStep`. The agent fills the
current step, calls `nextStep`, which validates the step like a user pressing Next, and then writes the fields of the next one.
A field that is not in effect, because its `VisibleWhen` condition is false (`Condition` on a dynamic schema), its container or tab is hidden, or its step is skipped, is
absent and refuses every step, a disabled field refuses every step too, and hidden inputs are never exposed.

```csharp
var schema = FormSchema.For<Onboarding>(s =>
{
    s.FormKey = "onboarding";
    s.Title = "Onboarding";
    s.Step("account", "Account", st => st.Field(o => o.Org, f => f.Label("Organization")));
    s.Step("confirm", "Confirm", st => st.Field(o => o.Accepted, f => f.Label("Accepted")));
});
var wizard = new FormController<Onboarding>(schema, new Onboarding());
agent.RegisterForm(wizard);

var result = await agent.ActAsync(
[
    new AgentActStep("Organization", "setValue", ["Klyroo"]),
    new AgentActStep("Onboarding", "nextStep"),
    new AgentActStep("Accepted", "toggle"),
    new AgentActStep("Onboarding", "submit"),
]);

public sealed class Onboarding
{
    public string Org { get; set; } = "";

    public bool Accepted { get; set; }
}
```

When the form refuses `nextStep` or `submit`, for example because a required field is empty, the step fails and the run
stops, so check `result.Error` instead of assuming progress. The error lists the fields to correct with the messages a
person sees: `the form has errors. "Organization": This field is required.` The message of a sensitive field is left
out, and the model is told that the user has to fill it in.
Use `agent.Snapshot(includeOffPage: false)` to show an agent only the fields that are rendered.

## Control a dashboard

Goal: let an agent change a dashboard filter and view, and refresh it.

Each filter that is not headless becomes a `select` component. The dashboard itself accepts `setView`,
`resetFilters` and `refresh`:

```csharp
using Klyroo.Dashboard;

var dashboard = new DashboardController("revenue");
dashboard.AddView("overview", "Overview");
dashboard.AddView("cohorts", "Cohorts");
dashboard.AddFilter(new DashboardFilterControl(
    "region",
    "Sales region",
    items: [new DashboardOption("eu", "Europe"), new DashboardOption("us", "United States")],
    defaultValues: ["eu"]));
agent.RegisterDashboard(dashboard);

await agent.ActAsync(
[
    new AgentActStep("Sales region", "setValue", ["us"]),
    new AgentActStep("revenue", "setView", ["cohorts"]),
    new AgentActStep("revenue", "refresh"),
]);
```

On a filter, `setValue` replaces the selection: with one value, or with every value of a list
(`["emea", "amer"]`) on a multiple filter. A multiple filter also accepts `toggle`, which adds or removes one value,
and `clear`, which empties the selection; `reset` restores the defaults. A value that is not an option, or a
selection larger than the filter's `Max`, fails the step without changing anything. The error says why and lists the
options, so a model can correct itself: `"mars" is not one of the options: "eu" (Europe), "us" (United States).`
Past 20 options it gives the first 20 and points to `query`. The dashboard is addressed by its key (`revenue`), not by
a title.

## Import a spreadsheet through the agent

Goal: let an agent map columns, answer unknown values, fix cells and submit an import that a user already loaded.

The agent cannot load a file. Load it in your code and register the importer:

```csharp
using Klyroo.Spreadsheet;

var importer = new SpreadsheetImporter<Contact>(SpreadsheetSchema.For<Contact>(s =>
{
    s.Key = "contacts-import";
    s.OnSubmit = rows => Task.FromResult<IReadOnlyList<SpreadsheetRejectedRow>?>([]);
    s.Column(r => r.Name, c => c.Key("name").Label("Name").Required());
    s.Column(r => r.Team, c => c.Key("team").Label("Team")
        .Options([new SpreadsheetOption<string?>("eng", "Engineering"), new SpreadsheetOption<string?>("ops", "Operations")]));
}));
importer.LoadText("Full name;Team\nAlice;Engineering\nBob;Devops", "contacts.csv");
agent.RegisterSpreadsheet(importer);
agent.AllowPolicy = async (step, confirm) => !confirm || await AskUserAsync(step); // submit and clearFile need confirmation

public sealed class Contact
{
    public string? Name { get; set; }

    public string? Team { get; set; }
}
```

The agent addresses a column by its key or its label. The key of a typed column is the name of the property (`Name`)
unless you call `Key("name")`, as above; the `cells` of a row record and the `field` of an issue use the same key.

The snapshot value is a summary, not the rows. Read it first, then page through what you need:

```csharp
var sheet = agent.Snapshot().First(c => c.Component == "spreadsheet");
var summary = (AgentSpreadsheetSummary)sheet.Value!; // the value is an AgentValue; a spreadsheet's is this summary
// summary.Step, summary.Rows, summary.InvalidRows, summary.OpenQuestions, summary.UnmappedRequiredColumns, summary.CanSubmit

var rows = agent.Query(new AgentQueryRequest { Within = "contacts-import", Collection = "rows", Filter = "invalid", Limit = 25 });
// rows[0].Records holds AgentRowRecord (RowNumber, Status, Cells, Issues); rows[0].Total tells whether to ask for the next page with Offset
```

The collections are `rows` (filter `importable`, `invalid`, `discarded`; records are `AgentRowRecord`), `issues` (`blocking`,
`warnings`; `AgentIssueRecord`), `columns` (`AgentColumnRecord`), `headers` (`AgentHeaderRecord`) and `questions` (`open`;
`AgentQuestionRecord`). Then act. Rows are addressed by the row number the user sees in the file, which is
the `rowNumber` of a record, so with a header on row 1 the first data row is row 2:

```csharp
var result = await agent.ActAsync(
[
    new AgentActStep("contacts-import", "assignColumn", ["Name", "Full name"]),   // field, header text (or the 0-based index as a number)
    new AgentActStep("contacts-import", "answerValue", ["Team", "Devops", "map", "ops"]),
    new AgentActStep("contacts-import", "editCell", [2, "name", "Alice Martin"]), // row number, field, text
    new AgentActStep("contacts-import", "discardRows", [3]),
    new AgentActStep("contacts-import", "nextStep"),
    new AgentActStep("contacts-import", "submit"),                                // needs confirmation
]);
```

`answerValue` takes the field, the raw value from the file, and `map` (with the choice to map to, by value or label),
`leaveEmpty`, `skipRows` or `create`. `ignoreColumn`, `resetColumn` and `restoreRows` undo a mapping decision or a
discard. A step that cannot run says why: an unknown row number, a read-only column, a choice that does not exist,
or the blockers of a `submit` or `nextStep`. The importer's key is the label, so use the reference when you register
more than one. The `submit` step is `Ok` only when the importer ends in the `Done` status with no rejected row.

## Expose the operations as LLM tools

Goal: connect `Snapshot`, `Query` and `ActAsync` to a tool-calling model or an MCP server.

`GetToolDefinitions` returns an `AgentToolDefinition` for each of the three tools: its name, description, hints and `InputSchema`. The schema is a
`JsonElement` with the same shape as the `inputSchema` of the tools in `klyroo-agent.js`, so you can hand it to a model
or an MCP server as is. `InvokeToolAsync` runs a call from its tool name and its raw JSON arguments:

```csharp
using System.Text.Json;
using Klyroo.Agent;

foreach (var tool in AgentBridgeService.GetToolDefinitions())
{
    Console.WriteLine($"{tool.Name}: {tool.Description} (consequential: {tool.ConsequentialHint})");
    Console.WriteLine(tool.InputSchema.GetRawText()); // the JSON Schema of the arguments
}

// toolName and arguments come from the model's tool call.
AgentToolResult result = await agent.InvokeToolAsync(toolName, arguments);
switch (result)
{
    case AgentSnapshotResult snapshot: /* snapshot.Components */ break;
    case AgentQueryResult query: /* query.Matches */ break;
    case AgentActResult act: /* act.Ok, act.Steps, act.Values, act.Error */ break;
    case AgentToolError error: /* a malformed call or an unknown tool: a value, not an exception */ break;
}
```

Pass the arguments as the `JsonElement` the host gives you. Do not turn each one into text: a number must stay a number
and a list must stay a list, because the codec of a form field reads them as typed JSON. If you build the steps yourself,
wrap the raw elements in `AgentArgument`:

```csharp
var steps = args.GetProperty("steps").EnumerateArray()
    .Select(s => new AgentActStep(
        s.GetProperty("ref").GetString()!,
        s.GetProperty("action").GetString()!,
        s.TryGetProperty("args", out var a) ? a.EnumerateArray().Select(x => new AgentArgument(x)).ToList() : null))
    .ToList();
var outcome = await agent.ActAsync(steps);
```

The definitions carry hints (`ReadOnlyHint`, `ConsequentialHint`, `UntrustedContentHint`) but the library does not
enforce them. Labels and values come from your UI and may contain user text, so treat tool results as untrusted
input to the model. What the library does enforce is the policy: steps that need confirmation are refused unless
`AllowPolicy` or the `allow` argument of `InvokeToolAsync` decides, so combine the tools with a policy.

## Use the bridge with Microsoft.Extensions.AI

Goal: give any `IChatClient` the bridge as tools, with a human decision before consequential actions.

Add the `Klyroo.Agent.AI` package, which depends on `Microsoft.Extensions.AI.Abstractions`:

```bash
dotnet add package Klyroo.Agent.AI --prerelease
```

`AsAIFunctions()` returns `snapshot`, `query` and `act` as `AIFunction` instances, with the descriptions and schemas
of the tool definitions, plus `act_with_approval`:

```csharp
using Klyroo.Agent.AI;
using Microsoft.Extensions.AI;

var options = new ChatOptions { Tools = [.. agent.AsAIFunctions()] };
```

`ApprovalRequiredAIFunction` marks a whole function, not one call, so the bridge cannot ask for approval only when a
step needs it. Instead it splits the work in two:

- `act` runs the steps that need no confirmation and stops at the first one that does. Its error names that step and
  tells the model to call `act_with_approval` with the remaining steps, starting there.
- `act_with_approval` is wrapped in `ApprovalRequiredAIFunction`. A `FunctionInvokingChatClient` does not run it: it
  returns a `ToolApprovalRequestContent` that holds the tool call, with its steps, to your code. Show the steps to the
  user and answer with `request.CreateResponse(approved)`. Only an approved call runs, and `AllowPolicy` still applies on
  top of it. `act` refuses a confirmation step before `AllowPolicy` is asked, so your policy is never prompted for a step
  that is going to be refused.

If your own code already decides, for example an `AllowPolicy` that asks the user in your UI, ask for three functions
only: `agent.AsAIFunctions(new AgentAIFunctionOptions { Confirmation = AgentConfirmationMode.UseBridgePolicy })`.
`act` then passes every step to `AllowPolicy`, and refuses flagged steps while it is `null`. To ask the user in your UI, prefer
`AllowPolicyAsync`, which also receives the token of the chat turn: when the user stops the chat or leaves the page, the pending
question is cancelled instead of waiting forever.

```csharp
agent.AllowPolicyAsync = async (step, confirm, token) => !confirm || await approvalDialog.AskAsync(step, token);
```

The functions return JSON. Malformed arguments return an object with an `error` field instead of throwing, and a
rejected value (a select option that does not exist, a number out of range) comes back as `ok: false` with the reason,
which the model can read and retry.

## Add an in-page chat in the same Blazor circuit

Goal: a chat box in the page whose assistant sees and edits the very forms the user is looking at.

The `KlyAgentChat` component of the `Klyroo.Agent.Chat` package does all of this, with streaming, Stop, Markdown, tool cards, inline Approve and Deny, Retry, Regenerate and Edit: `<KlyAgentChat Bridge="Agent" />`. See [Add a streaming chat with KlyAgentChat](chat.md). The rest of this section builds a minimal chat by hand, to show what the bridge needs from one.

`AgentBridgeService` is scoped, so every component of a Blazor Server circuit, the chat included, shares one instance
with the controllers registered on the page. Register the services once. The base `IChatClient` comes from your
provider; the bridge does not depend on which one:

```csharp
builder.Services.AddKlyrooAgent();
builder.Services.AddScoped<IChatClient>(sp => /* the IChatClient of your provider */);
```

The component wraps the client with function invocation and keeps the history. When the model calls
`act_with_approval`, the client returns an approval request instead of running it, and the component shows Approve and
Reject buttons:

```razor
@using Klyroo.Agent
@using Klyroo.Agent.AI
@using Microsoft.Extensions.AI
@implements IDisposable
@inject AgentBridgeService Agent
@inject IChatClient BaseClient

<ul>
    @foreach (var message in _history.Where(m => m.Role != ChatRole.Tool && !string.IsNullOrEmpty(m.Text)))
    {
        <li><strong>@message.Role</strong> @message.Text</li>
    }
</ul>

@if (_pending is { ToolCall: FunctionCallContent call })
{
    <p>The assistant wants to run <code>@call.Name</code>: @System.Text.Json.JsonSerializer.Serialize(call.Arguments)</p>
    <button @onclick="() => DecideAsync(true)">Approve</button>
    <button @onclick="() => DecideAsync(false)">Reject</button>
}
else
{
    <input @bind="_draft" @onkeyup="OnKeyUp" disabled="@_busy" />
}
@if (_error is not null)
{
    <p role="alert">@_error</p>
}

@code {
    // Cancelled when the user leaves the page, so the model call and a run of steps stop with the circuit.
    private readonly CancellationTokenSource _cts = new();
    private readonly List<ChatMessage> _history = [];
    private string? _error;
    private IChatClient _chat = default!;
    private ChatOptions _options = default!;
    private ToolApprovalRequestContent? _pending;
    private string _draft = "";
    private bool _busy;

    protected override void OnInitialized()
    {
        // Leave AllowConcurrentInvocation at its default (false): the bridge is not thread safe.
        _chat = new ChatClientBuilder(BaseClient).UseFunctionInvocation().Build();
        _options = new ChatOptions { Tools = [.. Agent.AsAIFunctions()] };
    }

    private async Task OnKeyUp(KeyboardEventArgs e)
    {
        if (e.Key != "Enter" || string.IsNullOrWhiteSpace(_draft)) return;
        _history.Add(new ChatMessage(ChatRole.User, _draft));
        _draft = "";
        await RunAsync();
    }

    private async Task DecideAsync(bool approved)
    {
        _history.Add(new ChatMessage(ChatRole.User, [_pending!.CreateResponse(approved)]));
        _pending = null;
        await RunAsync();
    }

    private async Task RunAsync()
    {
        _busy = true;
        _error = null;
        try
        {
            var response = await _chat.GetResponseAsync(_history, _options, _cts.Token);
            _history.AddRange(response.Messages);
            _pending = response.Messages.SelectMany(m => m.Contents).OfType<ToolApprovalRequestContent>().FirstOrDefault();
        }
        catch (OperationCanceledException) when (_cts.IsCancellationRequested)
        {
            // The user left the page.
        }
        catch (Exception)
        {
            // A rate limit, a timeout or a network error of the provider: an exception that escapes an event handler ends the circuit.
            _error = "The assistant is not available right now. Try again in a moment.";
        }
        finally
        {
            _busy = false;
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();
    }
}
```

The token passed to `GetResponseAsync` reaches the tool calls: when the user leaves the page, a run of `act` steps stops
before its next step (the steps that ran stay applied). Each tool call runs on the server inside the circuit, so a field the assistant sets updates the page through the
`Changed` event of its controller, as long as the page calls `InvokeAsync(StateHasChanged)` from it, as the component in
[Getting started](getting-started.md#5-use-it-from-blazor) does. The user sees the form change while the assistant
works, and a submit waits for the Approve button. Register `Observe` as shown below to keep an audit trail of what the
assistant changed. The model never reads a password field: it is `[redacted]` in every result, and it cannot write one
either unless you allow it (see [Secrets](concepts.md#secrets)).

## Log what the agent changed

Goal: keep an audit trail of agent edits.

`Observe` calls your callback after each successful step and returns a handle that unsubscribes when disposed:

```csharp
using var subscription = agent.Observe(change =>
    Console.WriteLine($"{change.Label}: {change.Previous?.ToDisplayString()} -> {change.Value?.ToDisplayString()} ({change.Reason})"));
```

Password and one-time-code values reach the callback as `[redacted]`. Only changes made through `ActAsync` are
reported, so edits a user types into the page do not appear. The callback runs synchronously inside `ActAsync`, so
keep it fast. An exception it throws is logged to `Logger` as a warning, with the exception; it cannot end the run or keep
other subscribers from being called.

## Use the browser runtime and WebMCP

Goal: let an in-browser agent inspect and operate the DOM, including controls that are not backed by a controller.

`Klyroo.Agent` ships `klyroo-agent.js` as a static web asset at `_content/Klyroo.Agent/klyroo-agent.js`. It is an
ES module, so import it from a module script. It is independent of `AgentBridgeService`: it reads the DOM, not
your controllers.

```html
<script type="module">
  import { createAgent } from '/_content/Klyroo.Agent/klyroo-agent.js';

  const agent = createAgent({
    // Return false to refuse a step. step.confirm is true for elements marked data-agent-confirm and for buttons that submit a form.
    allow: async (step) => !step.confirm || window.confirm(`Allow ${step.action} on ${step.ref}?`),
  });

  console.log(agent.snapshot());
  await agent.act({ steps: [{ ref: 'Project name', action: 'setValue', args: ['Atlas'] }] });

  // Registers snapshot, query and act with document.modelContext / navigator.modelContext when present.
  const unregister = agent.registerWebMcp();
</script>
```

Elements marked `data-agent-confirm`, and buttons that submit a form, are refused unless `allow` is set and returns exactly `true`.
Mark a submit button that needs no confirmation (a search form) with `data-agent-no-confirm`, on it or on an ancestor, or turn the rule off with
`createAgent({ confirmSubmit: false })`; `data-agent-confirm` still wins. `createAgent({ root })`
limits the agent to one subtree; `act` also refuses readonly elements and actions the snapshot does not list; `act` also refuses disabled and hidden elements and
returns `{ ok: false, error }` when an action throws, with a generic error; the exception goes to `createAgent({ onError: (err, step) => ... })`, by default `console.error`. Mark a field with `data-agent-redact` to hide its value in snapshots and observed changes; password inputs,
fields whose `autocomplete` is `current-password`, `new-password` or `one-time-code` (so a password shown as text stays hidden)
and `kly-pin-input` are redacted automatically. `registerWebMcp` does nothing when the browser has no `modelContext`
with a `registerTool` function. See [Concepts](concepts.md#the-browser-runtime) for what the module discovers.

## Keep an undo history

Goal: step back and forth through snapshots of your own state.

`UndoStack<T>` is a bounded history in `Klyroo.Agent.Core`. It does not hook into the bridge, so record the
snapshots yourself:

```csharp
using Klyroo.Agent;

var history = new UndoStack<string>("Initial", limit: 50);
history.Record("Updated");
Console.WriteLine(history.Undo()); // Initial
Console.WriteLine(history.Redo()); // Updated
```

Recording a value equal to the current one does nothing, and recording after an undo discards the redo branch.
Use a value or record type for `T`, because equality decides whether a snapshot is a change.

## Test your integration

The bridge is plain C#, so most tests need no browser. This xUnit test checks that an agent can edit a field and
that a flagged submit is refused:

```csharp
using Klyroo.Agent;
using Klyroo.Form;
using Xunit;

public sealed class AgentBridgeTests
{
    [Fact]
    public async Task Agent_can_set_a_value_and_a_denied_submit_changes_nothing()
    {
        var schema = FormSchema.For<Project>(s =>
        {
            s.FormKey = "project-settings";
            s.Title = "Project settings";
            s.Field(p => p.Name, f => f.Label("Project name"));
        });
        var form = new FormController<Project>(schema, new Project());
        var agent = new AgentBridgeService
        {
            AllowPolicy = (_, confirmRequired) => Task.FromResult(!confirmRequired),
        };
        agent.RegisterForm(form, confirmSubmit: true);

        var edit = await agent.ActAsync([new AgentActStep("Project name", "setValue", ["Atlas"])]);
        var submit = await agent.ActAsync([new AgentActStep("Project settings", "submit")]);

        Assert.True(edit.Ok);
        Assert.Equal("Atlas", form.Get(schema.Field(p => p.Name)));
        Assert.False(submit.Ok);
        Assert.Contains("refused by policy", submit.Error);
    }
}

public sealed class Project
{
    public string Name { get; set; } = "Apollo";
}
```

To check that a component registers its controller, render it with bUnit and call the bridge from the same
service provider. The component is the one from [Getting started](getting-started.md#5-use-it-from-blazor):

```csharp
using Bunit;
using Klyroo.Agent;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public sealed class ProjectSettingsTests : BunitContext
{
    [Fact]
    public async Task Component_registers_its_form_with_the_bridge()
    {
        Services.AddKlyrooAgent();
        var cut = Render<ProjectSettings>();
        var agent = Services.GetRequiredService<AgentBridgeService>();

        await cut.InvokeAsync(() => agent.ActAsync([new AgentActStep("Project name", "setValue", ["Atlas"])]));

        cut.WaitForAssertion(() => Assert.Contains("Atlas", cut.Markup));
    }
}
```

Register `AddKlyrooAgent()` before the first `Render`, because the component injects the service while it is
created.
