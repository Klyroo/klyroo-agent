# Add a streaming chat with KlyAgentChat

`KlyAgentChat` is a ready-made chat for any `Microsoft.Extensions.AI` `IChatClient`: answers stream in as safe Markdown, Stop and Escape cancel the request and the tools it runs, tool calls show their input and result, and the actions of Klyroo.Agent that need confirmation wait for Approve or Deny in the conversation. A failed request shows why, with Retry; the last answer can be regenerated and the last message edited and sent again. It is drawn with the chat components of Klyroo.UI and works under Interactive Server, WebAssembly and Auto.

This page shows how to add it, connect it to the forms of the page, and adapt it. The state behind it, `AgentChatSession`, is in `Klyroo.Agent.AI` and works without a UI, in .NET MAUI or in tests: see [Use the session without the component](#use-the-session-without-the-component).

- [Install and register](#install-and-register)
- [Add the chat to a page](#add-the-chat-to-a-page)
- [Let the assistant work on the page](#let-the-assistant-work-on-the-page)
- [Approvals](#approvals)
- [Errors, Retry, Regenerate and Edit](#errors-retry-regenerate-and-edit)
- [History and system prompt](#history-and-system-prompt)
- [Markdown and links](#markdown-and-links)
- [Render modes](#render-modes)
- [Accessibility and languages](#accessibility-and-languages)
- [Adapt the look and the content](#adapt-the-look-and-the-content)
- [Use the session without the component](#use-the-session-without-the-component)
- [Test a chat](#test-a-chat)

## Install and register

```bash
dotnet add package Klyroo.Agent.Chat --prerelease
```

Register the chat and an `IChatClient`. `AddKlyrooAgentChat` also calls `AddKlyrooUi` and `AddKlyrooAgent`:

```csharp
using Klyroo.Agent.Chat;
using Microsoft.Extensions.AI;

builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddKlyrooAgentChat();
// The client of your provider, for example with Microsoft.Extensions.AI.OpenAI:
builder.Services.AddChatClient(new OpenAI.Chat.ChatClient("gpt-5-mini", apiKey).AsIChatClient());
```

Load the stylesheets of Klyroo.UI and of the chat in `<head>`:

```razor
<link rel="stylesheet" href="@Assets["_content/Klyroo.UI/klyroo.preflight.css"]" />
<link rel="stylesheet" href="@Assets["_content/Klyroo.UI/klyroo.css"]" />
<link rel="stylesheet" href="@Assets["_content/Klyroo.Agent.Chat/klyroo-agent-chat.css"]" />
```

## Add the chat to a page

```razor
@page "/assistant"
@rendermode InteractiveServer

<KlyAgentChat SystemPrompt="You answer questions about our products." Class="h-[70dvh]" />
```

Without a `Client` parameter the chat takes the `IChatClient` of the services; set `Client` to use another one. The chat fills its container: give it a height, as above, or put it in a flex column.

What the user gets:

- **Streaming.** The answer appears as it arrives. The chat renders at most every `UpdateInterval` (50 ms by default), so a fast model does not send a render per token over the circuit: in the tests of the package, 1,000 tokens streamed over one second render the component 22 times.
- **Stop.** While the answer streams the send button becomes Stop, and Escape anywhere in the chat does the same. Stopping cancels the request and every tool call that runs, keeps the text that arrived (marked Stopped), and sends it with the next message so the model knows where it was cut. Leaving the page does the same.
- **Keyboard.** Enter sends, Shift+Enter adds a line.

The example `examples/AgentChatExample` of the repository runs all of this with a simulated model that needs no key: `dotnet run --project examples/AgentChatExample`.

## Let the assistant work on the page

Set `Bridge` to the `AgentBridgeService` of the page. The model gets the `snapshot`, `query` and `act` tools of [Klyroo.Agent.AI](guides.md#use-the-bridge-with-microsoftextensionsai), and sees and edits the forms, dashboards and spreadsheet imports registered with that bridge:

```razor
@using Klyroo.Form
@implements IDisposable
@inject AgentBridgeService Agent

@* Render the form with the Klyroo.Form components; the chat edits the same controller. *@
<KlyAgentChat Bridge="Agent" SystemPrompt="You help the user fill the project settings. Ask before you submit them." />

@code {
    private static readonly FormSchema<Project> Schema = FormSchema.For<Project>(s =>
    {
        s.FormKey = "project-settings";
        s.Title = "Project settings";
        s.Field(p => p.Name, f => f.Label("Project name"));
    });

    private FormController<Project> _form = default!;
    private IDisposable? _registration;

    protected override void OnInitialized()
    {
        _form = new FormController<Project>(Schema, new Project());
        _form.Changed += () => InvokeAsync(StateHasChanged);
        _registration = Agent.RegisterForm(_form, confirmSubmit: true);
    }

    public void Dispose() => _registration?.Dispose();
}
```

`AgentBridgeService` is scoped, so on Blazor Server the chat and the form share one instance per circuit. Your own tools go in `Tools`; options of the requests (model, temperature) in `ChatOptions`.

Each tool call is a card in the answer, with its name, its state (running, done, failed, denied, cancelled, waiting for your approval) and, on demand, its input and output as JSON. The bridge tools get readable names ("Reading the page", "Changing the page"); set `ToolTitle` to name yours, and `ToolTemplate` to draw a call yourself, for example a chart of its result:

```razor
<KlyAgentChat Tools="_tools" ToolTitle="@(call => call.Name == "get_order" ? "Looking up the order" : call.Name)">
    <ToolTemplate Context="call">
        @if (call.Name == "get_order" && call.Result is not null)
        {
            <OrderCard Json="@call.Result.ToString()" />
        }
    </ToolTemplate>
</KlyAgentChat>
```

## Approvals

A form `submit` or `reset`, a spreadsheet `submit` or `clearFile`, and an element marked `data-agent-confirm` for the browser runtime need a person's decision. `Confirmation` says how the chat asks for it:

| `Confirmation` | What happens |
| :--- | :--- |
| `RequireApproval` (default) | The model calls `act_with_approval`. The answer pauses, the card of the call shows the steps (`submit on “Refund”`) with Approve and Deny, and a screen reader hears "The assistant needs your approval". Approve runs the steps and the answer goes on; Deny tells the model the user refused. Sending a new message instead denies it. |
| `UseBridgePolicy` | The chat becomes the `AllowPolicyAsync` of the bridge while it lives, and gives the previous policy back when it goes away. Every flagged step of any `act` call waits for Approve or Deny in the chat, while the request stays open; Stop or Escape refuses it. Use it when other code than the chat also runs `act` on the bridge. |

Your own tools can ask too: wrap one in `ApprovalRequiredAIFunction` and the chat shows Approve and Deny for it the same way.

## Errors, Retry, Regenerate and Edit

A failure of the provider never ends the circuit. The chat shows it under the conversation, with a message by kind and a Retry button:

| Kind | Typical cause | Message (English) |
| :--- | :--- | :--- |
| `RateLimited` | HTTP 429, quota | The assistant is receiving too many requests. Wait a moment, then try again. |
| `Network` | DNS, refused connection, reset | The assistant could not be reached. Check your connection, then try again. |
| `ContentFiltered` | `ChatFinishReason.ContentFilter`, a filter error | The answer was blocked by the content filter of the provider. … |
| `Timeout` | HTTP 408 or 504, a timeout | The assistant took too long to answer. |
| `Unavailable` | HTTP 5xx, overloaded | The assistant is unavailable right now. Try again in a moment. |
| `Unknown` | anything else | Something went wrong while the assistant was answering. |

The text of the exception is never shown: it can hold a key or an address. `OnError` receives an `AgentChatError` with the `Kind` and the `Exception` for your logs, and the session logs it through the `ILogger` of the services. When your provider throws its own exception types, map them to an `AgentChatErrorKind` with `AgentChatSessionOptions.ClassifyError`, and return `null` for the built-in rules (`AgentChatErrors.Classify`):

```csharp
var options = new AgentChatSessionOptions
{
    ClassifyError = exception => exception is QuotaException ? AgentChatErrorKind.RateLimited : null,
};
```

Retry runs the failed request again: the text of the failed answer goes, the tool calls that had returned stay, so they do not run twice. The last answer has Regenerate and Copy buttons; the last message of the user has Edit, which puts it back in the prompt: sending replaces it and the answer that followed. Turn them off with `AllowRegenerate`, `AllowEdit` and `AllowCopy`.

## History and system prompt

`MaxMessages` (100 by default) bounds the conversation: when a message is sent or a turn ends above it, the oldest turns go, whole, so the model never receives an answer without its question or a tool result without its call. For a token budget or a summary, set `Reducer` to any `IChatReducer`, such as `MessageCountingChatReducer` or `SummarizingChatReducer` of `Microsoft.Extensions.AI`: it shrinks what each request sends, not what the user sees.

`SystemPrompt` is sent first with every request and never shown. A new value applies to the next request.

## Markdown and links

The answer of a model is untrusted: a prompt injection in a page or a document it read can make it write anything. `KlyAgentMarkdown` renders it with Markdig and these rules:

- Raw HTML is shown as text (`DisableHtml`): `<script>`, `<img onerror>` or `<iframe>` never become elements.
- Links keep only the schemes `http`, `https` and `mailto`, with an absolute address. Any other address (`javascript:`, `data:`, `vbscript:`, `file:`, a relative path), however it is spelled or encoded, removes the link and keeps its text. Allowed links open in a new tab with `rel="noopener noreferrer nofollow"`.
- Images are replaced by their alternative text, so an answer cannot make the browser load a tracking address.
- Headings start at `h3`, so an answer never outranks the headings of your page.
- Code blocks are text with a copy button; the language of the fence is kept only when it is a plain name.
- Text over 100,000 characters, or nesting the parser refuses, is shown as encoded text.

Use the component for any text a model wrote, outside a chat too:

```razor
<KlyAgentMarkdown Text="@_summary" Class="text-sm" />
```

`AgentChatMarkdown.ToHtml` and `IsAllowedUrl` give the same rules to your own components, and `AgentChatMarkdown.Render` returns the answer as `AgentMarkdownBlock` values: safe HTML in `Html`, or a code block with its `Code` and `Language`, for a component that draws the code itself.

## Render modes

| Render mode | Support |
| :--- | :--- |
| Interactive Server | Supported. The client runs on the server; keys stay there. |
| Interactive WebAssembly | Supported. The `IChatClient` runs in the browser: register one in the client project that calls an endpoint of your server, never a provider with its key. |
| Interactive Auto | Supported. Register an `IChatClient` in both projects; the server one answers until the WebAssembly runtime is loaded. |
| Prerendering | The chat renders empty, then becomes live. Buttons that need the browser (copy) wait for interactivity. |
| Static server rendering | Not supported: a streamed answer needs a live connection. The chat shows a placeholder ("Chat unavailable") instead of failing, and needs no `IChatClient`. Give the page an interactive render mode. |

## Accessibility and languages

- The conversation is a `role="log"` region that is not live (`aria-live="off"`), so a screen reader does not read the answer token by token. When an answer is complete, `KlyChatMessages` announces it once in a polite live region. The chat adds its own polite region for what the list does not announce: an approval that waits and an answer that was stopped. An error is a `role="alert"`.
- Every button has a name in the locale: Edit your message, Regenerate the answer, Copy the answer, Copy the code, Approve, Deny, Retry.
- The texts (`AgentChatTexts`, one set per locale in `AgentChatLocales`) follow the `KlyLocale` of the page, in the twelve locales of Klyroo.UI (English and French reviewed, the others drafts awaiting review). Change any of them once at startup:

```csharp
builder.Services.AddKlyrooAgentChat(o => o
    .Texts("en", t => t with { Empty = "Ask me about your order." })
    .Texts("fr", t => t with { Empty = "Posez-moi une question sur votre commande." }));
```

## Adapt the look and the content

- `Ui` overrides the classes of the slots (`AgentChatUi`: `Root`, `Messages`, `Markdown`, `Code`, `Error`, `Approval`, `Prompt`, `Placeholder`...), and `Class` wins on the root. The theme `KlyrooAgentChatOptions.AgentChat` changes them for every chat.
- `EmptyContent` replaces the text of an empty conversation (suggestions, a greeting); `PromptFooter` goes under the prompt (a model picker).
- `Label`, `Placeholder` and `PromptLabel` name the conversation and the prompt; `Autofocus` focuses the prompt; `Disabled` disables it.
- `Session` lets you create and keep the `AgentChatSession` yourself, to drive the chat from your code or keep a conversation when the component goes away; the component then stops it on dispose but does not dispose it.

## Use the session without the component

`AgentChatSession` (in `Klyroo.Agent.AI`) is the whole state machine: messages made of text, reasoning and tool parts, status, error, approvals, and the commands. A .NET MAUI page, a console or a test uses it directly:

```csharp
using var session = new AgentChatSession(chatClient, new AgentChatSessionOptions
{
    SystemPrompt = "You help the user fill the refund form.",
    MaxMessages = 60,
});
using var bridge = session.UseBridge(agent);
session.Changed += Redraw; // on the synchronization context of the command that started the request

await session.SendAsync("Refund order 1042, it arrived broken.");
if (session.PendingApprovals is [var approval, ..])
{
    await session.ApproveAsync(approval);
}
```

`Changed` is raised at most once per `UpdateInterval` while tokens stream. `Stop`, `RetryAsync`, `RegenerateAsync`, `EditLastUserMessageAsync`, `DenyAsync` and `Clear` complete the API; every command takes a `CancellationToken`, and disposing the session cancels what runs.

### Draw the conversation yourself

A session holds `AgentChatMessage` values. Each has a role and its parts in the order they arrived, and a part is an `AgentChatTextPart`, an `AgentChatReasoningPart` or an `AgentChatToolPart`:

```razor
@using Klyroo.Agent.AI
@using Klyroo.Agent.Chat
@implements IDisposable

@foreach (AgentChatMessage message in Session.Messages)
{
    <article @key="message.Id">
        <h3>@(message.Role == AgentChatRole.User ? "You" : "Assistant")</h3>
        @foreach (AgentChatPart part in message.Parts)
        {
            @switch (part)
            {
                case AgentChatTextPart text when message.Role == AgentChatRole.User:
                    <p>@text.Text</p>
                    break;
                case AgentChatTextPart text:
                    <KlyAgentMarkdown Text="@text.Text" />
                    break;
                case AgentChatReasoningPart reasoning:
                    <details><summary>Reasoning</summary>@reasoning.Text</details>
                    break;
                case AgentChatToolPart tool:
                    <p>@tool.Name: @Describe(tool.State)</p>
                    @if (tool.Approval is { State: AgentChatApprovalState.Pending } approval)
                    {
                        <p>@string.Join(", ", approval.Steps.Select(s => $"{s.Action} on {s.Ref}"))</p>
                        <button type="button" @onclick="() => Session.ApproveAsync(approval)">Approve</button>
                        <button type="button" @onclick="() => Session.DenyAsync(approval)">Deny</button>
                    }
                    break;
            }
        }
    </article>
}

@if (Session.Status == AgentChatStatus.Error)
{
    <p role="alert">The assistant could not answer. <button type="button" @onclick="() => Session.RetryAsync()">Retry</button></p>
}

@code {
    [Parameter, EditorRequired] public AgentChatSession Session { get; set; } = default!;

    protected override void OnInitialized() => Session.Changed += Refresh;

    public void Dispose() => Session.Changed -= Refresh;

    private void Refresh() => InvokeAsync(StateHasChanged);

    private static string Describe(AgentChatToolState state) => state switch
    {
        AgentChatToolState.Running => "running",
        AgentChatToolState.AwaitingApproval => "waiting for you",
        AgentChatToolState.Completed => "done",
        AgentChatToolState.Denied => "refused",
        AgentChatToolState.Cancelled => "stopped",
        _ => "failed",
    };
}
```

- Use the `Id` of a message and of a part as the `@key`: it stays the same while the answer streams.
- `AgentChatStatus` says whether a message can be sent (`Idle`), the request waits for its first token (`Submitted`), the answer arrives (`Streaming`) or the user must decide (`AwaitingApproval`).
- An answer is untrusted Markdown. Do not write it as a `MarkupString`; let `KlyAgentMarkdown` render it.
- An `AgentChatApproval` also has the `ToolName` and the `Arguments` of the call, for a tool of yours that has no bridge steps.

## Test a chat

The package is tested with a fake streaming `IChatClient` that yields scripted updates; do the same for your pages. With bUnit, register the chat, render it with your client, and send a message the way the browser does:

```csharp
Services.AddKlyrooAgentChat();
JSInterop.Mode = JSRuntimeMode.Loose;
SetRendererInfo(new RendererInfo("Server", true));

var cut = Render<KlyAgentChat>(p => p.Add(c => c.Client, fakeClient));
cut.Find("[data-kly-chat-sink]").TriggerEvent("onklychange", new KlyChangeEventArgs { Value = "Hello", Sequence = 1 });
cut.WaitForAssertion(() => Assert.Equal("idle", cut.Find("[data-kly-agent-chat]").GetAttribute("data-status")));
```

The root has `data-status` (`idle`, `submitted`, `streaming`, `awaiting-approval`, `error`), and the parts carry stable attributes for tests and end-to-end scripts: `data-kly-agent-message` (`user` or `assistant`), `data-kly-agent-tool` with `data-tool-state`, `data-kly-agent-approve`, `data-kly-agent-deny`, `data-kly-agent-error` (the kind), `data-kly-agent-retry`, `data-kly-agent-regenerate`, `data-kly-agent-edit`, `data-kly-agent-copy`.
