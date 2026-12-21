using Klyroo.Form;
using Xunit;

namespace Klyroo.Agent.Tests;

public sealed class ObserverIsolationTests
{
    private sealed class CapturingLogger : Microsoft.Extensions.Logging.ILogger
    {
        public List<(Microsoft.Extensions.Logging.LogLevel Level, string Message, Exception? Exception)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;

        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception), exception));
    }

    [Fact]
    public async Task A_throwing_observer_is_logged_with_its_exception()
    {
        var logger = new CapturingLogger();
        var agent = new AgentBridgeService { Logger = logger };
        var form = new DynamicFormController(new DynamicFormSchema { FormKey = "profile", Fields = [new DynamicFieldSchema { Key = "name", Label = "Name" }] });
        agent.RegisterForm(form);
        var failure = new InvalidOperationException("audit store down");
        using var failing = agent.Observe(_ => throw failure);

        var result = await agent.ActAsync([new AgentActStep("Name", "setValue", ["Ada"])]);

        Assert.True(result.Ok, result.Error);
        var entry = Assert.Single(logger.Entries);
        Assert.Equal(Microsoft.Extensions.Logging.LogLevel.Warning, entry.Level);
        Assert.Same(failure, entry.Exception);
        Assert.Contains("setValue", entry.Message);
    }

    [Fact]
    public async Task A_throwing_observer_does_not_abort_ActAsync_or_skip_other_observers()
    {
        var agent = new AgentBridgeService();
        var form = new DynamicFormController(new DynamicFormSchema
        {
            FormKey = "profile",
            Fields =
            [
                new DynamicFieldSchema { Key = "name", Label = "Name" },
                new DynamicFieldSchema { Key = "city", Label = "City" },
            ]
        });
        agent.RegisterForm(form);

        using var failing = agent.Observe(_ => throw new InvalidOperationException("observer failure"));
        var observed = new List<ObservedChange>();
        using var recording = agent.Observe(observed.Add);

        var result = await agent.ActAsync(
        [
            new AgentActStep("Name", "setValue", ["Ada"]),
            new AgentActStep("City", "setValue", ["London"]),
        ]);

        Assert.True(result.Ok, result.Error);
        Assert.Equal(2, result.Steps.Count);
        Assert.Equal(2, observed.Count);
        Assert.Equal("Ada", form.GetValue("name"));
        Assert.Equal("London", form.GetValue("city"));
    }
}
