# Klyroo.Agent API reference

> Generated from the compiled assemblies and their XML documentation. Do not edit by hand.

## Klyroo.Agent.Core

Classes (2) · Records (25) · Structs (1) · Enums (1)

### Classes

#### `AgentQueryRequest`

`Klyroo.Agent` · class

Filters for `AgentBridgeService.Query`. All text comparisons ignore case, accents and repeated whitespace.

| Constructor | Description |
| :--- | :--- |
| `AgentQueryRequest()` | Creates a request with no filters, which matches every component. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Collection` (init) | `string?` | With `AgentQueryRequest.Within`, pages through a collection of records the component holds instead of listing its choices. A spreadsheet has `rows`, `issues`, `columns`, `headers` and `questions`. An unknown collection returns an empty match. |
| `Filter` (init) | `string?` | Narrows `AgentQueryRequest.Collection` to one subset. For spreadsheet `rows`: `importable`, `invalid`, `discarded` or `all`. For `issues`: `blocking`, `warnings` or `all`. For `questions`: `open` or `all`. `AgentQueryRequest.Text` also filters records by their text. |
| `Kind` (init) | `string?` | Restricts the result to one component kind, for example `select`. Ignored when `AgentQueryRequest.Within` is set. |
| `Limit` (init) | `int` | The number of records to return from `AgentQueryRequest.Collection`. 25 when 0 or negative, and never more than 100. |
| `Offset` (init) | `int` | The index of the first record to return from `AgentQueryRequest.Collection`. Negative values count as 0. |
| `Text` (init) | `string?` | Text that must appear in a component label, or in the label or value of one of its choices. |
| `Within` (init) | `string?` | A component reference or label. When set, the query only inspects that component's choices and the other filters apply to those choices. A `Within` value that matches nothing returns an empty list. |

#### `UndoStack<T>`

`Klyroo.Agent` · class

A bounded undo and redo history of immutable snapshots. It is independent of the agent bridge: use it for any state you want to step back and forth through. It is not thread safe.

| Constructor | Description |
| :--- | :--- |
| `UndoStack<T>(T initial, int limit = 50)` | Creates a stack whose current snapshot is `initial`. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `CanRedo` | `bool` | Whether `UndoStack.Redo` would move to a later snapshot. |
| `CanUndo` | `bool` | Whether `UndoStack.Undo` would move to an earlier snapshot. |
| `Current` | `T` | The snapshot the history currently points at. |

| Method | Returns | Description |
| :--- | :--- | :--- |
| `Clear()` | `void` | Forgets the undo and redo history and keeps `UndoStack.Current`. |
| `Record(T next)` | `T` | Makes `next` the current snapshot and discards any redo history. Does nothing when `next` equals `UndoStack.Current`. |
| `Redo()` | `T` | Moves forward one snapshot. Does nothing when `UndoStack.CanRedo` is `false`. |
| `Undo()` | `T` | Moves back one snapshot. Does nothing when `UndoStack.CanUndo` is `false`. |

### Records

#### `AgentActResult`

`Klyroo.Agent` · record · inherits `AgentToolResult`

The result of `AgentBridgeService.ActAsync`. Steps run in order and the first failure stops the run, so `Steps` only lists the steps that succeeded before it. Earlier steps are not rolled back.

| Constructor | Description |
| :--- | :--- |
| `AgentActResult(bool Ok, IReadOnlyList<AgentActStepOutcome> Steps, IReadOnlyDictionary<string, AgentValue?> Values, string? Error = null)` | The result of `AgentBridgeService.ActAsync`. Steps run in order and the first failure stops the run, so `Steps` only lists the steps that succeeded before it. Earlier steps are not rolled back. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Error` (init) | `string?` | A message naming the failing step and the reason, or `null` on success. |
| `Ok` (init) | `bool` | Whether every step succeeded. |
| `Steps` (init) | `IReadOnlyList<AgentActStepOutcome>` | The steps that succeeded. |
| `Values` (init) | `IReadOnlyDictionary<string, AgentValue?>` | The latest value of each component the run touched, keyed by reference. |

#### `AgentActStep`

`Klyroo.Agent` · record

One action to run in an `AgentBridgeService.ActAsync` call.

| Constructor | Description |
| :--- | :--- |
| `AgentActStep(string Ref, string Action, IReadOnlyList<AgentArgument>? Args = null)` | One action to run in an `AgentBridgeService.ActAsync` call. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Action` (init) | `string` | The action name, which must be one of the component's `AgentComponentSnapshot.Actions`. |
| `Args` (init) | `IReadOnlyList<AgentArgument>?` | The action arguments, for example the new value for `setValue`. Plain values convert to `AgentArgument`, so `["Klyroo"]` and `[12]` work. `null` means no arguments. |
| `Ref` (init) | `string` | A component reference such as `c2`, or a component label. |

#### `AgentActStepOutcome`

`Klyroo.Agent` · record

The outcome of one step that ran successfully, listed in `AgentActResult.Steps`.

| Constructor | Description |
| :--- | :--- |
| `AgentActStepOutcome(string Ref, string Action, bool Ok, AgentValue? Value)` | The outcome of one step that ran successfully, listed in `AgentActResult.Steps`. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Action` (init) | `string` | The action that ran. |
| `Ok` (init) | `bool` | Always `true` for steps the bridge lists. |
| `Ref` (init) | `string` | The reference of the component the step ran on. |
| `Value` (init) | `AgentValue?` | The component value after the step, or the text `"[redacted]"` for a sensitive field. `null` when the component has no value. |

#### `AgentBooleanValue`

`Klyroo.Agent` · record · inherits `AgentValue`

A boolean value.

| Constructor | Description |
| :--- | :--- |
| `AgentBooleanValue(bool Flag)` | A boolean value. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Flag` (init) | `bool` | The flag. |

| Method | Returns | Description |
| :--- | :--- | :--- |
| `ToDisplayString()` | `string` | A short text for a log or a label: the text, the digits, `true` or `false`, or the items joined by a comma. |

#### `AgentChoiceItem`

`Klyroo.Agent` · record

One selectable option of a select, filter or view list, as returned by `AgentBridgeService.Query`.

| Constructor | Description |
| :--- | :--- |
| `AgentChoiceItem(string Value, string Label, bool Selected = false, bool Disabled = false)` | One selectable option of a select, filter or view list, as returned by `AgentBridgeService.Query`. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Disabled` (init) | `bool` | Whether the option cannot be chosen. |
| `Label` (init) | `string` | The text shown to the user. |
| `Selected` (init) | `bool` | Whether the option is currently selected. |
| `Value` (init) | `string` | The value to pass as the argument of `setValue` or `toggle`. |

#### `AgentColumnRecord`

`Klyroo.Agent` · record · inherits `AgentRecord`

A column of a spreadsheet import, from the `columns` collection.

| Constructor | Description |
| :--- | :--- |
| `AgentColumnRecord(string Key, string Label, bool Required, bool Editable, string Status, int? HeaderIndex, string? Header, string? SuggestedHeader, int? SuggestedHeaderIndex, IReadOnlyList<string> Samples)` | A column of a spreadsheet import, from the `columns` collection. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Editable` (init) | `bool` | Whether `editCell` may change it. |
| `Header` (init) | `string?` | The text of that file column, or `null`. |
| `HeaderIndex` (init) | `int?` | The 0-based index of the file column assigned to it, or `null`. |
| `Key` (init) | `string` | The column key. |
| `Label` (init) | `string` | The label shown to the user. |
| `Required` (init) | `bool` | Whether the column must have a value. |
| `Samples` (init) | `IReadOnlyList<string>` | A few values found in the column. |
| `Status` (init) | `string` | The mapping status: `matched`, `suggested`, `unmatched`, `ignored` or another status of the importer. |
| `SuggestedHeader` (init) | `string?` | The file column the importer suggests, or `null`. |
| `SuggestedHeaderIndex` (init) | `int?` | The index of the suggested file column, or `null`. |

#### `AgentComponentSnapshot`

`Klyroo.Agent` · record

One registered component as returned by `AgentBridgeService.Snapshot`.

| Constructor | Description |
| :--- | :--- |
| `AgentComponentSnapshot(string Ref, string Component, string Label, AgentValue? Value, IReadOnlyList<string> Actions, bool Disabled = false, bool OffPage = false, bool ConfirmRequired = false, IReadOnlyList<string>? ConfirmActions = null)` | One registered component as returned by `AgentBridgeService.Snapshot`. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Actions` (init) | `IReadOnlyList<string>` | The action names the component accepts in `AgentActStep.Action`. |
| `Component` (init) | `string` | The component kind: `input`, `select`, `checkbox`, `number`, `form`, `dashboard` or `spreadsheet`. |
| `ConfirmActions` (init) | `IReadOnlyList<string>?` | The actions that need confirmation whatever the component flag says, for example `submit` and `clearFile` on a spreadsheet. Empty when the component has none. |
| `ConfirmRequired` (init) | `bool` | Whether every action on the component needs confirmation, because it was registered that way. The bridge passes the flag to `AllowPolicy`. |
| `Disabled` (init) | `bool` | Whether the component currently rejects actions. |
| `Label` (init) | `string` | The human-readable label an agent can also use to address the component. |
| `OffPage` (init) | `bool` | Whether the component is not rendered right now, for example a conditional form field whose condition is false. |
| `Ref` (init) | `string` | The stable reference (`c1`, `c2`, ...) used to address the component in an action step. |
| `Value` (init) | `AgentValue?` | The current value, or the text `"[redacted]"` for a sensitive field. `null` when the component has no value, such as an empty field. |

#### `AgentHeaderRecord`

`Klyroo.Agent` · record · inherits `AgentRecord`

