using System.Net;
using System.Text;
using Markdig;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Klyroo.Agent.Chat;

/// <summary>
/// One block of an answer rendered by <see cref="AgentChatMarkdown"/>: HTML that is safe to write into the page, or a code block that the component writes
/// itself, with a copy button.
/// </summary>
/// <param name="Html">The HTML of the block, or <see langword="null"/> for a code block.</param>
/// <param name="Code">The text of a code block, or <see langword="null"/> for HTML. It is text: the component encodes it.</param>
/// <param name="Language">The language of a fenced code block (letters, digits, <c>+</c>, <c>-</c>, <c>#</c>, <c>.</c> and <c>_</c> only), or <see langword="null"/>.</param>
public sealed record AgentMarkdownBlock(string? Html, string? Code = null, string? Language = null)
{
    /// <summary><see langword="true"/> for a code block.</summary>
    public bool IsCode => Code is not null;
}

/// <summary>
/// Renders the Markdown of a model to HTML that is safe in a page. An answer is written by a model that reads text from anywhere (a page, a document, a
/// prompt someone injected), so it is treated as hostile:
/// <list type="bullet">
/// <item>Raw HTML is not rendered: Markdig's <c>DisableHtml</c> shows it as text.</item>
/// <item>A link keeps its address only if it is absolute and its scheme is in <see cref="AllowedSchemes"/> (<c>http</c>, <c>https</c>, <c>mailto</c>). Any other
///   (<c>javascript:</c>, <c>data:</c>, <c>vbscript:</c>, a relative address that would point into the app) loses its link and keeps its text. Control characters
///   and spaces that a browser ignores in a URL (<c>java&#9;script:</c>) are ignored by the check too, and character references are decoded by Markdig first.
///   A link opens in a new tab with <c>rel="noopener noreferrer nofollow"</c>, so the chat and its circuit stay.</item>
/// <item>Images are dropped and their alternative text stays: an address chosen by the model, loaded by the browser, can carry the conversation out.</item>
/// <item>Headings start at level 3 (<c>#</c> becomes an <c>h3</c>) and get no id, so an answer can neither outrank the headings of the page nor take an id of it.</item>
/// <item>Only plain CommonMark with pipe tables, task lists, strikethrough and bare links: no generic attributes (<c>{onclick=...}</c>), no media embeds, no math.</item>
/// <item>Code blocks at the top level come back as <see cref="AgentMarkdownBlock.Code"/> so the component can add a copy button; a code block inside a list or a quote stays HTML.</item>
/// <item>Text Markdig refuses (nested too deeply), or longer than <see cref="MaxCharacters"/>, is shown as plain text.</item>
/// </list>
/// The class is thread safe.
/// </summary>
public static class AgentChatMarkdown
{
    /// <summary>The schemes a link may use.</summary>
    public static IReadOnlyList<string> AllowedSchemes { get; } = ["http", "https", "mailto"];

    /// <summary>The longest text rendered as Markdown, in characters. A longer one is shown as plain text.</summary>
    public const int MaxCharacters = 100_000;

    private const string LinkRel = "noopener noreferrer nofollow";

    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UsePipeTables()
        .UseTaskLists()
        .UseEmphasisExtras(Markdig.Extensions.EmphasisExtras.EmphasisExtraOptions.Strikethrough)
        .UseAutoLinks()
        .DisableHtml()
        .Build();

