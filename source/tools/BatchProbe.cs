// Stand-in for the optional batch file test. Never starts the actual launcher.
using System;
using System.IO;
using System.Threading;
class BatchProbe
{
    static int Main()
    {
        if (!Path.GetFullPath(".").TrimEnd('\\').Equals(AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'),
            StringComparison.OrdinalIgnoreCase)) return 1;
        File.WriteAllText("probe.ready", "ok");
        for (int i = 0; i < 300 && !File.Exists("probe.done"); i++) Thread.Sleep(50);
        return 0;
    }
}
