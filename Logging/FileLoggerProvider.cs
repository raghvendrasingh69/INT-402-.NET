using System.Text;
using Microsoft.Extensions.Logging;

namespace STM.Logging;

/// <summary>Writes log lines to logs/stm-yyyyMMdd.log. Logging never throws into the app.</summary>
[ProviderAlias("File")]
public sealed class FileLoggerProvider : ILoggerProvider
{
    private readonly string _directory;
    private readonly object _gate = new();
    private bool _enabled = true;

    public FileLoggerProvider(string directory)
    {
        _directory = directory;
        try { Directory.CreateDirectory(directory); }
        catch { _enabled = false; }       // read-only disk: skip file logging, the app keeps running
    }

    public ILogger CreateLogger(string categoryName) => new FileLogger(categoryName, this);

    public void Dispose() { }

    private void Write(string text)
    {
        if (!_enabled) return;
        try
        {
            var file = Path.Combine(_directory, $"stm-{DateTime.Now:yyyyMMdd}.log");
            lock (_gate) File.AppendAllText(file, text + Environment.NewLine);
        }
        catch
        {
            // ignore: a logging failure must never break a request
        }
    }

    private sealed class FileLogger : ILogger
    {
        private readonly string _category;
        private readonly FileLoggerProvider _owner;

        public FileLogger(string category, FileLoggerProvider owner)
        {
            _category = category;
            _owner = owner;
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;

            // Newlines are removed from the message so a crafted URL cannot forge extra log lines
            var message = formatter(state, exception).Replace('\r', ' ').Replace('\n', ' ');

            var sb = new StringBuilder();
            sb.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"))
              .Append(" [").Append(logLevel).Append("] ")
              .Append(_category).Append(": ").Append(message);
            if (exception != null) sb.AppendLine().Append(exception);

            _owner.Write(sb.ToString());
        }
    }
}