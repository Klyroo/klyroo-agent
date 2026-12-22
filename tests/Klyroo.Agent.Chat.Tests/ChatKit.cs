using Bunit;
using Klyroo.UI;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Klyroo.Agent.Chat.Tests;

/// <summary>A bUnit context with Klyroo.Agent.Chat registered, an interactive renderer, and helpers to type in the prompt and wait for the chat.</summary>
public abstract class ChatKit : BunitContext
{
    private int _sequence;

    /// <summary>How long a test waits for the chat: long, since it only matters when a test fails or the machine is loaded.</summary>
    protected static readonly TimeSpan Wait = TimeSpan.FromSeconds(30);

    static ChatKit() => DefaultWaitTimeout = Wait;

    protected ChatKit(Action<KlyrooAgentChatOptions>? configure = null, Action<IServiceCollection>? services = null)
    {
        Services.AddKlyrooAgentChat(configure);
        services?.Invoke(Services);
        JSInterop.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new RendererInfo("Server", true));
    }

    protected static CancellationToken Token => Xunit.TestContext.Current.CancellationToken;

    private protected IRenderedComponent<KlyAgentChat> Chat(IChatClient client, Action<ComponentParameterCollectionBuilder<KlyAgentChat>>? configure = null) =>
        Render<KlyAgentChat>(p =>
        {
            p.Add(c => c.Client, client);
            configure?.Invoke(p);
        });

    /// <summary>
    /// Sends a message the way the browser does (the prompt reports the text on its sink), then waits until the chat took it: a dispatched event may run a
    /// moment later on a loaded machine, and a wait for idle right after would otherwise see the idle state from before the message.
    /// </summary>
    protected void Send<T>(IRenderedComponent<T> cut, string text) where T : KlyAgentChat
    {
        var before = Observed(cut);
        SendRaw(cut, text);
        cut.WaitForAssertion(() => Assert.NotEqual(before, Observed(cut)), Wait);
    }

    /// <summary>Sends a message without waiting for the chat to take it: for a message the chat must ignore.</summary>
    protected void SendRaw<T>(IRenderedComponent<T> cut, string text) where T : KlyAgentChat =>
        cut.Find("[data-kly-chat-sink]").TriggerEvent("onklychange", new KlyChangeEventArgs { Value = text, Sequence = ++_sequence });

    private static (int Users, string? LastUser, string Status) Observed<T>(IRenderedComponent<T> cut) where T : KlyAgentChat
    {
        var users = cut.FindAll("[data-kly-agent-message=user]");
        return (users.Count, users.LastOrDefault()?.TextContent, StatusOf(cut));
    }

    protected static string StatusOf<T>(IRenderedComponent<T> cut) where T : KlyAgentChat => cut.Find("[data-kly-agent-chat]").GetAttribute("data-status") ?? "";

    protected static void WaitForStatus<T>(IRenderedComponent<T> cut, string status) where T : KlyAgentChat =>
        cut.WaitForAssertion(() => Assert.Equal(status, StatusOf(cut)), Wait);

    protected static void WaitForIdle<T>(IRenderedComponent<T> cut) where T : KlyAgentChat => WaitForStatus(cut, "idle");
}