    /// <summary>Renders Markdown to blocks of safe HTML and code blocks, in order.</summary>
    /// <param name="markdown">The Markdown. <see langword="null"/> or blank gives no block.</param>
    /// <returns>The blocks.</returns>
    public static IReadOnlyList<AgentMarkdownBlock> Render(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return [];
        }
        if (markdown.Length > MaxCharacters)
        {
            return [Plain(markdown)];
        }
        try
        {
            var document = Markdown.Parse(markdown, Pipeline);
            Sanitize(document);
            var blocks = new List<AgentMarkdownBlock>();
            using var writer = new StringWriter();
            var renderer = new HtmlRenderer(writer);
            Pipeline.Setup(renderer);
            foreach (var block in document)
            {
                if (block is CodeBlock code)
                {
                    Flush(blocks, writer);
                    blocks.Add(new AgentMarkdownBlock(null, CodeText(code), LanguageOf(code)));
                    continue;
                }
                renderer.Render(block);
            }
            Flush(blocks, writer);
            return blocks;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or InsufficientExecutionStackException)
        {
            // Markdig refuses input nested too deeply to be sensible (thousands of "[" or ">" in a row): it is shown as the text it is.
            return [Plain(markdown)];
        }
    }

    /// <summary>Renders Markdown to one string of safe HTML; code blocks are <c>pre</c> elements without a copy button.</summary>
    /// <param name="markdown">The Markdown.</param>
    /// <returns>The HTML; empty for a blank text.</returns>
    public static string ToHtml(string? markdown)
    {
        var builder = new StringBuilder();
        foreach (var block in Render(markdown))
        {
            builder.Append(block.Html ?? $"<pre><code>{WebUtility.HtmlEncode(block.Code)}</code></pre>");
        }
        return builder.ToString();
    }

    /// <summary>
    /// <see langword="true"/> when a link may keep <paramref name="url"/>: an absolute address whose scheme is in <see cref="AllowedSchemes"/>. Control characters and
    /// white space are removed first, as a browser does.
    /// </summary>
    /// <param name="url">The address.</param>
    public static bool IsAllowedUrl(string? url)
    {
        if (string.IsNullOrEmpty(url))
        {
            return false;
        }
        var cleaned = new StringBuilder(url.Length);
        foreach (var c in url)
        {
            if (!char.IsControl(c) && !char.IsWhiteSpace(c))
            {
                cleaned.Append(c);
            }
        }
        var text = cleaned.ToString();
        var colon = text.IndexOf(':');
        if (colon <= 0)
        {
            return false;
        }
        var scheme = text[..colon];
        foreach (var c in scheme)
        {
            if (!char.IsAsciiLetterOrDigit(c) && c is not ('+' or '-' or '.'))
            {
                return false;
            }
        }
        if (!AllowedSchemes.Contains(scheme, StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }
        // http and https need a host: "https:evil" is a relative address to some browsers.
        return scheme.Equals("mailto", StringComparison.OrdinalIgnoreCase) || text.AsSpan(colon + 1).StartsWith("//", StringComparison.Ordinal);
    }

    private static void Sanitize(MarkdownDocument document)
    {
        foreach (var link in document.Descendants<LinkInline>().ToList())
        {
            if (link.IsImage || !IsAllowedUrl(link.Url))
            {
                // What the reader would have seen stays: the text of a link, the alternative text of an image. The address is gone.
                link.ReplaceBy(new ContainerInline(), copyChildren: true);
                continue;
            }
            var attributes = link.GetAttributes();
            attributes.AddPropertyIfNotExist("rel", LinkRel);
            attributes.AddPropertyIfNotExist("target", "_blank");
        }
        foreach (var auto in document.Descendants<AutolinkInline>().ToList())
        {
            if (!IsAllowedUrl(auto.IsEmail ? "mailto:" + auto.Url : auto.Url))
            {
                auto.ReplaceBy(new LiteralInline(auto.Url), copyChildren: false);
                continue;
            }
            var attributes = auto.GetAttributes();
            attributes.AddPropertyIfNotExist("rel", LinkRel);
            attributes.AddPropertyIfNotExist("target", "_blank");
        }
        foreach (var heading in document.Descendants<HeadingBlock>())
        {
            heading.Level = Math.Min(6, heading.Level + 2);
        }
    }

    private static void Flush(List<AgentMarkdownBlock> blocks, StringWriter writer)
    {
        var html = writer.GetStringBuilder();
        if (html.Length == 0)
        {
            return;
        }
        blocks.Add(new AgentMarkdownBlock(html.ToString()));
        html.Clear();
    }

    private static string CodeText(CodeBlock code)
    {
        var lines = code.Lines;
        var builder = new StringBuilder();
        for (var i = 0; i < lines.Count; i++)
        {
            if (i > 0)
            {
                builder.Append('\n');
            }
            builder.Append(lines.Lines[i].Slice.ToString());
        }
        return builder.ToString();
    }

    private static string? LanguageOf(CodeBlock code)
    {
        if (code is not FencedCodeBlock { Info: { Length: > 0 } info })
        {
            return null;
        }
        var word = info.Split([' ', '\t', '{', ','], 2, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        if (string.IsNullOrEmpty(word) || word.Length > 32)
        {
            return null;
        }
        foreach (var c in word)
        {
            if (!char.IsAsciiLetterOrDigit(c) && c is not ('+' or '-' or '#' or '.' or '_'))
            {
                return null;
            }
        }
        return word.ToLowerInvariant();
    }

    // Line breaks kept without a style attribute, which a strict Content-Security-Policy would block.
    private static AgentMarkdownBlock Plain(string text) =>
        new($"<p>{WebUtility.HtmlEncode(text).ReplaceLineEndings("<br>")}</p>");
}
