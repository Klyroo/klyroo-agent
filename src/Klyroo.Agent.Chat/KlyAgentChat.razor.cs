using System.Globalization;
using Klyroo.Agent.Chat.Internal;
using Klyroo.UI.Theming;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Klyroo.Agent.Chat;

/// <summary>
/// A streaming chat with a model for any <see cref="IChatClient"/>: Markdown answers rendered safely, tool calls with their results, inline Approve and Deny
/// for the actions of Klyroo.Agent that need confirmation, Stop, Retry, Regenerate and Edit, a bounded history and a live region. It renders an
/// <see cref="AgentChatSession"/> with the chat components of Klyroo.UI. Works under Interactive Server, WebAssembly and Auto; static server rendering shows a placeholder.
/// </summary>
/// <example>
/// <code>
/// &lt;KlyAgentChat Bridge="Agent" SystemPrompt="You help the user fill the refund form." /&gt;
/// </code>
/// </example>
public partial class KlyAgentChat
{
    private readonly CancellationTokenSource _lifetime = new();
    private readonly HashSet<string> _announced = new(StringComparer.Ordinal);
    private SlotSet _slots = default!;
    private AgentChatSession _session = default!;
    private IDisposable? _bridge;
    private bool _ownsSession;
    private bool _static;
    private bool _editing;
    private string? _draft;
    private string? _announcement;
    private AgentChatError? _reportedError;
    private EventCallback _retry;

    private AgentChatTexts Texts => Options.Extension<KlyrooAgentChatOptions>().ResolveTexts(CurrentLocale.Code);

    /// <summary>The client of the provider. Without it, the <see cref="IChatClient"/> of the services is used. Read once, when the chat starts.</summary>
    [Parameter] public IChatClient? Client { get; set; }

    /// <summary>
    /// A session you created and keep, to read or drive the chat from your code, or to keep a conversation when the component goes away. The component
    /// stops it when it is disposed but does not dispose it, and ignores <see cref="Client"/>, <see cref="SystemPrompt"/>, <see cref="MaxMessages"/>,
    /// <see cref="Reducer"/>, <see cref="Tools"/>, <see cref="ChatOptions"/> and <see cref="UpdateInterval"/>, which are options of the session. Read once.
    /// </summary>
    [Parameter] public AgentChatSession? Session { get; set; }

    /// <summary>
    /// The bridge of the page. Its <c>snapshot</c>, <c>query</c> and <c>act</c> tools are given to the model, and the actions that need confirmation
    /// (a form submit, an element marked <c>data-agent-confirm</c>) wait for Approve or Deny in the chat, see <see cref="Confirmation"/>. Read once.
    /// </summary>
    [Parameter] public AgentBridgeService? Bridge { get; set; }

    /// <summary>
    /// How the actions of <see cref="Bridge"/> that need confirmation reach the user. <see cref="AgentConfirmationMode.RequireApproval"/> (the default): the
    /// model calls <c>act_with_approval</c> and the chat asks before it runs. <see cref="AgentConfirmationMode.UseBridgePolicy"/>: the chat becomes the
    /// <see cref="AgentBridgeService.AllowPolicyAsync"/> of the bridge while it lives, so each flagged step asks in the chat. Read once.
    /// </summary>
    [Parameter] public AgentConfirmationMode Confirmation { get; set; } = AgentConfirmationMode.RequireApproval;

    /// <summary>Instructions sent first with every request, not shown. A change applies to the next request.</summary>
    [Parameter] public string? SystemPrompt { get; set; }

    /// <summary>The most messages the chat keeps (100 by default); the oldest turns go first. See <see cref="AgentChatSessionOptions.MaxMessages"/>. Read once, when the chat starts.</summary>
    [Parameter] public int MaxMessages { get; set; } = AgentChatSessionOptions.DefaultMaxMessages;

    /// <summary>Shrinks what each request sends, for a token budget or a summary. See <see cref="AgentChatSessionOptions.Reducer"/>. Read once.</summary>
    [Parameter] public IChatReducer? Reducer { get; set; }

    /// <summary>More tools for the model, besides those of <see cref="Bridge"/>. Read once.</summary>
    [Parameter] public IReadOnlyList<AITool>? Tools { get; set; }

