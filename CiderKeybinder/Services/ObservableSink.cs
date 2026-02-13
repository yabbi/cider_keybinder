using System.ComponentModel;
using System.Text;
using System.Windows;
using CiderKeybinder.Models;
using Serilog.Core;
using Serilog.Events;

namespace CiderKeybinder.Services;

/// <summary>
/// Serilog sink that builds a plain-text log for UI binding.
/// </summary>
public sealed class ObservableSink : ILogEventSink, INotifyPropertyChanged
{
    private const int MaxLines = 200;
    private readonly List<string> _lines = [];
    private readonly StringBuilder _sb = new();

    public LogEventLevel MinimumLevel { get; set; } = LogEventLevel.Information;

    private string _logText = string.Empty;
    public string LogText
    {
        get => _logText;
        private set
        {
            if (_logText == value) return;
            _logText = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(LogText)));
        }
    }

    public void Emit(LogEvent logEvent)
    {
        if (logEvent.Level < MinimumLevel)
            return;

        var level = logEvent.Level switch
        {
            LogEventLevel.Debug => "DBG",
            LogEventLevel.Information => "INF",
            LogEventLevel.Warning => "WRN",
            LogEventLevel.Error => "ERR",
            LogEventLevel.Fatal => "FTL",
            _ => "VRB"
        };

        var message = logEvent.RenderMessage();
        if (logEvent.Exception is not null)
            message += $" | {logEvent.Exception.GetType().Name}: {logEvent.Exception.Message}";

        var line = $"{logEvent.Timestamp:HH:mm:ss} [{level}] {message}";

        if (Application.Current?.Dispatcher is { } dispatcher)
        {
            dispatcher.BeginInvoke(() => AddLine(line));
        }
        else
        {
            AddLine(line);
        }
    }

    private void AddLine(string line)
    {
        _lines.Add(line);
        while (_lines.Count > MaxLines)
            _lines.RemoveAt(0);
        RebuildText();
    }

    public void Clear()
    {
        _lines.Clear();
        RebuildText();
    }

    private void RebuildText()
    {
        _sb.Clear();
        for (var i = 0; i < _lines.Count; i++)
        {
            if (i > 0) _sb.AppendLine();
            _sb.Append(_lines[i]);
        }
        LogText = _sb.ToString();
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