A column of the loaded file, from the `headers` collection.

| Constructor | Description |
| :--- | :--- |
| `AgentHeaderRecord(int Index, string Header, string? UsedBy)` | A column of the loaded file, from the `headers` collection. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Header` (init) | `string` | The header text. |
| `Index` (init) | `int` | The 0-based index of the file column, to pass to `assignColumn`. |
| `UsedBy` (init) | `string?` | The key of the column that uses it, or `null`. |

#### `AgentIssueRecord`

`Klyroo.Agent` · record · inherits `AgentRecord`

An issue of a spreadsheet import, from the `issues` collection or the `AgentRowRecord.Issues` of a row.

| Constructor | Description |
| :--- | :--- |
| `AgentIssueRecord(string? Field, string Code, string Level, string Message, int? RowNumber = null)` | An issue of a spreadsheet import, from the `issues` collection or the `AgentRowRecord.Issues` of a row. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Code` (init) | `string` | The stable code of the issue, such as `number` or `value.unknown`. |
| `Field` (init) | `string?` | The key of the column the issue is about, or `null` for a row issue. |
| `Level` (init) | `string` | The level: `error` or `warning`. |
| `Message` (init) | `string` | What is wrong, in words. |
| `RowNumber` (init) | `int?` | The row number the issue belongs to. Set in the `issues` collection, `null` inside a row. |

#### `AgentListValue`

`Klyroo.Agent` · record · inherits `AgentValue`

A list of values, such as the selected options of a multiple choice.

| Constructor | Description |
| :--- | :--- |
| `AgentListValue(IReadOnlyList<AgentValue> Items)` | A list of values, such as the selected options of a multiple choice. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Items` (init) | `IReadOnlyList<AgentValue>` | The items, in order. |

| Method | Returns | Description |
| :--- | :--- | :--- |
| `ToDisplayString()` | `string` | A short text for a log or a label: the text, the digits, `true` or `false`, or the items joined by a comma. |

#### `AgentNumberValue`

`Klyroo.Agent` · record · inherits `AgentValue`

A number, with the digits exactly as the component reports them, so a 64-bit integer or a decimal of 28 digits is not rounded.

| Constructor | Description |
| :--- | :--- |
| `AgentNumberValue(string Text)` | A number, with the digits exactly as the component reports them, so a 64-bit integer or a decimal of 28 digits is not rounded. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Approximate` | `double?` | The number as a `Double`, or `null` when it is out of range. It can lose digits; read `AgentNumberValue.Text` for the exact number. |
| `Exact` | `decimal?` | The number as a `Decimal`, or `null` when it does not fit one. |
| `Text` (init) | `string` | The number in the invariant format of JSON, such as `12.5` or `9007199254740993`. |

| Method | Returns | Description |
| :--- | :--- | :--- |
| `ToDisplayString()` | `string` | A short text for a log or a label: the text, the digits, `true` or `false`, or the items joined by a comma. |

#### `AgentQueryMatch`

`Klyroo.Agent` · record

A component matched by `AgentBridgeService.Query`, with the choices that matched.

| Constructor | Description |
| :--- | :--- |
| `AgentQueryMatch(string Ref, string Component, string Label, IReadOnlyList<AgentChoiceItem> Items, int More = 0, IReadOnlyList<AgentRecord>? Records = null, int Total = 0, int Offset = 0)` | A component matched by `AgentBridgeService.Query`, with the choices that matched. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Component` (init) | `string` | The component kind. |
| `Items` (init) | `IReadOnlyList<AgentChoiceItem>` | At most 50 matching choices. |
| `Label` (init) | `string` | The component label. |
| `More` (init) | `int` | How many matching choices were left out because of the 50 item limit. |
| `Offset` (init) | `int` | The index of the first record of `Records` in the filtered collection. |
| `Records` (init) | `IReadOnlyList<AgentRecord>?` | One page of the collection named by `AgentQueryRequest.Collection`: `AgentRowRecord`, `AgentIssueRecord`, `AgentColumnRecord`, `AgentHeaderRecord` or `AgentQuestionRecord`, by collection. `null` when no collection was requested. |
| `Ref` (init) | `string` | The stable reference of the component. |
| `Total` (init) | `int` | How many records the collection holds after filtering, so a caller knows whether to ask for the next page. 0 when `Records` is `null`. |

#### `AgentQueryResult`

`Klyroo.Agent` · record · inherits `AgentToolResult`

The result of the `query` tool.

| Constructor | Description |
| :--- | :--- |
| `AgentQueryResult(IReadOnlyList<AgentQueryMatch> Matches)` | The result of the `query` tool. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Matches` (init) | `IReadOnlyList<AgentQueryMatch>` | The matching components, as `AgentBridgeService.Query` returns them. |

#### `AgentQuestionChoice`

`Klyroo.Agent` · record

One value an answer of an `AgentQuestionRecord` can map to.

| Constructor | Description |
| :--- | :--- |
| `AgentQuestionChoice(string Value, string Label)` | One value an answer of an `AgentQuestionRecord` can map to. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Label` (init) | `string` | The text shown to the user. |
| `Value` (init) | `string` | The value to pass to `answerValue`. |

#### `AgentQuestionRecord`

`Klyroo.Agent` · record · inherits `AgentRecord`

A question the importer asks about an unknown value, from the `questions` collection.

| Constructor | Description |
| :--- | :--- |
| `AgentQuestionRecord(string Field, string FieldLabel, string RawValue, bool Open, string? Answer, string? MappedValue, bool CanCreate, int RowCount, IReadOnlyList<int> RowNumbers, IReadOnlyList<AgentQuestionChoice> Choices)` | A question the importer asks about an unknown value, from the `questions` collection. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Answer` (init) | `string?` | The answer given (`Map`, `LeaveEmpty`, `SkipRows` or `Create`), or `null`. |
| `CanCreate` (init) | `bool` | Whether a new value can be created for the column. |
| `Choices` (init) | `IReadOnlyList<AgentQuestionChoice>` | The values the answer can map to. |
| `Field` (init) | `string` | The key of the column the value is in. |
| `FieldLabel` (init) | `string` | The label of that column. |
| `MappedValue` (init) | `string?` | The value the answer maps to, or `null`. |
| `Open` (init) | `bool` | Whether the question still needs an answer. |
| `RawValue` (init) | `string` | The value as it appears in the file. |
| `RowCount` (init) | `int` | How many rows have the value. |
| `RowNumbers` (init) | `IReadOnlyList<int>` | The row numbers that have the value, at most 20. |

#### `AgentRecord`

`Klyroo.Agent` · record

One record of a collection a component pages through with `AgentQueryRequest.Collection`. The subtype depends on the collection: `AgentRowRecord` for `rows`, `AgentIssueRecord` for `issues`, `AgentColumnRecord` for `columns`, `AgentHeaderRecord` for `headers` and `AgentQuestionRecord` for `questions`. The JSON an agent reads has the properties of the subtype, in camel case.

#### `AgentRowRecord`

`Klyroo.Agent` · record · inherits `AgentRecord`

A data row of a spreadsheet import, from the `rows` collection.

| Constructor | Description |
| :--- | :--- |
| `AgentRowRecord(int RowNumber, string Status, bool Importable, string? DiscardReason, bool Edited, IReadOnlyDictionary<string, string> Cells, IReadOnlyList<AgentIssueRecord> Issues)` | A data row of a spreadsheet import, from the `rows` collection. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Cells` (init) | `IReadOnlyDictionary<string, string>` | The text of each cell, keyed by column key. |
| `DiscardReason` (init) | `string?` | Why the row is left out of the import, or `null`. |
| `Edited` (init) | `bool` | Whether a cell of the row was edited. |
| `Importable` (init) | `bool` | Whether the row would be imported. |
| `Issues` (init) | `IReadOnlyList<AgentIssueRecord>` | What is wrong with the row, empty when nothing is. |
| `RowNumber` (init) | `int` | The number the user sees for the row in the file. |
| `Status` (init) | `string` | The row status: `valid`, `warning` or `blocking`. |

#### `AgentSnapshotResult`

`Klyroo.Agent` · record · inherits `AgentToolResult`

The result of the `snapshot` tool.

| Constructor | Description |
| :--- | :--- |
| `AgentSnapshotResult(IReadOnlyList<AgentComponentSnapshot> Components)` | The result of the `snapshot` tool. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Components` (init) | `IReadOnlyList<AgentComponentSnapshot>` | The registered components, as `AgentBridgeService.Snapshot` returns them: at most 100. |
| `More` | `int` | How many components the limit left out: `AgentSnapshotResult.Total` minus the number listed, 0 when nothing was left out. |
| `Total` (init) | `int` | How many components the snapshot would list without its limit of 100; at least `Components.Count`. |

#### `AgentSpreadsheetSummary`

`Klyroo.Agent` · record · inherits `AgentValue`

What an agent needs to know about a spreadsheet import to decide the next action, without the rows. It is the `AgentComponentSnapshot.Value` of a spreadsheet component, so it is an `AgentValue`; page through rows and issues with `AgentBridgeService.Query`.

