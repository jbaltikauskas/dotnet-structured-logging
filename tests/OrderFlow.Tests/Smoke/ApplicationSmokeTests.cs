namespace OrderFlow.Tests.Smoke;

/// <summary>
/// Runs the real application end to end with the JSON console formatter and checks the emitted
/// event stream: the whole-pipeline smoke test from docs/08, section 8. It is the only test that
/// covers Program.cs, because the host wiring cannot be exercised in-process.
/// </summary>
[TUnit.Core.Category("Smoke")]
public sealed class ApplicationSmokeTests
{
    private static readonly TimeSpan RunTimeout = TimeSpan.FromSeconds(60);

    [Test]
    public async Task FullRun_ExitsCleanlyAndEmitsTheDocumentedEventStream()
    {
        // Arrange
        string appPath = Path.Combine(AppContext.BaseDirectory, "OrderFlow.dll");
        await Assert.That(File.Exists(appPath)).IsTrue();

        // Act
        (int exitCode, IReadOnlyList<EmittedEvent> events, string stderr) = await RunAsync(appPath);

        // Assert
        List<string> outcomeLevels = [.. events.Where(e => e.EventId == LogEvents.Pipeline.OrderOutcomeRecorded).Select(e => e.Level)];

        using (Assert.Multiple())
        {
            await Assert.That(exitCode).IsEqualTo(0).Because(stderr);
            await Assert.That(events).Contains(e => e.EventId == LogEvents.Lifecycle.AppStarting);
            await Assert.That(events).Contains(e => e.EventId == LogEvents.Lifecycle.ApplicationStopped);
            await Assert.That(events).Contains(e => e.EventId == LogEvents.Audit.AuditReportCompleted);
            await Assert.That(events).DoesNotContain(e => e.EventId == LogEvents.Audit.EventIdCatalogMismatch);

            // One outcome per sample order, at the severities pinned by the scenario tests.
            await Assert.That(outcomeLevels).IsEquivalentTo(
                ["Information", "Warning", "Warning", "Information", "Error", "Critical", "Critical"]);
        }
    }

    [Test]
    public async Task FullRun_TagsExactlyTheErrorAndCriticalRecordsWithTheBuildVersions()
    {
        // Arrange
        string appPath = Path.Combine(AppContext.BaseDirectory, "OrderFlow.dll");

        // Act
        (_, IReadOnlyList<EmittedEvent> events, _) = await RunAsync(appPath);

        // Assert
        List<EmittedEvent> severe = [.. events.Where(e => e.Level is "Error" or "Critical")];
        List<EmittedEvent> other = [.. events.Where(e => e.Level is not ("Error" or "Critical"))];

        using (Assert.Multiple())
        {
            await Assert.That(severe).IsNotEmpty();
            await Assert.That(severe).All(e => e.BuildVersion == BuildInfo.Current.AssemblyVersion);
            await Assert.That(other).All(e => e.BuildVersion is null);
        }
    }

    [Test]
    public async Task FullRun_OnlyEmitsRegisteredEventIdsFromApplicationCategories()
    {
        // Arrange
        string appPath = Path.Combine(AppContext.BaseDirectory, "OrderFlow.dll");

        // Act
        (_, IReadOnlyList<EmittedEvent> events, _) = await RunAsync(appPath);

        // Assert
        List<EmittedEvent> ours = [.. events.Where(e => e.Category.StartsWith("OrderFlow", StringComparison.Ordinal))];
        await Assert.That(ours).IsNotEmpty();
        await Assert.That(ours).All(e => LogEventCatalog.Find(e.EventId) is not null);
    }

    private static async Task<(int ExitCode, IReadOnlyList<EmittedEvent> Events, string Stderr)> RunAsync(string appPath)
    {
        ProcessStartInfo startInfo = new("dotnet")
        {
            ArgumentList = { appPath, "--formatter", "json", "--delay", "0" },
            WorkingDirectory = AppContext.BaseDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            StandardOutputEncoding = Encoding.UTF8,
            Environment = { ["DOTNET_ENVIRONMENT"] = "Production" }
        };

        using Process process = Process.Start(startInfo)
                                ?? throw new InvalidOperationException($"Could not start {appPath}.");
        using CancellationTokenSource timeout = new(RunTimeout);

        Task<string> stdout = process.StandardOutput.ReadToEndAsync(timeout.Token);
        Task<string> stderr = process.StandardError.ReadToEndAsync(timeout.Token);

        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"OrderFlow did not exit within {RunTimeout}.");
        }

        return (process.ExitCode, ParseJsonConsole(await stdout), await stderr);
    }

    /// <summary>Reads the JSON console formatter's output: a sequence of indented JSON objects.</summary>
    private static List<EmittedEvent> ParseJsonConsole(string output)
    {
        List<EmittedEvent> events = [];
        Utf8JsonReader reader = new(Encoding.UTF8.GetBytes(output), new JsonReaderOptions { AllowMultipleValues = true });

        while (reader.Read())
        {
            using var document = JsonDocument.ParseValue(ref reader);
            JsonElement root = document.RootElement;

            events.Add(new EmittedEvent(
                root.GetProperty("EventId").GetInt32(),
                root.GetProperty("LogLevel").GetString() ?? string.Empty,
                root.GetProperty("Category").GetString() ?? string.Empty,
                FindBuildVersion(root)));
        }

        return events;
    }

    /// <summary>Returns the AssemblyVersion carried by the build scope, or null when it is absent.</summary>
    private static string? FindBuildVersion(JsonElement root)
    {
        if (!root.TryGetProperty("Scopes", out JsonElement scopes) || scopes.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (JsonElement scope in scopes.EnumerateArray())
        {
            if (scope.ValueKind == JsonValueKind.Object && scope.TryGetProperty("AssemblyVersion", out JsonElement version))
            {
                return version.GetString();
            }
        }

        return null;
    }

    private sealed record EmittedEvent(int EventId, string Level, string Category, string? BuildVersion);
}
