namespace OrderFlow.Tests.Diagnostics;

public sealed class LogEventAuditProviderTests
{
    [Test]
    public async Task CreatedLogger_FeedsEveryRecordIntoTheSink_WithItsCategory()
    {
        // Arrange
        LogEventAuditSink sink = new();
        using LogEventAuditProvider provider = new(sink);
        ILogger logger = provider.CreateLogger("OrderFlow.Bootstrap");

        // Act
        logger.ApplicationReady(12);

        // Assert
        LogEventAuditRow row = await Assert.That(sink.Snapshot()).HasSingleItem();
        await Assert.That(row.Key).IsEqualTo(
            new LogEventKey(LogEvents.Lifecycle.ApplicationReady, "ApplicationReady", LogLevel.Information, "OrderFlow.Bootstrap"));
    }

    [Test]
    [Arguments(LogLevel.Trace, true)]
    [Arguments(LogLevel.Critical, true)]
    [Arguments(LogLevel.None, false)]
    public async Task CreatedLogger_IsEnabledForEveryRealLevel(LogLevel level, bool expected)
    {
        // Arrange
        using LogEventAuditProvider provider = new(new LogEventAuditSink());

        // Act
        bool enabled = provider.CreateLogger("OrderFlow.X").IsEnabled(level);

        // Assert
        await Assert.That(enabled).IsEqualTo(expected);
    }

    [Test]
    public async Task CreatedLogger_ReturnsADisposableScope()
    {
        // Arrange
        using LogEventAuditProvider provider = new(new LogEventAuditSink());
        ILogger logger = provider.CreateLogger("OrderFlow.X");

        // Act
        IDisposable? scope = logger.BeginScope("state");
        scope?.Dispose();

        // Assert
        await Assert.That(scope).IsNotNull();
    }

    [Test]
    public async Task ProviderAlias_IsEventIdAudit()
    {
        // The alias is how appsettings.json configures this provider's levels.
        ProviderAliasAttribute? alias = typeof(LogEventAuditProvider).GetCustomAttribute<ProviderAliasAttribute>();

        await Assert.That(alias?.Alias).IsEqualTo("EventIdAudit");
    }
}
