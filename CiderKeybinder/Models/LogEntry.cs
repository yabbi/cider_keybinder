using Serilog.Events;

namespace CiderKeybinder.Models;

public record LogEntry(DateTimeOffset Timestamp, LogEventLevel Level, string Message);
