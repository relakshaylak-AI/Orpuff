#if DISCOVERY_TESTS
// Compile alongside RadialWheel.cs with /define:DISCOVERY_TESTS /main:DiscoveryTests.
using System;
using System.IO;
using System.Reflection;
using System.Diagnostics;
using System.Windows.Forms;
using System.Collections.Generic;
using RadialWheel;

class DiscoveryTests : WheelForm
{
    static string root, user, common;
    static string Exe(string name)
    {
        string path = Path.Combine(root, name + ".exe");
        File.WriteAllBytes(path, new byte[0]); // never launched
        return path;
    }
    static string Link(string dir, string name, string target, string args = "")
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, name + ".lnk");
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic shortcut = shell.CreateShortcut(path);
        shortcut.TargetPath = target;
        shortcut.Arguments = args;
        shortcut.Save();
        return path;
    }
    static void Check(bool result, string message)
    {
        if (!result) throw new Exception(message);
        Console.WriteLine("PASS " + message);
    }
    static void Scan(WheelConfig c, int expected)
    {
        List<string> added;
        ConfigManager.Rescan(c, out added, true);
        Check(added.Count == expected, "expected " + expected + ", got " + string.Join(", ", added));
    }
    static void Test()
    {
        ConfigManager.TestDirectory = root;
        user = ConfigManager.StartMenuRoots()[0];
        common = ConfigManager.StartMenuRoots()[1];
        WheelConfig c = new WheelConfig { Hotkey = "unused-test-value", HotkeyChosen = true,
            Layout = "Radial Wheel", Theme = "Light Clean", Animations = false, AutoUpdate = true };
        string browser = Exe("chrome");
        c.EnsureGroup("Favorites").Apps.Add(new AppItem("Personal", browser));
        c.EnsureGroup("Game_Launchers");
        for (int i=0; i<8; i++) c.EnsureGroup("Chat").Apps.Add(new AppItem("Chat " + i, Exe("chat"+i)));
        Link(user,"Google Chrome",browser);
        Link(user,"Radial Wheel",Exe("RadialWheel"));
        Link(user,"Orpuff",Exe("Orpuff"));
        string obs = Exe("obsidian");
        Link(user,"Obsidian",obs);
        Link(common,"Other name",obs);
        Link(common,"Uninstall Example",Exe("removeApp"));
        Link(common,"OBS Studio Help",Exe("guide"));
        Link(common,"Browser extension",Exe("uninstall"));
        Link(common,"Password Manager",Exe("password"));
        Link(common,"Steam",Exe("steam"));
        Link(common,"Telegram",Exe("telegram"));
        string late = Path.Combine(root,"late.exe");
        Link(common,"Firefox",late);
        ConfigManager.TestPackages.Add(new AppItem("Obsidian",@"shell:AppsFolder\Test_abc!App"));
        Scan(c,3);
        Check(c.FindGroup("Office & Work").Apps[0].Name=="Obsidian" &&
            c.FindGroup("Files & System").Apps[0].Name=="Password Manager" &&
            c.FindGroup("Game_Launchers").Apps[0].Name=="Steam" &&
            c.FindGroup("Chat 2")==null && c.FindGroup("Chat").Apps.Count==8 && ConfigManager.Discover(c).Exists(a=>a.Name=="Telegram"),"categories, overflow and custom launcher group");
        Check(c.Groups[0].Apps[0].Name=="Personal" && c.Groups[0].Apps[0].Path==browser,
            "custom order, labels and paths");
        Scan(c,0);
        string riot=Exe("RiotClientServices");
        c.FindGroup("Game_Launchers").Apps.Add(new AppItem("RiotClient",riot));
        Link(common,"Riot Client",riot);
        Link(user,"Another client shortcut",riot,"--tray");
        string valorant=Link(user,"VALORANT",riot,"--launch-product=valorant --launch-patchline=live");
        Link(common,"Play Valorant",riot,"--launch-patchline=live --launch-product=VALORANT");
        Link(common,"League of Legends",riot,"--launch-product=league_of_legends");
        ConfigManager.TestSteam.Add("game:steam:400");
        ConfigManager.TestSteam.Add("game:steam:500");
        Link(user,"Portal",Exe("steam"),"-applaunch 400");
        File.WriteAllText(Path.Combine(common,"Portal alias.url"),"[InternetShortcut]\r\nURL=steam://rungameid/400");
        File.WriteAllText(Path.Combine(common,"Second game.url"),"[InternetShortcut]\r\nURL=steam://run/500");
        File.WriteAllText(Path.Combine(common,"Website.url"),"[InternetShortcut]\r\nURL=https://example.org");
        Link(common,"Epic Games Launcher",Exe("EpicGamesLauncher"));
        ConfigManager.TestPackages.Add(new AppItem("XBOX",@"shell:AppsFolder\Microsoft.GamingApp_abc!App"));
        ConfigManager.TestPackages.Add(new AppItem("Game Bar",@"shell:AppsFolder\Microsoft.XboxGamingOverlay_abc!App"));
        Scan(c,7);
        Check(c.FindGroup("Games").Apps.Count==4 &&
            c.FindGroup("Games").Apps.Exists(a=>a.Path==valorant) &&
            c.FindGroup("Game_Launchers").Apps.Count==4 &&
            c.FindGroup("Windows Tools").Apps[0].Name=="Game Bar",
            "shared launch targets, game arguments, aliases, Xbox and Game Bar");
        Scan(c,0);
        WheelConfig clean = new WheelConfig();
        List<string> detected;
        ConfigManager.Rescan(clean,out detected,false);
        Check(clean.FindGroup("Game_Launchers").Apps.Count==4 &&
            clean.FindGroup("Games").Apps.Count==4,"new install creates separate launcher group");
        Scan(clean,0);
        Exe("late");
        Link(user,"Profile A",browser,"--profile-directory=A");
        Link(common,"Profile A copy",browser,"--profile-directory=A");
        Link(common,"Profile B",browser,"--profile-directory=B");
        ConfigManager.TestPackages.Add(new AppItem("Spotify",@"shell:AppsFolder\Test_abc!Music"));
        Scan(c,4);
        Scan(c,0);
        string edge=Exe("msedge");
        string standard=Link(user,"Microsoft Edge",edge);
        string copy=Link(common,"Microsoft Edge (2)",edge,"--no-first-run --start-maximized");
        Link(user,"Edge Work",edge,"--profile-directory=Work");
        Link(common,"Edge Personal",edge,"--profile-directory=Personal");
        Link(user,"Mail Site",edge,"--app=https://example.invalid");
        Scan(c,4);
        Scan(c,0);
        WheelConfig duplicates=c.Clone();
        var web=duplicates.FindGroup("Web");
        int count=web.Apps.Count;
        web.Apps.Add(new AppItem("Edge",edge));
        web.Apps.Add(new AppItem("Microsoft Edge (2)",copy));
        web.Apps.Add(new AppItem("Microsoft Edge",standard));
        web.Apps.Add(new AppItem("Microsoft Edge",@"shell:AppsFolder\MSEdge"));
        duplicates.EnsureGroup("Pinned").Apps.Add(new AppItem("My browser",standard));
        var custom=duplicates.EnsureGroup("Custom");
        custom.Apps.Add(new AppItem("Same label",Exe("other1")));
        custom.Apps.Add(new AppItem("Same label",Exe("other2")));
        custom.Apps.Add(new AppItem("Same label",custom.Apps[0].Path));
        List<string> changes;
        Check(ConfigManager.Rescan(duplicates,out changes,true) && changes.Count==0 &&
            web.Apps.Count==count && duplicates.FindGroup("Pinned").Apps.Count==1 && custom.Apps.Count==2,
            "repair saved Edge aliases and exact duplicates, preserve other groups and unrelated targets");
        ConfigManager.Save(duplicates);
        var repaired=ConfigManager.Load();
        Check(!ConfigManager.Rescan(repaired,out changes,true) && repaired.TotalApps==duplicates.TotalApps,
            "saved repair is stable on rescan");
        WheelConfig after = c.Clone();
        after.FindGroup("Office & Work").Apps.Clear();
        ConfigManager.RecordRemovedApps(c,after);
        File.Delete(Path.Combine(user, "Obsidian.lnk"));
        Scan(after,0);
        ConfigManager.Save(after);
        ConfigManager.Save(after);
        WheelConfig saved=ConfigManager.Load();
        Check(saved.Groups.Count==after.Groups.Count && saved.TotalApps==after.TotalApps &&
            saved.Layout==c.Layout && saved.Hotkey==c.Hotkey && saved.Theme==c.Theme &&
            saved.AutoUpdate && !saved.Animations, "round trip including empty group");
        using(var test=new DiscoveryTests()) test.Pages(saved.Clone());
        RadialContext context = new RadialContext();
        try
        {
            string newLink=Link(Path.Combine(user,"Publisher"),"Visual Studio Code",Exe("code"));
            Stopwatch timer = Stopwatch.StartNew();
            while(timer.ElapsedMilliseconds < 9500 && ConfigManager.Load().FindGroup("Code")==null)
            {
                Application.DoEvents();
                System.Threading.Thread.Sleep(50);
            }
            WheelConfig updated=ConfigManager.Load();
            Check(updated.FindGroup("Code")!=null && updated.FindGroup("Code").Apps[0].Path==newLink &&
                updated.TotalApps==saved.TotalApps+1,"watcher, debounce and auto-save for simulated installation");
            Scan(updated,0);
        }
        finally
        {
            typeof(RadialContext).GetMethod("ExitApp",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(context,null);
        }
    }
    static void Crowded()
    {
        ConfigManager.TestPackages.Clear();
        ConfigManager.TestDirectory=Directory.CreateDirectory(Path.Combine(root,"Many apps")).FullName;
        string dir=ConfigManager.StartMenuRoots()[0];
        int id=0;
        foreach(string label in new[]{"Visual Studio Code","Visual Studio Community 2022","PyCharm Community Edition 2025.1",
            "IntelliJ IDEA Ultimate","Android Studio","Cursor","Windsurf","GitHub Desktop","Docker Desktop",
            "Postman","Windows Terminal","WebStorm","Notepad++","Sublime Text","RustRover","JetBrains Rider","GoLand"})
            Link(dir,label,Exe("editor"+id++));
        Link(dir,"Localized editor",Exe("Code"));
        foreach(string label in new[]{"ChatGPT","Claude","Microsoft Copilot","Google Gemini","Perplexity AI","LM Studio",
            "Codex","NotebookLM","DeepSeek","Ollama","Grok","ComfyUI"})
            Link(dir,label,Exe("assistant"+id++));
        ConfigManager.TestPackages.Add(new AppItem("OpenAI ChatGPT",@"shell:AppsFolder\OpenAI.ChatGPT_abc!App"));
        ConfigManager.TestPackages.Add(new AppItem("AI chat localized",@"shell:AppsFolder\Anthropic.Claude_abc!App"));
        ConfigManager.TestPackages.Add(new AppItem("Assistant localized",@"shell:AppsFolder\Microsoft.Copilot_abc!App"));
        if(ConfigManager.Categorize("Codex")!="AI") throw new Exception("Codex grouping");
        foreach(string label in new[]{"Visual Studio Installer","GitHub Desktop Updater","Copilot Extension","Epic Games Services",
            "Code SDK","Visual Studio Developer Command Prompt","Driver Settings","Office Activation","ChatGPT Help",
            "Desktop Runtime","Node.js command prompt","Steam Support","Game Services","Windows Tools","Microsoft Edge WebView2 Runtime",
            "Unknown Game Manager","Office Tools","Console Host","Graphics Settings","Web Browser Maintenance"})
            Link(Path.Combine(dir,"Development"),label,Exe("noise"+id++));
        for(int n=0;n<200;n++)
            ConfigManager.TestPackages.Add(new AppItem("Vendor Office Games Utility "+n,@"shell:AppsFolder\Vendor.Test_abc!Tool"+n));
        bool created;
        var c=ConfigManager.LoadOrCreate(out created);
        foreach(var g in c.Groups) Console.WriteLine(g.Name+" ("+g.Apps.Count+"): "+string.Join(", ",g.Apps.ConvertAll(a=>a.Name)));
        Check(created && c.CategoryGroup("Code").Apps.Count==8 && c.CategoryGroup("AI").Apps.Count==8 &&
            c.CategoryGroup("Code").Apps.Exists(a=>a.Name=="Visual Studio Code" || a.Name=="VS Code") &&
            c.CategoryGroup("AI").Apps.Exists(a=>a.Name=="Codex"),"crowded fresh profile: editors in Code, assistants in AI");
        Check(c.Groups.Count==3 && c.TotalApps==17 && c.FindGroup("My Apps")==null,
            "220 unsupported entries omitted, no numbered groups");
        Scan(c,0);
        Link(dir,"Google AI Studio",Exe("new-ai"));
        Scan(c,0);
        var overflow=ConfigManager.Discover(c);
        Check(overflow.Exists(a=>a.Name=="Google AI Studio" && a.Group==c.CategoryGroup("AI").Name),"new AI app suggested when group full");
        foreach(var app in overflow) if(app.Group==c.CategoryGroup("Code").Name) ConfigManager.Pin(c,app,app.Group);
        Check(c.CategoryGroup("Code").Apps.Count==17,"explicit pins available beyond first page");
        var legacy=new WheelConfig();
        legacy.EnsureGroup("My Apps 2").Apps.Add(new AppItem("ChatGPT",Exe("ai-old")));
        legacy.EnsureGroup("Office & Work").Apps.Add(new AppItem("Claude",Exe("claude-old")));
        legacy.EnsureGroup("Code 2").Apps.Add(new AppItem("VS Code",Exe("editor-old")));
        legacy.EnsureGroup("My Apps").Apps.Add(new AppItem("Printer SDK",Exe("noise-old")));
        legacy.EnsureGroup("Favorites").Apps.Add(new AppItem("Codex",Exe("personal")));
        legacy.EnsureGroup("Empty");
        var suggestions=ConfigManager.Review(legacy);
        Check(suggestions.Count==4 && legacy.TotalApps==5,"preview leaves existing configuration alone");
        ConfigManager.ApplyReview(legacy,suggestions.FindAll(a=>a.Destination!=null));
        Check(legacy.FindGroup("AI").Apps.Count==2 && legacy.FindGroup("Code").Apps.Count==1 &&
            legacy.FindGroup("My Apps").Apps.Count==1 && legacy.FindGroup("Favorites").Apps.Count==1 &&
            legacy.FindGroup("Empty")!=null && legacy.FindGroup("Code 2")==null,"only approved moves, custom groups preserved");
        ConfigManager.ApplyReview(legacy,ConfigManager.Review(legacy));
        Check(legacy.TotalApps==4 && legacy.FindGroup("My Apps")==null,"approved clutter hidden");
        using(var test=new DiscoveryTests()) test.AppPages(c.CategoryGroup("Code"));
    }
    void AppPages(AppGroup group)
    {
        CaptureSelection=true;
        SetAnimations(false);
        foreach(string layout in new[]{"Galaxy Burst","Radial Wheel"}) {
            SetGroups(new List<AppGroup>{group});
            SetLayout(layout);
            OnKeyDown(new KeyEventArgs(Keys.D1));
            OnKeyDown(new KeyEventArgs(Keys.PageDown));
            OnMouseWheel(new MouseEventArgs(MouseButtons.None,0,0,0,-120));
            var hot=(System.Drawing.Rectangle)typeof(WheelForm).GetProperty("PageRail",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(this,null);
            OnMouseMove(new MouseEventArgs(MouseButtons.None,0,hot.Left+1,hot.Top+8,0));
            var active=typeof(WheelForm).GetField("overRail",BindingFlags.NonPublic|BindingFlags.Instance);
            Check((bool)active.GetValue(this),layout+" rail reacts across full hit area");
            OnMouseLeave(EventArgs.Empty);
            Check(!(bool)active.GetValue(this),layout+" rail returns to quiet state");
            using(var b=new System.Drawing.Bitmap(Width,Height))
            using(var g=System.Drawing.Graphics.FromImage(b))
                typeof(WheelForm).GetMethod("DrawWheel",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(this,new object[]{g});
            TestSelection=null;
            OnKeyDown(new KeyEventArgs(Keys.D1));
            Check(TestSelection==group.Apps[16],layout+" selects app 17 from page three without launching");
            var rail=(System.Drawing.Rectangle)typeof(WheelForm).GetProperty("PageRail",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(this,null);
            OnMouseClick(new MouseEventArgs(MouseButtons.Left,1,rail.X+8,rail.Top+4,0));
            OnKeyDown(new KeyEventArgs(Keys.D1));
            Check(TestSelection==group.Apps[0],layout+" right rail selects first page");
            OnMouseClick(new MouseEventArgs(MouseButtons.Left,1,rail.X+8,rail.Bottom-4,0));
            OnKeyDown(new KeyEventArgs(Keys.D1));
            Check(TestSelection==group.Apps[16],layout+" right rail selects last page");
            OnKeyDown(new KeyEventArgs(Keys.PageDown));
            OnKeyDown(new KeyEventArgs(Keys.D1));
            Check(TestSelection==group.Apps[0],layout+" wraps to first app");
            OnKeyDown(new KeyEventArgs(Keys.Escape));
        }
    }
    void Pages(WheelConfig c)
    {
        while(c.Groups.Count<11)c.EnsureGroup("Example "+c.Groups.Count);
        c.Groups[10].Apps.Add(new AppItem("First",Exe("first")));
        c.Groups[10].Apps.Add(new AppItem("Second",Exe("second")));
        SetGroups(c.Groups); SetAnimations(false);
        foreach(string layout in new[]{"Galaxy Burst","Radial Wheel"})
        {
            SetLayout(layout);
            OnKeyDown(new KeyEventArgs(Keys.PageDown));
            using(var b = new System.Drawing.Bitmap(Width, Height))
            using(var g = System.Drawing.Graphics.FromImage(b))
                typeof(WheelForm).GetMethod("DrawWheel",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(this,new object[]{g});
            OnKeyDown(new KeyEventArgs(Keys.D1)); Application.DoEvents();
            Check((int)typeof(WheelForm).GetField("currentGroup",BindingFlags.NonPublic|BindingFlags.Instance)
                .GetValue(this)==10,layout+" page two selection");
            OnKeyDown(new KeyEventArgs(Keys.Escape));
            OnMouseWheel(new MouseEventArgs(MouseButtons.None,0,0,0,120));
            Check((int)typeof(WheelForm).GetField("groupOffset",BindingFlags.NonPublic|BindingFlags.Instance)
                .GetValue(this)==0,"return to page one");
            Hide();
        }
    }
    [STAThread] static int Main()
    {
        root=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"WheelTests-"+Guid.NewGuid())).FullName;
        try { Test();Crowded();return 0; }
        catch(Exception ex){Console.WriteLine(ex);return 1;}
        finally {Directory.Delete(root,true);}
    }
}
#endif
