using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Aether.Core.Tests.Support;

internal sealed record LogEntry(LogLevel Level, string Message, Exception? Exception,
    IReadOnlyDictionary<string, object?> Properties);

/// <summary>Whoever logs a message containing <paramref name="Text"/> stops right there, as a receive loop or a step held up does:
/// <see cref="Reached"/> completes as it stops, and it goes on once <see cref="Release"/> does.</summary>
internal sealed record LogHold(string Text)
{
    public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
}

internal sealed class RecordingLogger : ILogger<AetherClient>
{
    public ConcurrentQueue<LogEntry> Entries { get; } = new();
    public LogHold? Hold { get; set; }
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        var message = formatter(state, exception);
        Entries.Enqueue(new(logLevel, message, exception, state is IEnumerable<KeyValuePair<string, object?>> properties
            ? properties.ToDictionary(pair => pair.Key, pair => pair.Value) : new Dictionary<string, object?>()));
        if (Hold is not { } hold || !message.Contains(hold.Text, StringComparison.Ordinal)) return;
        hold.Reached.TrySetResult();
        hold.Release.Task.Wait();
    }
}
