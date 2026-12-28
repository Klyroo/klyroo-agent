using System.Net;
using System.Runtime.CompilerServices;
using Bunit;
using Klyroo.Agent.AI.Tests;
using Klyroo.UI;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using ChatRole = Microsoft.Extensions.AI.ChatRole;

namespace Klyroo.Agent.Chat.Tests;

public sealed class KlyAgentChatTests : ChatKit
{
    private static AgentChatTexts En => AgentChatLocales.En;

    // Conversation

    [Fact]
    public void An_empty_chat_shows_the_empty_text_and_a_prompt()
    {
        var cut = Chat(new FakeStreamingClient());

        Assert.Equal(En.Empty, cut.Find("[data-kly-agent-empty]").TextContent);
        Assert.NotNull(cut.Find("kly-chat-prompt textarea"));
        Assert.Equal("idle", StatusOf(cut));
    }

    [Fact]
    public void Empty_content_replaces_the_empty_text()
    {
        var cut = Chat(new FakeStreamingClient(), p => p.Add(c => c.EmptyContent, (RenderFragment)(b => b.AddMarkupContent(0, "<p id=hello>Hi</p>"))));

        Assert.NotNull(cut.Find("#hello"));
        Assert.Empty(cut.FindAll("[data-kly-agent-empty]"));
    }

    [Fact]
    public void A_message_is_sent_and_the_answer_streams_in_as_markdown()
    {
        var client = new FakeStreamingClient(FakeStreamingClient.Text("Hello ", "**world**", ", see [docs](https://example.com)."));
        var cut = Chat(client);

        Send(cut, "Hi there");

        cut.WaitForAssertion(() => Assert.Equal("world", cut.Find("[data-kly-agent-message=assistant] strong").TextContent), Wait);
        WaitForIdle(cut);
        Assert.Contains("Hi there", cut.Find("[data-kly-agent-message=user]").TextContent);
        var link = cut.Find("[data-kly-agent-message=assistant] a");
        Assert.Equal("https://example.com", link.GetAttribute("href"));
        Assert.Equal("noopener noreferrer nofollow", link.GetAttribute("rel"));
        Assert.Null(cut.Find("[data-kly-agent-message=assistant]").GetAttribute("data-streaming"));
        Assert.Equal("Hi there", client.Requests[0][^1].Text);
    }

    [Fact]
    public void The_text_of_the_user_is_text_never_markup()
    {
        var cut = Chat(new FakeStreamingClient(FakeStreamingClient.Text("ok")));

        Send(cut, "<img src=x onerror=alert(1)> **bold**");

        WaitForIdle(cut);
        var user = cut.Find("[data-kly-agent-message=user]");
        Assert.Empty(user.QuerySelectorAll("img"));
        Assert.Empty(user.QuerySelectorAll("strong"));
        Assert.Contains("<img src=x onerror=alert(1)>", user.TextContent);
    }

    [Fact]
    public void A_blank_message_is_not_sent()
    {
        var client = new FakeStreamingClient();
        var cut = Chat(client);

        SendRaw(cut, "   ");

        Assert.Empty(client.Requests);
        Assert.Empty(cut.FindAll("[data-kly-agent-message]"));
    }

