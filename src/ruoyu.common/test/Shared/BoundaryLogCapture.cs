using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;

namespace Ruoyu.Study.PortalBoundary.Tests;

public sealed class BoundaryLogCapture : ILogger, ILoggerProvider
{
    public readonly ConcurrentBag<string> Entries = new(); public readonly ConcurrentBag<Exception> Exceptions = new();
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel level) => true;
    public void Log<TState>(LogLevel level, EventId id, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    { Entries.Add(formatter(state, exception)); if (exception != null) Exceptions.Add(exception); }
    public ILogger CreateLogger(string categoryName) => this;
    public void Dispose() { }
}
