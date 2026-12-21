namespace Klyroo.Agent;

/// <summary>
/// What <c>AgentBridgeService.InvokeToolAsync</c> returns: one of <see cref="AgentSnapshotResult"/>,
/// <see cref="AgentQueryResult"/>, <see cref="AgentActResult"/> or <see cref="AgentToolError"/>. Match on the subtype.
/// </summary>
public closed record AgentToolResult;

/// <summary>The result of the <c>snapshot</c> tool.</summary>
/// <param name="Components">The registered components, as <c>AgentBridgeService.Snapshot</c> returns them: at most 100.</param>
public sealed record AgentSnapshotResult(IReadOnlyList<AgentComponentSnapshot> Components) : AgentToolResult
{
    /// <summary>How many components the snapshot would list without its limit of 100; at least <c>Components.Count</c>.</summary>
    public int Total { get; init; }

    /// <summary>How many components the limit left out: <see cref="Total"/> minus the number listed, 0 when nothing was left out.</summary>
    public int More => Math.Max(0, Total - Components.Count);
}

/// <summary>The result of the <c>query</c> tool.</summary>
/// <param name="Matches">The matching components, as <c>AgentBridgeService.Query</c> returns them.</param>
public sealed record AgentQueryResult(IReadOnlyList<AgentQueryMatch> Matches) : AgentToolResult;
