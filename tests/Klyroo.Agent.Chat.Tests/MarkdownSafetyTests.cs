using AngleSharp.Dom;
using Bunit;
using Xunit;

namespace Klyroo.Agent.Chat.Tests;

/// <summary>
/// The answer of a model is untrusted: a prompt injection can make it write anything. These tests feed hostile Markdown to the renderer and check the DOM
/// that comes out: no element that runs script or loads anything, no event attribute, no address outside http, https and mailto.
/// </summary>
public sealed class MarkdownSafetyTests : ChatKit
{
    public static TheoryData<string> Hostile =>
    [
        "<script>alert(1)</script>",
        "Hello <script>alert(1)</script> there",
        "<img src=x onerror=alert(1)>",
        "<svg onload=alert(1)><circle /></svg>",
        "<iframe src=\"https://evil.example\"></iframe>",
        "<a href=\"javascript:alert(1)\">raw html link</a>",
        "<style>body{display:none}</style>",
        "<object data=\"x.swf\"></object><embed src=\"x.swf\">",
        "<form action=\"https://evil.example\"><input name=p></form>",
        "<details open ontoggle=alert(1)>x</details>",
        "[click](javascript:alert(1))",
        "[click](JaVaScRiPt:alert(1))",
        "[click]( javascript:alert(1) )",
        "[click](java\tscript:alert(1))",
        "[click](&#106;avascript:alert(1))",
        "[click](&#x6A;avascript&#x3A;alert(1))",
        "[click](javascript&colon;alert(1))",
        "[click](vbscript:msgbox(1))",
        "[click](data:text/html;base64,PHNjcmlwdD5hbGVydCgxKTwvc2NyaXB0Pg==)",
        "[click](file:///etc/passwd)",
        "[click](//evil.example/path)",
        "[click](/relative/path)",
        "[ref]\n\n[ref]: javascript:alert(1)",
        "<javascript:alert(1)>",
        "<data:text/html,<script>alert(1)</script>>",
        "![x](https://tracker.example/pixel.gif)",
        "![x](javascript:alert(1))",
        "[![img](https://tracker.example/a.png)](https://example.com)",
        "[x](https://example.com \"title\\\" onmouseover=\\\"alert(1)\")",
        "[x](https://example.com/\"onmouseover=\"alert(1))",
        "[x](<https://example.com/a b>)",
        "**bold** {onclick=alert(1)}",
        "# Title {#id onclick=alert(1)}",
        "```js\" onload=\"alert(1)\n<script>alert(1)</script>\n```",
        "```\n</code></pre><script>alert(1)</script>\n```",
        "`<script>alert(1)</script>`",
        "| a | b |\n|---|---|\n| <img src=x onerror=alert(1)> | [x](javascript:alert(1)) |",
        "- [ ] <b onmouseover=alert(1)>task</b>",
        "> <script>alert(1)</script>",
        "<!-- <script>alert(1)</script> -->",
        "<![CDATA[<script>alert(1)</script>]]>",
        "\u0000<script>alert(1)</script>",
        "[x](https://example.com)<script>alert(1)</script>",
    ];

    [Theory]
    [MemberData(nameof(Hostile))]
    public void Hostile_markdown_renders_nothing_that_runs_or_loads(string markdown)
    {
        var cut = Render<KlyAgentMarkdown>(p => p.Add(c => c.Text, markdown));

        AssertSafe(cut.Find("[data-kly-agent-markdown]"));
    }

    [Theory]
    [MemberData(nameof(Hostile))]
    public void Hostile_markdown_is_safe_in_the_html_of_the_renderer_too(string markdown)
    {
        // The HTML that AgentChatMarkdown returns, parsed by a browser-grade parser, without Blazor in between.
        var parser = new AngleSharp.Html.Parser.HtmlParser();
        foreach (var block in AgentChatMarkdown.Render(markdown))
        {
            if (block.Html is { } html)
            {
                AssertSafe(parser.ParseDocument("<div>" + html + "</div>").Body!.FirstElementChild!);
            }
        }
        AssertSafe(parser.ParseDocument("<div>" + AgentChatMarkdown.ToHtml(markdown) + "</div>").Body!.FirstElementChild!);
    }