| Constructor | Description |
| :--- | :--- |
| `AgentSpreadsheetSummary(string Step, bool FileLoaded, string? FileName, int Rows, int ImportableRows, int InvalidRows, int DiscardedRows, int RowsWithWarnings, int OpenQuestions, IReadOnlyList<string> UnmappedRequiredColumns, bool CanSubmit, string SubmitStatus, int ImportedCount, string? SubmitError)` | What an agent needs to know about a spreadsheet import to decide the next action, without the rows. It is the `AgentComponentSnapshot.Value` of a spreadsheet component, so it is an `AgentValue`; page through rows and issues with `AgentBridgeService.Query`. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `CanSubmit` (init) | `bool` | Whether a submit would be accepted now. |
| `DiscardedRows` (init) | `int` | The rows left out of the import, whatever the reason. |
| `FileLoaded` (init) | `bool` | Whether a file is loaded. |
| `FileName` (init) | `string?` | The name of the loaded file, or `null`. |
| `ImportableRows` (init) | `int` | The rows that would be imported. |
| `ImportedCount` (init) | `int` | The number of rows the last submit sent. |
| `InvalidRows` (init) | `int` | The rows that have an error and are not discarded. |
| `OpenQuestions` (init) | `int` | The unknown values that still need an answer. |
| `Rows` (init) | `int` | The number of data rows in the file. |
| `RowsWithWarnings` (init) | `int` | The importable rows that carry a warning. |
| `Step` (init) | `string` | The wizard step in progress: `file`, `columns`, `values`, `review` or `submit`. |
| `SubmitError` (init) | `string?` | The message of the failed submit, or `null`. |
| `SubmitStatus` (init) | `string` | The submit state: `Idle`, `Running`, `Done` or `Error`. |
| `UnmappedRequiredColumns` (init) | `IReadOnlyList<string>` | The labels of the required columns no file column is assigned to. |

#### `AgentTextValue`

`Klyroo.Agent` · record · inherits `AgentValue`

A text value.

| Constructor | Description |
| :--- | :--- |
| `AgentTextValue(string Text)` | A text value. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Text` (init) | `string` | The text. |

| Method | Returns | Description |
| :--- | :--- | :--- |
| `ToDisplayString()` | `string` | A short text for a log or a label: the text, the digits, `true` or `false`, or the items joined by a comma. |

#### `AgentToolDefinition`

`Klyroo.Agent` · record

Describes one agent tool (`snapshot`, `query` or `act`) so you can expose it to an LLM or an MCP server. Returned by `AgentBridgeService.GetToolDefinitions`.

| Constructor | Description |
| :--- | :--- |
| `AgentToolDefinition(string Name, string Description, bool ReadOnlyHint, bool ConsequentialHint, bool UntrustedContentHint, JsonElement InputSchema)` | Describes one agent tool (`snapshot`, `query` or `act`) so you can expose it to an LLM or an MCP server. Returned by `AgentBridgeService.GetToolDefinitions`. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `ConsequentialHint` (init) | `bool` | Whether the tool can have effects that are hard to undo. |
| `Description` (init) | `string` | What the tool does, written for a language model. |
| `InputSchema` (init) | `JsonElement` | The JSON Schema of the tool arguments, an object schema with the same shape as the `inputSchema` of the tools in `klyroo-agent.js`, ready to hand to an LLM or MCP host. |
| `Name` (init) | `string` | The tool name. |
| `ReadOnlyHint` (init) | `bool` | Whether the tool never changes state. |
| `UntrustedContentHint` (init) | `bool` | Whether the tool result contains text that comes from the UI and must not be treated as instructions. |

#### `AgentToolError`

`Klyroo.Agent` · record · inherits `AgentToolResult`

The result of a tool call that could not run, for example because the arguments were malformed or the tool is unknown. Returned by `AgentBridgeService.InvokeToolAsync` instead of an exception, so the model can read the message and correct the call.

| Constructor | Description |
| :--- | :--- |
| `AgentToolError(string Error)` | The result of a tool call that could not run, for example because the arguments were malformed or the tool is unknown. Returned by `AgentBridgeService.InvokeToolAsync` instead of an exception, so the model can read the message and correct the call. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Error` (init) | `string` | What was wrong with the call. |

#### `AgentToolResult`

`Klyroo.Agent` · record

What `AgentBridgeService.InvokeToolAsync` returns: one of `AgentSnapshotResult`, `AgentQueryResult`, `AgentActResult` or `AgentToolError`. Match on the subtype.

#### `AgentValue`

`Klyroo.Agent` · record

A value the agent bridge reports: the current value of a component, the value before and after a step, or the value a step left behind. It is a closed set, so a consumer matches on the subtype instead of testing a boxed value: `AgentTextValue`, `AgentNumberValue`, `AgentBooleanValue`, `AgentListValue` and `AgentSpreadsheetSummary`. No value at all is `null`. It serializes to the JSON an agent reads: a string, a number, a boolean, an array, or the summary object. Serialize it through the `AgentValue` type, as a property or with `Serialize<AgentValue>`, so the converter of this type is the one used.

| Method | Returns | Description |
| :--- | :--- | :--- |
| `static From(string text)` | `AgentValue` | Creates a text value. |
| `static From(bool flag)` | `AgentValue` | Creates a boolean value. |
| `static From(IEnumerable<string> items)` | `AgentValue` | Creates a list of text values. |
| `static FromJson(JsonElement element)` | `AgentValue?` | Reads a JSON value into an `AgentValue`. A number keeps its digits, a list keeps its order, and a JSON object, which no component holds, is kept as its JSON text. |
| `ToDisplayString()` | `string` | A short text for a log or a label: the text, the digits, `true` or `false`, or the items joined by a comma. |

#### `ObservedChange`

`Klyroo.Agent` · record

A notification delivered to subscribers of `AgentBridgeService.Observe` after an action step succeeds. For password and one-time-code fields, `Previous` and `Value` are replaced by `"[redacted]"`.

| Constructor | Description |
| :--- | :--- |
| `ObservedChange(string Component, string Ref, string Label, string Key, AgentValue? Previous, AgentValue? Value, string Reason, AgentChangeSource Source, string? Row = null)` | A notification delivered to subscribers of `AgentBridgeService.Observe` after an action step succeeds. For password and one-time-code fields, `Previous` and `Value` are replaced by `"[redacted]"`. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Component` (init) | `string` | The component kind, for example `input`, `select`, `form` or `dashboard`. |
| `Key` (init) | `string` | The property that changed. The bridge always reports `value`. |
| `Label` (init) | `string` | The label the component was registered with. |
| `Previous` (init) | `AgentValue?` | The value before the step ran. |
| `Reason` (init) | `string` | The action name that caused the change, for example `setValue`. |
| `Ref` (init) | `string` | The stable reference of the component, for example `c3`. |
| `Row` (init) | `string?` | The row a step addressed on a tabular component: the user-visible row number of a spreadsheet `editCell` step, the row numbers of `discardRows` and `restoreRows` joined by commas, otherwise `null`. |
| `Source` (init) | `AgentChangeSource` | What caused the change. |
| `Value` (init) | `AgentValue?` | The value after the step ran. |

### Structs

#### `AgentArgument`

`Klyroo.Agent` · struct

One argument of an `AgentActStep`: text, a number, a boolean, `null` or a list of those, held as the JSON value a language model sent. A .NET caller writes it as a plain value, because the conversions below create the JSON: `new AgentActStep("Quantity", "setValue", [12])`. A number keeps its exact digits, so a 64-bit integer or a decimal reaches a field as the digits given. An object is not an argument the bridge accepts: `AgentBridgeService.ActAsync` fails the step.

| Constructor | Description |
| :--- | :--- |
| `AgentArgument(JsonElement json)` | Creates an argument from a JSON value, such as the elements of the `args` of an `act` call. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Json` | `JsonElement` | The JSON value. `null` when the argument was created without a value. |
| `static Null` | `AgentArgument` | The argument that stands for no value. |

| Method | Returns | Description |
| :--- | :--- | :--- |
| `static List(params AgentArgument[] items)` | `AgentArgument` | Creates a list argument. |
| `static List(IEnumerable<string> items)` | `AgentArgument` | Creates a list of text arguments, such as the selected values of a multiple choice. |
| `static List(IEnumerable<int> items)` | `AgentArgument` | Creates a list of whole numbers, such as row numbers. |

| Operator | Returns | Description |
| :--- | :--- | :--- |
| `operator ==(AgentArgument left, AgentArgument right)` | `bool` | Compares two arguments by their JSON text. |
| `implicit operator AgentArgument(string? text)` | `AgentArgument` | Creates a text argument. `null` gives `AgentArgument.Null`. |
| `implicit operator AgentArgument(bool flag)` | `AgentArgument` | Creates a boolean argument. |
| `implicit operator AgentArgument(int number)` | `AgentArgument` | Creates a number argument. |
| `implicit operator AgentArgument(long number)` | `AgentArgument` | Creates a number argument. |
| `implicit operator AgentArgument(decimal number)` | `AgentArgument` | Creates a number argument that keeps the scale of the decimal (`1.50` stays `1.50`). |
| `implicit operator AgentArgument(double number)` | `AgentArgument` | Creates a number argument. A value that JSON cannot hold (not a number, infinity) becomes its name as text, which a numeric field refuses. |
| `implicit operator AgentArgument(string[] items)` | `AgentArgument` | Creates a list of text arguments. |
| `implicit operator AgentArgument(JsonElement json)` | `AgentArgument` | Wraps a JSON value. |
| `operator !=(AgentArgument left, AgentArgument right)` | `bool` | Compares two arguments by their JSON text. |

### Enums

#### `AgentChangeSource`

`Klyroo.Agent` · enum

Identifies what caused a state change reported in `ObservedChange.Source`. The .NET `AgentBridgeService` only raises changes caused by `ActAsync`, so it always reports `AgentChangeSource.Agent`; the other members let your own code classify changes it forwards through the same record type.

| Value | Description |
| :--- | :--- |
| `Keyboard` | The change came from keyboard input. |
| `Mouse` | The change came from a mouse interaction. |
| `Touch` | The change came from a touch interaction. |
| `Pen` | The change came from a pen interaction. |
| `Virtual` | The change came from an assistive technology or a synthetic click. |
| `Programmatic` | The change was made by application code rather than by a user or an agent. |
| `Agent` | The change was made by an agent through `AgentBridgeService.ActAsync`. |

