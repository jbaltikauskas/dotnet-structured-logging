namespace OrderFlow.Tests.TestSupport;

/// <summary>A method annotated with <see cref="LoggerMessageAttribute"/>.</summary>
internal sealed record AnnotatedLogMethod(MethodInfo Method, LoggerMessageAttribute Attribute)
{
    public override string ToString() => $"{Method.DeclaringType?.Name}.{Method.Name}";
}

/// <summary>
/// Reads the <see cref="LoggerMessageAttribute"/> metadata of every log method in the application.
/// The attribute is retained in metadata, so the contract tests can inspect it without logging.
/// </summary>
internal static class LoggerMessageReflection
{
    private const BindingFlags AllDeclared = BindingFlags.Public | BindingFlags.NonPublic |
                                             BindingFlags.Static | BindingFlags.Instance |
                                             BindingFlags.DeclaredOnly;

    /// <summary>Every annotated log method in the application assembly.</summary>
    public static IReadOnlyList<AnnotatedLogMethod> All { get; } =
    [
        .. typeof(LogEvents).Assembly.GetTypes()
            .SelectMany(static type => type.GetMethods(AllDeclared))
            .Select(static method => (Method: method, Attribute: method.GetCustomAttribute<LoggerMessageAttribute>()))
            .Where(static item => item.Attribute is not null)
            .Select(static item => new AnnotatedLogMethod(item.Method, item.Attribute!)),
    ];

    /// <summary>The single annotated method declaring <paramref name="eventId"/>.</summary>
    public static AnnotatedLogMethod ForEventId(int eventId) =>
        All.Single(method => method.Attribute.EventId == eventId);
}
