namespace OrderFlow.Diagnostics;

/// <summary>Wires <see cref="ErrorEnrichingConsoleLoggerProvider"/> into the logging pipeline.</summary>
public static class EnrichmentLoggingBuilderExtensions
{
    /// <summary>
    /// Replaces the registered console provider with one that adds <paramref name="buildInfo"/> to
    /// every Error and Critical record. Call after <c>AddSimpleConsole</c> or <c>AddJsonConsole</c>.
    /// </summary>
    /// <exception cref="InvalidOperationException">No console provider has been registered yet.</exception>
    public static ILoggingBuilder EnrichErrorsWithBuildInfo(this ILoggingBuilder builder, BuildInfo buildInfo)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(buildInfo);

        ServiceDescriptor consoleDescriptor = builder.Services.FirstOrDefault(static descriptor =>
                descriptor.ServiceType == typeof(ILoggerProvider)
                && descriptor.ImplementationType == typeof(ConsoleLoggerProvider))
            ?? throw new InvalidOperationException(
                "No console logger provider is registered. Call AddSimpleConsole or AddJsonConsole before EnrichErrorsWithBuildInfo.");

        builder.Services.Remove(consoleDescriptor);
        builder.Services.AddSingleton<ConsoleLoggerProvider>();
        builder.Services.AddSingleton<ILoggerProvider>(services =>
            new ErrorEnrichingConsoleLoggerProvider(services.GetRequiredService<ConsoleLoggerProvider>(), buildInfo));

        return builder;
    }
}
