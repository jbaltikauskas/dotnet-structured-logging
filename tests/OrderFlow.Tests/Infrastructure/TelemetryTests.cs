namespace OrderFlow.Tests.Infrastructure;

public sealed class TelemetryTests
{
    [Test]
    public async Task RegisteredListener_SamplesThePipelineSource()
    {
        // Arrange
        using System.Diagnostics.ActivityListener listener = Telemetry.RegisterListener();

        // Act
        using System.Diagnostics.Activity? activity = Telemetry.Source.StartActivity("test");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Telemetry.Source.Name).IsEqualTo(Telemetry.ActivitySourceName);
            await Assert.That(activity).IsNotNull();
        }
    }
}
