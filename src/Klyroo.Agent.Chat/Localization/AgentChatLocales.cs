namespace Klyroo.Agent.Chat;

/// <summary>
/// The built-in texts of Klyroo.Agent.Chat, one set per locale of <see cref="KlyLocales.All"/> and keyed by the same codes. A component picks the set of its current
/// <see cref="KlyLocale.Code"/> with <see cref="KlyLocales.ResolveCode"/>, so "pt-PT" gets "pt" and an unknown language gets English. Change a set with
/// <see cref="KlyrooAgentChatOptions.Texts"/>.
/// </summary>
public static partial class AgentChatLocales
{
    private static IReadOnlyDictionary<string, AgentChatTexts>? _tables;

    /// <summary>Every set by locale code: the codes of <see cref="KlyLocales.All"/>.</summary>
    public static IReadOnlyDictionary<string, AgentChatTexts> Tables => _tables ??= new Dictionary<string, AgentChatTexts>(StringComparer.OrdinalIgnoreCase)
    {
        ["en"] = En,
        ["fr"] = Fr,
        ["de"] = De,
        ["es"] = Es,
        ["it"] = It,
        ["pt"] = Pt,
        ["pt-BR"] = PtBr,
        ["nl"] = Nl,
        ["ja"] = Ja,
        ["zh-Hans"] = ZhCn,
        ["ar"] = Ar,
        ["ru"] = Ru,
    };

    /// <summary>The codes whose texts were reviewed by a native speaker. The other sets are drafts waiting for review.</summary>
    public static IReadOnlyList<string> ReviewedCodes { get; } = ["en", "fr"];

    /// <summary>English.</summary>
    public static AgentChatTexts En { get; } = new();

    /// <summary>The set for a locale code, as a component picks it: the best match of <see cref="Tables"/>, English when none matches.</summary>
    /// <param name="code">A culture name, such as <c>"fr-CA"</c>.</param>
    public static AgentChatTexts Resolve(string code) => Tables[KlyLocales.ResolveCode(code ?? "", Tables.Keys)];
}
