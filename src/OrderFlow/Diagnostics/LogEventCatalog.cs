namespace OrderFlow.Diagnostics;

/// <summary>Human-readable name and owning subsystem for a single event id.</summary>
/// <param name="EventId">The numeric event id as emitted by <c>ILogger</c>.</param>
/// <param name="Name">The constant name, for example <c>PaymentDeclined</c>.</param>
/// <param name="Subsystem">The nested registry class the id was declared in.</param>
public readonly record struct LogEventDescriptor(int EventId, string Name, string Subsystem);

/// <summary>
/// Reflects over <see cref="LogEvents"/> once and exposes the declared ids as a frozen lookup, so
/// the runtime audit report can name the ids it counted instead of printing bare numbers.
/// </summary>
public static class LogEventCatalog
{
    private static readonly FrozenDictionary<int, LogEventDescriptor> ByEventId = Build();

    /// <summary>Every declared event id, ordered by id.</summary>
    public static IReadOnlyList<LogEventDescriptor> All { get; } =
        [.. ByEventId.Values.OrderBy(static descriptor => descriptor.EventId)];

    /// <summary>Total number of declared event ids.</summary>
    public static int Count => ByEventId.Count;

    /// <summary>Returns the descriptor for <paramref name="eventId"/> when it is a declared id.</summary>
    public static LogEventDescriptor? Find(int eventId) =>
        ByEventId.TryGetValue(eventId, out LogEventDescriptor descriptor) ? descriptor : null;

    /// <summary>Returns the constant name for <paramref name="eventId"/>, or <paramref name="fallback"/>.</summary>
    public static string NameOf(int eventId, string fallback = "(unregistered)") =>
        Find(eventId)?.Name ?? fallback;

    private static FrozenDictionary<int, LogEventDescriptor> Build()
    {
        Dictionary<int, LogEventDescriptor> map = [];

        foreach (Type subsystem in typeof(LogEvents).GetNestedTypes(BindingFlags.Public))
        {
            IEnumerable<FieldInfo> constants = subsystem
                .GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(static field => field.IsLiteral && field.FieldType == typeof(int));

            foreach (FieldInfo field in constants)
            {
                int value = (int)field.GetRawConstantValue()!;
                LogEventDescriptor descriptor = new(value, field.Name, subsystem.Name);

                if (map.TryAdd(value, descriptor))
                {
                    continue;
                }

                LogEventDescriptor existing = map[value];

                throw new InvalidOperationException(
                    $"Duplicate event id {value} declared as " +
                    $"{existing.Subsystem}.{existing.Name} and " +
                    $"{descriptor.Subsystem}.{descriptor.Name}.");
            }
        }

        return map.ToFrozenDictionary();
    }
}
