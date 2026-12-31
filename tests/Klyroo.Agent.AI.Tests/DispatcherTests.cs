using System.Runtime.CompilerServices;
using Klyroo.Agent.AI;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.AI;
using Xunit;

namespace Klyroo.Agent.AI.Tests;

/// <summary>
/// A Blazor circuit runs its components on one dispatcher (a synchronization context), and the form, dashboard and spreadsheet
/// controllers the bridge drives are not thread-safe. These tests run the chat loop on a real renderer dispatcher, with a model
/// that answers like one behind <c>HttpClient</c>, on a thread-pool thread, and check that <c>FunctionInvokingChatClient</c>
/// still calls the bridge on the dispatcher: it awaits without <c>ConfigureAwait(false)</c>, so it resumes on the context the
/// component started the chat on. If a version of Microsoft.Extensions.AI changes that, these tests fail.
/// </summary>
public sealed class DispatcherTests
{
    private sealed class NetworkChatClient(params ChatMessage[] replies) : IChatClient
    {
        private readonly Queue<ChatMessage> _replies = new(replies);

        public async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            // The answer arrives on a thread-pool thread, as the response of a real provider does.
            await Task.Delay(5, cancellationToken).ConfigureAwait(false);
            return new ChatResponse(_replies.Dequeue());
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var response = await GetResponseAsync(messages, options, cancellationToken).ConfigureAwait(false);
            foreach (var update in response.ToChatResponseUpdates())
            {
                await Task.Delay(1, cancellationToken).ConfigureAwait(false);
                yield return update;
            }
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }

    private static ChatMessage Call(string id, string tool, string json) =>
        new(ChatRole.Assistant, [new FunctionCallContent(id, tool, System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object?>>(json, AIJsonUtilities.DefaultOptions))]);

    private static async Task<(DynamicFormController Form, List<bool> OnDispatcher)> ChatOnDispatcher(bool streaming, AgentConfirmationMode mode)
    {
        var dispatcher = Dispatcher.CreateDefault();
        var form = new DynamicFormController(new DynamicFormSchema
        {
            FormKey = "refund",
            Title = "Refund",
            Fields = [new DynamicFieldSchema { Key = "amount", Label = "Amount", Kind = FormFieldKind.Number }],
        });
        var bridge = new AgentBridgeService();
        bridge.RegisterForm(form);
        var onDispatcher = new List<bool>();
        bridge.Observe(_ => onDispatcher.Add(dispatcher.CheckAccess()));
        bridge.AllowPolicy = (_, _) =>
        {
            onDispatcher.Add(dispatcher.CheckAccess());
            return Task.FromResult(true);
        };

        var model = new NetworkChatClient(
            Call("1", "snapshot", "{}"),
            Call("2", "act", """{ "steps": [ { "ref": "Amount", "action": "setValue", "args": [30] } ] }"""),
            new ChatMessage(ChatRole.Assistant, "Done."));
        using var chat = new ChatClientBuilder(model).UseFunctionInvocation().Build();
        var options = new ChatOptions { Tools = [.. bridge.AsAIFunctions(new AgentAIFunctionOptions { Confirmation = mode })] };
        var token = TestContext.Current.CancellationToken;
        List<ChatMessage> prompt = [new(ChatRole.User, "Refund 30.")];

        // As a component event handler does: the chat call starts on the dispatcher.
        await dispatcher.InvokeAsync(async () =>
        {
            Assert.True(dispatcher.CheckAccess());
            if (streaming)
            {
                await foreach (var _ in chat.GetStreamingResponseAsync(prompt, options, token))
                {
                }
            }
            else
            {
                await chat.GetResponseAsync(prompt, options, token);
            }
        });
        return (form, onDispatcher);
    }

    [Theory]
    [InlineData(false, AgentConfirmationMode.RequireApproval)]
    [InlineData(true, AgentConfirmationMode.RequireApproval)]
    [InlineData(false, AgentConfirmationMode.UseBridgePolicy)]
    [InlineData(true, AgentConfirmationMode.UseBridgePolicy)]
    public async Task The_function_invoking_client_calls_the_bridge_on_the_renderer_dispatcher(bool streaming, AgentConfirmationMode mode)
    {
        var (form, onDispatcher) = await ChatOnDispatcher(streaming, mode);

        Assert.Equal(30.0, form.GetValue("amount"));
        // The policy, then the change of the step: both on the dispatcher, after the model answered on another thread.
        Assert.Equal([true, true], onDispatcher);
    }
}
