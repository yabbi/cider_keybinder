namespace CiderKeybinder.Models;

public class AppSettings
{
    public string CiderBaseUrl { get; set; } = "http://localhost:10767";
    public string AppToken { get; set; } = "";
    public double VolumeStep { get; set; } = 0.05;
    public double SeekStep { get; set; } = 10.0;
    public bool RunOnStartup { get; set; }
    public bool MinimizeToTray { get; set; } = true;
}