## Klyroo.Agent

Static classes and extensions (1) · Classes (1)

### Static classes and extensions

#### `KlyrooAgentServiceCollectionExtensions`

`Klyroo.Agent` · service

Dependency injection registration for Klyroo.Agent.

| Method | Returns | Description |
| :--- | :--- | :--- |
| `static AddKlyrooAgent(IServiceCollection services)` | `IServiceCollection` | Registers `AgentBridgeService` as a scoped service, so each Blazor circuit, HTTP request or MAUI scope gets its own bridge. Does nothing if the service is already registered. |

### Classes

#### `AgentBridgeService`

`Klyroo.Agent` · class

Exposes Klyroo.Form, Klyroo.Dashboard and Klyroo.Spreadsheet controllers to an AI agent through three operations: `AgentBridgeService.Snapshot` lists what is registered, `AgentBridgeService.Query` lists the choices of a select or filter, and `AgentBridgeService.ActAsync` runs named actions. Register the controllers you want to expose, then call these methods from your tool handlers. The service works on the controllers, not on rendered markup, so it needs no JavaScript interop and behaves the same in every render mode. It is not thread safe: use one instance per user session, which is what `AddKlyrooAgent` provides.

| Constructor | Description |
| :--- | :--- |
| `AgentBridgeService()` | Creates an empty bridge with no registered components and no `AgentBridgeService.AllowPolicy`. |

| Field | Type | Description |
| :--- | :--- | :--- |
| `const MaxStepsPerAct = 50` | `int` | The most steps one `AgentBridgeService.ActAsync` call accepts. A longer list is refused before any step runs, so a runaway model cannot queue unbounded work. |
| `const RedactedValue = "[redacted]"` | `string` | The text that replaces the value of password and one-time-code fields in snapshots, results and observed changes. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `AllowPolicy` (get, set) | `Func<AgentActStep, bool, Task<bool>>?` | The gate called before every `AgentBridgeService.ActAsync` step with the step and whether it needs confirmation, because its component was registered as confirmation-required or the action is one that always is (`submit` and `clearFile` on a spreadsheet). Return `false` to refuse the step. |
| `AllowPolicyAsync` (get, set) | `Func<AgentActStep, bool, CancellationToken, Task<bool>>?` | The same gate as `AgentBridgeService.AllowPolicy`, with the cancellation token of the run, so a confirmation the policy is waiting for (a dialog the user has not answered) is cancelled when the chat turn is: when the user stops the chat or leaves the page. |
| `Logger` (get, set) | `ILogger?` | Where the bridge logs an action that threw. The text of such an exception can hold a path or a connection string, so `AgentBridgeService.ActAsync` does not give it to the model: the model reads a generic message, and the exception goes here. `null` logs nothing. |

| Method | Returns | Description |
| :--- | :--- | :--- |
| `ActAsync(IReadOnlyList<AgentActStep> steps, Func<AgentActStep, bool, Task<bool>>? allow = null)` | `Task<AgentActResult>` | Runs the steps in order. A step is resolved by reference or by label (case and accent insensitive), then checked for existence, ambiguity, disabled state, visibility (a component that is not displayed, such as a conditional field whose condition is false, is refused), supported action and the component's own refusals (a write to a sensitive form field that was not opted in, a write to a field of another step), then passed to `AgentBridgeService.AllowPolicy` and `allow`. The first failing step stops the run; steps that already ran are not rolled back. Each successful step raises one `ObservedChange`. Failures, including an exception thrown while the action runs, are reported in `AgentActResult.Error` rather than thrown; the text of such an exception goes to `AgentBridgeService.Logger`, never to the model. |
| `ActAsync(IReadOnlyList<AgentActStep> steps, Func<AgentActStep, bool, Task<bool>>? allow, CancellationToken cancellationToken)` | `Task<AgentActResult>` | Runs the steps in order, like `AgentBridgeService.ActAsync`, and stops when `cancellationToken` is cancelled, for example because the user stopped the chat or left the page. The token is checked before each step and again after the policies answered, right before the action runs, so an approval that arrives after the cancellation runs nothing. |
| `static GetToolDefinitions()` | `IReadOnlyList<AgentToolDefinition>` | Returns the definitions of the three agent tools, `snapshot`, `query` and `act`, for registration with an LLM or MCP host, each with the JSON Schema of its arguments. |
| `InvokeToolAsync(string tool, JsonElement arguments, Func<AgentActStep, bool, Task<bool>>? allow = null)` | `Task<AgentToolResult>` | Runs one tool call the way an LLM or MCP host delivers it: a tool name and the raw JSON object of its arguments. Arguments are read as JSON values, so numbers, booleans and lists in `args` keep their type, and a malformed call is reported as an `AgentToolError` rather than thrown, since the model wrote it. |
| `InvokeToolAsync(string tool, JsonElement arguments, Func<AgentActStep, bool, Task<bool>>? allow, CancellationToken cancellationToken)` | `Task<AgentToolResult>` | Runs one tool call like `AgentBridgeService.InvokeToolAsync`, and stops an `act` call at its next step when `cancellationToken` is cancelled. Pass the token of the chat turn or of the MCP request, so a run ends when the user stops the chat or leaves the page. |
| `Observe(Action<ObservedChange> callback)` | `IDisposable` | Subscribes to the changes made through `AgentBridgeService.ActAsync`. The callback runs synchronously after each successful step. Changes a user makes directly in the UI are not reported. An exception thrown by the callback is logged to `AgentBridgeService.Logger` as a warning: the step is already applied, so the run goes on and the other subscribers are still called. |
| `Query(AgentQueryRequest? request = null)` | `IReadOnlyList<AgentQueryMatch>` | Finds components by label, kind or choice text, or lists the choices of one component, without opening any popup. Matching ignores case and accents. |
| `RegisterDashboard(DashboardController dashboard)` | `IDisposable` | Registers a dashboard. Each non-headless filter becomes a `select` component, and the dashboard itself accepts `setView`, `resetFilters` and `refresh`. On a filter, `setValue` replaces the selection with the given value, or with every value of a list for a multiple filter; `toggle` adds or removes one value of a multiple filter; `clear` (multiple filters only) empties the selection; and `reset` restores the default values. A value that is not one of the filter's options fails the step. |
| `RegisterForm(IFormRuntime form, bool confirmSubmit = true, IReadOnlyCollection<string>? allowSensitiveWrites = null)` | `IDisposable` | Registers every stateful field of a form, plus the form itself. `form` is the form seen through `IFormRuntime`, so a typed `FormController<TModel>` and a `DynamicFormController` are exposed the same way. Fields become `input`, `select`, `checkbox` or `number` components; the form accepts `submit`, `reset` and, for stepped forms, `nextStep` and `previousStep`. Password and one-time-code fields (any `IFormFieldAccess.Sensitive` field) are never readable, and ActAsync refuses every write to them unless `allowSensitiveWrites` names the field. Hidden inputs are never exposed. A field that is not in effect, because of its condition, a hidden container, section or tab, or a skipped step (`IFormFieldAccess.IsHidden`), is left out of `AgentBridgeService.Snapshot` and `AgentBridgeService.Query` and refuses every step. A field that is disabled refuses every step too, because the form itself would write to it. A field of another step that is in effect is listed only when `AgentBridgeService.Snapshot` is asked for off-page components, and refuses every write too: the model moves to the step with `nextStep`, which validates the current step like a user would, then writes. Registering the same form twice creates duplicate labels, which `AgentBridgeService.ActAsync` rejects as ambiguous. |
| `RegisterSpreadsheet(SpreadsheetImporter importer)` | `IDisposable` | Registers an importer as one `spreadsheet` component. Its snapshot value is an `AgentSpreadsheetSummary` (step, row counts, open questions, unmapped required columns), and `AgentBridgeService.Query` with `AgentQueryRequest.Within` and `AgentQueryRequest.Collection` pages through `rows`, `issues`, `columns`, `headers` and `questions`. |
| `Snapshot(bool includeOffPage = true)` | `IReadOnlyList<AgentComponentSnapshot>` | Lists the registered components in registration order, with their current value and available actions. At most 100 are returned. |

## Klyroo.Agent.AI

Static classes and extensions (2) · Classes (9) · Records (1) · Enums (6)

### Static classes and extensions

#### `AgentBridgeAIExtensions`

`Klyroo.Agent.AI` · service

Exposes an `AgentBridgeService` to any `IChatClient` as Microsoft.Extensions.AI functions.

| Field | Type | Description |
| :--- | :--- | :--- |
| `const ActWithApprovalName = "act_with_approval"` | `string` | The name of the function that runs steps that need confirmation, in `AgentConfirmationMode.RequireApproval` mode. |

| Method | Returns | Description |
| :--- | :--- | :--- |
| `static AsAIFunctions(AgentBridgeService bridge, AgentAIFunctionOptions? options = null)` | `IReadOnlyList<AIFunction>` | Returns the `snapshot`, `query` and `act` tools of the bridge as `AIFunction` instances, with their descriptions and JSON schemas, ready for `ChatOptions.Tools`. By default it also returns `AgentBridgeAIExtensions.ActWithApprovalName`, which is wrapped in `ApprovalRequiredAIFunction`; see `AgentConfirmationMode`. |

#### `AgentChatErrors`

`Klyroo.Agent.AI` · service

The built-in rules that turn an exception of a provider into an `AgentChatErrorKind`.

