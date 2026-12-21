#if DISCOVERY_TESTS
using System;
using System.IO;
using RadialWheel;

// Always run from an empty, private working directory.
class ProfileChecks
{
    static void Require(bool value, string message)
    {
        if (!value) throw new Exception(message);
    }

    [STAThread] static void Main()
    {
        ConfigManager.TestDirectory = Path.Combine(Environment.CurrentDirectory, "burst-fixture");
        Require(!Directory.Exists(ConfigManager.TestDirectory), "Refusing an existing fixture");
        ConfigManager.TestPackages.Add(new AppItem("Paint", @"shell:AppsFolder\Microsoft.Paint_8wekyb3d8bbwe!App"));
        bool created;
        WheelConfig c = ConfigManager.LoadOrCreate(out created);
        Require(created && File.Exists(ConfigManager.ConfigPath) && c.Hotkey == "Ctrl+Alt+Space"
            && !c.HotkeyChosen && c.AutoUpdate && c.Animations && c.Layout == "Galaxy Burst"
            && c.FindGroup("Windows Tools").Apps.Count == 1, "First-run settings and package discovery");
        Console.WriteLine("PASS simulated first profile creation and defaults");
        c.Hotkey = "Alt+Q";
        c.HotkeyChosen = true;
        c.AutoUpdate = false;
        c.EnsureGroup("Custom").Apps.Add(new AppItem("My shortcut", @"D:\Example folder\custom.lnk"));
        ConfigManager.Save(c);
        byte[] saved = File.ReadAllBytes(ConfigManager.ConfigPath);
        var copy = ConfigManager.LoadOrCreate(out created);
        Require(!created && copy.Hotkey == "Alt+Q" && copy.HotkeyChosen && !copy.AutoUpdate
            && copy.FindGroup("Custom").Apps[0].Path == @"D:\Example folder\custom.lnk"
            && Convert.ToBase64String(saved) == Convert.ToBase64String(File.ReadAllBytes(ConfigManager.ConfigPath)),
            "Profile reuse");
        Console.WriteLine("PASS synthetic saved shortcut, disabled discovery and hotkey round trip");
        // Provide the rendering tests with a known, non-personal profile.
        var tools = c.FindGroup("Windows Tools");
        tools.Apps.Add(new AppItem("Clock", @"shell:AppsFolder\Microsoft.WindowsAlarms_8wekyb3d8bbwe!App"));
        tools.Apps.Add(new AppItem("Snipping Tool", @"shell:AppsFolder\Microsoft.ScreenSketch_8wekyb3d8bbwe!App"));
        tools.Apps.Add(new AppItem("Photos", @"shell:AppsFolder\Microsoft.Windows.Photos_8wekyb3d8bbwe!App"));
        tools.Apps.Add(new AppItem("Weather", @"shell:AppsFolder\Microsoft.BingWeather_8wekyb3d8bbwe!App"));
        tools.Apps.Add(new AppItem("Store", @"shell:AppsFolder\Microsoft.WindowsStore_8wekyb3d8bbwe!App"));
        tools.Apps.Add(new AppItem("Recorder", @"shell:AppsFolder\Microsoft.WindowsSoundRecorder_8wekyb3d8bbwe!App"));
        tools.Apps.Add(new AppItem("Character Map", Path.Combine(Environment.SystemDirectory, "charmap.exe")));
        c.Groups.Remove(c.FindGroup("Custom"));
        while (c.Groups.Count < 10)
            c.EnsureGroup("Demo " + c.Groups.Count).Apps.Add(new AppItem("Demo", "ms-settings:"));
        ConfigManager.Save(c);
    }
}
#endif
