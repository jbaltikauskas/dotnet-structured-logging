namespace OrderFlow.Tests.DependencyInjection;

/// <summary>Code that resolves its loggers from a container: register the fake provider instead.</summary>
public sealed class FakeLoggingDiTests
{
    [Test]
    public async Task FakeLogging_CollectsRecordsFromTheContainerLogger()
    {
        // Arrange
        ServiceCollection services = new();
        services.AddLogging(builder => builder.AddFakeLogging(options => options.FilteredLevels.Add(LogLevel.Information)));
        await using ServiceProvider provider = services.BuildServiceProvider();

        ILogger<FakeLoggingDiTests> logger = provider.GetRequiredService<ILogger<FakeLoggingDiTests>>();

        // Act
        new IntakeLog(logger).ValidationSucceeded("ORD-9");
        new IntakeLog(logger).ValidationStarted("ORD-9", "intake-v3", 6);

        // Assert: FilteredLevels restricts capture to Information, so the Debug record is dropped
        FakeLogCollector collector = provider.GetFakeLogCollector();
        FakeLogRecord record = await Assert.That(collector.GetSnapshot()).HasSingleItem();
        await Assert.That(record.Id.Id).IsEqualTo(LogEvents.Intake.ValidationSucceeded);
    }

    [Test]
    public async Task ContainerBuiltPipeline_LogsUnderTheServiceTypeCategories()
    {
        // Arrange: the same registrations as Program.cs, with fake logging and fixed jitter
        ServiceCollection services = new();
        services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Trace).AddFakeLogging());
        services.AddSingleton(TestData.Options());
        services.AddSingleton<IJitterSource, FixedJitterSource>();
        services.AddSingleton<IOrderValidator, OrderValidator>();
        services.AddSingleton<IInventoryService, InventoryService>();
        services.AddSingleton<IPaymentGateway, PaymentGateway>();
        services.AddSingleton<IShippingService, ShippingService>();
        services.AddSingleton<OrderProcessor>();
        await using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });

        // Act
        OrderOutcome outcome = await provider.GetRequiredService<OrderProcessor>()
            .ProcessAsync(TestData.Order("ORD-1001"), TestData.BatchId, CancellationToken.None);

        // Assert: per-category filters in appsettings.json key on these names
        List<string> categories = [.. provider.GetFakeLogCollector().GetSnapshot()
            .Select(record => record.Category ?? string.Empty)
            .Distinct()
            .Order(StringComparer.Ordinal)];

        using (Assert.Multiple())
        {
            await Assert.That(outcome.Status).IsEqualTo(OrderStatus.Completed);
            await Assert.That(categories).IsEquivalentTo(
                [
                    "OrderFlow.Services.InventoryService",
                    "OrderFlow.Services.OrderProcessor",
                    "OrderFlow.Services.OrderValidator",
                    "OrderFlow.Services.PaymentGateway",
                    "OrderFlow.Services.ShippingService",
                ]);
        }
    }
}
