#if DISCOVERY_TESTS
using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using System.Collections.Generic;
using RadialWheel;

class QuickAccessTests
{
    static string root,menu;
    static dynamic shell;
    static void Check(bool ok,string text)
    {
        if(!ok) throw new Exception(text);
        Console.WriteLine("PASS "+text);
    }
    static string Link(string label,string exe,string arguments="")
    {
        string binary=Path.Combine(root,exe+".exe");
        if(!File.Exists(binary)) File.WriteAllBytes(binary,new byte[0]);
        string path=Path.Combine(menu,label+".lnk");
        dynamic shortcut=shell.CreateShortcut(path);
        shortcut.TargetPath=binary;
        shortcut.Arguments=arguments;
        shortcut.Save();
        return binary;
    }
    static void Package(string name,string id)
    {
        ConfigManager.TestPackages.Add(new AppItem(name,@"shell:AppsFolder\"+id+"_xyz!App"));
    }
    static void Test()
    {
        ConfigManager.TestDirectory=root;
        menu=Directory.CreateDirectory(ConfigManager.StartMenuRoots()[0]).FullName;
        shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        List<string> changes;
        foreach(string app in new[]{"Photoshop","CapCut","Figma"}) {
            ConfigManager.TestPackages.Clear();
            Package(app,"Test."+app);
            var pc=new WheelConfig {AdaptiveNames=true};
            ConfigManager.Rescan(pc,out changes,false);
            string label=app=="Photoshop"?"Photos":app=="CapCut"?"Video":"Design";
            Check(pc.FindGroup(label)!=null,"generated "+label+" from "+app);
            pc.FindGroup(label).Name="My studio";
            ConfigManager.Save(pc);
            pc=ConfigManager.Load();
            Package("Krita","Test.Krita");
            ConfigManager.Rescan(pc,out changes,false);
            Check(pc.FindGroup("My studio").Apps.Count==2 && pc.FindGroup("Video & Photo")==null,
                "renamed group survives reload and receives matching apps");
        }
        ConfigManager.TestPackages.Clear();
        for(int i=0;i<1500;i++) Package("Unclassified program "+i,"Vendor.Item"+i);
        for(int i=0;i<500;i++) Package("Background Service "+i,"Vendor.Service"+i);
        for(int i=0;i<100;i++) Link("Companion "+i,"agent"+i,"--background");
        foreach(var name in new[]{"ChatGPT","Gemini","Claude","Ollama","DeepSeek","Perplexity","Codex",
            "Microsoft Copilot","Grok","Open WebUI","NotebookLM","LM Studio","ComfyUI"}) Package(name,"AI." + name.Replace(" ",""));
        Package("Slack","Chat.Slack");
        Package("ODBC Data Sources (64-bit)","Windows.ODBC");
        Link("iSCSI Initiator","iscsicpl");
        Link("Remote Desktop Connection","mstsc");
        Link("Paint","odbcad32");
        var old=new WheelConfig();
        old.EnsureGroup("Windows Tools").Apps.Add(new AppItem("Paint","paint:"));
        var page=old.EnsureGroup("Windows Tools 2");
        page.Apps.Add(new AppItem("Paint","paint:"));
        page.Apps.Add(new AppItem("Camera","camera:"));
        page.Apps.Add(new AppItem("Claude","claude:"));
        page.Apps.Add(new AppItem("Steps Recorder","steps:"));
        old.EnsureGroup("My Apps 2").Apps.Add(new AppItem("iSCSI Initiator","iscsi:"));
        old.EnsureGroup("My Apps").Apps.Add(new AppItem("ODBC Data Sources (32-bit)","odbc:"));
        old.EnsureGroup("Personal 2").Apps.Add(new AppItem("ODBC","manual:"));
        var view=ConfigManager.AvailableGroups(old);
        Check(view.Count==3 && view[0].Apps.Count==2 && view[1].Name=="AI" &&
            view[2].Name=="Personal 2" && old.TotalApps==8 && old.Groups.Count==5,
            "legacy overflow merged, duplicates and admin tools hidden, originals intact");
        old.Pinned.Add("odbc:");
        Check(ConfigManager.AvailableGroups(old).Exists(g=>g.Name=="My Apps"),"explicit user pin overrides filtering");
        Package("App localized","Microsoft.VisualStudioCode");
        Package("Video utility","Video.Unwanted");
        Package("Sketchpad Extra","Design.Sketch");
        ConfigManager.TestPackages[ConfigManager.TestPackages.Count-1].Category="Photo & Video";
        string edit=Link("My language editor","unfamiliar");
        ConfigManager.TestEvidence[edit]=new ConfigManager.Evidence {Product="PyCharm",Publisher="JetBrains"};
        string unknown=Link("Writing tool","writer-new");
        ConfigManager.TestEvidence[unknown]=new ConfigManager.Evidence {Product="Word",Publisher="Unknown"};
        string folder=Directory.CreateDirectory(Path.Combine(root,"Development")).FullName;
        Link("New IDE",Path.Combine(folder,"custom"));
        Link("Cursor","cursor");
        Link("Steam","steam");
        Link("Firefox","firefox");
        Link("Brave","brave","--silent");
        Link("Chrome","setup");
        File.Delete(Link("Discord","missing"));
        File.WriteAllText(Link("Word","corrupt"),"fake");
        Link("Excel","powershell","-File sample");
        Link("Telegram","helper");
        string fake=Path.Combine(menu,"Stale Steam.url");
        File.WriteAllText(fake,"[InternetShortcut]\r\nURL=steam://rungameid/98765");
        var reg=Path.Combine(root,"VendorSuite.exe");
        File.WriteAllBytes(reg,new byte[0]);
        ConfigManager.TestRegistry.Add(new AppItem("DBeaver",reg));
        ConfigManager.TestRegistry.Add(new AppItem("Microsoft Teams",Path.Combine(root,"gone.exe")));
        var catalog=Path.Combine(root,"AppCatalog.tsv");
        File.WriteAllText(catalog,"Code\tLocal Editor\nBogus\tFake Product\n");
        Link("Local Editor","customeditor");
        var cfg=new WheelConfig { Hotkey="Alt+Q",HotkeyChosen=true,Animations=false,Theme="Light Clean",Layout="Radial Wheel" };
        cfg.Excluded.Add("Chat");
        cfg.EnsureGroup("Favorites").Apps.Add(new AppItem("Personal",Path.Combine(root,"keep-my-file.lnk")));
        cfg.EnsureGroup("Empty");
        List<string> added;
        var watch=Stopwatch.StartNew();
        ConfigManager.Rescan(cfg,out added,false);
        Console.WriteLine("Stress: "+ConfigManager.TestPackages.Count+" package entries, "+Directory.GetFiles(menu).Length+
            " shortcuts, "+added.Count+" auto additions, "+watch.ElapsedMilliseconds+" ms for this synthetic scan");
        foreach(var g in cfg.Groups) Console.WriteLine(g.Name+" "+g.Apps.Count);
        Check(cfg.FindGroup("AI").Apps.Count==8 && cfg.FindGroup("Code").Apps.Count==4 &&
            cfg.FindGroup("Code").Apps.Exists(a=>a.Name=="Local Editor") &&
            cfg.FindGroup("Code").Apps.Exists(a=>a.Name=="My language editor"),"one-page budget, package, product + publisher and custom catalog");
        Check(cfg.FindGroup("Chat")==null && cfg.FindGroup("My Apps")==null &&
            cfg.FindGroup("Web").Apps.Count==1 && cfg.TotalApps==15,"exclude unselected, ambiguous, missing, corrupt and background entries");
        Check(!ConfigManager.Rescan(cfg,out added,false),"repeat scan is stable");
        var picks=ConfigManager.Discover(cfg);
        Check(!picks.Exists(a=>a.Name.StartsWith("ODBC") || a.Name=="iSCSI Initiator" || a.Name=="Paint") &&
            picks.Exists(a=>a.Name=="Remote Desktop Connection" && a.Score<80),"admin tools excluded and optional tools manual");
        Check(picks.Exists(a=>a.Name=="New IDE" && a.Group=="Code" && a.Confidence=="Medium") &&
            picks.Exists(a=>a.Name=="Writing tool" && a.Group=="Office & Work" && a.Confidence=="Medium") &&
            picks.Exists(a=>a.Name=="Sketchpad Extra" && a.Group=="Video & Photo" && a.Confidence=="Medium") &&
            picks.Exists(a=>a.Name=="Unclassified program 7" && a.Confidence=="Low"),"folder, product, shell category and low-confidence suggestions");
        Check(picks.Exists(a=>a.Path==reg && a.Score<80) && !picks.Exists(a=>a.Name=="Microsoft Teams" ||
            a.Name=="Stale Steam" || a.Name=="Brave" || a.Name=="Word" || a.Name=="Discord" ||
            a.Name=="Excel" || a.Name=="Telegram" || a.Name=="Chrome"),"registry-only entries reviewed, bad targets and stale games filtered");
        Check(picks.Exists(a=>a.Name=="Slack") && picks.FindAll(a=>a.Group=="AI").Count==5,"discover excluded and overflow apps");
        File.Delete(reg);
        Check(!ConfigManager.Pin(cfg,picks.Find(a=>a.Path==reg),"Favorites"),"recheck executable at pin time");
        var pick=picks.Find(a=>a.Name=="Slack");
        Check(ConfigManager.Pin(cfg,pick,"Favorites") && !ConfigManager.Pin(cfg,pick,"Favorites"),"pin one app, reject duplicates");
        var code=cfg.FindGroup("Code");
        Check(ConfigManager.Move(cfg,code,code.Apps.FindIndex(a=>a.Name=="Cursor"),"AI"),"move Cursor by user choice");
        ConfigManager.Save(cfg);
        bool created;
        var saved=ConfigManager.LoadOrCreate(out created);
        Check(!created && saved.Hotkey=="Alt+Q" && saved.HotkeyChosen && !saved.Animations && saved.Layout=="Radial Wheel" &&
            saved.Theme=="Light Clean" && saved.Groups[0].Name=="Favorites" && saved.Groups[0].Apps[0].Name=="Personal" &&
            saved.Groups[1].Name=="Empty" && saved.Excluded.Contains("Chat"),"existing shortcuts, preferences, order, groups and interests survive reload");
        Check(!ConfigManager.Rescan(saved,out added,false) && saved.FindGroup("AI").Apps.Exists(a=>a.Name=="Cursor") &&
            !ConfigManager.Review(saved).Exists(change=>change.Item.Name=="Cursor"),"manual correction survives rescan and review");
        string firefox=Path.Combine(root,"firefox.exe");
        File.Delete(firefox);
        ConfigManager.Rescan(saved,out added,false);
        Check(!ConfigManager.AvailableGroups(saved).Exists(g=>g.Name=="Web") && saved.FindGroup("Web").Apps.Count==1,
            "unavailable app hidden without erasing the shortcut");
        File.WriteAllBytes(firefox,new byte[0]);
        ConfigManager.Rescan(saved,out added,false);
        Check(ConfigManager.AvailableGroups(saved).Exists(g=>g.Name=="Web"),"returning app visible again");
        string probe=Path.Combine(Environment.CurrentDirectory,"MetadataFixture.exe");
        if(File.Exists(probe)) {
            string raw=Link("Unfamiliar editor","fixture");
            File.Copy(probe,raw,true);
            ConfigManager.Rescan(saved,out added,false);
            Check(saved.FindGroup("Code").Apps.Exists(a=>a.Name=="Unfamiliar editor"),"real PE, file version, product and publisher metadata");
        }
        var before=saved.Clone();
        saved.FindGroup("Web").Apps.Clear();
        ConfigManager.RecordRemovedApps(before,saved);
        ConfigManager.Rescan(saved,out added,false);
        Check(saved.FindGroup("Web").Apps.Count==0,"removed apps stay removed");
        File.AppendAllText(catalog,"Code\tLocal Editor Two\n");
        File.SetLastWriteTimeUtc(catalog,DateTime.UtcNow.AddSeconds(5));
        Link("Local Editor Two","customeditor2");
        ConfigManager.Rescan(saved,out added,false);
        Check(added.Count==1 && saved.FindGroup("Code").Apps.Exists(a=>a.Name=="Local Editor Two"),"catalog refresh without rebuild");
        VerifyUI();
    }

    static void VerifyUI()
    {
        var c=new WheelConfig();
        using(var timer=new Timer()) {
            timer.Interval=100;
            timer.Tick+=delegate {
                var window=Form.ActiveForm;
                if(window==null) { foreach(Form f in Application.OpenForms) window=f; }
                if(window==null) return;
                if(window.Text.Contains("interests") || window.Text.Contains("Quick access")) {
                    foreach(Control control in window.Controls)
                        if(control is CheckBox) ((CheckBox)control).Checked=Equals(control.Tag,"AI");
                    ((Button)window.AcceptButton).PerformClick();
                }
            };
            timer.Start();
            Check(QuickDialogs.Choose(c,true) && !c.Excluded.Contains("AI") && c.Excluded.Count==11,"onboarding saves only selected interests");
        }
        List<string> added;
        ConfigManager.Rescan(c,out added,false);
        Check(c.Groups.Count==1 && c.Groups[0].Name=="AI","focused first scan");
        var draft=c.Clone();
        var choices=ConfigManager.Discover(draft);
        int step=0;
        using(var timer=new Timer()) {
            timer.Interval=120;
            timer.Tick+=delegate {
                Form window=null;
                foreach(Form f in Application.OpenForms) if(f.Text.Contains("Discover Apps")) window=f;
                if(window==null) return;
                ListView list=null;
                Button pin=null,save=null;
                foreach(Control control in window.Controls) {
                    if(control is ListView) list=(ListView)control;
                    if(control.Text=="Add to group") pin=(Button)control;
                    if(control.Text=="Save") save=(Button)control;
                    if(step==0 && control is TextBox) control.Text="Slack";
                }
                if(step==0 && list.Items.Count==1) { list.Items[0].Selected=true;step++; }
                else if(step==1 && pin.Enabled) { pin.PerformClick();step++; }
                else if(step==2 && save.Enabled) { save.PerformClick();step++; }
                else window.Close();
            };
            timer.Start();
            Check(QuickDialogs.Browse(draft,choices) && draft.FindGroup("Chat").Apps[0].Name=="Slack" &&
                c.FindGroup("Chat")==null,"Discover UI search, select, pin and save on isolated clone");
        }
    }

    [STAThread] static int Main()
    {
        root=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"OrpuffTest-"+Guid.NewGuid())).FullName;
        try { Test();return 0; }
        catch(Exception e) {Console.WriteLine(e);return 1;}
        finally {Directory.Delete(root,true);}
    }
}
#endif