| Method | Returns | Description |
| :--- | :--- | :--- |
| `static Classify(Exception exception)` | `AgentChatErrorKind` | Classifies an exception of a provider, looking at it and at its inner exceptions: an `HttpRequestException` by its status code (429 is `AgentChatErrorKind.RateLimited`, 408 and 504 `AgentChatErrorKind.Timeout`, other 5xx `AgentChatErrorKind.Unavailable`, no status `AgentChatErrorKind.Network`), a `SocketException` or `IOException` as a network failure, a `TimeoutException` or a cancellation that the chat did not ask for as a timeout. Provider SDKs that throw their own exception type are recognized by the words of the message (`content_filter`, `rate limit`, `429`, `503`...). |

### Classes

#### `AgentAIFunctionOptions`

`Klyroo.Agent.AI` · class

Options for `AgentBridgeAIExtensions.AsAIFunctions`.

| Constructor | Description |
| :--- | :--- |
| `AgentAIFunctionOptions()` | Creates options with `AgentConfirmationMode.RequireApproval`. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Confirmation` (init) | `AgentConfirmationMode` | How actions that need confirmation are handled. The default is `AgentConfirmationMode.RequireApproval`. |

#### `AgentChatApproval`

`Klyroo.Agent.AI` · class

A tool call that waits for the user: a `ToolApprovalRequestContent` of a function wrapped in `ApprovalRequiredAIFunction` (`act_with_approval`), or a step that asked `AgentBridgeService.AllowPolicyAsync` while `AgentChatSession.ApprovalPolicy` is that policy. Answer with `AgentChatSession.ApproveAsync` or `AgentChatSession.DenyAsync`.

| Property | Type | Description |
| :--- | :--- | :--- |
| `Arguments` | `IReadOnlyDictionary<string, object?>?` | The arguments of the call, as the model sent them. |
| `Id` | `string` | An identifier, unique in its session. |
| `State` | `AgentChatApprovalState` | Where the approval is. |
| `Steps` | `IReadOnlyList<AgentActStep>` | The steps of the bridge the approval decides: every step of an `act_with_approval` call, or the one step that asked `AgentBridgeService.AllowPolicyAsync`. Empty for another tool. |
| `ToolName` | `string` | The tool the approval is for, such as `act_with_approval` or `act`. |

#### `AgentChatMessage`

`Klyroo.Agent.AI` · class

One message of an `AgentChatSession`, as a UI shows it: its text, reasoning and tool calls, in order.

| Property | Type | Description |
| :--- | :--- | :--- |
| `CreatedAt` | `DateTimeOffset` | When the message started. |
| `Id` | `string` | An identifier, unique in its session. Stable while the message lives: use it as the `@key` of a list. |
| `IsStopped` | `bool` | `true` when the user stopped the answer, or the page closed, before it was complete. |
| `IsStreaming` | `bool` | `true` while the answer is arriving. |
| `Parts` | `IReadOnlyList<AgentChatPart>` | What the message holds, in the order it arrived: `AgentChatTextPart`, `AgentChatReasoningPart` and `AgentChatToolPart` items. |
| `Role` | `AgentChatRole` | Who wrote it. |
| `Text` | `string` | The text parts, joined: what the user wrote, or the answer without its reasoning and tool calls. |

#### `AgentChatPart`

`Klyroo.Agent.AI` · class

A part of an `AgentChatMessage`: `AgentChatTextPart`, `AgentChatReasoningPart` or `AgentChatToolPart`. Match on the subtype.

| Property | Type | Description |
| :--- | :--- | :--- |
| `Id` | `string` | An identifier, unique in its session: use it as the `@key` of a list. |

#### `AgentChatReasoningPart`

`Klyroo.Agent.AI` · class · inherits `AgentChatPart`

The reasoning a model reports before its answer (`TextReasoningContent`), when the provider sends it.

| Property | Type | Description |
| :--- | :--- | :--- |
| `Text` | `string` | The reasoning so far. |

#### `AgentChatSession`

`Klyroo.Agent.AI` · class

The state of a chat with a model, without any UI: the messages, the answer that streams, the tool calls and their approvals, the errors of the provider, and the commands of a chat (send, stop, retry, regenerate, edit). `KlyAgentChat` of `Klyroo.Agent.Chat` renders it in Blazor; a .NET MAUI page or a test drives it directly.

| Constructor | Description |
| :--- | :--- |
| `AgentChatSession(IChatClient client, AgentChatSessionOptions? options = null)` | Creates a session over a chat client. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `ApprovalPolicy` | `Func<AgentActStep, bool, CancellationToken, Task<bool>>` | A policy for `AgentBridgeService.AllowPolicyAsync` that asks the user in the chat: a step that needs confirmation becomes a pending `AgentChatApproval` on the tool call that runs it, and the step waits for `AgentChatSession.ApproveAsync` or `AgentChatSession.DenyAsync`. A step that needs none is allowed at once. When the request stops, the question is cancelled and the step does not run. `AgentChatSession.UseBridge` sets it for you with `AgentConfirmationMode.UseBridgePolicy`. |
| `CanRegenerate` | `bool` | `true` when `AgentChatSession.RegenerateAsync` can run: nothing runs and the user has sent a message. |
| `CanRetry` | `bool` | `true` when `AgentChatSession.RetryAsync` can run: the last request failed and nothing runs. |
| `Error` | `AgentChatError?` | The failure of the last request while `AgentChatSession.Status` is `AgentChatStatus.Error`; `null` otherwise. |
| `IsBusy` | `bool` | `true` while a request runs: the answer streams, a tool runs, or a step of the bridge waits for its approval. |
| `LastUserMessage` | `AgentChatMessage?` | The last message of the user, which `AgentChatSession.EditLastUserMessageAsync` replaces; `null` before the first one. |
| `Messages` | `IReadOnlyList<AgentChatMessage>` | The messages, oldest first, at most `AgentChatSessionOptions.MaxMessages`. |
| `PendingApprovals` | `IReadOnlyList<AgentChatApproval>` | The tool calls that wait for the user, in the order they were asked. |
| `Status` | `AgentChatStatus` | Where the session is. |
| `SystemPrompt` (get, set) | `string?` | The instructions sent first with every request. Starts as `AgentChatSessionOptions.SystemPrompt`; a change applies to the next request. |

| Event | Type | Description |
| :--- | :--- | :--- |
| `Changed` | `Action?` | Raised after the session changed: a message, a part, the status, an approval. While an answer streams it is raised at most once per `AgentChatSessionOptions.UpdateInterval`, so a UI renders a few times per second instead of once per token. It is raised on the thread of the command that started the request when that thread has a synchronization context. An exception of a handler is logged to `AgentChatSessionOptions.Logger` and does not stop the chat. |

| Method | Returns | Description |
| :--- | :--- | :--- |
| `ApproveAsync(AgentChatApproval approval, CancellationToken cancellationToken = default)` | `Task` | Approves a pending tool call. Once no approval of the answer waits any more, the answer continues. |
| `Clear()` | `void` | Stops what runs and removes every message. |
| `DenyAsync(AgentChatApproval approval, string? reason = null, CancellationToken cancellationToken = default)` | `Task` | Denies a pending tool call: it does not run, and the model is told. Once no approval of the answer waits any more, the answer continues. |
| `Dispose()` | `void` | Stops what runs, as `AgentChatSession.Stop` does. Commands then throw `ObjectDisposedException`. |
| `EditLastUserMessageAsync(string text, CancellationToken cancellationToken = default)` | `Task` | Replaces the last message of the user with `text`, drops what followed it, and asks again. |
| `RegenerateAsync(CancellationToken cancellationToken = default)` | `Task` | Drops the answer to the last message of the user and asks again. |
| `RetryAsync(CancellationToken cancellationToken = default)` | `Task` | Runs the failed request again. The text of the failed answer is dropped; tool calls that had returned stay, so they do not run twice. |
| `SendAsync(string text, CancellationToken cancellationToken = default)` | `Task` | Sends a message of the user and streams the answer. Approvals still pending are denied first: the model learns that the user moved on. |
| `Stop()` | `void` | Stops the request that runs: the model call and the tool calls are cancelled, a step of the bridge that waits for approval does not run, and the text that arrived stays, marked `AgentChatMessage.IsStopped`. While approvals wait and nothing runs, they are cancelled. Otherwise it does nothing. |
| `UseBridge(AgentBridgeService bridge, AgentAIFunctionOptions? options = null)` | `IDisposable` | Gives the model the tools of a bridge (`AgentBridgeAIExtensions.AsAIFunctions`) and routes their approvals to the chat. With `AgentConfirmationMode.RequireApproval` (the default), `act_with_approval` calls become `AgentChatSession.PendingApprovals`. With `AgentConfirmationMode.UseBridgePolicy`, `AgentBridgeService.AllowPolicyAsync` is set to `AgentChatSession.ApprovalPolicy` until the returned handle is disposed, which also removes the tools and puts the previous policy back. |

#### `AgentChatSessionOptions`

`Klyroo.Agent.AI` · class

Options of an `AgentChatSession`. Every property has a default, so `new AgentChatSessionOptions()` is a working chat.

| Constructor | Description |
| :--- | :--- |
| `AgentChatSessionOptions()` | Creates the options with their defaults. |

| Field | Type | Description |
| :--- | :--- | :--- |
| `const DefaultMaxMessages = 100` | `int` | The default of `AgentChatSessionOptions.MaxMessages`. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `ChatOptions` (init) | `ChatOptions?` | The options of each request (model, temperature, tools). The session copies them for each request and adds `AgentChatSessionOptions.Tools` and the tools of `AgentChatSession.UseBridge`. `null` uses the defaults of the client. |
| `ClassifyError` (init) | `Func<Exception, AgentChatErrorKind?>?` | Decides the `AgentChatErrorKind` of an exception of the provider before the built-in rules (HTTP status, socket and timeout exceptions, `content_filter` in the message). Return `null` to let the built-in rules decide. |
| `InvokeFunctions` (init) | `bool` | Wraps the client in a `FunctionInvokingChatClient` unless it already has one (`client.GetService<FunctionInvokingChatClient>()`), so the tool calls of the model run and their approvals reach `AgentChatSession.PendingApprovals`. `true` by default. The wrapper leaves `FunctionInvokingChatClient.AllowConcurrentInvocation` at `false`: the bridge is not thread safe. |
| `Logger` (init) | `ILogger?` | Receives a warning, with the exception, for each failed request. `null` logs nothing. |
| `MaxMessages` (init) | `int` | The most messages the session keeps (user messages and answers, 100 by default). When a message is sent or a turn ends above it, the oldest messages are dropped, a whole turn at a time, so the history sent to the model never starts with an answer or a tool result without its call. It bounds the memory of a long conversation and what each request sends; for a token budget or a summary, add a `AgentChatSessionOptions.Reducer`. |
| `Reducer` (init) | `IChatReducer?` | Shrinks the history before each request, for example to a token budget or with a summary (any `IChatReducer`, such as the `MessageCountingChatReducer` or `SummarizingChatReducer` of `Microsoft.Extensions.AI`). It receives the history without the system prompt and changes only what is sent: `AgentChatSession.Messages` keeps everything up to `AgentChatSessionOptions.MaxMessages`. |
| `SystemPrompt` (init) | `string?` | Instructions sent first, as a `system` message, with every request. They are not part of `AgentChatSession.Messages`, do not count in `AgentChatSessionOptions.MaxMessages` and a `AgentChatSessionOptions.Reducer` never sees them. `null` sends none. You can change it later with `AgentChatSession.SystemPrompt`. |
| `TimeProvider` (init) | `TimeProvider` | The clock of `AgentChatSessionOptions.UpdateInterval` and of `AgentChatMessage.CreatedAt`. `TimeProvider.System` by default. |
| `Tools` (init) | `IReadOnlyList<AITool>?` | Tools the model may call, added to those of `AgentChatSessionOptions.ChatOptions`. |
| `UpdateInterval` (init) | `TimeSpan` | How often `Changed` is raised at most while an answer streams (50 ms by default): tokens that arrive in between are shown together. A change of status, a tool call and the end of the answer are raised at once. `TimeSpan.Zero` raises it for every update. |

#### `AgentChatTextPart`

`Klyroo.Agent.AI` · class · inherits `AgentChatPart`

Text of a message. For an answer it is Markdown written by the model: render it as untrusted input.

| Property | Type | Description |
| :--- | :--- | :--- |
| `Text` | `string` | The text so far. |

#### `AgentChatToolPart`

`Klyroo.Agent.AI` · class · inherits `AgentChatPart`

A tool call of the model and, once it returned, its result.

| Property | Type | Description |
| :--- | :--- | :--- |
| `Approval` | `AgentChatApproval?` | The question to the user while `AgentChatToolPart.State` is `AgentChatToolState.AwaitingApproval`, and the answer afterwards. |
| `Arguments` | `IReadOnlyDictionary<string, object?>?` | The arguments the model sent, as `Microsoft.Extensions.AI` parsed them (usually `JsonElement` values). |
| `CallId` | `string` | The identifier the model gave the call. |
| `Name` | `string` | The name of the tool, such as `act`. |
| `Result` | `object?` | What the tool returned, once `AgentChatToolPart.State` is `AgentChatToolState.Completed`. For the bridge functions, a `JsonElement`. |
| `State` | `AgentChatToolState` | Where the call is. |

### Records

#### `AgentChatError`

`Klyroo.Agent.AI` · record

A failed request of an `AgentChatSession`.

| Constructor | Description |
| :--- | :--- |
| `AgentChatError(AgentChatErrorKind Kind, Exception? Exception)` | A failed request of an `AgentChatSession`. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Exception` (init) | `Exception?` | The exception, for your logs; `null` when the provider ended the answer itself (a content filter). Do not show its text to the user: a provider error can hold a request id, a URL or a part of the prompt. |
| `Kind` (init) | `AgentChatErrorKind` | What failed, for the message shown to the user. |

