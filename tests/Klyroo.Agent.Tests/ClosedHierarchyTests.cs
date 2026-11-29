using Xunit;

namespace Klyroo.Agent.Tests;

/// <summary>
/// Verifies C# 15 closed hierarchy exhaustiveness across assembly boundaries
/// without a fallback discard arm for <see cref="AgentValue"/>,
/// <see cref="AgentRecord"/>, and <see cref="AgentToolResult"/>.
/// </summary>
public sealed class ClosedHierarchyTests
{
    [Fact]
    public void AgentValue_switch_is_exhaustive_without_discard()
    {
        AgentValue[] values =
        [
            new AgentTextValue("ok"),
            new AgentNumberValue("42"),
            new AgentBooleanValue(true),
            new AgentListValue([new AgentTextValue("x")]),
            new AgentSpreadsheetSummary("review", true, "data.csv", 10, 10, 0, 0, 0, 0, [], true, "idle", 0, null),
        ];

        Assert.Equal(["text", "number", "bool", "list:1", "spreadsheet:review"], values.Select(DescribeValue).ToArray());
    }

    [Fact]
    public void AgentRecord_switch_is_exhaustive_without_discard()
    {
        AgentRecord[] records =
        [
            new AgentRowRecord(1, "valid", true, null, false, new Dictionary<string, string>(), []),
            new AgentIssueRecord("amount", "min", "error", "Too low"),
            new AgentColumnRecord("amount", "Amount", true, true, "matched", 0, "Amount", null, null, []),
            new AgentHeaderRecord(0, "Amount", "amount"),
            new AgentQuestionRecord("status", "Status", "pend", true, null, null, false, 1, [1], []),
        ];

        Assert.Equal(["row:1", "issue:min", "column:amount", "header:0", "question:status"], records.Select(DescribeRecord).ToArray());
    }

    [Fact]
    public void AgentToolResult_switch_is_exhaustive_without_discard()
    {
        AgentToolResult[] results =
        [
            new AgentSnapshotResult([]),
            new AgentQueryResult([]),
            new AgentActResult(true, [], new Dictionary<string, AgentValue?>()),
            new AgentToolError("boom"),
        ];

        Assert.Equal(["snapshot:0", "query:0", "act:True", "error:boom"], results.Select(DescribeResult).ToArray());
    }

    private static string DescribeValue(AgentValue value) => value switch
    {
        AgentTextValue => "text",
        AgentNumberValue => "number",
        AgentBooleanValue => "bool",
        AgentListValue l => $"list:{l.Items.Count}",
        AgentSpreadsheetSummary s => $"spreadsheet:{s.Step}",
    };

    private static string DescribeRecord(AgentRecord record) => record switch
    {
        AgentRowRecord r => $"row:{r.RowNumber}",
        AgentIssueRecord i => $"issue:{i.Code}",
        AgentColumnRecord c => $"column:{c.Key}",
        AgentHeaderRecord h => $"header:{h.Index}",
        AgentQuestionRecord q => $"question:{q.Field}",
    };

    private static string DescribeResult(AgentToolResult result) => result switch
    {
        AgentSnapshotResult s => $"snapshot:{s.Components.Count}",
        AgentQueryResult q => $"query:{q.Matches.Count}",
        AgentActResult a => $"act:{a.Ok}",
        AgentToolError e => $"error:{e.Error}",
    };
}
