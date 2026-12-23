using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using RadialWheel;
using System.Windows.Forms;

sealed class LifecycleTests : Registration
{
    public Dictionary<string,object> Record;
    public object Startup { get; set; }
    public bool Fail;
    public Dictionary<string,object> Read() { return Record; }
    public void Write(Dictionary<string,object> values)
    {
        Record = values;
        if (Fail) { Fail = false; throw new IOException("Injected registration failure"); }
    }
    static void Check(bool ok, string text)
    {
        if (!ok) throw new Exception(text);
        Console.WriteLine("PASS "+text);
    }
    static void Reject(Action operation, string message)
    {
        try { operation(); } catch (IOException ex) {
            if (!ex.Message.Contains(message)) throw;
            Console.WriteLine("PASS refused/rolled back: "+message);
            return;
        }
        throw new Exception("Expected refusal: "+message);
    }

    [STAThread]
    static void Main(string[] args)
    {
        string root = Directory.CreateDirectory(Path.Combine(Environment.CurrentDirectory,Guid.NewGuid().ToString())).FullName;
        string menu = Directory.CreateDirectory(Path.Combine(root,"Start Menu")).FullName;
        string folder = Path.Combine(root,"Orpuff");
        string app = Path.Combine(folder,"Orpuff.exe"), setup = Path.Combine(folder,"Setup.exe");
        string link = Path.Combine(menu,"Orpuff.lnk");
        string package = typeof(Installation).Assembly.Location;
        var db = new LifecycleTests();
        bool busy = true;
        var engine = new Installation(folder,menu,db,delegate { return busy; });
        Action install = delegate { engine.Apply(false,null,package); };
        Action uninstall = delegate { engine.Apply(true,null,package); };
        Reject(install,"Exit Orpuff");
        busy = false;
        db.Fail = true;
        Reject(delegate { engine.Apply(false,true,package); },"Injected");
        Check(!Directory.Exists(folder) && !File.Exists(link) && db.Record == null && db.Startup == null,"fresh failure recovery");
        install();
        Check(File.ReadAllBytes(args[0]).SequenceEqual(File.ReadAllBytes(app)) &&
            File.ReadAllBytes(setup).SequenceEqual(File.ReadAllBytes(package)) && db.Startup == null,"exact installed payload and default startup off");
        Check((string)db.Record["DisplayVersion"] == args[1] && (string)db.Record["UninstallString"] == "\""+setup+"\" /uninstall","version and removal command");
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        string previousApp=Path.Combine(folder,"Kiki.exe"), previousLink=Path.Combine(menu,"Kiki.lnk");
        File.Move(app,previousApp);
        File.Move(link,previousLink);
        dynamic previousShortcut=shell.CreateShortcut(previousLink);
        previousShortcut.TargetPath=previousApp;previousShortcut.Save();
        db.Record["Kiki.exeHash"]=db.Record["Orpuff.exeHash"];
        db.Record.Remove("Orpuff.exeHash");
        db.Record["DisplayVersion"]="2.1.0";
        db.Startup="\""+previousApp+"\"";
        db.Fail=true;
        Reject(install,"Injected");
        Check(File.Exists(previousApp)&&File.Exists(previousLink)&&!File.Exists(app)&&!File.Exists(link),"legacy rollback");
        install();
        Check(!File.Exists(previousApp)&&!File.Exists(previousLink)&&File.Exists(app)&&
            (string)db.Startup=="\""+app+"\"" && (string)db.Record["DisplayName"]=="Orpuff","legacy upgrade and sign-in retarget");
        db.Startup=null;
        dynamic shortcut = shell.CreateShortcut(link);
        Check(shortcut.TargetPath == app && shortcut.WorkingDirectory == folder,"real shell shortcut");
        string extra = Path.Combine(folder,"config.txt");
        File.WriteAllText(extra,"keep");
        var before = File.ReadAllBytes(link);
        db.Record["DisplayVersion"] = "1.3.1";
        db.Fail = true;
        Reject(delegate { engine.Apply(false,true,package); },"Injected");
        Check(db.Startup == null && (string)db.Record["DisplayVersion"] == "1.3.1" &&
            before.SequenceEqual(File.ReadAllBytes(link)) && File.ReadAllBytes(args[0]).SequenceEqual(File.ReadAllBytes(app)),"upgrade rollback");
        engine.Apply(false,true,package);
        install();
        Check((string)db.Record["DisplayVersion"] == args[1] && (string)db.Startup == "\""+app+"\"","simulated upgrade, opt-in and repair");
        db.Record["DisplayVersion"] = "9.0.0";
        Reject(install,"newer");
        db.Record["DisplayVersion"] = args[1];
        busy = true;
        Reject(uninstall,"Exit Orpuff");
        busy = false;
        var saved = File.ReadAllBytes(app);
        File.AppendAllText(app,"modified");
        Reject(install,"Changed file");
        File.WriteAllBytes(app,saved);
        shortcut.TargetPath = setup;
        shortcut.Save();
        Reject(uninstall,"shortcut belongs");
        File.WriteAllBytes(link,before);
        uninstall();
        Check(!File.Exists(app) && !File.Exists(setup) && db.Record == null && db.Startup == null &&
            !File.Exists(link) && File.ReadAllText(extra) == "keep","remove owned files and startup only");
        Reject(install,"conflicting folder");
        File.Delete(extra);
        Directory.Delete(folder);
        db.Startup = "portable.exe";
        Reject(delegate { engine.Apply(false,true,package); },"Another copy");
        install();
        uninstall();
        Check((string)db.Startup == "portable.exe" && !Directory.Exists(folder),"preserve foreign startup and remove empty folder");
        db.Startup = null;
        foreach(bool remove in new[]{false,true}) {
            using(var ui = new Wizard(folder,remove,false,engine,delegate(bool? choice) {
                if(choice!=null) throw new Exception("Unexpected startup");
                engine.Apply(remove,choice,package);
            }))
            using(var timer = new Timer()) {
                ui.ShowInTaskbar=false;
                ui.Opacity=0;
                int ticks=0;
                timer.Interval=100;
                timer.Tick+=delegate {
                    if(++ticks>150) throw new Exception("Wizard timeout");
                    var next=(Button)ui.AcceptButton;
                    if(next.Enabled) next.PerformClick();
                };
                timer.Start();
                Check(ui.ShowDialog()==DialogResult.OK && File.Exists(app)!=remove && db.Startup==null,
                    remove ? "Orpuff wizard uninstall and Finish" : "Orpuff wizard Next, Install, Finish and startup off");
            }
        }
        string desktop=Directory.CreateDirectory(Path.Combine(root,"Desktop")).FullName;
        string icon=Path.Combine(desktop,"Orpuff.lnk");
        string custom=Path.Combine(root,"Custom Folder");
        foreach(var drive in DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed && d.IsReady))
            Check(Installation.Available(Path.Combine(drive.Name,"Orpuff"))>0,"free space on "+drive.Name);
        Reject(delegate { engine.SetFolder("relative"); },"local folder");
        Reject(delegate { engine.SetFolder(Path.GetPathRoot(folder)); },"drive root");
        Directory.CreateDirectory(custom);
        var fresh=new Installation(folder,menu,db,()=>false,desktop);
        using(var ui=new Wizard(folder,false,false,fresh,delegate(bool? start){fresh.Apply(false,start,package);}))
        using(var timer=new Timer()) {
            ui.Opacity=0;
            ui.ShowInTaskbar=false;
            int count=0;
            timer.Interval=100;
            timer.Tick+=delegate {
                if(++count>150) throw new Exception("Custom wizard timeout");
                if(count==1) {
                    var toggle=(Button)ui.Controls.Find("Appearance",true)[0];
                    Check(ui.BackColor.R<50,"installer defaults dark");
                    toggle.PerformClick();
                    Check(ui.BackColor.R>220,"installer light mode");
                    toggle.PerformClick();
                    Check(ui.BackColor.R<50,"installer dark mode restored");
                }
                var next=(Button)ui.AcceptButton;
                if(next.Text=="Install" && next.Enabled) {
                    ui.Controls["Destination"].Text="relative";
                    Check(!next.Enabled,"invalid folder disables Install");
                    ui.Controls["Destination"].Text=custom;
                    Check(next.Enabled && ui.Controls["Browse"].Enabled &&
                        ui.Controls["Capacity"].Text.Contains("GB available"),"folder picker, path edit and storage label");
                    ((CheckBox)ui.Controls["Desktop"]).Checked=true;
                }
                if(next.Enabled) next.PerformClick();
            };
            timer.Start();
            Check(ui.ShowDialog()==DialogResult.OK && File.Exists(icon) &&
                (string)shell.CreateShortcut(icon).TargetPath==Path.Combine(custom,"Orpuff.exe"),"custom wizard desktop shortcut target");
        }
        db.Record["DisplayVersion"]="1.5.0";
        var update=new Installation(folder,menu,db,()=>false,desktop);
        Check(update.Folder==custom && update.DesktopSelected,"rediscover custom folder and shortcut");
        update.Apply(false,true,package);
        update.SetFolder(root);
        Reject(delegate {update.Apply(false,null,package);},"new or empty");
        update.SetFolder(folder);
        db.Fail=true;
        Reject(delegate {update.Apply(false,null,package);},"Injected");
        Check(!Directory.Exists(folder) && File.Exists(Path.Combine(custom,"Orpuff.exe")) &&
            (string)db.Record["InstallLocation"]==custom && (string)db.Startup=="\""+Path.Combine(custom,"Orpuff.exe")+"\"",
            "failed relocation restores original files, registration and startup");
        update=new Installation(folder,menu,db,()=>false,desktop);
        string chosen=Directory.CreateDirectory(Path.Combine(root,"Moved Orpuff")).FullName;
        bool picked=false;
        using(var ui=new Wizard(custom,false,true,update,delegate(bool? start){update.Apply(false,start,package);},
            delegate { picked=true; return chosen; }))
        using(var timer=new Timer()) {
            ui.Opacity=0;
            ui.ShowInTaskbar=false;
            int count=0;
            timer.Interval=100;
            timer.Tick+=delegate {
                if(++count>150) throw new Exception("Move wizard timeout");
                var next=(Button)ui.AcceptButton;
                if(next.Text=="Update or repair" && next.Enabled) {
                    var browse=(Button)ui.Controls["Browse"];
                    Check(browse.Visible && browse.Enabled && !((TextBox)ui.Controls["Destination"]).ReadOnly,"upgrade allows Browse and typing");
                    browse.PerformClick();
                    Check(picked && ui.Controls["Destination"].Text==chosen && next.Text=="Move and update","Browse applies selected folder");
                }
                if(next.Enabled) next.PerformClick();
            };
            timer.Start();
            Check(ui.ShowDialog()==DialogResult.OK && picked,"move wizard completes");
        }
        string moved=Path.Combine(chosen,"Orpuff.exe");
        Check(File.Exists(moved) && !Directory.GetFileSystemEntries(custom).Any() &&
            (string)shell.CreateShortcut(icon).TargetPath==moved && (string)shell.CreateShortcut(link).TargetPath==moved &&
            (string)db.Startup=="\""+moved+"\"" && (string)db.Record["InstallLocation"]==chosen,"move retargets both shortcuts and simulated startup");
        custom=chosen;
        update=new Installation(folder,menu,db,()=>false,desktop);
        update.Apply(false,null,package);
        Check((string)db.Record["UninstallString"]=="\""+Path.Combine(custom,"Setup.exe")+"\" /uninstall","custom removal command");
        update.Apply(true,null,package);
        Check(!File.Exists(icon) && Directory.Exists(custom) && !Directory.GetFileSystemEntries(custom).Any(),"clean uninstall preserves pre-existing empty folder");
        File.WriteAllText(icon,"personal");
        var other=new Installation(folder,menu,db,()=>false,desktop);
        Check(!other.DesktopAvailable,"foreign desktop shortcut protected");
        other.Apply(false,null,package);
        other.Apply(true,null,package);
        Check(File.ReadAllText(icon)=="personal","unrelated desktop file remains");
        if(args.Length==3) {
            string second=Path.Combine(args[2],"Orpuff");
            var external=new Installation(second,menu,db,()=>false,desktop);
            external.Apply(false,true,package);
            Check(File.Exists(Path.Combine(second,"Orpuff.exe")) && (string)db.Startup=="\""+Path.Combine(second,"Orpuff.exe")+"\"","second drive payload and simulated startup");
            var reload=new Installation(folder,menu,db,()=>false,desktop);
            reload.Apply(false,null,package);
            reload.Apply(true,null,package);
            Check(!Directory.Exists(second) && db.Startup==null,"second drive repair and removal");
        }
    }
}