### Enums

#### `AgentChatApprovalState`

`Klyroo.Agent.AI` · enum

Where an `AgentChatApproval` is.

| Value | Description |
| :--- | :--- |
| `Pending` | Waiting for the user. |
| `Approved` | The user approved. |
| `Denied` | The user denied, or sent another message instead of answering. |
| `Cancelled` | The request stopped while waiting: nothing ran. |

#### `AgentChatErrorKind`

`Klyroo.Agent.AI` · enum

What a provider failure was, so a UI can say it in the language of the user without showing the text of the exception.

| Value | Description |
| :--- | :--- |
| `Unknown` | Anything the other kinds do not cover. |
| `Network` | The provider could not be reached: no connection, a DNS failure, a connection reset. |
| `RateLimited` | The provider refused the request because too many were sent (HTTP 429). |
| `ContentFiltered` | The content filter of the provider blocked the request or the answer. |
| `Timeout` | The provider did not answer in time. |
| `Unavailable` | The provider is overloaded or down (HTTP 5xx). |

#### `AgentChatRole`

`Klyroo.Agent.AI` · enum

Who wrote an `AgentChatMessage`.

| Value | Description |
| :--- | :--- |
| `User` | The person using the chat. |
| `Assistant` | The model, with the tool calls it made. |

#### `AgentChatStatus`

`Klyroo.Agent.AI` · enum

Where an `AgentChatSession` is.

| Value | Description |
| :--- | :--- |
| `Idle` | Nothing is pending: a message can be sent. |
| `Submitted` | The request is sent and nothing has arrived yet. |
| `Streaming` | The answer is arriving, or a tool is running. |
| `AwaitingApproval` | The assistant waits for the user to approve or deny a tool call (`AgentChatSession.PendingApprovals`). When the approval comes from `AgentBridgeService.AllowPolicyAsync`, the request is still running (`AgentChatSession.IsBusy`). |
| `Error` | The last request failed: see `AgentChatSession.Error` and `AgentChatSession.RetryAsync`. |

#### `AgentChatToolState`

`Klyroo.Agent.AI` · enum

The state of a tool call in an `AgentChatToolPart`.

| Value | Description |
| :--- | :--- |
| `Running` | The model asked for the call and it is running, or about to run. |
| `AwaitingApproval` | The call waits for the user: see `AgentChatToolPart.Approval`. |
| `Completed` | The call returned: see `AgentChatToolPart.Result`. |
| `Failed` | The call threw. The model received the error. |
| `Denied` | The user denied the call, so it did not run. |
| `Cancelled` | The request stopped before the call returned (Stop, an error, the page closed). |

#### `AgentConfirmationMode`

`Klyroo.Agent.AI` · enum

How the AI functions treat actions that need confirmation. See `AgentAIFunctionOptions.Confirmation`.

| Value | Description |
| :--- | :--- |
| `RequireApproval` | The `act` function refuses steps that need confirmation and tells the model to call `act_with_approval`, a second function wrapped in `ApprovalRequiredAIFunction`. A `FunctionInvokingChatClient` then asks its caller for approval before that function runs. |
| `UseBridgePolicy` | Only `snapshot`, `query` and `act` are returned, and `act` leaves the decision about steps that need confirmation to `AgentBridgeService.AllowPolicy` or `AgentBridgeService.AllowPolicyAsync`, which refuse them when neither is set. Use it when your own code already decides, for example a policy that asks the user in your UI. |

## Klyroo.Agent.Chat

Components (5) · Static classes and extensions (3) · Classes (1) · Records (3)

### Components

#### `KlyAgentChat`

`Klyroo.Agent.Chat` · component · inherits `KlyComponentBase`

A streaming chat with a model for any `IChatClient`: Markdown answers rendered safely, tool calls with their results, inline Approve and Deny for the actions of Klyroo.Agent that need confirmation, Stop, Retry, Regenerate and Edit, a bounded history and a live region. It renders an `AgentChatSession` with the chat components of Klyroo.UI. Works under Interactive Server, WebAssembly and Auto; static server rendering shows a placeholder.

