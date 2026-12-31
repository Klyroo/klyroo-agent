using System.Text.Json;
using System.Text.Json.Serialization;

namespace Klyroo.Agent;

/// <summary>
/// The results of the bridge tools, without reflection: a trimmed app (every published WebAssembly app) has none, and a tool that had done its work was
/// reported to the model as failed.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(IReadOnlyList<AgentComponentSnapshot>))]
[JsonSerializable(typeof(IReadOnlyList<AgentQueryMatch>))]
[JsonSerializable(typeof(AgentActResult))]
[JsonSerializable(typeof(AgentToolError))]
[JsonSerializable(typeof(System.Text.Json.Nodes.JsonArray))]
internal sealed partial class AgentResultJson : JsonSerializerContext;
