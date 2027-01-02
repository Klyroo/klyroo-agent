using System.Text.Json;
using Xunit;

namespace Klyroo.Agent.Tests;

public sealed class ToolDefinitionTests
{
    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static (AgentBridgeService Agent, DynamicFormController Form) Bridge()
    {
        var form = new DynamicFormController(new DynamicFormSchema
        {
            FormKey = "order",
            Title = "Order",
            Fields =
            [
                new DynamicFieldSchema { Key = "qty", Label = "Quantity", Kind = FormFieldKind.Number },
                new DynamicFieldSchema
                {
                    Key = "toppings", Label = "Toppings", Kind = FormFieldKind.CheckboxGroup,
                    Options = [new("cheese", "Cheese"), new("olives", "Olives")],
                },
                new DynamicFieldSchema { Key = "note", Label = "Note", VisibleWhen = f => f.GetValue<double>("qty") > 5 },
            ],
        });
        var agent = new AgentBridgeService();
        agent.RegisterForm(form);
        return (agent, form);
    }

    [Fact]
    public void Every_tool_definition_carries_an_object_input_schema_with_described_properties()
    {
        var tools = AgentBridgeService.GetToolDefinitions().ToDictionary(t => t.Name);

        Assert.Equal(["snapshot", "query", "act"], tools.Keys);
        foreach (var tool in tools.Values)
        {
            Assert.Equal(JsonValueKind.Object, tool.InputSchema.ValueKind);
            Assert.Equal("object", tool.InputSchema.GetProperty("type").GetString());
            Assert.Equal(JsonValueKind.Object, tool.InputSchema.GetProperty("properties").ValueKind);
        }

        var query = tools["query"].InputSchema.GetProperty("properties");
        foreach (var name in new[] { "within", "text", "kind", "collection", "filter", "offset", "limit" })
        {
            Assert.True(query.TryGetProperty(name, out var property), name);
            Assert.False(string.IsNullOrWhiteSpace(property.GetProperty("description").GetString()), name);
        }
    }