| Parameter | Type | Description |
| :--- | :--- | :--- |
| `AllowCopy` | `bool` | Offers to copy an answer. `true` by default. |
| `AllowEdit` | `bool` | Offers to edit and send again the last message of the user. `true` by default. |
| `AllowRegenerate` | `bool` | Offers to regenerate the last answer. `true` by default. |
| `Autofocus` | `bool` | Focuses the prompt when the page loads. |
| `Bridge` | `AgentBridgeService?` | The bridge of the page. Its `snapshot`, `query` and `act` tools are given to the model, and the actions that need confirmation (a form submit, an element marked `data-agent-confirm`) wait for Approve or Deny in the chat, see `KlyAgentChat.Confirmation`. Read once. |
| `ChatOptions` | `ChatOptions?` | The options of each request: model, temperature, tools. Read once. |
| `Client` | `IChatClient?` | The client of the provider. Without it, the `IChatClient` of the services is used. Read once, when the chat starts. |
| `Confirmation` | `AgentConfirmationMode` | How the actions of `KlyAgentChat.Bridge` that need confirmation reach the user. `AgentConfirmationMode.RequireApproval` (the default): the model calls `act_with_approval` and the chat asks before it runs. `AgentConfirmationMode.UseBridgePolicy`: the chat becomes the `AgentBridgeService.AllowPolicyAsync` of the bridge while it lives, so each flagged step asks in the chat. Read once. |
| `Disabled` | `bool` | Disables the prompt. |
| `EmptyContent` | `RenderFragment?` | Shown in an empty conversation instead of the built-in text: suggestions, a greeting. |
| `Label` | `string?` | The accessible name of the conversation. Defaults to the text of Klyroo.UI. |
| `MaxMessages` | `int` | The most messages the chat keeps (100 by default); the oldest turns go first. See `AgentChatSessionOptions.MaxMessages`. Read once, when the chat starts. |
| `OnError` | `EventCallback<AgentChatError>` | Called when a request fails, after the chat shows the error, with the exception for your logs. |
| `Placeholder` | `string?` | The hint of the empty prompt. Defaults to the text of Klyroo.UI. |
| `PromptFooter` | `RenderFragment?` | Below the prompt: a model picker, a button to attach files. |
| `PromptLabel` | `string?` | The accessible name of the prompt. Defaults to the text of Klyroo.UI. |
| `Reducer` | `IChatReducer?` | Shrinks what each request sends, for a token budget or a summary. See `AgentChatSessionOptions.Reducer`. Read once. |
| `Session` | `AgentChatSession?` | A session you created and keep, to read or drive the chat from your code, or to keep a conversation when the component goes away. The component stops it when it is disposed but does not dispose it, and ignores `KlyAgentChat.Client`, `KlyAgentChat.SystemPrompt`, `KlyAgentChat.MaxMessages`, `KlyAgentChat.Reducer`, `KlyAgentChat.Tools`, `KlyAgentChat.ChatOptions` and `KlyAgentChat.UpdateInterval`, which are options of the session. Read once. |
| `SystemPrompt` | `string?` | Instructions sent first with every request, not shown. A change applies to the next request. |
| `Tools` | `IReadOnlyList<AITool>?` | More tools for the model, besides those of `KlyAgentChat.Bridge`. Read once. |
| `ToolTemplate` | `RenderFragment<AgentChatToolPart>?` | Draws the details of a tool call instead of its JSON input and output: a chart of a result, a card for a record (generative UI). |
| `ToolTitle` | `Func<AgentChatToolPart, string>?` | The name shown for a tool call. Without it, the bridge tools get a name of the locale and the others their function name. |
| `Ui` | `AgentChatUi?` | Per-instance class overrides of the slots of the chat, see `AgentChatUi`. The `Class` parameter wins on the root slot. |
| `UpdateInterval` | `TimeSpan` | How often the chat renders at most while an answer streams (50 ms by default). See `AgentChatSessionOptions.UpdateInterval`. Read once. |

Also accepts the parameters of `KlyComponentBase`.

| Property | Type | Description |
| :--- | :--- | :--- |
| `CurrentSession` | `AgentChatSession?` | The session the chat renders: the one of `KlyAgentChat.Session`, or the one it created. `null` in static server rendering. |

#### `KlyAgentMarkdown`

`Klyroo.Agent.Chat` · component · inherits `KlyComponentBase`

Markdown written by a model, rendered safely (`AgentChatMarkdown`) with a copy button on each code block.

| Parameter | Type | Description |
| :--- | :--- | :--- |
| `Text` | `string?` | The Markdown. It is parsed again only when it changes, so a streamed answer costs one parse per render, not per token. |
| `Ui` | `AgentChatUi?` | Per-instance class overrides of the slots (`markdown`, `code`, `codeHeader`, `codeLanguage`, `pre`), see `AgentChatUi`. The `Class` parameter wins on the `markdown` slot. |

Also accepts the parameters of `KlyComponentBase`.

#### `AgentChatApprovalView`

`Klyroo.Agent.Chat.Internal` · component · inherits `KlyComponentBase`

| Parameter | Type | Description |
| :--- | :--- | :--- |
| `Approval` | `AgentChatApproval` |  |
| `OnApprove` | `EventCallback<AgentChatApproval>` |  |
| `OnDeny` | `EventCallback<AgentChatApproval>` |  |
| `Slots` | `SlotSet` |  |
| `Texts` | `AgentChatTexts` |  |

Also accepts the parameters of `KlyComponentBase`.

#### `AgentChatCodeBlock`

`Klyroo.Agent.Chat.Internal` · component · inherits `KlyComponentBase`

| Parameter | Type | Description |
| :--- | :--- | :--- |
| `Code` | `string` |  |
| `Language` | `string?` |  |
| `Slots` | `SlotSet` |  |
| `Texts` | `AgentChatTexts` |  |

Also accepts the parameters of `KlyComponentBase`.

#### `AgentChatToolView`

`Klyroo.Agent.Chat.Internal` · component · inherits `KlyComponentBase`

| Parameter | Type | Description |
| :--- | :--- | :--- |
| `OnApprove` | `EventCallback<AgentChatApproval>` |  |
| `OnDeny` | `EventCallback<AgentChatApproval>` |  |
| `Part` | `AgentChatToolPart` |  |
| `Slots` | `SlotSet` |  |
| `Template` | `RenderFragment<AgentChatToolPart>?` |  |
| `Texts` | `AgentChatTexts` |  |
| `Title` | `string` |  |

Also accepts the parameters of `KlyComponentBase`.

### Static classes and extensions

#### `AgentChatLocales`

`Klyroo.Agent.Chat` · service

The built-in texts of Klyroo.Agent.Chat, one set per locale of `KlyLocales.All` and keyed by the same codes. A component picks the set of its current `KlyLocale.Code` with `KlyLocales.ResolveCode`, so "pt-PT" gets "pt" and an unknown language gets English. Change a set with `KlyrooAgentChatOptions.Texts`.

| Property | Type | Description |
| :--- | :--- | :--- |
| `static Ar` | `AgentChatTexts` | العربية. Draft, waiting for review. |
| `static De` | `AgentChatTexts` | Deutsch. Draft, waiting for review. |
| `static En` | `AgentChatTexts` | English. |
| `static Es` | `AgentChatTexts` | Español. Draft, waiting for review. |
| `static Fr` | `AgentChatTexts` | Français. Reviewed. |
| `static It` | `AgentChatTexts` | Italiano. Draft, waiting for review. |
| `static Ja` | `AgentChatTexts` | 日本語. Draft, waiting for review. |
| `static Nl` | `AgentChatTexts` | Nederlands. Draft, waiting for review. |
| `static Pt` | `AgentChatTexts` | Português (Portugal). Draft, waiting for review. |
| `static PtBr` | `AgentChatTexts` | Português (Brasil). Draft, waiting for review. |
| `static ReviewedCodes` | `IReadOnlyList<string>` | The codes whose texts were reviewed by a native speaker. The other sets are drafts waiting for review. |
| `static Ru` | `AgentChatTexts` | Русский. Draft, waiting for review. |
| `static Tables` | `IReadOnlyDictionary<string, AgentChatTexts>` | Every set by locale code: the codes of `KlyLocales.All`. |
| `static ZhCn` | `AgentChatTexts` | 简体中文. Draft, waiting for review. |

| Method | Returns | Description |
| :--- | :--- | :--- |
| `static Resolve(string code)` | `AgentChatTexts` | The set for a locale code, as a component picks it: the best match of `AgentChatLocales.Tables`, English when none matches. |

#### `AgentChatMarkdown`

`Klyroo.Agent.Chat` · service

Renders the Markdown of a model to HTML that is safe in a page. An answer is written by a model that reads text from anywhere (a page, a document, a prompt someone injected), so it is treated as hostile: Raw HTML is not rendered: Markdig's `DisableHtml` shows it as text. A link keeps its address only if it is absolute and its scheme is in `AgentChatMarkdown.AllowedSchemes` (`http`, `https`, `mailto`). Any other (`javascript:`, `data:`, `vbscript:`, a relative address that would point into the app) loses its link and keeps its text. Control characters and spaces that a browser ignores in a URL (`java script:`) are ignored by the check too, and character references are decoded by Markdig first. A link opens in a new tab with `rel="noopener noreferrer nofollow"`, so the chat and its circuit stay. Images are dropped and their alternative text stays: an address chosen by the model, loaded by the browser, can carry the conversation out. Headings start at level 3 (`#` becomes an `h3`) and get no id, so an answer can neither outrank the headings of the page nor take an id of it. Only plain CommonMark with pipe tables, task lists, strikethrough and bare links: no generic attributes (`{onclick=...}`), no media embeds, no math. Code blocks at the top level come back as `AgentMarkdownBlock.Code` so the component can add a copy button; a code block inside a list or a quote stays HTML. Text Markdig refuses (nested too deeply), or longer than `AgentChatMarkdown.MaxCharacters`, is shown as plain text. The class is thread safe.

| Field | Type | Description |
| :--- | :--- | :--- |
| `const MaxCharacters = 100000` | `int` | The longest text rendered as Markdown, in characters. A longer one is shown as plain text. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `static AllowedSchemes` | `IReadOnlyList<string>` | The schemes a link may use. |

| Method | Returns | Description |
| :--- | :--- | :--- |
| `static IsAllowedUrl(string? url)` | `bool` | `true` when a link may keep `url`: an absolute address whose scheme is in `AgentChatMarkdown.AllowedSchemes`. Control characters and white space are removed first, as a browser does. |
| `static Render(string? markdown)` | `IReadOnlyList<AgentMarkdownBlock>` | Renders Markdown to blocks of safe HTML and code blocks, in order. |
| `static ToHtml(string? markdown)` | `string` | Renders Markdown to one string of safe HTML; code blocks are `pre` elements without a copy button. |

#### `KlyrooAgentChatServiceCollectionExtensions`

`Klyroo.Agent.Chat` · service

Dependency injection registration for Klyroo.Agent.Chat.

