using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Console;

namespace OrderFlow.Tests.Diagnostics;

public sealed class ErrorEnrichingConsoleLoggerProviderTests
{
    private const string Category = "OrderFlow.Test";

    private static readonly BuildInfo Build = new("3.2.1.0", "3.2.1.456", "Production", "2026-11-27 10:00:00");

    [Test]
    [Arguments(LogLevel.Error)]
    [Arguments(LogLevel.Critical)]
    public async Task Log_AtErrorOrAbove_RunsInsideTheBuildScope(LogLevel level)
    {
        // Arrange
        RecordingLoggerProvider inner = new();
        using ILoggerFactory factory = CreateFactory(inner);

        // Act
        factory.CreateLogger(Category).Log(level, new EventId(1), "boom");

        // Assert
        RecordingLoggerProvider.RecordedLog record = await Assert.That(inner.Records).HasSingleItem();
        await Assert.That(record.Scopes).Contains(Build.ToScope());
    }

    [Test]
    [Arguments(LogLevel.Trace)]
    [Arguments(LogLevel.Debug)]
    [Arguments(LogLevel.Information)]
    [Arguments(LogLevel.Warning)]
    public async Task Log_BelowError_IsForwardedWithoutTheBuildScope(LogLevel level)
    {
        // Arrange
        RecordingLoggerProvider inner = new();
        using ILoggerFactory factory = CreateFactory(inner);

        // Act
        factory.CreateLogger(Category).Log(level, new EventId(1), "fine");

        // Assert
        RecordingLoggerProvider.RecordedLog record = await Assert.That(inner.Records).HasSingleItem();
        await Assert.That(record.Scopes).IsEmpty();
    }

    [Test]
    public async Task Log_PopsTheBuildScope_SoItDoesNotLeakIntoTheNextRecord()
    {
        // Arrange
        RecordingLoggerProvider inner = new();
        using ILoggerFactory factory = CreateFactory(inner);
        ILogger logger = factory.CreateLogger(Category);

        // Act
        logger.LogError("first");
        logger.LogWarning("second");

        // Assert
        await Assert.That(inner.Records[1].Scopes).IsEmpty();
    }

    [Test]
    public async Task Log_KeepsOuterScopes_AndAddsTheBuildScopeInnermost()
    {
        // Arrange
        RecordingLoggerProvider inner = new();
        using ILoggerFactory factory = CreateFactory(inner);
        ILogger logger = factory.CreateLogger(Category);

        // Act
        using (logger.Order("ORD-1", "CUST-1", "corr-1"))
        {
            logger.LogCritical("down");
        }

        // Assert
        RecordingLoggerProvider.RecordedLog record = await Assert.That(inner.Records).HasSingleItem();
        using (Assert.Multiple())
        {
            await Assert.That(inner.ScopeProviderWasSet).IsTrue();
            await Assert.That(record.Scopes.Count).IsEqualTo(2);
            await Assert.That(record.Scopes[0]?.ToString()).IsEqualTo("OrderId=ORD-1, CustomerId=CUST-1, CorrelationId=corr-1");
            await Assert.That(record.Scopes[1]).IsSameReferenceAs(Build.ToScope());
        }
    }

    [Test]
    public async Task Log_ForwardsTheOriginalEventCategoryAndMessage()
    {
        // Arrange
        RecordingLoggerProvider inner = new();
        using ILoggerFactory factory = CreateFactory(inner);

        // Act
        factory.CreateLogger(Category).Log(LogLevel.Error, new EventId(4004, "PaymentDeclined"), "declined {Code}", 51);

        // Assert
        RecordingLoggerProvider.RecordedLog record = await Assert.That(inner.Records).HasSingleItem();
        using (Assert.Multiple())
        {
            await Assert.That(record.EventId.Id).IsEqualTo(4004);
            await Assert.That(record.Message).IsEqualTo("declined 51");
            await Assert.That(record.Category).IsEqualTo(Category);
        }
    }

