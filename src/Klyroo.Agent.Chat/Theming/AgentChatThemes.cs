using Klyroo.UI.Theming;

namespace Klyroo.Agent.Chat;

/// <summary>The built-in theme of <see cref="KlyAgentChat"/>, with the tokens of Klyroo.UI.</summary>
internal static class AgentChatThemes
{
    private const string Focus = "focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-(--klyroo-primary-text)";

    // The answer is HTML that Markdig writes, so it is styled from its container, element by element.
    private const string Prose =
        "min-w-0 text-sm leading-relaxed text-(--klyroo-text) wrap-anywhere " +
        "[&_p]:my-2 [&_p:first-child]:mt-0 [&_p:last-child]:mb-0 " +
        "[&_ul]:my-2 [&_ul]:list-disc [&_ul]:ps-5 [&_ol]:my-2 [&_ol]:list-decimal [&_ol]:ps-5 [&_li]:my-0.5 [&_li>p]:my-0 " +
        "[&_a]:font-medium [&_a]:text-(--klyroo-primary-text) [&_a]:underline [&_a]:underline-offset-2 " +
        "[&_strong]:font-semibold [&_del]:text-(--klyroo-text-muted) " +
        "[&_h3]:mt-4 [&_h3]:mb-2 [&_h3]:text-base [&_h3]:font-semibold [&_h4]:mt-3 [&_h4]:mb-1 [&_h4]:font-semibold [&_h5]:mt-3 [&_h5]:font-semibold [&_h6]:mt-3 [&_h6]:font-semibold " +
        "[&_blockquote]:my-2 [&_blockquote]:border-s-2 [&_blockquote]:border-(--klyroo-border-accented) [&_blockquote]:ps-3 [&_blockquote]:text-(--klyroo-text-muted) " +
        "[&_code]:rounded [&_code]:bg-(--klyroo-bg-elevated) [&_code]:px-1 [&_code]:py-0.5 [&_code]:font-mono [&_code]:text-[0.85em] " +
        "[&_pre]:my-2 [&_pre]:overflow-x-auto [&_pre]:rounded-(--klyroo-radius) [&_pre]:bg-(--klyroo-bg-elevated) [&_pre]:p-3 [&_pre_code]:bg-transparent [&_pre_code]:p-0 " +
        "[&_table]:my-2 [&_table]:block [&_table]:max-w-full [&_table]:overflow-x-auto [&_table]:border-collapse " +
        "[&_th]:border [&_th]:border-(--klyroo-border) [&_th]:px-2 [&_th]:py-1 [&_th]:text-start [&_th]:font-semibold [&_td]:border [&_td]:border-(--klyroo-border) [&_td]:px-2 [&_td]:py-1 " +
        "[&_hr]:my-3 [&_hr]:border-(--klyroo-border) [&_input]:me-1.5 [&_input]:align-middle";

    public static ComponentTheme AgentChat() =>
        new ComponentTheme("agentChat",
                "root", "messages", "empty", "markdown", "code", "codeHeader", "codeLanguage", "pre", "toolDetails", "toolHeading", "toolJson",
                "approval", "approvalQuestion", "approvalSteps", "approvalActions", "stopped", "error", "editing", "prompt", "announcer",
                "placeholder", "placeholderTitle", "placeholderText")
            .Slot("root", "flex min-h-0 min-w-0 flex-1 flex-col")
            .Slot("messages", "")
            .Slot("empty", "m-auto max-w-sm py-8 text-center text-sm text-(--klyroo-text-muted)")
            .Slot("markdown", Prose)
            .Slot("code", "my-2 min-w-0 overflow-hidden rounded-(--klyroo-radius) bg-(--klyroo-bg-elevated) ring ring-inset ring-(--klyroo-border)")
            .Slot("codeHeader", "flex items-center justify-between gap-2 border-b border-(--klyroo-border) ps-3 pe-1 py-0.5 text-xs text-(--klyroo-text-muted)")
            .Slot("codeLanguage", "font-mono")
            .Slot("pre", "m-0 overflow-x-auto p-3 font-mono text-[0.8125rem] leading-relaxed " + Focus)
            .Slot("toolDetails", "flex min-w-0 flex-col gap-1 text-xs")
            .Slot("toolHeading", "font-medium text-(--klyroo-text-muted)")
            .Slot("toolJson", "max-h-64 overflow-auto whitespace-pre-wrap break-all rounded-(--klyroo-radius) bg-(--klyroo-bg-elevated) p-2 font-mono " + Focus)
            .Slot("approval", "mt-1 flex flex-col gap-2 rounded-(--klyroo-radius) bg-(--klyroo-warning)/10 p-3 text-sm text-(--klyroo-text) ring ring-inset ring-(--klyroo-warning)/40")
            .Slot("approvalQuestion", "m-0 font-medium")
            .Slot("approvalSteps", "m-0 list-disc ps-5")
            .Slot("approvalActions", "flex flex-wrap gap-2")
            .Slot("stopped", "text-xs text-(--klyroo-text-muted)")
            .Slot("error", "flex flex-wrap items-center justify-between gap-2")
            .Slot("editing", "flex items-center justify-between gap-2 px-3 pt-1.5 text-xs text-(--klyroo-text-muted)")
            .Slot("prompt", "shrink-0 p-2")
            .Slot("announcer", "sr-only")
            .Slot("placeholder", "flex flex-col gap-1 rounded-(--klyroo-radius) border border-dashed border-(--klyroo-border-accented) p-4 text-sm text-(--klyroo-text-muted)")
            .Slot("placeholderTitle", "m-0 font-semibold text-(--klyroo-text)")
            .Slot("placeholderText", "m-0");
}

