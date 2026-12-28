using System.ComponentModel;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;

namespace AgentChatExample;

/// <summary>
/// A model that needs no key: it streams canned Markdown word by word, calls a tool, asks to place an order (a tool that needs approval) and fails on demand,
/// so every state of KlyAgentChat can be seen. Replace it with the IChatClient of your provider.
/// </summary>
public sealed partial class SimulatedChatClient : IChatClient
{
    /// <summary>The tools of the sample: one that runs at once, one that waits for Approve.</summary>
    public static IReadOnlyList<AITool> Tools { get; } =
    [
        AIFunctionFactory.Create(GetOrderStatus, "get_order_status"),
        new ApprovalRequiredAIFunction(AIFunctionFactory.Create(PlaceOrder, "place_order")),
    ];

    [Description("Gets the status of an order.")]
    private static string GetOrderStatus([Description("The order number.")] int id) => id % 2 == 0 ? $"Order {id} shipped on 18 December." : $"Order {id} is being packed.";

    [Description("Places an order. Needs the approval of the user.")]
    private static string PlaceOrder([Description("What to order.")] string item, [Description("How many.")] int quantity) =>
        $"Order 2001 placed: {quantity} × {item}.";

    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        GetStreamingResponseAsync(messages, options, cancellationToken).ToChatResponseAsync(cancellationToken);

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var history = messages.ToList();
        var last = history[^1];

        // After a tool ran: say what it returned.
        if (last.Role == ChatRole.Tool && last.Contents.OfType<FunctionResultContent>().LastOrDefault() is { } result)
        {
            await foreach (var update in Words($"Here is what I found: **{result.Result}**", cancellationToken))
            {
                yield return update;
            }
            yield break;
        }

        var text = last.Text;
        if (Number().Match(text) is { Success: true } number && text.Contains("order", StringComparison.OrdinalIgnoreCase) && !text.Contains("place", StringComparison.OrdinalIgnoreCase))
        {
            yield return Call("get_order_status", new Dictionary<string, object?> { ["id"] = int.Parse(number.Value, System.Globalization.CultureInfo.InvariantCulture) });
            yield break;
        }
        if (text.Contains("place", StringComparison.OrdinalIgnoreCase))
        {
            await foreach (var update in Words("I can place it once you approve.", cancellationToken))
            {
                yield return update;
            }
            var quantity = Number().Match(text) is { Success: true } q ? int.Parse(q.Value, System.Globalization.CultureInfo.InvariantCulture) : 1;
            yield return Call("place_order", new Dictionary<string, object?> { ["item"] = "mug", ["quantity"] = quantity });
            yield break;
        }
        if (text.Contains("fail", StringComparison.OrdinalIgnoreCase))
        {
            await foreach (var update in Words("Let me think about", cancellationToken))
            {
                yield return update;
            }
            throw new HttpRequestException("Rate limit reached (simulated).", null, HttpStatusCode.TooManyRequests);
        }
        var answer = text.Contains("code", StringComparison.OrdinalIgnoreCase)
            ? "Here is a component that greets the user:\n\n```razor\n<p>Hello, @Name!</p>\n\n@code {\n    [Parameter] public string Name { get; set; } = \"\";\n}\n```\n\nCopy it with the button of the block."
            : "Sure. A few things I can do in this sample:\n\n- look up an order, like *order 1042*;\n- **place an order**, after you approve it;\n- show some `code`.\n\nLinks stay safe: [Klyroo](https://github.com/klyroo) opens in a new tab, a `javascript:` link would be shown as text.";
        await foreach (var update in Words(answer, cancellationToken))
        {
            yield return update;
        }
    }

    private static ChatResponseUpdate Call(string name, Dictionary<string, object?> arguments) =>
        new(ChatRole.Assistant, [new FunctionCallContent("call-" + Guid.NewGuid().ToString("N")[..8], name, arguments)]);

    // Word by word, like a model streams tokens.
    private static async IAsyncEnumerable<ChatResponseUpdate> Words(string text, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var id = Guid.NewGuid().ToString("N");
        foreach (var word in Regex.Split(text, @"(?<=\s)"))
        {
            await Task.Delay(25, cancellationToken);
            yield return new ChatResponseUpdate(ChatRole.Assistant, word) { MessageId = id };
        }
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => serviceType == typeof(SimulatedChatClient) ? this : null;

    public void Dispose()
    {
    }

    [GeneratedRegex(@"\d+")]
    private static partial Regex Number();
}
