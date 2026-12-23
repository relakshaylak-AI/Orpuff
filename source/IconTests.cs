#if DISCOVERY_TESTS
// Compile with RadialWheel.cs /define:DISCOVERY_TESTS /main:IconTests.
// Uses a copy of config.txt in burst-fixture. No hotkey registration.
// Explicit launch switches are limited to local Calculator and Character Map.
using System;
using System.Drawing;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using RadialWheel;

class IconTests : WheelForm
{
    const BindingFlags F = BindingFlags.NonPublic | BindingFlags.Instance;
    object Field(string n) { return typeof(WheelForm).GetField(n,F).GetValue(this); }
    object Call(string n, params object[] args)
    {
        return typeof(WheelForm).GetMethod(n,F).Invoke(this,args);
    }
    static void Check(bool ok,string msg) { if (!ok) throw new Exception(msg); }

    static string Pixels(Bitmap b)
    {
        using (var stream = new MemoryStream())
        {
            b.Save(stream,System.Drawing.Imaging.ImageFormat.Png);
            return Convert.ToBase64String(stream.ToArray());
        }
    }

    void Run(string mode)
    {
        var c = ConfigManager.Load();
        SetGroups(c.Groups);
        Check(!(bool)Field("hotkeyRegistered"), "unexpected global hotkey");
        var cache = (Dictionary<string,Bitmap>)Field("iconCache");
        var packageIcon = typeof(IconLoader).GetMethod("PackageIcon",BindingFlags.NonPublic|BindingFlags.Static);
        int packages = 0;
        foreach (var app in cache.Keys)
        {
            if (!app.StartsWith(@"shell:AppsFolder\")) continue;
            using (var result = (Bitmap)packageIcon.Invoke(null,new object[]{app.Substring(17)}))
                Check(result != null && Pixels(result)==Pixels(cache[app]), "Package asset unavailable " + app);
            packages++;
        }
        Console.WriteLine("PASS local manifest icons: "+packages);
        var group = c.CategoryGroup("Windows Tools");
        var images = new HashSet<string>();
        foreach (AppItem a in group.Apps)
            Check(images.Add(Pixels(cache[a.Path])), "Repeated Windows Tools icon "+a.Name);
        Console.WriteLine("PASS distinct Tools icons: "+images.Count);
        SetAnimations(false);
        Call("SelectSegment",c.Groups.IndexOf(group));
        foreach (string layout in new[]{"Galaxy Burst","Orpuff"})
        {
            SetLayout(layout);
            Size = layout=="Galaxy Burst" ? new Size(1280,720) : new Size(520,520);
            using (Bitmap b=new Bitmap(Width,Height))
            using (var g=Graphics.FromImage(b))
            {
                Call("DrawWheel",g);
                b.Save(layout=="Galaxy Burst" ? "Windows-Tools-preview.png" : "compact-test.png");
            }
        }

        var fresh = new WheelConfig();
        fresh.EnsureGroup("Favorites");
        SetGroups(fresh.Groups);
        string folder=ConfigManager.StartMenuRoots()[0];
        Directory.CreateDirectory(folder);
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        string linkPath=Path.Combine(folder,"Character Map.lnk");
        dynamic link=shell.CreateShortcut(linkPath);
        link.TargetPath=Path.Combine(Environment.SystemDirectory,"charmap.exe");
        link.Save();
        string notePath=Path.Combine(folder,"Notepad.lnk");
        dynamic note=shell.CreateShortcut(notePath);
        note.TargetPath=Path.Combine(Environment.SystemDirectory,"notepad.exe");
        note.Save();
        const string calculator=@"shell:AppsFolder\Microsoft.WindowsCalculator_8wekyb3d8bbwe!App";
        ConfigManager.TestPackages.Add(new AppItem("Calculator",calculator));
        List<string> added;
        Check(ConfigManager.Rescan(fresh,out added,false) && added.Count==2 &&
            fresh.FindGroup("Files & System").Apps.Exists(a=>a.Path==notePath) &&
            fresh.FindGroup("Windows Tools")==null, "Notepad and Calculator added, Character Map skipped");
        fresh.FindGroup("Favorites").Apps.Add(new AppItem("Character Map",linkPath));
        SetGroups(fresh.Groups);
        cache=(Dictionary<string,Bitmap>)Field("iconCache");
        using (var fallback=SystemIcons.Application.ToBitmap())
        {
            Check(Pixels(cache[notePath])!=Pixels(fallback) && Pixels(cache[linkPath])!=Pixels(fallback) && Pixels(cache[calculator])!=Pixels(fallback)
                && Pixels(cache[linkPath])!=Pixels(cache[calculator]),"New icons");
        }
        Console.WriteLine("PASS discovered Notepad and Calculator, manual Character Map icon, cache replaced");
        if (mode=="--calculator" || mode=="--charmap")
        {
            string path=mode=="--calculator"?calculator:linkPath;
            foreach(var grp in fresh.Groups)
                foreach(var app in grp.Apps)
                    if(app.Path==path) {Call("Launch",app);return;}
            throw new Exception("missing new item");
        }
    }
    [STAThread] static int Main(string[] args)
    {
        ConfigManager.TestDirectory=Path.Combine(Environment.CurrentDirectory,"burst-fixture");
        try { using(var test=new IconTests()) test.Run(args.Length==0?"":args[0]); return 0; }
        catch(Exception e) { Console.WriteLine(e); return 1; }
    }
}
#endif
