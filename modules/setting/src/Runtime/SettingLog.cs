using System.Diagnostics;

namespace Modules.Setting;

public static class SettingLog
{
    public static Action<string, string>? Sink { get; set; }

    public static void Write(string category, string message)
    {
        Sink?.Invoke(category, message);
        Debug.WriteLine($"[SeraphSettingLib:{category}] {message}");
    }
}