    [Test]
    public async Task IsEnabled_IsDelegatedToTheInnerLogger()
    {
        // Arrange
        RecordingLoggerProvider inner = new() { IsEnabledPredicate = static level => level >= LogLevel.Warning };
        using ErrorEnrichingConsoleLoggerProvider provider = new(inner, Build);
        ILogger logger = provider.CreateLogger(Category);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(logger.IsEnabled(LogLevel.Information)).IsFalse();
            await Assert.That(logger.IsEnabled(LogLevel.Error)).IsTrue();
        }
    }

    [Test]
    public async Task Dispose_DisposesTheInnerProvider()
    {
        // Arrange
        RecordingLoggerProvider inner = new();
        ErrorEnrichingConsoleLoggerProvider provider = new(inner, Build);

        // Act
        provider.Dispose();

        // Assert
        await Assert.That(inner.IsDisposed).IsTrue();
    }

    [Test]
    public async Task Constructor_RejectsNullArguments()
    {
        using (Assert.Multiple())
        {
            await Assert.That(() => new ErrorEnrichingConsoleLoggerProvider(null!, Build)).Throws<ArgumentNullException>();
            await Assert.That(() => new ErrorEnrichingConsoleLoggerProvider(new RecordingLoggerProvider(), null!))
                .Throws<ArgumentNullException>();
        }
    }

    [Test]
    public async Task ConsoleLogLevelRules_StillApply_ThroughTheConsoleAlias()
    {
        // Arrange: the same shape as appsettings.json, with the console rule tightened to Warning
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["LogLevel:Default"] = "Trace",
                ["Console:LogLevel:Default"] = "Warning",
            })
            .Build();
        RecordingLoggerProvider inner = new();

        ServiceCollection services = new();
        services.AddLogging(builder =>
        {
            builder.AddConfiguration(configuration);
            builder.Services.AddSingleton<ILoggerProvider>(new ErrorEnrichingConsoleLoggerProvider(inner, Build));
        });
        await using ServiceProvider provider = services.BuildServiceProvider();
        ILogger logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger(Category);

        // Act
        logger.LogInformation("filtered out");
        logger.LogWarning("kept");

        // Assert
        RecordingLoggerProvider.RecordedLog record = await Assert.That(inner.Records).HasSingleItem();
        await Assert.That(record.Level).IsEqualTo(LogLevel.Warning);
    }

    [Test]
    public async Task EnrichErrorsWithBuildInfo_ReplacesTheConsoleProviderWithTheDecorator()
    {
        // Arrange
        ServiceCollection services = new();
        services.AddLogging(builder => builder.AddSimpleConsole().EnrichErrorsWithBuildInfo(Build));
        await using ServiceProvider provider = services.BuildServiceProvider();

        // Act
        List<ILoggerProvider> providers = [.. provider.GetServices<ILoggerProvider>()];

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(providers.Count(p => p is ErrorEnrichingConsoleLoggerProvider)).IsEqualTo(1);
            await Assert.That(providers).DoesNotContain(p => p is ConsoleLoggerProvider);
        }
    }

    [Test]
    public async Task EnrichErrorsWithBuildInfo_Throws_WhenNoConsoleProviderIsRegistered()
    {
        // Arrange
        ILoggingBuilder builder = CaptureBuilder();

        // Act / Assert
        await Assert.That(() => builder.EnrichErrorsWithBuildInfo(Build)).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task EnrichErrorsWithBuildInfo_RejectsNullArguments()
    {
        // Arrange
        ILoggingBuilder builder = CaptureBuilder();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(() => builder.EnrichErrorsWithBuildInfo(null!)).Throws<ArgumentNullException>();
            await Assert.That(() => ((ILoggingBuilder)null!).EnrichErrorsWithBuildInfo(Build)).Throws<ArgumentNullException>();
        }
    }

    private static ILoggerFactory CreateFactory(RecordingLoggerProvider inner) =>
        LoggerFactory.Create(builder => builder
            .SetMinimumLevel(LogLevel.Trace)
            .AddProvider(new ErrorEnrichingConsoleLoggerProvider(inner, Build)));

    private static ILoggingBuilder CaptureBuilder()
    {
        ILoggingBuilder? captured = null;
        new ServiceCollection().AddLogging(builder => captured = builder);
        return captured!;
    }
}
