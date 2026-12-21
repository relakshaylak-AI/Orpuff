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
        string folder = Path.Combine(root,"Kiki");
        string app = Path.Combine(folder,"Kiki.exe"), setup = Path.Combine(folder,"Setup.exe");
        string link = Path.Combine(menu,"Kiki.lnk");
        string package = typeof(Installation).Assembly.Location;
        var db = new LifecycleTests();
        bool busy = true;
        var engine = new Installation(folder,menu,db,delegate { return busy; });
        Action install = delegate { engine.Apply(false,null,package); };
        Action uninstall = delegate { engine.Apply(true,null,package); };
        Reject(install,"Exit Kiki");
        busy = false;
        db.Fail = true;
        Reject(delegate { engine.Apply(false,true,package); },"Injected");
        Check(!Directory.Exists(folder) && !File.Exists(link) && db.Record == null && db.Startup == null,"fresh failure recovery");
        install();
        Check(File.ReadAllBytes(args[0]).SequenceEqual(File.ReadAllBytes(app)) &&
            File.ReadAllBytes(setup).SequenceEqual(File.ReadAllBytes(package)) && db.Startup == null,"exact installed payload and default startup off");
        Check((string)db.Record["DisplayVersion"] == args[1] && (string)db.Record["UninstallString"] == "\""+setup+"\" /uninstall","version and removal command");
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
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
        Reject(uninstall,"Exit Kiki");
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
                    remove ? "Kiki wizard uninstall and Finish" : "Kiki wizard Next, Install, Finish and startup off");
            }
        }
    }
}