| Method | Returns | Description |
| :--- | :--- | :--- |
| `static AddKlyrooAgentChat(IServiceCollection services, Action<KlyrooAgentChatOptions>? configure = null)` | `IServiceCollection` | Registers what `KlyAgentChat` needs: `AddKlyrooUi()`, because the chat builds on the chat components of Klyroo.UI, and `AddKlyrooAgent()`, the scoped `AgentBridgeService`. Register the `IChatClient` of your provider yourself, or pass one to the `Client` parameter. In a Blazor Web App with interactive WebAssembly or Auto, call it in the server project and in the client project. |

### Classes

#### `KlyrooAgentChatOptions`

`Klyroo.Agent.Chat` · class

Configuration of Klyroo.Agent.Chat: the theme of `KlyAgentChat` and the built-in texts of each locale. It is an extension of `KlyrooOptions` (`KlyrooOptions.Extension`). Configure it with `services.AddKlyrooAgentChat(c => ...)`, in code shared by the server and the WebAssembly client.

| Constructor | Description |
| :--- | :--- |
| `KlyrooAgentChatOptions()` | Creates the options with the built-in theme and the texts of `AgentChatLocales`. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `AgentChat` | `ComponentTheme` | The theme of `KlyAgentChat` and of the parts it renders (Markdown, code blocks, tool calls, approvals). Change a slot with `.Slot(...)` in `AddKlyrooAgentChat`. |

| Method | Returns | Description |
| :--- | :--- | :--- |
| `Texts(string localeCode, Func<AgentChatTexts, AgentChatTexts> change)` | `KlyrooAgentChatOptions` | Changes the texts of a locale, like `KlyLocales.Extend` does for Klyroo.UI: `change` receives the set the locale resolves to and returns the one to use, usually `t => t with { ... }`. `localeCode` is a code of `KlyLocales.All` ("fr"), or the code of a locale you added ("en-AU"): a locale without a set of its own starts from the set `KlyLocales.ResolveCode` picks for it, then its changes apply. The texts become read-only the first time a component resolves one. |

### Records

#### `AgentChatTexts`

`Klyroo.Agent.Chat` · record

The built-in texts of `KlyAgentChat` and `KlyAgentMarkdown`: errors, buttons, tool call states, approvals and the announcements of the live region. There is one set per locale of Klyroo.UI (`AgentChatLocales`), and a component shows the set of its current locale. Change a set with `KlyrooAgentChatOptions.Texts` in `AddKlyrooAgentChat(c => ...)`.

| Constructor | Description |
| :--- | :--- |
| `AgentChatTexts()` | Creates the texts with their English defaults. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `ApprovalAnnouncement` (init) | `string` | Announced when a tool call waits for the user: `{0}` is the name of the tool. |
| `ApprovalQuestion` (init) | `string` | The question above the steps of an approval. |
| `ApprovalStep` (init) | `string` | One step of an approval: `{0}` is the action (`submit`), `{1}` the component (`Refund`). |
| `Approve` (init) | `string` | The button that approves a tool call (`"Approve"`). |
| `CancelEdit` (init) | `string` | The button that stops editing (`"Cancel"`). |
| `Copied` (init) | `string` | Said once a copy succeeded (`"Copied"`). |
| `CopyCode` (init) | `string` | The accessible name of the button that copies a code block. |
| `CopyMessage` (init) | `string` | The accessible name of the button that copies an answer. |
| `Deny` (init) | `string` | The button that denies a tool call (`"Deny"`). |
| `Edit` (init) | `string` | The accessible name of the button that edits the last message of the user. |
| `Editing` (init) | `string` | Shown above the prompt while the last message is edited. |
| `Empty` (init) | `string` | Shown in an empty conversation when the chat has no `EmptyContent`. |
| `ErrorContentFiltered` (init) | `string` | The content filter of the provider blocked the request or the answer (`AgentChatErrorKind.ContentFiltered`). |
| `ErrorNetwork` (init) | `string` | The provider could not be reached (`AgentChatErrorKind.Network`). |
| `ErrorRateLimited` (init) | `string` | The provider refused too many requests (`AgentChatErrorKind.RateLimited`). |
| `ErrorTimeout` (init) | `string` | The provider did not answer in time (`AgentChatErrorKind.Timeout`). |
| `ErrorUnavailable` (init) | `string` | The provider is overloaded or down (`AgentChatErrorKind.Unavailable`). |
| `ErrorUnknown` (init) | `string` | A failure that no other text describes. |
| `Regenerate` (init) | `string` | The accessible name of the button that asks the last question again. |
| `Retry` (init) | `string` | The button that runs a failed request again (`"Retry"`). |
| `StaticDescription` (init) | `string` | The text of the placeholder shown in static server rendering. |
| `StaticTitle` (init) | `string` | The heading of the placeholder shown in static server rendering (`"Chat unavailable"`). |
| `Stopped` (init) | `string` | Shown under an answer the user stopped (`"Stopped"`). |
| `StoppedAnnouncement` (init) | `string` | Announced when an answer is stopped. |
| `ToolAct` (init) | `string` | The name shown for the `act` tool of the bridge. |
| `ToolActWithApproval` (init) | `string` | The name shown for the `act_with_approval` tool of the bridge. |
| `ToolAwaitingApproval` (init) | `string` | The state of a tool call that waits for the user (`"waiting for your approval"`). |
| `ToolCancelled` (init) | `string` | The state of a tool call that stopped with the request (`"cancelled"`). |
| `ToolCompleted` (init) | `string` | The state of a tool call that returned (`"done"`). |
| `ToolDenied` (init) | `string` | The state of a tool call the user denied (`"denied"`). |
| `ToolFailed` (init) | `string` | The state of a tool call that threw (`"failed"`). |
| `ToolInput` (init) | `string` | The heading of the arguments of a tool call (`"Input"`). |
| `ToolOutput` (init) | `string` | The heading of the result of a tool call (`"Output"`). |
| `ToolQuery` (init) | `string` | The name shown for the `query` tool of the bridge. |
| `ToolRunning` (init) | `string` | The state of a tool call that runs (`"running"`). |
| `ToolSnapshot` (init) | `string` | The name shown for the `snapshot` tool of the bridge. |

#### `AgentChatUi`

`Klyroo.Agent.Chat` · record

Per-instance class overrides of the slots of `KlyAgentChat` and of the parts it renders.

| Property | Type | Description |
| :--- | :--- | :--- |
| `Announcer` (init) | `string?` | Classes merged into the `announcer` slot: the live region (visually hidden by default). |
| `Approval` (init) | `string?` | Classes merged into the `approval` slot: the box with the question and the Approve and Deny buttons. |
| `ApprovalActions` (init) | `string?` | Classes merged into the `approvalActions` slot: the buttons. |
| `ApprovalQuestion` (init) | `string?` | Classes merged into the `approvalQuestion` slot. |
| `ApprovalSteps` (init) | `string?` | Classes merged into the `approvalSteps` slot: the list of the steps to approve. |
| `Code` (init) | `string?` | Classes merged into the `code` slot: the box of a code block. |
| `CodeHeader` (init) | `string?` | Classes merged into the `codeHeader` slot: the bar with the language and the copy button. |
| `CodeLanguage` (init) | `string?` | Classes merged into the `codeLanguage` slot. |
| `Editing` (init) | `string?` | Classes merged into the `editing` slot: the note above the prompt while the last message is edited. |
| `Empty` (init) | `string?` | Classes merged into the `empty` slot: the text of an empty conversation. |
| `Error` (init) | `string?` | Classes merged into the `error` slot: the text and the Retry button of a failure. |
| `Markdown` (init) | `string?` | Classes merged into the `markdown` slot: the container of an answer, which styles the HTML of the Markdown. |
| `Messages` (init) | `string?` | Classes merged into the `messages` slot: the `KlyChatMessages` list. |
| `Placeholder` (init) | `string?` | Classes merged into the `placeholder` slot: what static server rendering shows instead of the chat. |
| `PlaceholderText` (init) | `string?` | Classes merged into the `placeholderText` slot. |
| `PlaceholderTitle` (init) | `string?` | Classes merged into the `placeholderTitle` slot. |
| `Pre` (init) | `string?` | Classes merged into the `pre` slot: the code itself. |
| `Prompt` (init) | `string?` | Classes merged into the `prompt` slot: the `KlyChatPrompt`. |
| `Root` (init) | `string?` | Classes merged into the `root` slot: the element around the messages and the prompt. |
| `Stopped` (init) | `string?` | Classes merged into the `stopped` slot: the note under a stopped answer. |
| `ToolDetails` (init) | `string?` | Classes merged into the `toolDetails` slot: the input and output of a tool call. |
| `ToolHeading` (init) | `string?` | Classes merged into the `toolHeading` slot. |
| `ToolJson` (init) | `string?` | Classes merged into the `toolJson` slot: the JSON of an input or an output. |

#### `AgentMarkdownBlock`

`Klyroo.Agent.Chat` · record

One block of an answer rendered by `AgentChatMarkdown`: HTML that is safe to write into the page, or a code block that the component writes itself, with a copy button.

| Constructor | Description |
| :--- | :--- |
| `AgentMarkdownBlock(string? Html, string? Code = null, string? Language = null)` | One block of an answer rendered by `AgentChatMarkdown`: HTML that is safe to write into the page, or a code block that the component writes itself, with a copy button. |

| Property | Type | Description |
| :--- | :--- | :--- |
| `Code` (init) | `string?` | The text of a code block, or `null` for HTML. It is text: the component encodes it. |
| `Html` (init) | `string?` | The HTML of the block, or `null` for a code block. |
| `IsCode` | `bool` | `true` for a code block. |
| `Language` (init) | `string?` | The language of a fenced code block (letters, digits, `+`, `-`, `#`, `.` and `_` only), or `null`. |
