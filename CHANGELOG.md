# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed

- The `reset` of a form that is defined at runtime goes back to the values it was loaded with, as the one of a typed form does. Before, it went back to the defaults of the schema, which is what `DynamicFormController.Reset()` did.

## [0.2.0-preview.1]

### Added

- Guides to draw the conversation yourself, show Markdown with `KlyAgentMarkdown` and choose the text of an error.
- A page for `KlyAgentChat` in the documentation, with a live example above its code.
- The getting started guide points to the two examples, and CI publishes `examples/HeadlessAgentExample` with NativeAOT and runs it.

### Changed

- The three components of the `Klyroo.Agent.Chat.Internal` namespace no longer appear in editor completion or in the API reference: they are public only because Razor needs them. They still work.
- A dashboard filter that refuses a value says why instead of `returned false`: the value is not an option (the error lists them), the option is disabled, or there are too many values. A model can then correct itself in its next call.
- A form that refuses `submit`, `nextStep` or `previousStep` says why instead of `returned false`: the fields with an error and their messages, the last or the first step, or a submission still running. The message of a sensitive field is left out.

### Fixed

- `AsAIFunctions`, and so `KlyAgentChat` with a `Bridge`, works in a trimmed app, such as every published WebAssembly app. The tool did its work, then the model was told "Function failed", because the result was written with reflection. `Klyroo.Agent.AI` is now checked for trimming and NativeAOT when it is built.
- `klyroo-agent-chat.css` no longer repeats rules of `klyroo.css`. Loaded after it, the copies won over the responsive and the soft variants of every component of the page: the mobile menu showed on a wide screen, and a soft badge lost its contrast.
- An error whose reason ends with a full stop no longer ends with two.

## [0.1.0-preview.4]

### Changed

- The getting started guide gives a complete page: a route, a render mode, a button that acts as an agent would, and the registration disposed with the page. A form left registered was found twice after the user came back.
- Klyroo.Agent.AI uses Microsoft.Extensions.AI 11.1.0 and Klyroo.Agent.Chat uses Markdig 1.8.0.

## [0.1.0-preview.3]

### Security