    [Fact]
    public void Without_a_client_the_chat_says_what_is_missing()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<KlyAgentChat>());

        Assert.Contains("IChatClient", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_system_prompt_goes_first_and_a_change_applies_to_the_next_request()
    {
        var client = new FakeStreamingClient(FakeStreamingClient.Text("one"), FakeStreamingClient.Text("two"));
        var cut = Chat(client, p => p.Add(c => c.SystemPrompt, "Be brief."));

        Send(cut, "first");
        WaitForIdle(cut);
        cut.Render(p => p.Add(c => c.SystemPrompt, "Be very brief."));
        Send(cut, "second");
        WaitForIdle(cut);

        Assert.Equal(ChatRole.System, client.Requests[0][0].Role);
        Assert.Equal("Be brief.", client.Requests[0][0].Text);
        Assert.Equal("Be very brief.", client.Requests[1][0].Text);
        Assert.DoesNotContain(cut.FindAll("[data-kly-agent-message]"), m => m.TextContent.Contains("brief", StringComparison.Ordinal));
    }

    [Fact]
    public void The_history_keeps_at_most_max_messages()
    {
        var client = new FakeStreamingClient(FakeStreamingClient.Text("a1"), FakeStreamingClient.Text("a2"), FakeStreamingClient.Text("a3"));
        var cut = Chat(client, p => p.Add(c => c.MaxMessages, 4));

        foreach (var text in new[] { "q1", "q2", "q3" })
        {
            Send(cut, text);
            WaitForIdle(cut);
        }

        var messages = cut.FindAll("[data-kly-agent-message]");
        Assert.Equal(4, messages.Count);
        Assert.Contains("q2", messages[0].TextContent);
        Assert.Equal(["q2", "a2", "q3"], client.Requests[2].Select(m => m.Text));
    }

    [Fact]
    public void Chat_options_and_tools_reach_the_model()
    {
        var client = new FakeStreamingClient(FakeStreamingClient.Text("ok"));
        var tool = AIFunctionFactory.Create((int id) => "record " + id, "lookup");
        var cut = Chat(client, p => p.Add(c => c.ChatOptions, new ChatOptions { ModelId = "m1" }).Add(c => c.Tools, [tool]));

        Send(cut, "hi");
        WaitForIdle(cut);

        Assert.Equal("m1", client.Options[0]!.ModelId);
        Assert.Contains(client.Options[0]!.Tools!, t => t.Name == "lookup");
    }

    [Fact]
    public void Reasoning_is_shown_apart_from_the_answer()
    {
        var client = new FakeStreamingClient((_, token) => Updates(token,
            new ChatResponseUpdate(ChatRole.Assistant, new List<AIContent> { new TextReasoningContent("Thinking about it") }) { MessageId = "m" },
            new ChatResponseUpdate(ChatRole.Assistant, "The answer") { MessageId = "m" }));
        var cut = Chat(client);

        Send(cut, "why?");
        WaitForIdle(cut);

        var assistant = cut.Find("[data-kly-agent-message=assistant]");
        Assert.NotNull(assistant.QuerySelector("kly-chat-disclosure"));
        Assert.Equal("The answer", assistant.QuerySelector("[data-kly-agent-markdown]")!.TextContent.Trim());
    }

    // Stop, Escape, dispose

    [Fact]
    public void While_the_answer_streams_the_prompt_offers_stop_and_stop_cancels_the_request()
    {
        var client = new FakeStreamingClient(FakeStreamingClient.Hangs("Partial answer"));
        var cut = Chat(client);

        Send(cut, "hi");
        cut.WaitForAssertion(() => Assert.Equal("true", cut.Find("[data-kly-agent-message=assistant]").GetAttribute("data-streaming")), Wait);
        Assert.Equal("streaming", StatusOf(cut));
        cut.Find("kly-chat-prompt button[aria-label=Stop]").Click();

        WaitForIdle(cut);
        Assert.True(client.RequestTokens[0].IsCancellationRequested);
        Assert.Contains("Partial answer", cut.Find("[data-kly-agent-message=assistant]").TextContent);
        Assert.Equal(En.Stopped, cut.Find("[data-kly-agent-stopped]").TextContent);
        Assert.Equal(En.StoppedAnnouncement, cut.Find("[data-kly-agent-announcer]").TextContent);
    }

    [Fact]
    public void Escape_stops_the_answer_from_anywhere_in_the_chat()
    {
        var client = new FakeStreamingClient(FakeStreamingClient.Hangs("Partial"));
        var cut = Chat(client);

        Send(cut, "hi");
        WaitForStatus(cut, "streaming");
        cut.Find("[data-kly-agent-chat]").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        WaitForIdle(cut);
        Assert.True(client.RequestTokens[0].IsCancellationRequested);
    }

    [Fact]
    public void Other_keys_do_not_stop_and_no_key_handler_exists_while_idle()
    {
        var client = new FakeStreamingClient(FakeStreamingClient.Hangs("Partial"));
        var cut = Chat(client);

        // Idle: no handler, so typing in the prompt sends no event to the server.
        Assert.Throws<MissingEventHandlerException>(() => cut.Find("[data-kly-agent-chat]").KeyDown(new KeyboardEventArgs { Key = "a" }));

        Send(cut, "hi");
        WaitForStatus(cut, "streaming");
        cut.Find("[data-kly-agent-chat]").KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Equal("streaming", StatusOf(cut));
        Assert.False(client.RequestTokens[0].IsCancellationRequested);
    }

    [Fact]
    public async Task Leaving_the_page_cancels_the_request()
    {
        var client = new FakeStreamingClient(FakeStreamingClient.Hangs("Partial"));
        var cut = Chat(client);

        Send(cut, "hi");
        WaitForStatus(cut, "streaming");
        await DisposeComponentsAsync();

        Assert.True(client.RequestTokens[0].IsCancellationRequested);
    }

    [Fact]
    public async Task A_session_of_the_caller_is_stopped_on_dispose_but_kept()
    {
        var client = new FakeStreamingClient(FakeStreamingClient.Hangs("Partial"), FakeStreamingClient.Text("later"));
        using var session = new AgentChatSession(client);
        var cut = Render<KlyAgentChat>(p => p.Add(c => c.Session, session));
        Assert.Same(session, cut.Instance.CurrentSession);

        Send(cut, "hi");
        WaitForStatus(cut, "streaming");
        await DisposeComponentsAsync();

        Assert.True(client.RequestTokens[0].IsCancellationRequested);
        // The component is gone, so nothing renders: poll the session.
        for (var i = 0; i < 100 && session.IsBusy; i++)
        {
            await Task.Delay(50, Token);
        }
        Assert.False(session.IsBusy);
        Assert.Equal(2, session.Messages.Count);
        Assert.True(session.CanRegenerate); // not disposed
    }

    // Errors, retry, regenerate, edit

    public static TheoryData<Exception, string, string> Failures => new()
    {
        { new HttpRequestException("Too many", null, HttpStatusCode.TooManyRequests), "rate-limited", En.ErrorRateLimited },
        { new HttpRequestException("Unreachable"), "network", En.ErrorNetwork },
        { new HttpRequestException("Down", null, HttpStatusCode.ServiceUnavailable), "unavailable", En.ErrorUnavailable },
        { new TimeoutException(), "timeout", En.ErrorTimeout },
        { new InvalidOperationException("Boom"), "unknown", En.ErrorUnknown },
    };

    [Theory]
    [MemberData(nameof(Failures))]
    public void A_failure_is_shown_inline_by_kind_with_retry(Exception exception, string kind, string text)
    {
        var client = new FakeStreamingClient(FakeStreamingClient.Fails(exception, "Half"), FakeStreamingClient.Text("Recovered"));
        var cut = Chat(client);

        Send(cut, "hi");
        WaitForStatus(cut, "error");

        var error = cut.Find("[data-kly-agent-error]");
        Assert.Equal(kind, error.GetAttribute("data-kly-agent-error"));
        Assert.Contains(text, error.TextContent);
        Assert.Equal("alert", cut.Find("[role=alert]").GetAttribute("role"));
        Assert.DoesNotContain(exception.Message == "" ? "\u0000" : exception.Message, error.TextContent);

        cut.Find("[data-kly-agent-retry]").Click();

        WaitForIdle(cut);
        Assert.Empty(cut.FindAll("[data-kly-agent-error]"));
        var answers = cut.FindAll("[data-kly-agent-message=assistant]");
        Assert.Single(answers);
        Assert.Equal("Recovered", answers[0].TextContent.Trim());
        Assert.Equal(["hi"], client.Requests[1].Select(m => m.Text));
    }

    [Fact]
    public void A_filtered_answer_says_so()
    {
        var cut = Chat(new FakeStreamingClient(FakeStreamingClient.Filtered("Some")));

        Send(cut, "hi");
        WaitForStatus(cut, "error");

        Assert.Equal("content-filtered", cut.Find("[data-kly-agent-error]").GetAttribute("data-kly-agent-error"));
        Assert.Contains(En.ErrorContentFiltered, cut.Find("[data-kly-agent-error]").TextContent);
    }

    [Fact]
    public void Errors_follow_the_locale()
    {
        var client = new FakeStreamingClient(FakeStreamingClient.Fails(new HttpRequestException("x", null, HttpStatusCode.TooManyRequests)));
        var cut = Render<KlyAgentChat>(p => p.AddCascadingValue(KlyLocales.Fr).Add(c => c.Client, client));

        Send(cut, "salut");
        WaitForStatus(cut, "error");

        Assert.Contains(AgentChatLocales.Fr.ErrorRateLimited, cut.Find("[data-kly-agent-error]").TextContent);
        Assert.Contains(AgentChatLocales.Fr.Retry, cut.Find("[data-kly-agent-retry]").TextContent);
    }

    [Fact]
    public void The_retry_button_of_the_prompt_retries_too()
    {
        var client = new FakeStreamingClient(FakeStreamingClient.Fails(new TimeoutException()), FakeStreamingClient.Text("ok"));
        var cut = Chat(client);

        Send(cut, "hi");
        WaitForStatus(cut, "error");
        cut.Find("kly-chat-prompt button[aria-label=Retry]").Click();

        WaitForIdle(cut);
        Assert.Equal(2, client.Requests.Count);
    }

    [Fact]
    public void On_error_receives_the_kind_and_the_exception_once()
    {
        var failure = new HttpRequestException("x", null, HttpStatusCode.TooManyRequests);
        var errors = new List<AgentChatError>();
        var client = new FakeStreamingClient(FakeStreamingClient.Fails(failure));
        var cut = Chat(client, p => p.Add(c => c.OnError, (AgentChatError e) => errors.Add(e)));

        Send(cut, "hi");
        WaitForStatus(cut, "error");
        cut.WaitForAssertion(() => Assert.Single(errors), Wait);

        Assert.Equal(AgentChatErrorKind.RateLimited, errors[0].Kind);
        Assert.Same(failure, errors[0].Exception);
    }

    [Fact]
    public void Regenerate_replaces_the_last_answer()
    {
        var client = new FakeStreamingClient(FakeStreamingClient.Text("First"), FakeStreamingClient.Text("Second"));
        var cut = Chat(client);

        Send(cut, "hi");
        WaitForIdle(cut);
        cut.Find("[data-kly-agent-regenerate]").Click();

        cut.WaitForAssertion(() => Assert.Equal("Second", cut.Find("[data-kly-agent-message=assistant]").TextContent.Trim()), Wait);
        WaitForIdle(cut);
        Assert.Single(cut.FindAll("[data-kly-agent-message=assistant]"));
        Assert.Equal(["hi"], client.Requests[1].Select(m => m.Text));
    }

    [Fact]
    public void Regenerate_is_offered_on_the_last_answer_only_and_not_while_streaming()
    {
        var client = new FakeStreamingClient(FakeStreamingClient.Text("One"), FakeStreamingClient.Hangs("Two"));
        var cut = Chat(client);

        Send(cut, "a");
        WaitForIdle(cut);
        Assert.Single(cut.FindAll("[data-kly-agent-regenerate]"));
        Send(cut, "b");
        WaitForStatus(cut, "streaming");

        Assert.Empty(cut.FindAll("[data-kly-agent-regenerate]"));
        Assert.Empty(cut.FindAll("[data-kly-agent-edit]"));
    }

    [Fact]
    public void Regenerate_edit_and_copy_can_be_turned_off()
    {
        var cut = Chat(new FakeStreamingClient(FakeStreamingClient.Text("One")),
            p => p.Add(c => c.AllowRegenerate, false).Add(c => c.AllowEdit, false).Add(c => c.AllowCopy, false));

        Send(cut, "a");
        WaitForIdle(cut);

        Assert.Empty(cut.FindAll("[data-kly-agent-regenerate]"));
        Assert.Empty(cut.FindAll("[data-kly-agent-edit]"));
        Assert.Empty(cut.FindAll("[data-kly-agent-copy-message]"));
    }

    [Fact]
    public void The_last_message_of_the_user_can_be_edited_and_sent_again()
    {
        var client = new FakeStreamingClient(FakeStreamingClient.Text("About cats"), FakeStreamingClient.Text("About dogs"));
        var cut = Chat(client);

        Send(cut, "Tell me about cats");
        WaitForIdle(cut);
        cut.Find("[data-kly-agent-edit]").Click();

        // A click returns once dispatched; the render that follows may come a moment later while the end of the previous turn settles.
        Assert.Equal(En.Editing, cut.WaitForElement("[data-kly-agent-editing] span").TextContent);
        Assert.Equal("Tell me about cats", cut.Find("kly-chat-prompt textarea").GetAttribute("value"));
        Send(cut, "Tell me about dogs");

        cut.WaitForAssertion(() => Assert.Equal("About dogs", cut.Find("[data-kly-agent-message=assistant]").TextContent.Trim()), Wait);
        WaitForIdle(cut);
        var messages = cut.FindAll("[data-kly-agent-message]");
        Assert.Equal(2, messages.Count);
        Assert.Contains("Tell me about dogs", messages[0].TextContent);
        Assert.Empty(cut.FindAll("[data-kly-agent-editing]"));
        Assert.Equal(["Tell me about dogs"], client.Requests[1].Select(m => m.Text));
    }

    [Fact]
    public void An_edit_can_be_cancelled()
    {
        var client = new FakeStreamingClient(FakeStreamingClient.Text("One"), FakeStreamingClient.Text("Two"));
        var cut = Chat(client);

        Send(cut, "first");
        WaitForIdle(cut);
        cut.Find("[data-kly-agent-edit]").Click();
        cut.WaitForElement("[data-kly-agent-cancel-edit]").Click();

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-kly-agent-editing]")), Wait);
        Send(cut, "second");
        WaitForIdle(cut);
        Assert.Equal(4, cut.FindAll("[data-kly-agent-message]").Count);
    }

    [Fact]
    public void Only_the_last_message_of_the_user_has_an_edit_button()
    {
        var cut = Chat(new FakeStreamingClient(FakeStreamingClient.Text("One"), FakeStreamingClient.Text("Two")));

        Send(cut, "first");
        WaitForIdle(cut);
        Send(cut, "second");
        WaitForIdle(cut);

        var users = cut.FindAll("[data-kly-agent-message=user]");
        Assert.Empty(users[0].QuerySelectorAll("[data-kly-agent-edit]"));
        Assert.Single(users[1].QuerySelectorAll("[data-kly-agent-edit]"));
    }

    // Copy

    [Fact]
    public void An_answer_and_a_code_block_are_copied_to_the_clipboard()
    {
        var client = new FakeStreamingClient(FakeStreamingClient.Text("Run this:\n\n```csharp\nvar x = 1 < 2;\n```\n"));
        var cut = Chat(client);

        Send(cut, "code?");
        WaitForIdle(cut);
        var code = cut.Find("[data-kly-agent-code]");
        Assert.Equal("csharp", code.GetAttribute("data-language"));
        Assert.Equal("var x = 1 < 2;", code.QuerySelector("pre code")!.TextContent);
        Assert.Equal("language-csharp", code.QuerySelector("pre code")!.GetAttribute("class"));

        cut.Find("[data-kly-agent-copy]").Click();
        cut.WaitForAssertion(() => Assert.Equal(En.Copied, cut.Find("[data-kly-agent-copy]").GetAttribute("aria-label")), Wait);
        cut.Find("[data-kly-agent-copy-message]").Click();

        cut.WaitForAssertion(() => Assert.Equal(2, JSInterop.Invocations["navigator.clipboard.writeText"].Count), Wait);
        var copies = JSInterop.Invocations["navigator.clipboard.writeText"];
        Assert.Equal("var x = 1 < 2;", copies[0].Arguments[0]);
        Assert.StartsWith("Run this:", (string)copies[1].Arguments[0]!, StringComparison.Ordinal);
    }

    [Fact]
    public void Copy_buttons_wait_for_interactivity_while_prerendering()
    {
        SetRendererInfo(new RendererInfo("Static", false));
        var client = new FakeStreamingClient();
        using var session = new AgentChatSession(client);
        var cut = Render<KlyAgentChat>(p => p.Add(c => c.Session, session).SetAssignedRenderMode(new InteractiveServerRenderMode()));

        Assert.Empty(cut.FindAll("[data-static]"));
        Assert.NotNull(cut.Find("kly-chat-prompt"));
    }

    // Render modes

    [Fact]
    public void Static_server_rendering_shows_a_placeholder_and_needs_no_client()
    {
        SetRendererInfo(new RendererInfo("Static", false));

        var cut = Render<KlyAgentChat>();

        var placeholder = cut.Find("[data-kly-agent-chat][data-static]");
        Assert.Equal("note", placeholder.GetAttribute("role"));
        Assert.Contains(En.StaticTitle, placeholder.TextContent);
        Assert.Empty(cut.FindAll("kly-chat-prompt"));
        Assert.Null(cut.Instance.CurrentSession);
    }

    [Fact]
    public void The_placeholder_follows_the_locale()
    {
        SetRendererInfo(new RendererInfo("Static", false));

        var cut = Render<KlyAgentChat>(p => p.AddCascadingValue(KlyLocales.De));

        Assert.Contains(AgentChatLocales.De.StaticTitle, cut.Find("[data-static]").TextContent);
    }

    // Accessibility

    [Fact]
    public void Tokens_are_not_announced_the_log_is_quiet_and_the_list_announces_a_finished_answer()
    {
        var client = new FakeStreamingClient(FakeStreamingClient.Hangs("Partial"));
        var cut = Chat(client);

        Send(cut, "hi");
        WaitForStatus(cut, "streaming");

        Assert.Equal("off", cut.Find("[role=log]").GetAttribute("aria-live"));
        Assert.Equal("", cut.Find("[data-kly-agent-announcer]").TextContent);
        Assert.Equal("polite", cut.Find("[data-kly-agent-announcer]").GetAttribute("aria-live"));
        // KlyChatMessages reads the content of a message once data-streaming goes away.
        Assert.Equal("true", cut.Find("[data-kly-agent-message=assistant]").GetAttribute("data-streaming"));
        Assert.NotNull(cut.Find("[data-kly-chat-announce]"));
    }

    [Fact]
    public void The_buttons_of_a_message_have_names()
    {
        var cut = Chat(new FakeStreamingClient(FakeStreamingClient.Text("One")));

        Send(cut, "a");
        WaitForIdle(cut);

        Assert.Equal(En.Edit, cut.Find("[data-kly-agent-edit]").GetAttribute("aria-label"));
        Assert.Equal(En.Regenerate, cut.Find("[data-kly-agent-regenerate]").GetAttribute("aria-label"));
        Assert.Equal(En.CopyMessage, cut.Find("[data-kly-agent-copy-message]").GetAttribute("aria-label"));
    }

    [Fact]
    public void The_texts_of_the_chat_follow_the_locale()
    {
        var cut = Render<KlyAgentChat>(p => p.AddCascadingValue(KlyLocales.Ja).Add(c => c.Client, new FakeStreamingClient(FakeStreamingClient.Text("はい"))));

        Assert.Equal(AgentChatLocales.Ja.Empty, cut.Find("[data-kly-agent-empty]").TextContent);
        Send(cut, "こんにちは");
        WaitForIdle(cut);
        Assert.Equal(AgentChatLocales.Ja.Regenerate, cut.Find("[data-kly-agent-regenerate]").GetAttribute("aria-label"));
    }

    // Styling

    [Fact]
    public void Ui_and_class_override_the_slots()
    {
        var cut = Chat(new FakeStreamingClient(), p => p.Add(c => c.Ui, new AgentChatUi { Empty = "my-empty", Announcer = "my-announcer" }).Add(c => c.Class, "my-root"));

        Assert.Contains("my-root", cut.Find("[data-kly-agent-chat]").ClassList);
        Assert.Contains("my-empty", cut.Find("[data-kly-agent-empty]").ClassList);
        Assert.Contains("my-announcer", cut.Find("[data-kly-agent-announcer]").ClassList);
    }

    private static async IAsyncEnumerable<ChatResponseUpdate> Updates([EnumeratorCancellation] CancellationToken token, params ChatResponseUpdate[] updates)
    {
        foreach (var update in updates)
        {
            await Task.Yield();
            token.ThrowIfCancellationRequested();
            yield return update;
        }
    }
}

/// <summary>Options of the package: changed texts.</summary>
public sealed class KlyAgentChatOptionsTests() : ChatKit(o => o.Texts("en", t => t with { Empty = "Ask me about your order." }))
{
    [Fact]
    public void Texts_changed_in_the_options_are_used()
    {
        var cut = Chat(new FakeStreamingClient());

        Assert.Equal("Ask me about your order.", cut.Find("[data-kly-agent-empty]").TextContent);
    }
}

/// <summary>The IChatClient of the services, when the Client parameter is not set.</summary>
public sealed class KlyAgentChatServicesTests() : ChatKit(services: s => s.AddSingleton<IChatClient>(new FakeStreamingClient(FakeStreamingClient.Text("from services"))))
{
    [Fact]
    public void The_client_of_the_services_is_used_without_a_parameter()
    {
        var cut = Render<KlyAgentChat>();

        Send(cut, "hi");

        cut.WaitForAssertion(() => Assert.Contains("from services", cut.Find("[data-kly-agent-message=assistant]").TextContent), Wait);
    }
}