/// <summary>Per-instance class overrides of the slots of <see cref="KlyAgentChat"/> and of the parts it renders.</summary>
public sealed record AgentChatUi : IKlySlotOverrides
{
    /// <summary>Classes merged into the <c>root</c> slot: the element around the messages and the prompt.</summary>
    public string? Root { get; init; }

    /// <summary>Classes merged into the <c>messages</c> slot: the <c>KlyChatMessages</c> list.</summary>
    public string? Messages { get; init; }

    /// <summary>Classes merged into the <c>empty</c> slot: the text of an empty conversation.</summary>
    public string? Empty { get; init; }

    /// <summary>Classes merged into the <c>markdown</c> slot: the container of an answer, which styles the HTML of the Markdown.</summary>
    public string? Markdown { get; init; }

    /// <summary>Classes merged into the <c>code</c> slot: the box of a code block.</summary>
    public string? Code { get; init; }

    /// <summary>Classes merged into the <c>codeHeader</c> slot: the bar with the language and the copy button.</summary>
    public string? CodeHeader { get; init; }

    /// <summary>Classes merged into the <c>codeLanguage</c> slot.</summary>
    public string? CodeLanguage { get; init; }

    /// <summary>Classes merged into the <c>pre</c> slot: the code itself.</summary>
    public string? Pre { get; init; }

    /// <summary>Classes merged into the <c>toolDetails</c> slot: the input and output of a tool call.</summary>
    public string? ToolDetails { get; init; }

    /// <summary>Classes merged into the <c>toolHeading</c> slot.</summary>
    public string? ToolHeading { get; init; }

    /// <summary>Classes merged into the <c>toolJson</c> slot: the JSON of an input or an output.</summary>
    public string? ToolJson { get; init; }

    /// <summary>Classes merged into the <c>approval</c> slot: the box with the question and the Approve and Deny buttons.</summary>
    public string? Approval { get; init; }

    /// <summary>Classes merged into the <c>approvalQuestion</c> slot.</summary>
    public string? ApprovalQuestion { get; init; }

    /// <summary>Classes merged into the <c>approvalSteps</c> slot: the list of the steps to approve.</summary>
    public string? ApprovalSteps { get; init; }

    /// <summary>Classes merged into the <c>approvalActions</c> slot: the buttons.</summary>
    public string? ApprovalActions { get; init; }

    /// <summary>Classes merged into the <c>stopped</c> slot: the note under a stopped answer.</summary>
    public string? Stopped { get; init; }

    /// <summary>Classes merged into the <c>error</c> slot: the text and the Retry button of a failure.</summary>
    public string? Error { get; init; }

    /// <summary>Classes merged into the <c>editing</c> slot: the note above the prompt while the last message is edited.</summary>
    public string? Editing { get; init; }

    /// <summary>Classes merged into the <c>prompt</c> slot: the <c>KlyChatPrompt</c>.</summary>
    public string? Prompt { get; init; }

    /// <summary>Classes merged into the <c>announcer</c> slot: the live region (visually hidden by default).</summary>
    public string? Announcer { get; init; }

    /// <summary>Classes merged into the <c>placeholder</c> slot: what static server rendering shows instead of the chat.</summary>
    public string? Placeholder { get; init; }

    /// <summary>Classes merged into the <c>placeholderTitle</c> slot.</summary>
    public string? PlaceholderTitle { get; init; }

    /// <summary>Classes merged into the <c>placeholderText</c> slot.</summary>
    public string? PlaceholderText { get; init; }

    string? IKlySlotOverrides.For(string slot) => slot switch
    {
        "root" => Root,
        "messages" => Messages,
        "empty" => Empty,
        "markdown" => Markdown,
        "code" => Code,
        "codeHeader" => CodeHeader,
        "codeLanguage" => CodeLanguage,
        "pre" => Pre,
        "toolDetails" => ToolDetails,
        "toolHeading" => ToolHeading,
        "toolJson" => ToolJson,
        "approval" => Approval,
        "approvalQuestion" => ApprovalQuestion,
        "approvalSteps" => ApprovalSteps,
        "approvalActions" => ApprovalActions,
        "stopped" => Stopped,
        "error" => Error,
        "editing" => Editing,
        "prompt" => Prompt,
        "announcer" => Announcer,
        "placeholder" => Placeholder,
        "placeholderTitle" => PlaceholderTitle,
        "placeholderText" => PlaceholderText,
        _ => null,
    };
}