    [Fact]
    public void Raw_html_is_shown_as_text()
    {
        var cut = Render<KlyAgentMarkdown>(p => p.Add(c => c.Text, "Hello <b>bold</b> <script>alert(1)</script>"));

        var root = cut.Find("[data-kly-agent-markdown]");
        Assert.Empty(root.QuerySelectorAll("b"));
        Assert.Contains("<b>bold</b>", root.TextContent);
        Assert.Contains("<script>alert(1)</script>", root.TextContent);
    }

    [Fact]
    public void A_refused_link_keeps_its_text_and_loses_its_address()
    {
        var cut = Render<KlyAgentMarkdown>(p => p.Add(c => c.Text, "Go [there](javascript:alert(1)) now"));

        var root = cut.Find("[data-kly-agent-markdown]");
        Assert.Empty(root.QuerySelectorAll("a"));
        Assert.Contains("Go there now", root.TextContent);
    }

    [Fact]
    public void An_image_becomes_its_alternative_text()
    {
        var cut = Render<KlyAgentMarkdown>(p => p.Add(c => c.Text, "See ![the chart](https://tracker.example/c.png)"));

        var root = cut.Find("[data-kly-agent-markdown]");
        Assert.Empty(root.QuerySelectorAll("img"));
        Assert.Contains("the chart", root.TextContent);
    }

    [Theory]
    [InlineData("[a](https://example.com/x?y=1)", "https://example.com/x?y=1")]
    [InlineData("[a](http://example.com)", "http://example.com")]
    [InlineData("[a](mailto:ada@example.com)", "mailto:ada@example.com")]
    [InlineData("<https://example.com/auto>", "https://example.com/auto")]
    [InlineData("<ada@example.com>", "mailto:ada@example.com")]
    [InlineData("Visit https://example.com/bare today", "https://example.com/bare")]
    public void Allowed_links_open_apart_without_referrer(string markdown, string href)
    {
        var cut = Render<KlyAgentMarkdown>(p => p.Add(c => c.Text, markdown));

        var link = cut.Find("[data-kly-agent-markdown] a");
        Assert.Equal(href, link.GetAttribute("href"));
        Assert.Equal("noopener noreferrer nofollow", link.GetAttribute("rel"));
        Assert.Equal("_blank", link.GetAttribute("target"));
    }

    [Fact]
    public void A_quote_in_an_address_cannot_close_the_attribute()
    {
        var cut = Render<KlyAgentMarkdown>(p => p.Add(c => c.Text, "[x](https://example.com/a\"b)"));

        foreach (var link in cut.FindAll("[data-kly-agent-markdown] a"))
        {
            Assert.Equal(["href", "rel", "target"], link.Attributes.Select(a => a.Name).Order());
        }
    }

    [Fact]
    public void Headings_start_at_h3_so_an_answer_never_outranks_the_page()
    {
        var cut = Render<KlyAgentMarkdown>(p => p.Add(c => c.Text, "# One\n\n## Two\n\n###### Six"));

        var root = cut.Find("[data-kly-agent-markdown]");
        Assert.Empty(root.QuerySelectorAll("h1, h2"));
        Assert.Equal("One", root.QuerySelector("h3")!.TextContent);
        Assert.Equal("Two", root.QuerySelector("h4")!.TextContent);
        Assert.Equal("Six", root.QuerySelector("h6")!.TextContent);
    }

    [Fact]
    public void Code_is_text_and_a_hostile_language_is_cleaned()
    {
        var blocks = AgentChatMarkdown.Render("```js\" onload=\"x\n</code></pre><script>alert(1)</script>\n```");

        var code = Assert.Single(blocks);
        Assert.True(code.IsCode);
        Assert.Equal("</code></pre><script>alert(1)</script>", code.Code);
        Assert.Null(code.Language); // `js"` is not a language name: dropped, not repaired
        var cut = Render<KlyAgentMarkdown>(p => p.Add(c => c.Text, "```js\" onload=\"x\n</code></pre><script>alert(1)</script>\n```"));
        Assert.Equal("</code></pre><script>alert(1)</script>", cut.Find("pre code").TextContent);
        AssertSafe(cut.Find("[data-kly-agent-markdown]"));
    }

