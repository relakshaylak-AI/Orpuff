using System.IO;
using RadialWheel;

// Build-time resource only. No tray, profile, startup changes or hotkeys.
internal static class ExportIcon
{
    static void Main(string[] args)
    {
        using (var icon = RadialContext.CreateTrayIcon())
        using (var output = new FileStream(args[0], FileMode.CreateNew))
            icon.Save(output);
    }
}