    /// <summary>The options of each request: model, temperature, tools. Read once.</summary>
    [Parameter] public ChatOptions? ChatOptions { get; set; }

    /// <summary>How often the chat renders at most while an answer streams (50 ms by default). See <see cref="AgentChatSessionOptions.UpdateInterval"/>. Read once.</summary>
    [Parameter] public TimeSpan UpdateInterval { get; set; } = TimeSpan.FromMilliseconds(50);

    /// <summary>The accessible name of the conversation. Defaults to the text of Klyroo.UI.</summary>
    [Parameter] public string? Label { get; set; }

    /// <summary>The hint of the empty prompt. Defaults to the text of Klyroo.UI.</summary>
    [Parameter] public string? Placeholder { get; set; }

    /// <summary>The accessible name of the prompt. Defaults to the text of Klyroo.UI.</summary>
    [Parameter] public string? PromptLabel { get; set; }

    /// <summary>Focuses the prompt when the page loads.</summary>
    [Parameter] public bool Autofocus { get; set; }

    /// <summary>Disables the prompt.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Offers to edit and send again the last message of the user. <see langword="true"/> by default.</summary>
    [Parameter] public bool AllowEdit { get; set; } = true;

    /// <summary>Offers to regenerate the last answer. <see langword="true"/> by default.</summary>
    [Parameter] public bool AllowRegenerate { get; set; } = true;

    /// <summary>Offers to copy an answer. <see langword="true"/> by default.</summary>
    [Parameter] public bool AllowCopy { get; set; } = true;

    /// <summary>Shown in an empty conversation instead of the built-in text: suggestions, a greeting.</summary>
    [Parameter] public RenderFragment? EmptyContent { get; set; }

    /// <summary>Draws the details of a tool call instead of its JSON input and output: a chart of a result, a card for a record (generative UI).</summary>
    [Parameter] public RenderFragment<AgentChatToolPart>? ToolTemplate { get; set; }

    /// <summary>The name shown for a tool call. Without it, the bridge tools get a name of the locale and the others their function name.</summary>
    [Parameter] public Func<AgentChatToolPart, string>? ToolTitle { get; set; }

    /// <summary>Below the prompt: a model picker, a button to attach files.</summary>
    [Parameter] public RenderFragment? PromptFooter { get; set; }

    /// <summary>Called when a request fails, after the chat shows the error, with the exception for your logs.</summary>
    [Parameter] public EventCallback<AgentChatError> OnError { get; set; }

    /// <summary>Per-instance class overrides of the slots of the chat, see <see cref="AgentChatUi"/>. The <c>Class</c> parameter wins on the root slot.</summary>
    [Parameter] public AgentChatUi? Ui { get; set; }

