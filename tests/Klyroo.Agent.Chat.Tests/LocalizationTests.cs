using System.Reflection;
using System.Text.RegularExpressions;
using Klyroo.UI;
using Xunit;

namespace Klyroo.Agent.Chat.Tests;

/// <summary>Every locale of Klyroo.UI has a complete set of texts: no missing, blank or untranslated text, and the same placeholders as English.</summary>
public sealed partial class LocalizationTests
{
    private static readonly string[] AllCodes = ["en", "fr", "de", "es", "it", "pt", "pt-BR", "nl", "ja", "zh-Hans", "ar", "ru"];

    // Texts that are the same word in English and in the language: "Input" and "Output" are used as is in Italian software.
    private static readonly HashSet<(string Code, string Property)> SameAsEnglish =
    [
        ("it", nameof(AgentChatTexts.ToolInput)),
        ("it", nameof(AgentChatTexts.ToolOutput)),
    ];

    private static IEnumerable<PropertyInfo> TextProperties => typeof(AgentChatTexts).GetProperties().Where(p => p.PropertyType == typeof(string));

    [Fact]
    public void There_is_a_set_for_every_locale_of_Klyroo_UI()
    {
        Assert.Equal(AllCodes.Order(StringComparer.Ordinal), AgentChatLocales.Tables.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(KlyLocales.All.Select(l => l.Code).Order(StringComparer.Ordinal), AgentChatLocales.Tables.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(["en", "fr"], AgentChatLocales.ReviewedCodes);
    }

    public static TheoryData<string> Codes => [.. AllCodes];

    [Theory]
    [MemberData(nameof(Codes))]
    public void Every_text_is_filled_and_keeps_the_placeholders_of_english(string code)
    {
        var texts = AgentChatLocales.Tables[code];
        foreach (var property in TextProperties)
        {
            var value = (string?)property.GetValue(texts);
            var english = (string)property.GetValue(AgentChatLocales.En)!;
            Assert.False(string.IsNullOrWhiteSpace(value), $"{code}.{property.Name} is blank");
            Assert.Equal(Placeholders(english), Placeholders(value!));
            Assert.Equal(value, value!.Trim());
        }
    }

    [Theory]
    [MemberData(nameof(Codes))]
    public void Every_text_is_translated(string code)
    {
        if (code == "en")
        {
            return;
        }
        var texts = AgentChatLocales.Tables[code];
        var untranslated = TextProperties
            .Where(p => !SameAsEnglish.Contains((code, p.Name)))
            .Where(p => Equals(p.GetValue(texts), p.GetValue(AgentChatLocales.En)))
            .Select(p => p.Name)
            .ToList();
        Assert.True(untranslated.Count == 0, $"{code}: {string.Join(", ", untranslated)} same as English");
    }

    [Fact]
    public void The_record_has_no_text_that_is_not_a_string()
    {
        // A new text must be a string property, so the completeness tests above see it.
        Assert.All(typeof(AgentChatTexts).GetProperties().Where(p => p.Name != "EqualityContract"), p => Assert.Equal(typeof(string), p.PropertyType));
        Assert.True(TextProperties.Count() >= 36);
    }

    [Theory]
    [InlineData("fr-CA", "fr")]
    [InlineData("pt-PT", "pt")]
    [InlineData("pt-BR", "pt-BR")]
    [InlineData("zh-Hans-CN", "zh-Hans")]
    [InlineData("xx", "en")]
    [InlineData("", "en")]
    public void A_locale_code_resolves_to_its_best_set(string code, string expected)
    {
        Assert.Same(AgentChatLocales.Tables[expected], AgentChatLocales.Resolve(code));
    }

    [Fact]
    public void Texts_can_be_changed_until_first_used()
    {
        var options = new KlyrooAgentChatOptions().Texts("fr", t => t with { Retry = "Relancer" });

        Assert.Equal("Relancer", options.ResolveTexts("fr-CA").Retry);
        Assert.Equal(AgentChatLocales.En.Retry, options.ResolveTexts("en").Retry);
        Assert.Throws<InvalidOperationException>(() => options.Texts("fr", t => t));
    }

    private static List<string> Placeholders(string text) => [.. Placeholder().Matches(text).Select(m => m.Value).Order(StringComparer.Ordinal)];

    [GeneratedRegex(@"\{\d+\}")]
    private static partial Regex Placeholder();
}