    [Fact]
    public void The_act_schema_requires_steps_with_ref_and_action_like_the_browser_runtime()
    {
        var act = AgentBridgeService.GetToolDefinitions().Single(t => t.Name == "act").InputSchema;

        Assert.Equal(["steps"], act.GetProperty("required").EnumerateArray().Select(e => e.GetString()));
        var item = act.GetProperty("properties").GetProperty("steps").GetProperty("items");
        Assert.Equal(["ref", "action"], item.GetProperty("required").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal("array", item.GetProperty("properties").GetProperty("args").GetProperty("type").GetString());
    }

    [Fact]
    public void The_dotnet_schemas_cover_the_properties_of_the_browser_schemas()
    {
        var script = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Klyroo.Agent", "wwwroot", "klyroo-agent.js"));
        var queryBlock = script[script.IndexOf("name: 'query'", StringComparison.Ordinal)..];
        queryBlock = queryBlock[..queryBlock.IndexOf("name: 'act'", StringComparison.Ordinal)];
        var jsProperties = System.Text.RegularExpressions.Regex.Matches(queryBlock, @"^\s{8}(\w+): \{ type", System.Text.RegularExpressions.RegexOptions.Multiline)
            .Select(m => m.Groups[1].Value)
            .ToList();
        Assert.NotEmpty(jsProperties);

        var dotnet = AgentBridgeService.GetToolDefinitions().Single(t => t.Name == "query").InputSchema.GetProperty("properties");
        foreach (var name in jsProperties) Assert.True(dotnet.TryGetProperty(name, out _), name);
    }

    [Fact]
    public void Hints_are_unchanged()
    {
        var tools = AgentBridgeService.GetToolDefinitions().ToDictionary(t => t.Name);
        Assert.True(tools["snapshot"].ReadOnlyHint);
        Assert.True(tools["query"].ReadOnlyHint);
        Assert.True(tools["act"].ConsequentialHint);
        Assert.All(tools.Values, t => Assert.True(t.UntrustedContentHint));
    }

    [Fact]
    public async Task InvokeTool_passes_typed_JSON_arguments_through_to_the_fields()
    {
        var (agent, form) = Bridge();

        var result = await agent.InvokeToolAsync("act", Json("""
            { "steps": [
                { "ref": "Quantity", "action": "setValue", "args": [7] },
                { "ref": "Toppings", "action": "setValue", "args": [["cheese", "Olives"]] }
            ] }
            """));

        var act = Assert.IsType<AgentActResult>(result);
        Assert.True(act.Ok, act.Error);
        Assert.Equal(7.0, form.GetValue("qty"));
        Assert.Equal(["cheese", "olives"], Assert.IsAssignableFrom<IReadOnlyList<string>>(form.GetValue("toppings")));
    }

    [Fact]
    public async Task InvokeTool_snapshot_honors_includeOffPage_and_query_reads_all_its_arguments()
    {
        var (agent, form) = Bridge();

        var visible = Assert.IsType<AgentSnapshotResult>(await agent.InvokeToolAsync("snapshot", Json("""{ "includeOffPage": false }"""))).Components;
        Assert.DoesNotContain(visible, c => c.Label == "Note");
        var all = Assert.IsType<AgentSnapshotResult>(await agent.InvokeToolAsync("snapshot", default)).Components;
        Assert.DoesNotContain(all, c => c.Label == "Note"); // its condition is false, so it is not in effect
        form.SetValue("qty", 9.0);
        var after = Assert.IsType<AgentSnapshotResult>(await agent.InvokeToolAsync("snapshot", default)).Components;
        Assert.Contains(after, c => c.Label == "Note");

        var choices = Assert.IsType<AgentQueryResult>(await agent.InvokeToolAsync("query", Json("""{ "within": "Toppings", "text": "oliv" }"""))).Matches;
        Assert.Equal("olives", Assert.Single(Assert.Single(choices).Items).Value);
    }

    [Fact]
    public async Task InvokeTool_query_pages_a_collection()
    {
        var importer = new SpreadsheetImporter<PersonRow>(TestSheets.OneColumn("rows"));
        importer.LoadText("A\n1\n2\n3", "r.csv");
        var agent = new AgentBridgeService();
        agent.RegisterSpreadsheet(importer);

        var result = Assert.IsType<AgentQueryResult>(await agent.InvokeToolAsync("query",
            Json("""{ "within": "rows", "collection": "rows", "limit": 2, "offset": 1 }"""))).Matches;

        var match = Assert.Single(result);
        Assert.Equal(3, match.Total);
        Assert.Equal([3, 4], match.Records!.Cast<AgentRowRecord>().Select(r => r.RowNumber));
    }

    [Theory]
    [InlineData("act", """{ }""")]
    [InlineData("act", """{ "steps": "x" }""")]
    [InlineData("act", """{ "steps": [ { "action": "setValue" } ] }""")]
    [InlineData("act", """{ "steps": [ { "ref": 5, "action": "setValue" } ] }""")]
    [InlineData("act", """{ "steps": [ { "ref": "Quantity", "action": "setValue", "args": "7" } ] }""")]
    [InlineData("query", """{ "limit": "ten" }""")]
    [InlineData("query", """{ "within": 3 }""")]
    [InlineData("snapshot", """{ "includeOffPage": "no" }""")]
    [InlineData("snapshot", """[1]""")]
    [InlineData("shred", """{ }""")]
    public async Task A_malformed_call_returns_an_error_value_and_changes_nothing(string tool, string arguments)
    {
        var (agent, form) = Bridge();

        var result = await agent.InvokeToolAsync(tool, Json(arguments));

        var error = Assert.IsType<AgentToolError>(result);
        Assert.False(string.IsNullOrWhiteSpace(error.Error));
        Assert.Null(form.GetValue("qty"));
    }

    [Fact]
    public async Task InvokeTool_act_goes_through_the_policy_like_ActAsync()
    {
        var form = new DynamicFormController(new DynamicFormSchema { FormKey = "pay", Title = "Payment", Fields = [new DynamicFieldSchema { Key = "a", Label = "A" }] });
        var agent = new AgentBridgeService();
        agent.RegisterForm(form, confirmSubmit: true);
        var call = Json("""{ "steps": [ { "ref": "Payment", "action": "submit" } ] }""");

        var refused = Assert.IsType<AgentActResult>(await agent.InvokeToolAsync("act", call));
        Assert.False(refused.Ok);
        Assert.Contains("needs confirmation", refused.Error);

        var approved = Assert.IsType<AgentActResult>(await agent.InvokeToolAsync("act", call, (_, _) => Task.FromResult(true)));
        Assert.True(approved.Ok, approved.Error);
    }

    [Fact]
    public async Task Dashboard_filters_accept_raw_JSON_lists_from_a_tool_call()
    {
        var dashboard = new DashboardController("sales");
        var region = dashboard.AddFilter(new DashboardFilterControl(
            "region", "Region", items: [new("emea", "EMEA"), new("amer", "AMER")], defaultValues: ["emea"], multiple: true));
        var agent = new AgentBridgeService();
        agent.RegisterDashboard(dashboard);

        var result = Assert.IsType<AgentActResult>(await agent.InvokeToolAsync("act",
            Json("""{ "steps": [ { "ref": "Region", "action": "setValue", "args": [["amer", "emea"]] } ] }""")));

        Assert.True(result.Ok, result.Error);
        Assert.Equal(["amer", "emea"], region.Values.OrderBy(v => v));
    }

    [Fact]
    public async Task Limit_and_offset_written_as_25_0_are_whole_numbers()
    {
        var importer = new SpreadsheetImporter<PersonRow>(TestSheets.OneColumn("rows"));
        importer.LoadText("A\n1\n2\n3", "r.csv");
        var agent = new AgentBridgeService();
        agent.RegisterSpreadsheet(importer);

        var result = Assert.IsType<AgentQueryResult>(await agent.InvokeToolAsync("query",
            Json("""{ "within": "rows", "collection": "rows", "limit": 2.0, "offset": 1.0 }"""))).Matches;

        Assert.Equal([3, 4], Assert.Single(result).Records!.Cast<AgentRowRecord>().Select(r => r.RowNumber));
        Assert.IsType<AgentToolError>(await agent.InvokeToolAsync("query", Json("""{ "limit": 2.5 }""")));
    }

    [Fact]
    public void The_act_schema_agrees_with_the_parser_on_args_and_the_step_cap()
    {
        var steps = AgentBridgeService.GetToolDefinitions().Single(t => t.Name == "act").InputSchema.GetProperty("properties").GetProperty("steps");
        Assert.Equal(AgentBridgeService.MaxStepsPerAct, steps.GetProperty("maxItems").GetInt32());

        var item = steps.GetProperty("items").GetProperty("properties");
        Assert.Equal(1, item.GetProperty("ref").GetProperty("minLength").GetInt32());
        Assert.Equal(1, item.GetProperty("action").GetProperty("minLength").GetInt32());

        var argTypes = item.GetProperty("args").GetProperty("items").GetProperty("type").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.DoesNotContain("object", argTypes);
        Assert.Equivalent(new[] { "string", "number", "boolean", "null", "array" }, argTypes);
        var nested = item.GetProperty("args").GetProperty("items").GetProperty("items").GetProperty("type").EnumerateArray().Select(e => e.GetString());
        Assert.DoesNotContain("object", nested);
    }

    [Theory]
    [InlineData("""{ "steps": [ { "ref": "Quantity", "action": "setValue", "args": [ { "a": 1 } ] } ] }""")]
    [InlineData("""{ "steps": [ { "ref": "Quantity", "action": "setValue", "args": [ [ { "a": 1 } ] ] } ] }""")]
    [InlineData("""{ "steps": [ { "ref": "", "action": "setValue" } ] }""")]
    [InlineData("""{ "steps": [ { "ref": "Quantity", "action": "" } ] }""")]
    public async Task The_parser_refuses_what_the_schema_does_not_allow(string arguments)
    {
        var (agent, form) = Bridge();

        var result = await agent.InvokeToolAsync("act", Json(arguments));

        Assert.IsType<AgentToolError>(result);
        Assert.Null(form.GetValue("qty"));
    }

    [Fact]
    public async Task Every_value_kind_the_schema_allows_is_accepted_by_the_parser()
    {
        var (agent, _) = Bridge();

        var result = await agent.InvokeToolAsync("act", Json("""
            { "steps": [
                { "ref": "Quantity", "action": "setValue", "args": ["3"] },
                { "ref": "Quantity", "action": "setValue", "args": [3] },
                { "ref": "Quantity", "action": "setValue", "args": [3.5] },
                { "ref": "Quantity", "action": "clear", "args": [null] },
                { "ref": "Toppings", "action": "setValue", "args": [["cheese"]] },
                { "ref": "Toppings", "action": "clear", "args": [true] }
            ] }
            """));

        Assert.True(Assert.IsType<AgentActResult>(result).Ok, ((AgentActResult)result).Error);
    }

    [Fact]
    public async Task The_snapshot_tool_says_how_many_components_the_limit_left_out()
    {
        var agent = new AgentBridgeService();
        agent.RegisterForm(new DynamicFormController(new DynamicFormSchema
        {
            FormKey = "big",
            Title = "Big",
            Fields = [.. Enumerable.Range(1, 120).Select(i => new DynamicFieldSchema { Key = $"f{i}", Label = $"Field {i}" })],
        }), confirmSubmit: false);

        using var arguments = System.Text.Json.JsonDocument.Parse("{}");
        var result = Assert.IsType<AgentSnapshotResult>(await agent.InvokeToolAsync("snapshot", arguments.RootElement, null, TestContext.Current.CancellationToken));

        Assert.Equal(100, result.Components.Count);
        Assert.Equal(121, result.Total);
        Assert.Equal(21, result.More);
    }
}
