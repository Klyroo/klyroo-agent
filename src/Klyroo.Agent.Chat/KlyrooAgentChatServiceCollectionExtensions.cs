using Microsoft.Extensions.DependencyInjection;

namespace Klyroo.Agent.Chat;

/// <summary>Dependency injection registration for Klyroo.Agent.Chat.</summary>
public static class KlyrooAgentChatServiceCollectionExtensions
{
    /// <summary>
    /// Registers what <see cref="KlyAgentChat"/> needs: <c>AddKlyrooUi()</c>, because the chat builds on the chat components of Klyroo.UI, and
    /// <c>AddKlyrooAgent()</c>, the scoped <see cref="AgentBridgeService"/>. Register the <c>IChatClient</c> of your provider yourself, or pass one to the
    /// <c>Client</c> parameter. In a Blazor Web App with interactive WebAssembly or Auto, call it in the server project and in the client project.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Changes the options, such as the texts of a locale with <see cref="KlyrooAgentChatOptions.Texts"/>. The options are stored with the Klyroo.UI options, so a second call changes the same instance.</param>
    /// <returns>The same collection, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> is <see langword="null"/>.</exception>
    public static IServiceCollection AddKlyrooAgentChat(this IServiceCollection services, Action<KlyrooAgentChatOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddKlyrooUi(options => configure?.Invoke(options.Extension<KlyrooAgentChatOptions>()));
        services.AddKlyrooAgent();
        return services;
    }
}
