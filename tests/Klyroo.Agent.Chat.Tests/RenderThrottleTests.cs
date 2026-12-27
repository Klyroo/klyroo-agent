using System.Diagnostics;
using Bunit;
using Klyroo.Agent.AI.Tests;
using Xunit;

namespace Klyroo.Agent.Chat.Tests;

/// <summary>
/// A streamed answer must not render once per token: on Blazor Server each render is a diff sent over the circuit. These tests stream 1,000 tokens through a fake
/// model and count the renders of KlyAgentChat itself (its own render cycles, not those of the components inside it).
/// </summary>
public sealed class RenderThrottleTests(ITestOutputHelper output) : ChatKit
{
    [Fact]
    public void A_thousand_tokens_over_one_second_render_about_twenty_times()
    {
        // One token per millisecond of a manual clock, and a yield after each, so the renderer is free to render between tokens as it is on a real
        // circuit: 1,000 ms of streaming at one render per 50 ms is about 20 renders.
        var clock = new ManualTimeProvider();
        var client = new FakeStreamingClient(FakeStreamingClient.Tokens(1_000, async _ =>
        {
            clock.Advance(TimeSpan.FromMilliseconds(1));
            await Task.Yield();
        }));
        using var session = new AgentChatSession(client, new AgentChatSessionOptions { TimeProvider = clock });
        var cut = Render<CountingChat>(p => p.Add(c => c.Session, session));
        var before = cut.Instance.Renders;

        Send(cut, "count");
        WaitForIdle(cut);

        var renders = cut.Instance.Renders - before;
        output.WriteLine($"{renders} renders of KlyAgentChat for 1,000 tokens over 1,000 ms (manual clock)");
        Assert.InRange(renders, 15, 30);
        Assert.Contains("t999", cut.Find("[data-kly-agent-message=assistant]").TextContent);
    }

    [Fact]
    public void A_thousand_tokens_in_real_time_render_far_fewer_times_than_tokens()
    {
        // The real clock, a yield after each token and a short pause every 50: the renders follow the clock, not the tokens, whatever the machine.
        var client = new FakeStreamingClient(FakeStreamingClient.Tokens(1_000, async i =>
        {
            if (i % 50 == 0)
            {
                await Task.Delay(10);
            }
            await Task.Yield();
        }));
        var cut = Render<CountingChat>(p => p.Add(c => c.Client, client));
        var before = cut.Instance.Renders;
        var watch = Stopwatch.StartNew();

        Send(cut, "count");
        WaitForIdle(cut);
        watch.Stop();

        var renders = cut.Instance.Renders - before;
        output.WriteLine($"{renders} renders of KlyAgentChat for 1,000 tokens in {watch.ElapsedMilliseconds} ms");
        // At most one render per 50 ms of streaming, plus those of the send, the first token and the end, with a margin for a loaded machine.
        Assert.InRange(renders, 2, (watch.ElapsedMilliseconds / 50) + 10);
        Assert.True(renders < 100, $"{renders} renders");
        Assert.Contains("t999", cut.Find("[data-kly-agent-message=assistant]").TextContent);
    }

    [Fact]
    public void Without_throttling_the_chat_renders_per_token()
    {
        // The counts above mean something only because the count is high without the throttle.
        var client = new FakeStreamingClient(FakeStreamingClient.Tokens(100, async _ => await Task.Yield()));
        var cut = Render<CountingChat>(p => p.Add(c => c.Client, client).Add(c => c.UpdateInterval, TimeSpan.Zero));
        var before = cut.Instance.Renders;

        Send(cut, "count");
        cut.WaitForAssertion(() => Assert.Equal("idle", StatusOf(cut)), TimeSpan.FromSeconds(30));

        var renders = cut.Instance.Renders - before;
        output.WriteLine($"{renders} renders of KlyAgentChat for 100 tokens without throttling");
        Assert.True(renders >= 50, $"{renders} renders");
    }
}

/// <summary>KlyAgentChat that counts its own renders.</summary>
public sealed class CountingChat : KlyAgentChat
{
    public int Renders { get; private set; }

    protected override void OnAfterRender(bool firstRender)
    {
        Renders++;
        base.OnAfterRender(firstRender);
    }
}
