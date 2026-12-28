using AgentChatExample;
using AgentChatExample.Components;
using Klyroo.Agent.Chat;
using Microsoft.Extensions.AI;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents().AddInteractiveServerComponents();

// The chat, its texts and the bridge of Klyroo.Agent (AddKlyrooAgentChat calls AddKlyrooUi and AddKlyrooAgent).
builder.Services.AddKlyrooAgentChat();

// The model. This sample streams canned answers, so it runs without a key or a network. With a real provider, register its IChatClient instead, for example
// with the Microsoft.Extensions.AI.OpenAI package:
//   builder.Services.AddChatClient(new OpenAI.Chat.ChatClient("gpt-5-mini", apiKey).AsIChatClient());
// The client stays on the server: the browser only receives rendered markup.
builder.Services.AddScoped<IChatClient, SimulatedChatClient>();

var app = builder.Build();

app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.Run();
