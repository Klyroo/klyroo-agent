# AgentChat

A streaming chat for any Microsoft.Extensions.AI IChatClient (KlyAgentChat), drawn with the chat components of Klyroo.UI. The answer streams in as safe Markdown, Stop and Escape cancel it, tool calls are cards with their input and output, a tool that needs approval waits for Approve or Deny in the answer, and a failed request shows why with Retry. The state behind it is AgentChatSession of Klyroo.Agent.AI. The package is an add-on that Klyroo.Stack does not include: register it with AddKlyrooAgentChat.

## Examples

### Streaming, approval and errors

The model here is a simulated IChatClient that streams canned answers word by word. Enter sends and Shift+Enter adds a line; while the answer streams the send button is Stop, and Escape does the same. The place_order tool is wrapped in ApprovalRequiredAIFunction, so the answer pauses on a card with Approve and Deny, and the order count under the chat only changes after Approve. The answer is Markdown rendered with raw HTML as text, links limited to http, https and mailto and opened with rel="noopener noreferrer nofollow". The conversation is a log that is not live, and the finished answer is announced once. A rate limit (429) shows an alert with Retry. Statically rendered the chat shows a placeholder: it needs an interactive render mode.

```razor demo="AgentChatExample"
@using Klyroo.Agent.Chat
@implements IDisposable

<div class="flex w-full flex-col gap-3">
    @* The model is AgentChatDemo, a simulated IChatClient: with a real provider, leave Client out and register its IChatClient in the services. *@
    <KlyAgentChat Client="_model" Tools="_model.Tools" SystemPrompt="You help the user with their orders. Ask before you place one."
                  Label="Order assistant" Class="h-[28rem] w-full" data-testid="agent-chat">
        <EmptyContent>
            <p class="m-auto max-w-sm text-center text-sm text-(--klyroo-text-muted)">
                Try “Order 3 mugs”, “Write a long answer”, “Show me unsafe Markdown” or “fail”.
            </p>
        </EmptyContent>
    </KlyAgentChat>
    <p class="m-0 text-sm text-(--klyroo-text-muted)" data-testid="agent-chat-orders">Orders placed: @_model.OrdersPlaced</p>
</div>

@code {
    private readonly AgentChatDemo _model = new();

    // The tool runs inside the request of the chat: the count outside it renders when it changes.
    protected override void OnInitialized() => _model.OrderPlaced += Redraw;

    private void Redraw() => _ = InvokeAsync(StateHasChanged);

    public void Dispose() => _model.OrderPlaced -= Redraw;
}
```

## API

### `KlyAgentChat`


#### Parameters

| Name | Type | Default | Description |
| :--- | :--- | :--- | :--- |
| `AllowCopy` | `bool` | `true` |  |
| `AllowEdit` | `bool` | `true` |  |
| `AllowRegenerate` | `bool` | `true` |  |
| `Autofocus` | `bool` | `false` |  |
| `Bridge` | `AgentBridgeService` |  |  |
| `ChatOptions` | `ChatOptions` |  |  |
| `Class` | `string` |  | Classes added to the root element, merged last so they win over the theme. |
| `Client` | `IChatClient` |  |  |
| `Confirmation` | `AgentConfirmationMode` | `AgentConfirmationMode.RequireApproval` | Values: `RequireApproval`, `UseBridgePolicy`. |
| `Disabled` | `bool` | `false` |  |
| `Label` | `string` |  |  |
| `MaxMessages` | `int` | `100` |  |
| `Placeholder` | `string` |  |  |
| `PromptLabel` | `string` |  |  |
| `Reducer` | `IChatReducer` |  |  |
| `Session` | `AgentChatSession` |  |  |
| `SystemPrompt` | `string` |  |  |
| `ToolTitle` | `Func<AgentChatToolPart, string>` |  |  |
| `Tools` | `IReadOnlyList<AITool>` |  |  |
| `Ui` | `AgentChatUi` |  |  |
| `UpdateInterval` | `TimeSpan` | `00:00:00.0500000` |  |

#### Events

| Name | Type | Description |
| :--- | :--- | :--- |
| `OnError` | `EventCallback<AgentChatError>` |  |

#### Slots

| Name | Type | Description |
| :--- | :--- | :--- |
| `EmptyContent` | `RenderFragment` |  |
| `PromptFooter` | `RenderFragment` |  |
| `ToolTemplate` | `RenderFragment<AgentChatToolPart>` |  |

#### Ui slots

`Ui` takes a `AgentChatUi` with one class string per slot, merged after the theme.

| Slot | Styles |
| :--- | :--- |
| `Root` |  |
| `Messages` |  |
| `Empty` |  |
| `Markdown` |  |
| `Code` |  |
| `CodeHeader` |  |
| `CodeLanguage` |  |
| `Pre` |  |
| `ToolDetails` |  |
| `ToolHeading` |  |
| `ToolJson` |  |
| `Approval` |  |
| `ApprovalQuestion` |  |
| `ApprovalSteps` |  |
| `ApprovalActions` |  |
| `Stopped` |  |
| `Error` |  |
| `Editing` |  |
| `Prompt` |  |
| `Announcer` |  |
| `Placeholder` |  |
| `PlaceholderTitle` |  |
| `PlaceholderText` |  |
