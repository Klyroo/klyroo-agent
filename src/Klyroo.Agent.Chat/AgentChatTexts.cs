namespace Klyroo.Agent.Chat;

/// <summary>
/// The built-in texts of <see cref="KlyAgentChat"/> and <see cref="KlyAgentMarkdown"/>: errors, buttons, tool call states, approvals and the
/// announcements of the live region. There is one set per locale of Klyroo.UI (<see cref="AgentChatLocales"/>), and a component shows the set of its
/// current locale. Change a set with <see cref="KlyrooAgentChatOptions.Texts"/> in <c>AddKlyrooAgentChat(c =&gt; ...)</c>.
/// </summary>
/// <remarks>
/// The texts the chat takes from Klyroo.UI (the name of the conversation, the placeholder of the prompt, Send, Stop, the typing indicator) come from the
/// <c>KlyMessages</c> of the locale. A text with <c>{0}</c> or <c>{1}</c> is formatted by the component; keep the placeholders when you translate it.
/// A new instance holds the English texts.
/// </remarks>
/// <example>
/// <code>
/// builder.Services.AddKlyrooAgentChat(c =&gt; c.Texts("fr", t =&gt; t with { Empty = "Posez une question sur ce formulaire." }));
/// </code>
/// </example>
public sealed record AgentChatTexts
{
    /// <summary>Creates the texts with their English defaults.</summary>
    public AgentChatTexts()
    {
    }

    /// <summary>The heading of the placeholder shown in static server rendering (<c>"Chat unavailable"</c>).</summary>
    public string StaticTitle { get; init; } = "Chat unavailable";

    /// <summary>The text of the placeholder shown in static server rendering.</summary>
    public string StaticDescription { get; init; } = "This page is not interactive, so the assistant cannot answer here.";

    /// <summary>Shown in an empty conversation when the chat has no <c>EmptyContent</c>.</summary>
    public string Empty { get; init; } = "Ask the assistant a question to start.";

    /// <summary>A failure that no other text describes.</summary>
    public string ErrorUnknown { get; init; } = "Something went wrong while the assistant was answering.";

    /// <summary>The provider could not be reached (<c>AgentChatErrorKind.Network</c>).</summary>
    public string ErrorNetwork { get; init; } = "The assistant could not be reached. Check your connection, then try again.";

    /// <summary>The provider refused too many requests (<c>AgentChatErrorKind.RateLimited</c>).</summary>
    public string ErrorRateLimited { get; init; } = "The assistant is receiving too many requests. Wait a moment, then try again.";

    /// <summary>The content filter of the provider blocked the request or the answer (<c>AgentChatErrorKind.ContentFiltered</c>).</summary>
    public string ErrorContentFiltered { get; init; } = "The answer was blocked by the content filter of the provider. Rephrase your message, then try again.";

    /// <summary>The provider did not answer in time (<c>AgentChatErrorKind.Timeout</c>).</summary>
    public string ErrorTimeout { get; init; } = "The assistant took too long to answer.";

    /// <summary>The provider is overloaded or down (<c>AgentChatErrorKind.Unavailable</c>).</summary>
    public string ErrorUnavailable { get; init; } = "The assistant is unavailable right now. Try again in a moment.";

    /// <summary>The button that runs a failed request again (<c>"Retry"</c>).</summary>
    public string Retry { get; init; } = "Retry";

    /// <summary>The accessible name of the button that asks the last question again.</summary>
    public string Regenerate { get; init; } = "Regenerate the answer";

    /// <summary>The accessible name of the button that copies an answer.</summary>
    public string CopyMessage { get; init; } = "Copy the answer";

    /// <summary>The accessible name of the button that copies a code block.</summary>
    public string CopyCode { get; init; } = "Copy the code";

    /// <summary>Said once a copy succeeded (<c>"Copied"</c>).</summary>
    public string Copied { get; init; } = "Copied";

    /// <summary>The accessible name of the button that edits the last message of the user.</summary>
    public string Edit { get; init; } = "Edit your message";

    /// <summary>Shown above the prompt while the last message is edited.</summary>
    public string Editing { get; init; } = "Editing your last message. Sending replaces it and the answer that followed.";

    /// <summary>The button that stops editing (<c>"Cancel"</c>).</summary>
    public string CancelEdit { get; init; } = "Cancel";

    /// <summary>Shown under an answer the user stopped (<c>"Stopped"</c>).</summary>
    public string Stopped { get; init; } = "Stopped";

    /// <summary>Announced when an answer is stopped.</summary>
    public string StoppedAnnouncement { get; init; } = "The answer was stopped.";

    /// <summary>The state of a tool call that runs (<c>"running"</c>).</summary>
    public string ToolRunning { get; init; } = "running";

    /// <summary>The state of a tool call that returned (<c>"done"</c>).</summary>
    public string ToolCompleted { get; init; } = "done";

    /// <summary>The state of a tool call that threw (<c>"failed"</c>).</summary>
    public string ToolFailed { get; init; } = "failed";

    /// <summary>The state of a tool call the user denied (<c>"denied"</c>).</summary>
    public string ToolDenied { get; init; } = "denied";

    /// <summary>The state of a tool call that waits for the user (<c>"waiting for your approval"</c>).</summary>
    public string ToolAwaitingApproval { get; init; } = "waiting for your approval";

    /// <summary>The state of a tool call that stopped with the request (<c>"cancelled"</c>).</summary>
    public string ToolCancelled { get; init; } = "cancelled";

    /// <summary>The heading of the arguments of a tool call (<c>"Input"</c>).</summary>
    public string ToolInput { get; init; } = "Input";

    /// <summary>The heading of the result of a tool call (<c>"Output"</c>).</summary>
    public string ToolOutput { get; init; } = "Output";

    /// <summary>The name shown for the <c>snapshot</c> tool of the bridge.</summary>
    public string ToolSnapshot { get; init; } = "Reading the page";

    /// <summary>The name shown for the <c>query</c> tool of the bridge.</summary>
    public string ToolQuery { get; init; } = "Searching the page";

    /// <summary>The name shown for the <c>act</c> tool of the bridge.</summary>
    public string ToolAct { get; init; } = "Changing the page";

    /// <summary>The name shown for the <c>act_with_approval</c> tool of the bridge.</summary>
    public string ToolActWithApproval { get; init; } = "Changes that need your approval";

    /// <summary>The question above the steps of an approval.</summary>
    public string ApprovalQuestion { get; init; } = "The assistant wants to do this. Do you approve?";

    /// <summary>One step of an approval: <c>{0}</c> is the action (<c>submit</c>), <c>{1}</c> the component (<c>Refund</c>).</summary>
    public string ApprovalStep { get; init; } = "{0} on “{1}”";

    /// <summary>The button that approves a tool call (<c>"Approve"</c>).</summary>
    public string Approve { get; init; } = "Approve";

    /// <summary>The button that denies a tool call (<c>"Deny"</c>).</summary>
    public string Deny { get; init; } = "Deny";

    /// <summary>Announced when a tool call waits for the user: <c>{0}</c> is the name of the tool.</summary>
    public string ApprovalAnnouncement { get; init; } = "The assistant needs your approval: {0}.";
}
