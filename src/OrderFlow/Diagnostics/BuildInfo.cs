namespace OrderFlow.Diagnostics;

/// <summary>
/// Identifies the build that wrote a log record. Attached as a scope to every Error and Critical
/// record by <see href="ErrorEnrichingConsoleLoggerProvider"/>, so a failure can be traced to the
/// exact binary without each <c>[LoggerMessage]</c> method having to carry version parameters.
/// </summary>
/// <param name="AssemblyVersion">The assembly identity version.</param>
/// <param name="FileVersion">The Win32 file version.</param>
/// <param name="BuildType">The <c>VSTS.Build.Type</c> assembly metadata (Development, Production, ...).</param>
/// <param name="BuildDate">The <c>VSTS.Build.Date</c> assembly metadata (UTC build timestamp).</param>
public sealed record BuildInfo(string AssemblyVersion, string FileVersion, string BuildType, string BuildDate)
{
    /// <summary>Value used when an assembly carries no version information.</summary>
    public const string UnknownVersion = "0.0.0";

    /// <summary>Value used when an assembly carries no build-type or build-date metadata.</summary>
    public const string UnknownMetadata = "Unknown";

    /// <summary>Log property name for <see cref="BuildType"/>.</summary>
    public const string BuildTypeKey = "VSTSBuildType";

    /// <summary>Log property name for <see cref="BuildDate"/>.</summary>
    public const string BuildDateKey = "VSTS.Build.Date";

    /// <summary>Assembly metadata key written by <c>Directory.AssemblyVersion.props</c>.</summary>
    public const string BuildTypeMetadataKey = "VSTS.Build.Type";

    /// <summary>Assembly metadata key written by <c>Directory.AssemblyVersion.props</c>.</summary>
    public const string BuildDateMetadataKey = "VSTS.Build.Date";

    private static readonly Lazy<BuildInfo> CurrentBuild = new(() => FromAssembly(typeof(BuildInfo).Assembly));

    private StructuredScope? _scope;

    /// <summary>Build information for the assembly that compiles this file, computed once.</summary>
    public static BuildInfo Current => CurrentBuild.Value;

    /// <summary>
    /// Reads <see cref="AssemblyName.Version"/>, <see cref="AssemblyFileVersionAttribute"/> and the
    /// <c>VSTS.Build.Type</c> / <c>VSTS.Build.Date</c> <see cref="AssemblyMetadataAttribute"/> values.
    /// </summary>
    public static BuildInfo FromAssembly(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);

        string assemblyVersion = assembly.GetName().Version?.ToString() ?? UnknownVersion;
        string fileVersion = assembly.GetCustomAttribute<AssemblyFileVersionAttribute>()?.Version ?? UnknownVersion;
        string buildType = ReadMetadata(assembly, BuildTypeMetadataKey);
        string buildDate = ReadMetadata(assembly, BuildDateMetadataKey);

        return new BuildInfo(assemblyVersion, fileVersion, buildType, buildDate);
    }

    /// <summary>The build properties, in log order, under the names they are logged with.</summary>
    public IReadOnlyList<KeyValuePair<string, object>> ToProperties() =>
    [
        new(nameof(AssemblyVersion), AssemblyVersion),
        new(nameof(FileVersion), FileVersion),
        new(BuildTypeKey, BuildType),
        new(BuildDateKey, BuildDate),
    ];

    /// <summary>Scope state carrying every build property; built once and reused for every record.</summary>
    public StructuredScope ToScope() => _scope ??= new StructuredScope([.. ToProperties()]);

    private static string ReadMetadata(Assembly assembly, string key)
    {
        string? value = assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => string.Equals(attribute.Key, key, StringComparison.Ordinal))?.Value;

        return string.IsNullOrWhiteSpace(value) ? UnknownMetadata : value;
    }
}