    /// <summary>The session the chat renders: the one of <see cref="Session"/>, or the one it created. <see langword="null"/> in static server rendering.</summary>
    public AgentChatSession? CurrentSession => _static ? null : _session;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        // Static server rendering has no circuit to stream to. A prerender of an interactive page has a render mode: it renders the chat, which works once live.
        _static = !RendererInfo.IsInteractive && AssignedRenderMode is null;
        _retry = EventCallback.Factory.Create(this, RetryAsync);
        if (_static)
        {
            return;
        }
        if (Session is not null)
        {
            _session = Session;
        }
        else
        {
            var client = Client ?? Services.GetService<IChatClient>()
                ?? throw new InvalidOperationException("KlyAgentChat needs an IChatClient: set the Client parameter, register an IChatClient in the services, or set the Session parameter.");
            _session = new AgentChatSession(client, new AgentChatSessionOptions
            {
                SystemPrompt = SystemPrompt,
                MaxMessages = MaxMessages,
                Reducer = Reducer,
                Tools = Tools,
                ChatOptions = ChatOptions,
                UpdateInterval = UpdateInterval,
                Logger = Services.GetService<ILoggerFactory>()?.CreateLogger<KlyAgentChat>(),
            });
            _ownsSession = true;
        }
        if (Bridge is not null)
        {
            _bridge = _session.UseBridge(Bridge, new AgentAIFunctionOptions { Confirmation = Confirmation });
        }
        _session.Changed += OnSessionChanged;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        _slots = ResolveSlots(Options.Extension<KlyrooAgentChatOptions>().AgentChat, new Dictionary<string, string?>(), Ui, _static ? "placeholder" : "root");
        if (_ownsSession && !_static)
        {
            _session.SystemPrompt = SystemPrompt;
        }
    }

    private string StatusValue => _session.Status switch
    {
        AgentChatStatus.Submitted => "submitted",
        AgentChatStatus.Streaming => "streaming",
        AgentChatStatus.AwaitingApproval => "awaiting-approval",
        AgentChatStatus.Error => "error",
        _ => "idle",
    };

    // The prompt: Stop while a request runs (an approval of the bridge policy included), Retry after an error.
    private KlyChatStatus PromptStatus => _session.Status == AgentChatStatus.Error
        ? KlyChatStatus.Error
        : _session.IsBusy ? (_session.Status == AgentChatStatus.Submitted ? KlyChatStatus.Submitted : KlyChatStatus.Streaming) : KlyChatStatus.Idle;

    // The list: the typing indicator while the model works, not while the user is asked to approve.
    private KlyChatStatus ListStatus => _session.Status switch
    {
        AgentChatStatus.Error => KlyChatStatus.Error,
        AgentChatStatus.Submitted => KlyChatStatus.Submitted,
        AgentChatStatus.Streaming => KlyChatStatus.Streaming,
        _ => KlyChatStatus.Idle,
    };

    private EventCallback RetryHandler => _session.CanRetry ? _retry : default;

    // Escape stops the answer from anywhere in the chat. The handler exists only while something can be stopped, so typing in the prompt sends no event to the server.
    private EventCallback<KeyboardEventArgs> EscapeHandler => _session.IsBusy || _session.PendingApprovals.Count > 0
        ? EventCallback.Factory.Create<KeyboardEventArgs>(this, OnKeyDown)
        : default;

    private RenderFragment? ErrorFragment => _session.Error is { } error ? builder => RenderError(builder, error) : null;

    private string ErrorText(AgentChatErrorKind kind) => kind switch
    {
        AgentChatErrorKind.Network => Texts.ErrorNetwork,
        AgentChatErrorKind.RateLimited => Texts.ErrorRateLimited,
        AgentChatErrorKind.ContentFiltered => Texts.ErrorContentFiltered,
        AgentChatErrorKind.Timeout => Texts.ErrorTimeout,
        AgentChatErrorKind.Unavailable => Texts.ErrorUnavailable,
        _ => Texts.ErrorUnknown,
    };

    private void RenderError(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder, AgentChatError error)
    {
        builder.OpenElement(0, "div");
        builder.AddAttribute(1, "class", _slots["error"]);
        builder.AddAttribute(2, "data-kly-agent-error", KindValue(error.Kind));
        builder.OpenElement(3, "span");
        builder.AddContent(4, ErrorText(error.Kind));
        builder.CloseElement();
        if (_session.CanRetry)
        {
            builder.OpenComponent<KlyButton>(5);
            builder.AddComponentParameter(6, nameof(KlyButton.Size), KlySize.Sm);
            builder.AddComponentParameter(7, nameof(KlyButton.Color), KlyColor.Error);
            builder.AddComponentParameter(8, nameof(KlyButton.Variant), KlyButtonVariant.Soft);
            builder.AddComponentParameter(9, nameof(KlyButton.LeadingIcon), RenderIcon(Options.Icons.Reload, "size-4"));
            builder.AddComponentParameter(10, nameof(KlyButton.OnClick), EventCallback.Factory.Create<MouseEventArgs>(this, RetryAsync));
            builder.AddComponentParameter(11, "data-kly-agent-retry", true);
            builder.AddComponentParameter(12, nameof(KlyButton.ChildContent), (RenderFragment)(b => b.AddContent(0, Texts.Retry)));
            builder.CloseComponent();
        }
        builder.CloseElement();
    }

    private static string KindValue(AgentChatErrorKind kind) => kind switch
    {
        AgentChatErrorKind.Network => "network",
        AgentChatErrorKind.RateLimited => "rate-limited",
        AgentChatErrorKind.ContentFiltered => "content-filtered",
        AgentChatErrorKind.Timeout => "timeout",
        AgentChatErrorKind.Unavailable => "unavailable",
        _ => "unknown",
    };

    private string TitleOf(AgentChatToolPart tool)
    {
        if (ToolTitle?.Invoke(tool) is { Length: > 0 } title)
        {
            return title;
        }
        return tool.Name switch
        {
            "snapshot" => Texts.ToolSnapshot,
            "query" => Texts.ToolQuery,
            "act" => Texts.ToolAct,
            AgentBridgeAIExtensions.ActWithApprovalName => Texts.ToolActWithApproval,
            _ => tool.Name,
        };
    }

    private bool IsShownOnAPart(AgentChatApproval approval)
    {
        foreach (var message in _session.Messages)
        {
            foreach (var part in message.Parts)
            {
                if (part is AgentChatToolPart { Approval: { } shown } && ReferenceEquals(shown, approval))
                {
                    return true;
                }
            }
        }
        return false;
    }

    private RenderFragment? UserActions(AgentChatMessage message)
    {
        if (!AllowEdit || _session.IsBusy || !ReferenceEquals(message, _session.LastUserMessage))
        {
            return null;
        }
        return builder =>
        {
            builder.OpenComponent<KlyButton>(0);
            builder.AddComponentParameter(1, nameof(KlyButton.Size), KlySize.Xs);
            builder.AddComponentParameter(2, nameof(KlyButton.Variant), KlyButtonVariant.Ghost);
            builder.AddComponentParameter(3, nameof(KlyButton.Color), KlyColor.Neutral);
            builder.AddComponentParameter(4, nameof(KlyButton.Square), true);
            builder.AddComponentParameter(5, nameof(KlyButton.LeadingIcon), RenderIcon(Options.Icons.Edit, "size-4"));
            builder.AddComponentParameter(6, nameof(KlyButton.OnClick), EventCallback.Factory.Create<MouseEventArgs>(this, () => StartEdit(message)));
            builder.AddComponentParameter(7, "aria-label", Texts.Edit);
            builder.AddComponentParameter(8, "data-kly-agent-edit", true);
            builder.CloseComponent();
        };
    }

    private RenderFragment? AssistantActions(AgentChatMessage message)
    {
        if (message.IsStreaming)
        {
            return null;
        }
        var copy = AllowCopy && message.Text.Length > 0;
        var regenerate = AllowRegenerate && !_session.IsBusy && _session.PendingApprovals.Count == 0 && ReferenceEquals(message, _session.Messages[^1]);
        if (!copy && !regenerate)
        {
            return null;
        }
        return builder =>
        {
            if (copy)
            {
                builder.OpenComponent<KlyButton>(0);
                builder.AddComponentParameter(1, nameof(KlyButton.Size), KlySize.Xs);
                builder.AddComponentParameter(2, nameof(KlyButton.Variant), KlyButtonVariant.Ghost);
                builder.AddComponentParameter(3, nameof(KlyButton.Color), KlyColor.Neutral);
                builder.AddComponentParameter(4, nameof(KlyButton.Square), true);
                builder.AddComponentParameter(5, nameof(KlyButton.Disabled), !RendererInfo.IsInteractive);
                builder.AddComponentParameter(6, nameof(KlyButton.LeadingIcon), RenderIcon(Options.Icons.Copy, "size-4"));
                builder.AddComponentParameter(7, nameof(KlyButton.OnClick), EventCallback.Factory.Create<MouseEventArgs>(this, () => CopyAsync(message)));
                builder.AddComponentParameter(8, "aria-label", Texts.CopyMessage);
                builder.AddComponentParameter(9, "data-kly-agent-copy-message", true);
                builder.CloseComponent();
            }
            if (regenerate)
            {
                builder.OpenComponent<KlyButton>(10);
                builder.AddComponentParameter(11, nameof(KlyButton.Size), KlySize.Xs);
                builder.AddComponentParameter(12, nameof(KlyButton.Variant), KlyButtonVariant.Ghost);
                builder.AddComponentParameter(13, nameof(KlyButton.Color), KlyColor.Neutral);
                builder.AddComponentParameter(14, nameof(KlyButton.Square), true);
                builder.AddComponentParameter(15, nameof(KlyButton.LeadingIcon), RenderIcon(Options.Icons.Reload, "size-4"));
                builder.AddComponentParameter(16, nameof(KlyButton.OnClick), EventCallback.Factory.Create<MouseEventArgs>(this, RegenerateAsync));
                builder.AddComponentParameter(17, "aria-label", Texts.Regenerate);
                builder.AddComponentParameter(18, "data-kly-agent-regenerate", true);
                builder.CloseComponent();
            }
        };
    }

    private void OnSessionChanged() => _ = InvokeAsync(() =>
    {
        UpdateAnnouncement();
        StateHasChanged();
    });

    // What KlyChatMessages does not announce: an approval that waits for the user, an answer that was stopped. One text at a time, never the tokens.
    private void UpdateAnnouncement()
    {
        foreach (var approval in _session.PendingApprovals)
        {
            if (_announced.Add("a:" + approval.Id))
            {
                var part = _session.Messages.SelectMany(m => m.Parts).OfType<AgentChatToolPart>().FirstOrDefault(p => ReferenceEquals(p.Approval, approval));
                var title = part is null ? approval.ToolName : TitleOf(part);
                _announcement = string.Format(FormatCulture, Texts.ApprovalAnnouncement, title);
            }
        }
        if (_session.Messages.Count > 0 && _session.Messages[^1] is { IsStopped: true, IsStreaming: false } stopped && _announced.Add("s:" + stopped.Id))
        {
            _announcement = Texts.StoppedAnnouncement;
        }
    }

    private async Task SubmitAsync(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || _session.IsBusy || _lifetime.IsCancellationRequested)
        {
            return;
        }
        if (_editing && _session.LastUserMessage is not null)
        {
            _editing = false;
            _draft = null;
            await _session.EditLastUserMessageAsync(text, _lifetime.Token);
        }
        else
        {
            _editing = false;
            _draft = null;
            await _session.SendAsync(text, _lifetime.Token);
        }
        await ReportErrorAsync();
    }

    private void Stop() => _session.Stop();

    private void OnKeyDown(KeyboardEventArgs e)
    {
        if (e.Key == "Escape")
        {
            _session.Stop();
        }
    }

    private async Task RetryAsync()
    {
        if (!_session.CanRetry)
        {
            return;
        }
        await _session.RetryAsync(_lifetime.Token);
        await ReportErrorAsync();
    }

    private async Task RegenerateAsync()
    {
        if (!_session.CanRegenerate)
        {
            return;
        }
        _editing = false;
        await _session.RegenerateAsync(_lifetime.Token);
        await ReportErrorAsync();
    }

    private void StartEdit(AgentChatMessage message)
    {
        _editing = true;
        _draft = message.Text;
    }

    private void CancelEdit()
    {
        _editing = false;
        _draft = null;
    }

    private async Task ApproveAsync(AgentChatApproval approval) => await ResolveAsync(approval, true);

    private async Task DenyAsync(AgentChatApproval approval) => await ResolveAsync(approval, false);

    private async Task ResolveAsync(AgentChatApproval approval, bool approved)
    {
        // A second click on a button of the same approval, or an approval that a Stop cancelled meanwhile, does nothing.
        if (approval.State != AgentChatApprovalState.Pending || !_session.PendingApprovals.Contains(approval))
        {
            return;
        }
        await (approved ? _session.ApproveAsync(approval, _lifetime.Token) : _session.DenyAsync(approval, cancellationToken: _lifetime.Token));
        await ReportErrorAsync();
    }

    private Task CopyAsync(AgentChatMessage message) => AgentChatClipboard.CopyAsync(JS, message.Text);

    private async Task ReportErrorAsync()
    {
        if (_session.Error is { } error && !ReferenceEquals(error, _reportedError))
        {
            _reportedError = error;
            await OnError.InvokeAsync(error);
        }
    }

    /// <summary>Stops the request and the tool calls that run, disconnects the bridge, and disposes the session the component created.</summary>
    public void Dispose()
    {
        GC.SuppressFinalize(this);
        _lifetime.Cancel();
        _lifetime.Dispose();
        if (_static || _session is null)
        {
            return;
        }
        _session.Changed -= OnSessionChanged;
        _bridge?.Dispose();
        if (_ownsSession)
        {
            _session.Dispose();
        }
        else
        {
            _session.Stop();
        }
    }
}
