using System.Text.Json;
using Xunit;

namespace Klyroo.Agent.Tests;

/// <summary>A filter action that is refused tells the model why, so it can correct itself, and leaves the selection as it was.</summary>
public sealed class FilterRefusalTests
{
    private static readonly DashboardOption[] Regions =
        [new("emea", "Europe"), new("amer", "Americas"), new("apac", "apac"), new("moon", "Moon", Disabled: true)];

    private static (AgentBridgeService Agent, DashboardFilterControl Filter) Setup(DashboardFilterControl filter)
    {
        var dashboard = new DashboardController("sales");
        dashboard.AddFilter(filter);
        var agent = new AgentBridgeService();
        agent.RegisterDashboard(dashboard);
        return (agent, filter);
    }

    private static DashboardFilterControl Single() => new("region", "Region", items: Regions, defaultValues: ["emea"]);

    private static DashboardFilterControl Multiple(int? max = null) => new("region", "Region", items: Regions, defaultValues: ["emea"], multiple: true, max: max);

    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static async Task<string> Refused((AgentBridgeService Agent, DashboardFilterControl Filter) setup, string action, params AgentArgument[] args)
    {
        var before = setup.Filter.Values.ToArray();
        var result = await setup.Agent.ActAsync([new AgentActStep("Region", action, args)]);
        Assert.False(result.Ok);
        Assert.Equal(before, setup.Filter.Values);
        var start = $"Step 1: action \"{action}\" on \"Region\" was rejected: ";
        Assert.StartsWith(start, result.Error);
        return result.Error![start.Length..];
    }

    [Fact]
    public async Task An_unknown_value_is_answered_with_the_options_that_can_be_selected()
    {
        const string expected = "\"mars\" is not one of the options: \"emea\" (Europe), \"amer\" (Americas), \"apac\".";
        Assert.Equal(expected, await Refused(Setup(Single()), "setValue", Json("\"mars\"")));
        Assert.Equal(expected, await Refused(Setup(Multiple()), "setValue", Json("[\"amer\",\"mars\"]")));
        Assert.Equal(expected, await Refused(Setup(Multiple()), "toggle", Json("\"mars\"")));
    }

    [Fact]
    public async Task The_value_the_error_gives_is_accepted_by_the_next_call()
    {
        var setup = Setup(Single());
        Assert.Contains("\"amer\" (Americas)", await Refused(setup, "setValue", Json("\"Americas\"")));
        Assert.True((await setup.Agent.ActAsync([new AgentActStep("Region", "setValue", ["amer"])])).Ok);
        Assert.Equal("amer", setup.Filter.Value);
    }

    [Fact]
    public async Task A_disabled_option_is_named_as_disabled() =>
        Assert.Equal("the option \"moon\" is disabled.", await Refused(Setup(Single()), "setValue", Json("\"moon\"")));

    [Fact]
    public async Task A_long_list_of_options_is_cut_and_points_to_query()
    {
        var cities = Enumerable.Range(1, 23).Select(i => new DashboardOption($"c{i}", $"c{i}")).ToArray();
        var reason = await Refused(Setup(new DashboardFilterControl("region", "Region", items: cities)), "setValue", Json("\"x\""));
        Assert.EndsWith("\"c20\", and 3 more. Use query on the filter to list them.", reason);
        Assert.DoesNotContain("\"c21\"", reason);
    }

    [Fact]
    public async Task A_filter_without_options_says_so() =>
        Assert.Equal("\"2026-01-01\" cannot be selected: the filter has no option to choose from.",
            await Refused(Setup(new DashboardFilterControl("region", "Region", DashboardFilterKind.Date)), "setValue", Json("\"2026-01-01\"")));

    [Fact]
    public async Task Too_many_values_are_counted_in_the_reason()
    {
        Assert.Equal("the filter takes one value, and 2 were given.", await Refused(Setup(Single()), "setValue", Json("[\"emea\",\"amer\"]")));
        Assert.Equal("the filter takes at most one value, and 2 were given.", await Refused(Setup(Multiple(max: 1)), "setValue", Json("[\"emea\",\"amer\"]")));
        Assert.Contains("remove one first", await Refused(Setup(Multiple(max: 1)), "toggle", Json("\"amer\"")));
    }

    [Fact]
    public async Task A_missing_value_is_asked_for()
    {
        Assert.StartsWith("give the value of an option.", await Refused(Setup(Single()), "setValue"));
        Assert.StartsWith("give the value of an option.", await Refused(Setup(Multiple()), "setValue", Json("[]")));
        Assert.StartsWith("give the value of the option", await Refused(Setup(Multiple()), "toggle"));
    }
}
