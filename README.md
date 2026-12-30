# Klyroo.Agent

A semantic bridge that lets AI agents read and operate Klyroo forms, dashboards and spreadsheet imports from .NET code.

[![CI](https://github.com/klyroo/klyroo-agent/actions/workflows/ci.yml/badge.svg)](https://github.com/klyroo/klyroo-agent/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/vpre/Klyroo.Agent.svg)](https://www.nuget.org/packages/Klyroo.Agent)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](https://github.com/klyroo/klyroo-agent/blob/main/LICENSE) [![Docs](https://img.shields.io/badge/docs-agent.klyroo.xyz-6366f1)](https://agent.klyroo.xyz/) [![Discord](https://img.shields.io/badge/discord-join%20the%20community-5865F2?logo=discord&logoColor=white)](https://klyroo.xyz/discord/) [![Good first issues](https://img.shields.io/github/issues/Klyroo/klyroo-agent/good%20first%20issue?label=good%20first%20issues&color=7057ff)](https://github.com/Klyroo/klyroo-agent/issues?q=is%3Aopen+label%3A%22good+first+issue%22)

[![The Klyroo.Agent playground: a console where you type the JSON a model would send to the snapshot, query and act tools and read what the bridge returns for a live signup wizard, the target and confirmation policy knobs on the left and the C# code on the right](https://raw.githubusercontent.com/Klyroo/klyroo-agent/main/.github/assets/playground-light.png)](https://klyroo.xyz/playground/agent/)

**[Documentation](https://agent.klyroo.xyz/)** · **[Open the playground](https://klyroo.xyz/playground/agent/)** · [Getting started](docs/getting-started.md) · [Guides](docs/guides.md) · [Contributing](CONTRIBUTING.md) · **[Discord](https://klyroo.xyz/discord/)**

An agent that drives a UI through CSS selectors breaks whenever the markup changes. Klyroo.Agent skips the markup:
you register the controllers behind your UI, and the agent works with their labels, values and named actions. The
bridge is plain C# with no JavaScript interop, so it behaves the same in every Blazor render mode, in .NET MAUI and
in a console app.

## Why Klyroo.Agent

Adding an AI assistant to a Blazor app usually means writing a tool for every screen and then guarding each one by hand; with Klyroo.Agent you register the controllers your pages already have and the tools and guards come with them:

- **Three tools cover every registered screen.** `snapshot`, `query` and `act` work on any form, dashboard or spreadsheet import you register, and `AsAIFunctions()` from `Klyroo.Agent.AI` hands them to any `IChatClient`, so a new page needs one register call instead of a new tool schema.
- **The assistant edits the page the user is looking at.** `AgentBridgeService` is scoped, so in a Blazor Server circuit the chat component and the page share one instance, and a field the assistant sets reaches the screen through the `Changed` event of its controller.
- **Consequential steps wait for a person.** A form `submit` or `reset` and a spreadsheet `submit` or `clearFile` are refused by default until an `AllowPolicy` decides (`confirmSubmit: false` turns this off for a form), and by default `Klyroo.Agent.AI` routes them through `act_with_approval`, which a `FunctionInvokingChatClient` returns to your code as an approval request instead of running it.
- **Values go through the form's own rules.** `setValue` on a form field is read by the codec of that field in `Klyroo.Form`, so an option that does not exist or a number out of range fails the step with the reason and leaves the form untouched.
- **Failures come back as text the model can act on.** A refused or failed step returns `Ok = false` with a message that names the step, the component and the reason, and the text of an exception goes to `AgentBridgeService.Logger` instead of the prompt, where it could leak a path or a connection string.
- **Secrets stay out of the conversation.** Password and one-time-code fields read as `[redacted]` in every snapshot, result and observed change, and the model cannot write them unless you name them in `allowSensitiveWrites`.

The [playground](https://klyroo.xyz/playground/agent/) is a simulation with no model and no network: type the JSON a model would send to `snapshot`, `query` or `act`, and read what `AgentBridgeService` returns for a live signup wizard, spreadsheet import or dashboard, refusals included, under a confirmation policy you choose.

## What you can build

| You want | Start with |
| :--- | :--- |
| A chat box whose assistant fills in the form the user is looking at | [Add an in-page chat in the same Blazor circuit](docs/guides.md#add-an-in-page-chat-in-the-same-blazor-circuit) |
| Tools for any `IChatClient`, with a human decision before a submit | [Use the bridge with Microsoft.Extensions.AI](docs/guides.md#use-the-bridge-with-microsoftextensionsai) |
| An MCP server or your own tool loop over the same three tools | [Expose the operations as LLM tools](docs/guides.md#expose-the-operations-as-llm-tools) |
| An assistant that may fill a form but never submit it on its own | [Require approval before consequential actions](docs/guides.md#require-approval-before-consequential-actions) |
| An onboarding wizard an agent walks through step by step | [Drive a multi-step wizard](docs/guides.md#drive-a-multi-step-wizard) |
| An assistant that changes dashboard filters and views on request | [Control a dashboard](docs/guides.md#control-a-dashboard) |
| An agent that maps columns and fixes rows of an uploaded CSV file | [Import a spreadsheet through the agent](docs/guides.md#import-a-spreadsheet-through-the-agent) |
| An audit trail of every change the assistant made | [Log what the agent changed](docs/guides.md#log-what-the-agent-changed) |

## Features

- **Snapshot**: lists every registered component with a stable reference (`c1`, `c2`, ...), its label, current value and the actions it accepts, capped at 100 entries.
- **Query**: lists the choices of a select or filter, filtered by text, without opening a popup. Matching ignores case and accents.
- **Act**: runs named actions (`setValue`, `toggle`, `clear`, `reset`, `submit`, `nextStep`, `setView`, `refresh`, and the spreadsheet actions `assignColumn`, `answerValue`, `editCell`, `discardRows` and more) by reference or label, stops at the first failing step and reports why.
- **Typed values**: values, step arguments, query records and tool results are typed (`AgentValue`, `AgentArgument`, `AgentRecord`, `AgentToolResult`), with no `object` in the public API. `setValue` on a form field is read by the codec of the field in `Klyroo.Form` (JSON numbers keep their digits, text, lists, option labels) and refused with the reason when it does not fit the type of the member.
- **Permission gate**: `AllowPolicy` and a per-call `allow` callback can refuse any step. Steps that need confirmation (forms, which are registered with `confirmSubmit: true` by default, a spreadsheet `submit` or `clearFile`) are refused when no policy is set.
- **Spreadsheet imports**: the snapshot value is a summary (step, counts, open questions, unmapped required columns) and `Query` pages through rows and issues, addressed by the row number the user sees.
- **Secret redaction**: password and one-time-code fields (any sensitive field) appear as `[redacted]` in snapshots, results and observed changes, and the model cannot write them unless you name them in `RegisterForm(form, allowSensitiveWrites: [...])`.
- **Observe**: `Observe` delivers one `ObservedChange` per successful step, with the previous and new value.
- **Tool definitions**: `GetToolDefinitions` returns the `snapshot`, `query` and `act` tool descriptions, with read-only and consequential hints and the JSON schema of the arguments, and `InvokeToolAsync` runs a call from its raw JSON arguments and returns an `AgentToolResult`.
- **Microsoft.Extensions.AI**: `Klyroo.Agent.AI` turns the bridge into `AIFunction` instances for any `IChatClient`, with an approval step for confirmation-required actions.
- **Chat UI**: `KlyAgentChat` of `Klyroo.Agent.Chat` is a streaming chat for any `IChatClient`, built on the chat components of Klyroo.UI: Stop and Escape, safe Markdown, tool calls, inline Approve and Deny for the bridge, Retry, Regenerate, Edit, a bounded history, a live region and twelve locales. Its state, `AgentChatSession`, works without a UI.
- **Browser runtime**: a separate JavaScript module (`klyroo-agent.js`) offers the same three operations over the DOM and can register them with WebMCP when the browser provides it.

## Packages

| Package | Description |
| :--- | :--- |
| [`Klyroo.Agent.Core`](https://www.nuget.org/packages/Klyroo.Agent.Core) | The data types of the bridge (`AgentActStep`, `AgentArgument`, `AgentValue`, `AgentActResult`, `AgentToolResult`, `ObservedChange`, ...) and `UndoStack<T>`. No dependencies, NativeAOT compatible. |
| [`Klyroo.Agent`](https://www.nuget.org/packages/Klyroo.Agent) | `AgentBridgeService`, `AddKlyrooAgent()`, and the browser runtime served from `_content/Klyroo.Agent/`. Depends on `Klyroo.Agent.Core`, `Klyroo.Form.Core`, `Klyroo.Dashboard.Core` and `Klyroo.Spreadsheet.Core`. |
| [`Klyroo.Agent.AI`](https://www.nuget.org/packages/Klyroo.Agent.AI) | `AsAIFunctions()`: the bridge as `Microsoft.Extensions.AI` functions, with approval for confirmation-required actions. Depends on `Klyroo.Agent` and `Microsoft.Extensions.AI.Abstractions`. |
| [`Klyroo.Agent.Chat`](https://www.nuget.org/packages/Klyroo.Agent.Chat) | `KlyAgentChat`, the chat component, and `KlyAgentMarkdown`. Depends on `Klyroo.Agent.AI`, `Klyroo.UI` and `Markdig`. |
| [`@klyroo/agent`](https://github.com/klyroo/klyroo-agent/blob/main/packages/agent/README.md) | Source of the browser runtime (npm package manifest). Not published to npm; the same file ships inside `Klyroo.Agent`. |

## Prerequisites

To use the library in an app:

- **The .NET 10 or .NET 11 SDK**, and an app that targets `net10.0` or `net11.0`. The packages are prereleases, so every `dotnet add package` command needs `--prerelease`.
- **The controllers you expose**: `Klyroo.Agent` references the `Klyroo.Form.Core`, `Klyroo.Dashboard.Core` and `Klyroo.Spreadsheet.Core` packages, so the bridge works with any app that builds a `FormController<TModel>` (or a `DynamicFormController`), a `DashboardController` or a `SpreadsheetImporter<TRow>`, rendered or not. Register it with `AddKlyrooAgent()`.
- **An AI host that calls your code**: the bridge exposes `snapshot`, `query` and `act` as methods and tool definitions; your MCP server, chat endpoint or tool loop calls them. The library does not call a model itself.
- **For the browser runtime** (`klyroo-agent.js`): a browser with ES modules, the static web assets of the app served (`MapStaticAssets` or `UseStaticFiles`), and, for `registerWebMcp`, a browser that exposes the WebMCP `modelContext` API, which is still experimental.

To build this repository you need the .NET 11 SDK (a newer SDK works too, see `global.json`) and clones of `klyroo-dashboard`, `klyroo-form` and `klyroo-spreadsheet` in the same parent folder: some projects reference them by relative path (`../klyroo-dashboard/...`). See [Contributing](https://github.com/klyroo/klyroo-agent/blob/main/CONTRIBUTING.md).

## Installation

```bash
dotnet add package Klyroo.Agent --prerelease
```

Register the bridge in `Program.cs` (Blazor) or `MauiProgram.cs` (.NET MAUI Blazor Hybrid):

```csharp
using Klyroo.Agent;

builder.Services.AddKlyrooAgent();
```

`AgentBridgeService` is registered as a scoped service. The package has no stylesheet. If you only need the data
types, install `Klyroo.Agent.Core` instead.

## Quick start

Register a form, then let a caller inspect it and change it:

```csharp
using Klyroo.Agent;
using Klyroo.Form;

var agent = new AgentBridgeService();

var schema = FormSchema.For<Project>(s =>
{
    s.FormKey = "project-settings";
    s.Title = "Project settings";
    s.Field(p => p.Name, f => f.Label("Project name"));
    s.Field(p => p.Region, f => f.Options(
    [
        new FormOption<string>("us-east", "US East"),
        new FormOption<string>("eu-west", "Europe West"),
    ]));
});
var form = new FormController<Project>(schema, new Project());

agent.RegisterForm(form);

foreach (var component in agent.Snapshot())
{
    Console.WriteLine($"{component.Ref} {component.Component} \"{component.Label}\" = {component.Value?.ToDisplayString()}");
}
// c1 input "Project name" = Apollo
// c2 select "Region" = us-east
// c3 form "Project settings" = clean

var matches = agent.Query(new AgentQueryRequest { Within = "region", Text = "europe" });
Console.WriteLine(matches[0].Items[0].Value); // eu-west

var result = await agent.ActAsync(
[
    new AgentActStep("Project name", "setValue", ["Atlas"]),
    new AgentActStep("Region", "setValue", ["eu-west"]),
]);
Console.WriteLine(result.Ok ? "done" : result.Error);
Console.WriteLine(form.Get(schema.Field(p => p.Name))); // Atlas

public sealed class Project
{
    public string Name { get; set; } = "Apollo";

    public string Region { get; set; } = "us-east";
}
```

In a Blazor component, inject the scoped service instead of creating one, as shown in
[Getting started](https://github.com/klyroo/klyroo-agent/blob/main/docs/getting-started.md).

## Documentation

| | |
| :--- | :--- |
| [Getting started](https://github.com/klyroo/klyroo-agent/blob/main/docs/getting-started.md) | Step-by-step first integration |
| [Guides](https://github.com/klyroo/klyroo-agent/blob/main/docs/guides.md) | Task-oriented recipes |
| [Concepts](https://github.com/klyroo/klyroo-agent/blob/main/docs/concepts.md) | How the library works |
| [Chat](https://github.com/klyroo/klyroo-agent/blob/main/docs/chat.md) | A streaming chat with `KlyAgentChat` |
| [Platforms](https://github.com/klyroo/klyroo-agent/blob/main/docs/platforms.md) | Render modes, .NET MAUI, NativeAOT |
| [API reference](https://github.com/klyroo/klyroo-agent/blob/main/docs/api-reference.md) | Every public type and member |
| [FAQ](https://github.com/klyroo/klyroo-agent/blob/main/docs/faq.md) | Troubleshooting and limitations |

## Compatibility

- .NET 10 and .NET 11: the packages target `net10.0` and `net11.0`, and building this repository needs the .NET 11 SDK (`global.json`).
- `Klyroo.Agent.Core` declares `IsAotCompatible` and `IsTrimmable`, so it works in NativeAOT and trimmed apps.
- `Klyroo.Agent` declares `IsTrimmable` and the supported platforms `browser`, `ios`, `android`, `maccatalyst` and `windows`. It does not declare `IsAotCompatible`.
- `AgentBridgeService` has no dependency on a render mode: it works in Static SSR, Interactive Server, WebAssembly, Auto, .NET MAUI Blazor Hybrid and non-UI hosts.
- The browser runtime needs a browser; WebMCP registration is skipped when the browser has no `modelContext` API.

## Klyroo ecosystem

Klyroo is a family of independent .NET libraries that compose. Each one has its own repository, versions and releases.

| Library | Description |
| :--- | :--- |
| [Klyroo.UI](https://github.com/klyroo/klyroo-ui) | Accessible Blazor components for the web and .NET MAUI Blazor Hybrid, styled with Tailwind CSS v4 |
| [Klyroo.Query](https://github.com/klyroo/klyroo-query) | Typed query model, URL state sync, and IQueryable / EF Core execution |
| [Klyroo.Table](https://github.com/klyroo/klyroo-table) | Data lists with table and card-grid layouts, filters, selection and actions |
| [Klyroo.Form](https://github.com/klyroo/klyroo-form) | Schema-driven forms, validation and wizards |
| [Klyroo.Dashboard](https://github.com/klyroo/klyroo-dashboard) | Dashboard controller, filters and Blazor blocks: stats, gauges, charts, tables and feeds |
| [Klyroo.Display](https://github.com/klyroo/klyroo-display) | Code highlighting, secret and file list components, media player controls and file preview |
| [Klyroo.Spreadsheet](https://github.com/klyroo/klyroo-spreadsheet) | Import wizard for CSV, TSV, Excel and pasted data, with column and value mapping |
| [Klyroo.Guides](https://github.com/klyroo/klyroo-guides) | In-app guides: step-by-step tours across pages, a getting started checklist and progress per user |
| **[Klyroo.Agent](https://github.com/klyroo/klyroo-agent)** | Bridge that lets AI agents read and act on Klyroo forms, dashboards and imports |
| [Klyroo.Hotkey](https://github.com/klyroo/klyroo-hotkey) | Server-side .NET client for Hotkey cloud browsers, human handoffs and signed webhooks |
| [Klyroo.Stack](https://github.com/klyroo/klyroo-stack) | Meta-package, MCP documentation server and `dotnet new` templates |

## Contributing

Klyroo.Agent is built in the open, and a contribution of any size helps, from a typo in a guide to a new action on a component. A few places to start:

- **Pick a [good first issue](https://github.com/Klyroo/klyroo-agent/issues?q=is%3Aopen+label%3A%22good+first+issue%22).** Each one names the files to touch and how to check the result, and you can ask questions on the issue itself.
- **Pin down a documented behavior of the browser runtime.** The tests in `packages/agent/test/act.test.mjs` cover `act` and its policies, but nothing yet checks `registerWebMcp` or the caps of `snapshot` (100 elements) and `query` (50 matches). One test, run with `node --test` and no dependencies, is a complete pull request.
- **Improve the documentation.** Every page of [agent.klyroo.xyz](https://agent.klyroo.xyz/) has an "Edit this page" link to its Markdown file in `docs/`.
- **Join the community on [Discord](https://klyroo.xyz/discord/).** Ask for help, show what you build with Klyroo, and talk with the people who write it.
- **Report what surprised you.** A bug report with a minimal reproduction, or a question in [Discussions](https://github.com/Klyroo/klyroo-agent/discussions), shows us where the library or its docs fall short.

[CONTRIBUTING.md](https://github.com/klyroo/klyroo-agent/blob/main/CONTRIBUTING.md) walks you from a fresh clone to an open pull request, with a map of the code. Please follow the [code of conduct](https://github.com/klyroo/klyroo-agent/blob/main/CODE_OF_CONDUCT.md), and report security issues privately as described in [SECURITY.md](https://github.com/klyroo/klyroo-agent/blob/main/SECURITY.md).

The [contributor graph](https://github.com/Klyroo/klyroo-agent/graphs/contributors) lists everyone who has helped build Klyroo.Agent.

[![Contributors to Klyroo.Agent](https://contrib.rocks/image?repo=Klyroo/klyroo-agent)](https://github.com/Klyroo/klyroo-agent/graphs/contributors)

## License

[MIT](https://github.com/klyroo/klyroo-agent/blob/main/LICENSE)