- `Klyroo.Agent` requires `Microsoft.AspNetCore.Components.Web` 10.0.16 or later on .NET 10 and 11.0.1 or later on .NET 11. On .NET 10 the previous package accepted 10.0.0, which can bring a version of `Microsoft.Extensions.Validation` with a high severity advisory ([GHSA-rqwp-67g9-2w53](https://github.com/advisories/GHSA-rqwp-67g9-2w53), fixed in 10.0.16) and an NU1903 warning at restore.

### Added

- A documentation site at https://klyroo.github.io/klyroo-agent/, built from `README.md` and `docs/` and published by `.github/workflows/docs.yml` (the build is `docs-site/` of klyroo-stack). `docs/site.yml` sets the title, tagline, install command, NuGet packages, order of the pages and accent color; the Markdown files themselves are read as they are.
- `RegisterForm`, `RegisterDashboard` and `RegisterSpreadsheet` return a handle that removes the registered components when disposed.
- `ObservedChange.Row` holds the row number of a spreadsheet `editCell` step.
- A dashboard filter `setValue` accepts a list of values for a multiple filter.
- `Klyroo.Agent.AI`, a new package: `AgentBridgeService.AsAIFunctions()` returns `snapshot`, `query` and `act` as `Microsoft.Extensions.AI` `AIFunction` instances with their schemas. Steps that need confirmation are refused by `act` and run through `act_with_approval`, which is wrapped in `ApprovalRequiredAIFunction`, so a `FunctionInvokingChatClient` asks for approval first. `AgentConfirmationMode.UseBridgePolicy` leaves the decision to `AllowPolicy` instead. The guides show an in-page chat in the same Blazor circuit.
- `AgentToolDefinition.InputSchema`, the JSON Schema of the tool arguments, and `AgentBridgeService.InvokeToolAsync`, which runs a tool call from its raw JSON arguments and returns an `AgentToolError` for a malformed call.
- Spreadsheet imports: the snapshot value is an `AgentSpreadsheetSummary`, `Query` pages through `rows`, `issues`, `columns`, `headers` and `questions` (`Collection`, `Offset`, `Limit`, `Filter` on `AgentQueryRequest`; `Records`, `Total`, `Offset` on `AgentQueryMatch`), and the new actions `assignColumn`, `ignoreColumn`, `resetColumn`, `answerValue`, `discardRows` and `restoreRows` address rows by the row number the user sees.
- `AgentComponentSnapshot.ConfirmActions` lists the actions that need confirmation whatever the component flag says. A spreadsheet `submit` and `clearFile` are in it.
- A refused step explains why (`was rejected: ...`): a select value that is not an option, a number out of range, an unknown row number, a read-only column, the blockers of a `submit`.
- `klyroo-agent.js` snapshot items report `confirmRequired`, and `packages/agent` has a `node --test` suite that runs the runtime against a fake DOM.
- `ActAsync` and `InvokeToolAsync` overloads that take a `CancellationToken`: the run stops before its next step, and again after the policies answered, once the token is cancelled, and throws `OperationCanceledException`. The functions of `Klyroo.Agent.AI` pass the token of the chat turn, so a run of `act` steps ends when the user stops the chat or leaves the page; before, every step of the call still ran. The in-page chat of the guides cancels on dispose and shows a provider failure instead of letting it end the circuit.
- `AgentSnapshotResult.Total` and `AgentSnapshotResult.More`: how many components the snapshot tool found and how many its limit of 100 left out. When it left some out, the JSON array of the `snapshot` function of `Klyroo.Agent.AI` ends with `{"more": 21, "total": 121}`, like `klyroo-agent.js`, whose last item also gets `total`. Before, the .NET snapshot stopped at 100 without a word, so the model believed it saw the whole page. A snapshot that fits is unchanged, and so are the golden files.
- `AgentBridgeService.AllowPolicyAsync`, the same gate as `AllowPolicy` with the cancellation token of the run, so a confirmation that a policy is still waiting for (a dialog nobody answered) is cancelled with the chat turn. Before, the run could only check the token after the policy answered. When both are set, a step runs only if both allow it.
- `AgentChatSession` in `Klyroo.Agent.AI`: the state of a streaming chat without UI, for Blazor, .NET MAUI and tests. It streams with `IChatClient.GetStreamingResponseAsync` (wrapping the client in a `FunctionInvokingChatClient` unless it has one) and keeps `Messages` made of text, reasoning and tool call parts. `Stop` cancels the request and the tool calls that run, as do `Dispose` and the token of a command; `RetryAsync`, `RegenerateAsync` and `EditLastUserMessageAsync` replay a turn. A failure of the provider never throws: it becomes `Error` with an `AgentChatErrorKind` (`RateLimited`, `Network`, `ContentFiltered`, `Timeout`, `Unavailable`; see `AgentChatErrors.Classify`). `Changed` is raised at most once per `UpdateInterval` (50 ms) while tokens stream. `MaxMessages` (100) bounds the history and each request by whole turns, `Reducer` takes any `IChatReducer`, and `SystemPrompt` is sent first without being a message. `UseBridge` gives the model the tools of a bridge: `act_with_approval` calls become `PendingApprovals`, and with `AgentConfirmationMode.UseBridgePolicy` the session becomes the `AllowPolicyAsync` of the bridge, so a step flagged `data-agent-confirm` or a form submit waits for `ApproveAsync` or `DenyAsync` in the chat. `Klyroo.Agent.AI` now references `Microsoft.Extensions.AI`.
- `Klyroo.Agent.Chat`, a new package: `KlyAgentChat`, a streaming chat for any `IChatClient` built on the chat components of Klyroo.UI, so an app no longer copies the chat of the guides. It renders an `AgentChatSession`: the answer streams in with at most one render per `UpdateInterval` (22 renders for 1,000 tokens over one second in the tests), Stop and Escape cancel the request and its tool calls, and leaving the page cancels too. Answers are Markdown rendered by `KlyAgentMarkdown` with Markdig: raw HTML is text, links keep only absolute `http`, `https` and `mailto` addresses and open with `rel="noopener noreferrer nofollow"`, images become their alternative text, headings start at `h3`, and code blocks have a copy button. Tool calls are cards with their state, input and output (`ToolTemplate` and `ToolTitle` change them); with `Bridge` the model gets the tools of the page, and `act_with_approval`, or every flagged step with `Confirmation="AgentConfirmationMode.UseBridgePolicy"`, waits for Approve or Deny in the answer. A failed request is shown by kind (rate limit, network, content filter, timeout, unavailable) with Retry and reported to `OnError`; the last answer can be regenerated and copied, the last message edited and sent again. `MaxMessages`, `Reducer` and `SystemPrompt` bound and steer the history. A polite live region announces approvals and stops (the list of Klyroo.UI announces each finished answer once), Enter sends and Shift+Enter adds a line, and every text is in the twelve locales (`AgentChatTexts`, `AgentChatLocales`, `KlyrooAgentChatOptions.Texts`). It works under Interactive Server, WebAssembly and Auto; under static server rendering it shows a placeholder. The package ships its classes as `klyroo-agent-chat.css` (`build/build-css.sh`). The guide is `docs/chat.md` and `examples/AgentChatExample` runs it with a simulated model.

### Changed

- **Behavior change (browser runtime):** `klyroo-agent.js` treats a button that submits a form (a submit button, the default type, with a form owner) like a `data-agent-confirm` element, as the .NET bridge treats a form `submit` (`RegisterForm(confirmSubmit: true)`): `press` on it is refused unless an `allow` policy returns `true`, and its snapshot item has `confirmRequired: true`. Before, the agent could submit any form by pressing its button. Opt out per element with `data-agent-no-confirm` on the button or an ancestor, or for the whole agent with `createAgent({ confirmSubmit: false })`; `data-agent-confirm` still wins over both.
- The ecosystem table of the README describes Klyroo.Display by what it keeps (code highlighting, secret and file list components, media player controls and file preview), since its read-only display blocks are typed components of Klyroo.UI.
- **Breaking (preview, JSON):** the model can neither read nor write a sensitive form field (password, one-time code, any `IFormFieldAccess.Sensitive`). `ActAsync` refuses every action on it (`setValue`, `clear`, `toggle`, `reset`) before the policy is asked, with `was refused: the field is sensitive and the application does not let the AI model change it.`, and the reason never carries the value. Before, `setValue` on a password field succeeded and only the value in the result was redacted. An application that wants the model to fill such a field names it at registration: `RegisterForm(form, confirmSubmit, allowSensitiveWrites: ["Code"])`, a list of `IFormFieldAccess.Key` for that form; reads stay `[redacted]` even then. The JSON of `act` changes accordingly: the golden `act-form-ok.json` (a `setValue` on the field `Secret`) now ends with `"ok":false` and the `error` above at step 6 instead of a sixth successful step and `"c6":"[redacted]"` in `values`.
- **Breaking (preview):** a write to a field of another step of a stepped form (`OffPage`, a field that is in effect but not on the current step) is refused like `Query` already left it out: `was refused: the field belongs to another step of the form; move there with the form's nextStep action, which validates the current step like a user, then write it.` Snapshot and query behave as before. Dynamic forms, where a field could be written from any step, now follow the same rule.
- **Breaking (preview):** the bridge is strongly typed and no public member is an `object` any more. It follows the typed `Klyroo.Form`, `Klyroo.Spreadsheet` and `Klyroo.Dashboard`.
  - `RegisterForm` takes an `IFormRuntime` instead of a `FormController`, so a typed `FormController<TModel>` and a `DynamicFormController` are exposed the same way (the old `FormController` is `DynamicFormController`, the old `FormSchema` is `DynamicFormSchema`). The coercion of what a model sends moved out of the bridge: `IFormFieldAccess.TrySet(JsonElement)` of `Klyroo.Form` reads the JSON with the codec of the field (the internal `FormValueCoercion` and its number helpers are gone), so a `long` or `decimal` member keeps every digit and a value outside the type of the member is refused with a reason. The bridge still refuses a disabled, hidden or sensitive field itself, since the form writes to a disabled field when asked.
  - `AgentValue` (`AgentTextValue`, `AgentNumberValue`, `AgentBooleanValue`, `AgentListValue` and `AgentSpreadsheetSummary`) replaces `object?` in `AgentComponentSnapshot.Value`, `AgentActStepOutcome.Value`, `AgentActResult.Values` and `ObservedChange.Previous` and `Value`. `null` is no value. It serializes to the JSON the `object?` produced.
  - `AgentActStep.Args` is `IReadOnlyList<AgentArgument>?`. `AgentArgument` is a struct over the JSON value with implicit conversions from `string`, `bool`, `int`, `long`, `double`, `decimal`, `string[]` and `JsonElement`, so `["Atlas"]` and `[12]` still compile; `AgentArgument.List(...)` builds a list and a number keeps its digits. Internally the actions read `IReadOnlyList<JsonElement>`, and a step whose argument holds an object fails with `An object is not a valid value`. A `double` that JSON cannot hold (`NaN`, infinity) becomes text, which a numeric field refuses.
  - `AgentQueryMatch.Records` is `IReadOnlyList<AgentRecord>?`: `AgentRowRecord`, `AgentIssueRecord`, `AgentColumnRecord`, `AgentHeaderRecord` and `AgentQuestionRecord` (with `AgentQuestionChoice`) replace the dictionaries. Their JSON is the same, null properties included.
  - `AgentBridgeService.InvokeToolAsync` returns `Task<AgentToolResult>`: `AgentSnapshotResult` (`Components`), `AgentQueryResult` (`Matches`), `AgentActResult` or `AgentToolError`. `Klyroo.Agent.AI` writes the same JSON as before: a bare array for a snapshot and a query, the record for the others (`JsonCompatibilityTests` compares 28 tool calls with text written by the untyped bridge; regenerating all 28 with the old bridge shows two reviewed differences only: the `selected` flag of a chosen multiple choice option in `query`, and the refusal of a write to a sensitive field in `act`).
  - The spreadsheet adapter follows the typed `Klyroo.Spreadsheet`: `RegisterSpreadsheet` takes the non-generic `SpreadsheetImporter` base, so a `SpreadsheetImporter<TRow>` is registered as is. A column is addressed by its key, which is the property name (`Name`) unless the schema calls `Key("name")`; the `cells` of a row record, the `field` of an issue and the `key` of a column use that key.
  - The multiple choice options of `Query` report `Selected` for every chosen value; they always said `false`, because the text of the list was compared with the option.
- **Breaking (preview):** the text of an exception that an action throws is no longer part of `AgentActResult.Error`, since it can hold a path, a query or a connection string. The step fails with `failed: the application reported an error` and the exception goes to the new `AgentBridgeService.Logger` (`ILogger?`). A spreadsheet `submit` that ends in an error reports its status (`the submit ended with status Error`), and `AgentSpreadsheetSummary.SubmitError` is `null` after an ordinary exception; a `SpreadsheetUserMessageException` thrown by the callback keeps its message, as in `Klyroo.Spreadsheet`. `Klyroo.Agent` now references `Microsoft.Extensions.Logging.Abstractions`.
- **Breaking (preview):** `RegisterForm` defaults `confirmSubmit` to `true`, so a form is not submitted by an agent until an `AllowPolicy` or `allow` callback approves it. Pass `confirmSubmit: false` to keep the old behavior.
- `ActAsync` calls the per-call `allow` callback before `AllowPolicy` (it used to be after), so a step that the callback refuses, such as a confirmation step in `act`, never prompts the person `AllowPolicy` asks. A call is limited to `AgentBridgeService.MaxStepsPerAct` (50) steps, and the `act` schema says so.
- Form fields that are not in effect (condition false, hidden container, tab or section, skipped step) are absent from `Snapshot` and `Query` and refuse every step, by the rule `FormController.ActiveFields` uses for the output; before, only fields with a false `Condition` were flagged off-page and `Query` still listed their choices. `OffPage` now means a field of another step that is in effect. `Hidden` fields are never registered.
- `clear` stores the empty value of the field kind (`false` for a checkbox or switch, an empty list for tags and multiple choices) and checkboxes accept it.
- JSON numbers keep the digits as sent (`AgentArgument` holds the JSON value), never a silently dropped `null`; text fields and spreadsheet cells keep the exact digits. A whole number written `25.0` is accepted for `limit`, `offset`, row numbers and header indexes. The `act` schema lists the argument kinds the parser accepts (no objects).
- `setView` fails when the key is not an enabled view.
- `klyroo-agent.js`: a `data-agent-confirm` step needs a policy that returns exactly `true`; `act` refuses readonly and `aria-readonly` elements, runs only the actions the snapshot lists, prefers an exact ref over a label, treats `visibility: hidden`, `inert` and `aria-hidden` ancestors as not displayed, accepts at most 50 steps, and `createAgent({ root })` scopes snapshot, query and act to one subtree. Refs are weak and pruned when an element is removed. The select no longer advertises `open` and `close`.
- **Breaking (preview):** steps that need confirmation are refused when neither `AllowPolicy` nor the `allow` argument of `ActAsync` is set. Before, `ConfirmRequired` was only a flag and such steps ran. To allow them, set a policy such as `agent.AllowPolicy = (step, confirm) => Task.FromResult(!confirm || userApproved)`, or `(_, _) => Task.FromResult(true)` to approve everything. The same default applies to `data-agent-confirm` elements in `klyroo-agent.js`: pass `allow` to `createAgent`.
- **Breaking (preview):** a spreadsheet `editCell` takes the row number the user sees in the file (the header is usually row 1, so the first data row is 2) instead of an internal 0-based index, and `ObservedChange.Row` reports that number. The spreadsheet snapshot value is an `AgentSpreadsheetSummary` instead of the step key; read `Step` for the old value.
- **Breaking (preview):** the `AgentToolDefinition` record has a sixth parameter, `InputSchema`.
- Every component, the dashboard filters included, reads its step arguments as JSON values (`IReadOnlyList<JsonElement>` inside the bridge), so a host that passes raw JSON and a .NET caller that passes plain values give the same result.

### Removed

- `klyroo-behaviors.js` and the `@klyroo/behaviors` source. The module imported a `./shared.js` that was never shipped, so it could not load. The same helpers are in the Klyroo.UI script as `Klyroo.behaviors` and `Klyroo.definePrimitive`.

### Fixed

- A form `setValue` stored the raw argument. A model's `JsonElement` or text now becomes the value the field kind stores (a number, a boolean, a date text, a list of option values) with the invariant culture, and a select, radio or autocomplete value that is not an enabled option is refused with the reason. See the table in [Concepts](docs/concepts.md#values-and-arguments).
- `klyroo-agent.js` `act` ran actions on disabled and hidden elements and let an exception from an action or a policy reject the whole call. It now refuses them and returns `{ ok: false, error }`.
- A step whose action throws, such as a failing `OnSubmit` or a non-numeric `editCell` row, now fails the run with an `Error` instead of throwing out of `ActAsync`.
- A dashboard filter `setValue` toggled the value, so setting a selected value removed it, and `clear` restored the defaults. `setValue` now sets the selection, `clear` empties it (multiple filters only), and an unknown value or a selection over `Max` fails the step instead of reporting success.
- Steps on a component that is not displayed, such as a hidden conditional field, are refused.
- An exception thrown by an `Observe` callback escaped `ActAsync` after the step was applied, ending the run and skipping the other subscribers. It is now ignored.
- `klyroo-agent.js` sent the text of an exception thrown by an action or a policy to the model (`failed: <message>`), and its WebMCP tools did too, while the .NET bridge keeps it from the model since it can hold a path, a query or a token. The error now says `the application reported an error.`, and the exception goes to the new `onError(err, step)` option of `createAgent`, by default `console.error`.
- `klyroo-agent.js` follows the same rule: an empty `ref` is refused instead of matching an element without a label, a label shared with a hidden element addresses the shown one, and `query` with `within` prefers an exact ref over an earlier element whose label reads like it, as `act` did.
- An empty or blank step `Ref` matched a component without a label; it is now refused (`a step needs a ref or a label`). `Query` with `within` compared refs ignoring case while `ActAsync` did not, and took the first label match even when it was not shown, so it could list the choices of another component than the one `act` would change. Both now find a component by one rule: an exact ref, else the label, counting only the shown components when some are shown, so a field in a closed group no longer makes the label of a shown field ambiguous.
- An exception thrown by an `Observe` callback, such as an audit store that is down, was swallowed without a trace. It is now logged to `AgentBridgeService.Logger` as a warning (event 2) with the exception; the run still goes on.
- `klyroo-agent.js` read and wrote one-time codes, and a password once a "show password" button turned its input into `type="text"`. An element whose `autocomplete` holds `current-password`, `new-password` or `one-time-code` is now sensitive like a password input: `[redacted]` in snapshots and observed changes, and refused to `setValue` and `clear` unless it has `data-agent-allow-write`.
- `klyroo-agent.js` `setValue` on a native `select` with a value that is not one of its options reported success, while the browser had cleared the selection. It now fails with `"x" is not an option of "Country"` and leaves the select as it was.
- Once some rows of a spreadsheet import were accepted, or while a submit runs, the importer ignores a change to the column mapping, an answer to a question and an edit, discard or restore of an accepted row, but the bridge reported these steps as successful. They now fail with the reason (`rows of this file were already imported`, `row 2 was already imported and cannot change`) and change nothing.

## [0.1.0-preview.2]

### Changed

- Dedicated 256x256 NuGet package icon (`#6366f1` Klyroo.Agent indigo accent) and `.NET 10` + `.NET 11` multi-targeting (`net10.0;net11.0`).

## [0.1.0-preview.1] - 2026-11-24

### Added

- `AgentBridgeService` with `Snapshot`, `Query` and `ActAsync`: list registered components with stable references, list the choices of a select or filter without opening a popup, and run named actions by reference or label, stopping at the first failing step.
- Registration of Klyroo.Form forms (including stepped forms), Klyroo.Dashboard dashboards and Klyroo.Spreadsheet importers with `RegisterForm`, `RegisterDashboard` and `RegisterSpreadsheet`.
- Permission gating with `AllowPolicy`, a per-call `allow` callback and confirmation-required forms.
- Redaction of password and one-time-code values in snapshots, results and observed changes.
- `Observe` change stream delivering an `ObservedChange` for each successful step, and `GetToolDefinitions` describing the `snapshot`, `query` and `act` tools with read-only and consequential hints.
- `AddKlyrooAgent()` dependency injection registration (scoped).
- `UndoStack<T>`, a bounded undo and redo history, in the dependency-free, NativeAOT-compatible `Klyroo.Agent.Core` package.
- Browser runtime `klyroo-agent.js` (snapshot, query, act, observe and WebMCP registration) shipped as a static web asset of `Klyroo.Agent`.

[Unreleased]: https://github.com/klyroo/klyroo-agent/compare/v0.2.0-preview.1...HEAD
[0.2.0-preview.1]: https://github.com/klyroo/klyroo-agent/compare/v0.1.0-preview.4...v0.2.0-preview.1
[0.1.0-preview.4]: https://github.com/klyroo/klyroo-agent/compare/v0.1.0-preview.3...v0.1.0-preview.4
[0.1.0-preview.3]: https://github.com/klyroo/klyroo-agent/compare/v0.1.0-preview.2...v0.1.0-preview.3
[0.1.0-preview.2]: https://github.com/klyroo/klyroo-agent/compare/v0.1.0-preview.1...v0.1.0-preview.2
[0.1.0-preview.1]: https://github.com/klyroo/klyroo-agent/releases/tag/v0.1.0-preview.1
