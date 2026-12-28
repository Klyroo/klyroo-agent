using Microsoft.JSInterop;

namespace Klyroo.Agent.Chat.Internal;

/// <summary>Writes text to the clipboard of the browser from .NET, so the chat needs no script of its own.</summary>
internal static class AgentChatClipboard
{
    /// <summary>
    /// Copies <paramref name="text"/>. Returns <see langword="false"/> when the browser refuses (no permission, an insecure origin), does not answer within two
    /// seconds, or the circuit is gone: a copy never ends the circuit.
    /// </summary>
    public static async Task<bool> CopyAsync(IJSRuntime js, string text)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            await js.InvokeVoidAsync("navigator.clipboard.writeText", timeout.Token, text);
            return true;
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException or OperationCanceledException or InvalidOperationException)
        {
            return false;
        }
    }
}
