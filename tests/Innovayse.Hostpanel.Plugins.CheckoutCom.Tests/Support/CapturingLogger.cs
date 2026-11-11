using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Support;

/// <summary>A logger that keeps every line, so a test can assert that a warning was written and that a secret was not.</summary>
/// <typeparam name="T">The category the logger is for.</typeparam>
internal sealed class CapturingLogger<T> : ILogger<T>
{
    /// <summary>Gets every line written, in order.</summary>
    public List<LogEntry> Entries { get; } = new();

    /// <inheritdoc/>
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
    {
        return null;
    }

    /// <inheritdoc/>
    public bool IsEnabled(LogLevel logLevel)
    {
        return true;
    }

    /// <inheritdoc/>
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        Entries.Add(new LogEntry(logLevel, formatter(state, exception)));
    }
}
