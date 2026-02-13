using System.Diagnostics;
using Microsoft.Win32;
using Serilog;

namespace CiderKeybinder.Services;

public static class StartupManager
{
    private const string AppName = "CiderKeybinder";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, false);
            return key?.GetValue(AppName) is not null;
        }
    }

    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, true);
        if (key is null) return;

        if (enabled)
        {
            var exePath = Process.GetCurrentProcess().MainModule?.FileName;
            if (exePath is null) return;
            key.SetValue(AppName, $"\"{exePath}\"");
            Log.Information("Startup registry entry added: {Path}", exePath);
        }
        else
        {
            key.DeleteValue(AppName, throwOnMissingValue: false);
            Log.Information("Startup registry entry removed");
        }
    }
}