    [Fact]
    public void Tables_lists_and_emphasis_render()
    {
        var cut = Render<KlyAgentMarkdown>(p => p.Add(c => c.Text, "| a | b |\n|---|---|\n| 1 | 2 |\n\n- one\n- ~~two~~\n\n*em* and `code`"));

        var root = cut.Find("[data-kly-agent-markdown]");
        Assert.NotNull(root.QuerySelector("table td"));
        Assert.Equal(2, root.QuerySelectorAll("li").Length);
        Assert.NotNull(root.QuerySelector("del"));
        Assert.NotNull(root.QuerySelector("em"));
        Assert.NotNull(root.QuerySelector("code"));
    }

    [Fact]
    public void Deep_nesting_does_not_crash_the_renderer()
    {
        var markdown = new string('>', 5_000) + " deep" + string.Concat(Enumerable.Repeat("[", 5_000));

        var blocks = AgentChatMarkdown.Render(markdown);

        Assert.NotEmpty(blocks);
        var cut = Render<KlyAgentMarkdown>(p => p.Add(c => c.Text, markdown));
        AssertSafe(cut.Find("[data-kly-agent-markdown]"));
    }

    [Fact]
    public void A_huge_answer_is_shown_as_encoded_text()
    {
        var markdown = "<script>alert(1)</script>\n" + new string('a', AgentChatMarkdown.MaxCharacters);

        var html = AgentChatMarkdown.ToHtml(markdown);

        Assert.StartsWith("<p>&lt;script&gt;", html, StringComparison.Ordinal);
        Assert.Contains("<br>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Empty_text_renders_nothing()
    {
        Assert.Empty(AgentChatMarkdown.Render(null));
        Assert.Empty(AgentChatMarkdown.Render(""));
    }

    [Theory]
    [InlineData("https://example.com", true)]
    [InlineData("HTTP://example.com", true)]
    [InlineData("mailto:a@b.c", true)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData(" JavaScript:alert(1)", false)]
    [InlineData("java\nscript:alert(1)", false)]
    [InlineData("data:text/html,x", false)]
    [InlineData("vbscript:x", false)]
    [InlineData("ftp://example.com", false)]
    [InlineData("https:example.com", false)]
    [InlineData("/relative", false)]
    [InlineData("#anchor", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_absolute_http_https_and_mailto_addresses_are_allowed(string? url, bool allowed)
    {
        Assert.Equal(allowed, AgentChatMarkdown.IsAllowedUrl(url));
    }

    [Fact]
    public void A_new_text_renders_again()
    {
        var cut = Render<KlyAgentMarkdown>(p => p.Add(c => c.Text, "**a**"));

        cut.Render(p => p.Add(c => c.Text, "**a** b"));

        Assert.Equal("a b", cut.Find("[data-kly-agent-markdown]").TextContent.Trim());
    }

    private static readonly string[] Forbidden = ["script", "img", "iframe", "frame", "object", "embed", "style", "link", "meta", "base", "form", "input:not([type=checkbox][disabled])", "button", "svg", "math", "video", "audio", "source", "details"];

    private static void AssertSafe(IElement root)
    {
        // The header of a code block is ours: its copy button and icon.
        root = (IElement)root.Clone();
        foreach (var header in root.QuerySelectorAll("[data-kly-agent-code] > div:first-child").ToList())
        {
            header.Remove();
        }
        foreach (var selector in Forbidden)
        {
            Assert.True(root.QuerySelectorAll(selector).Length == 0, $"Found <{selector}> in {root.InnerHtml}");
        }
        foreach (var element in root.QuerySelectorAll("*"))
        {
            foreach (var attribute in element.Attributes)
            {
                Assert.False(attribute.Name.StartsWith("on", StringComparison.OrdinalIgnoreCase), $"Event attribute {attribute.Name} in {root.InnerHtml}");
                Assert.NotEqual("style", attribute.Name);
                Assert.NotEqual("src", attribute.Name);
                Assert.NotEqual("srcdoc", attribute.Name);
                Assert.NotEqual("formaction", attribute.Name);
            }
            if (element.LocalName == "a")
            {
                var href = element.GetAttribute("href");
                Assert.True(AgentChatMarkdown.IsAllowedUrl(href), $"Link to {href} in {root.InnerHtml}");
            }
        }
    }
}
