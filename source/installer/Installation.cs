using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Win32;

namespace RadialWheel
{
    public interface Registration
    {
        Dictionary<string,object> Read();
        void Write(Dictionary<string,object> values);
        object Startup { get; set; }
    }

    internal sealed class WindowsRegistration : Registration
    {
        const string Path = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Kiki";
        public Dictionary<string,object> Read()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(Path))
            {
                if (key == null) return null;
                var values = new Dictionary<string,object>(StringComparer.OrdinalIgnoreCase);
                foreach (string name in key.GetValueNames()) values[name] = key.GetValue(name);
                return values;
            }
        }
        public void Write(Dictionary<string,object> values)
        {
            if (values == null) { Registry.CurrentUser.DeleteSubKey(Path,false); return; }
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(Path))
            {
                foreach(string name in new[]{"Orpuff.exeHash","Kiki.exeHash"})
                    if(!values.ContainsKey(name)) key.DeleteValue(name,false);
                foreach (var pair in values) key.SetValue(pair.Key,pair.Value);
            }
        }
        public object Startup
        {
            get {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(StartupLink.Key))
                    return key == null ? null : key.GetValue(StartupLink.Name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
            }
            set {
                using (RegistryKey key = value == null ? Registry.CurrentUser.OpenSubKey(StartupLink.Key,true)
                    : Registry.CurrentUser.CreateSubKey(StartupLink.Key))
                {
                    if (value != null) key.SetValue(StartupLink.Name,value);
                    else if (key != null) key.DeleteValue(StartupLink.Name,false);
                }
            }
        }
    }

    public sealed class Installation
    {
        string folder, app, setup;
        readonly string link, desktop;
        readonly string legacyLink,legacyDesktop;
        static bool Legacy(Dictionary<string,object> prior) {
            return prior!=null && prior.ContainsKey("Kiki.exeHash") && !prior.ContainsKey("Orpuff.exeHash");
        }
        string registered;
        public string Folder { get { return folder; } }
        public bool DesktopSelected { get; set; }
        public bool DesktopAvailable { get { return desktop!=null && (DesktopOwned(reg.Read()) || !File.Exists(desktop)); } }
        bool DesktopOwned(Dictionary<string,object> record)
        {
            string path=Legacy(record)?legacyDesktop:desktop;
            return path!=null && record!=null && record.ContainsKey("DesktopHash") &&
                File.Exists(path) && Hash(File.ReadAllBytes(path)).Equals(record["DesktopHash"]);
        }
        readonly Registration reg;
        readonly Func<bool> busy;
        const string Owner = "Kiki.PerUser.v1";
        public Installation(string directory, string programs, Registration registration, Func<bool> running, string desktopDirectory=null)
        {
            reg=registration;
            busy=running;
            link=Path.Combine(programs,"Orpuff.lnk");
            legacyLink=Path.Combine(programs,"Kiki.lnk");
            if (Directory.Exists(desktopDirectory)) legacyDesktop=Path.Combine(desktopDirectory,"Kiki.lnk");
            if (Directory.Exists(desktopDirectory)) desktop=Path.Combine(desktopDirectory,"Orpuff.lnk");
            var prior=reg.Read();
            if (prior!=null) {
                if (!prior.ContainsKey("Owner") || !Owner.Equals(prior["Owner"]) ||
                    !prior.ContainsKey("InstallLocation")) throw new IOException("Unknown Orpuff installation record.");
                directory=(string)prior["InstallLocation"];
            }
            SetFolder(directory);
            if(prior!=null) registered=folder;
            DesktopSelected=DesktopOwned(prior);
        }

        public static long Required {
            get {
                var assembly=typeof(Installation).Assembly;
                using(var resource=assembly.GetManifestResourceStream("Orpuff.exe"))
                    return new FileInfo(assembly.Location).Length+resource.Length+1024*1024;
            }
        }

        public static long Available(string path)
        {
            if (String.IsNullOrWhiteSpace(path) || path.Length>205 ||
                !System.Text.RegularExpressions.Regex.IsMatch(path,@"^[a-zA-Z]:\\") ||
                path.IndexOf(':',2)>=0 || path.IndexOfAny(new[]{'*','?','/'})>=0)
                throw new IOException(@"Enter a local folder such as D:\Orpuff (up to 205 characters).");
            string full=Path.GetFullPath(path).TrimEnd('\\');
            if(full.Length<=3 || !full.Equals(path.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))
                throw new IOException("Choose a dedicated folder, not the drive root.");
            var drive=new DriveInfo(full.Substring(0,3));
            if(!drive.IsReady || (drive.DriveType!=DriveType.Fixed && drive.DriveType!=DriveType.Removable))
                throw new IOException("Select an available local drive.");
            return drive.AvailableFreeSpace;
        }

        public void SetFolder(string path)
        {
            Available(path);
            string full=Path.GetFullPath(path).TrimEnd('\\');
            if(String.Equals(full,registered,StringComparison.OrdinalIgnoreCase)) full=registered;
            folder=full;
            app=Path.Combine(folder,"Orpuff.exe");
            setup=Path.Combine(folder,"Setup.exe");
        }

        public bool Enabled { get { return StartupLink.IsOurs(reg.Startup,Legacy(reg.Read())?Path.Combine(registered,"Kiki.exe"):app); } }
        public bool Foreign { get { return reg.Startup != null && !Enabled; } }

        static string Hash(byte[] bytes)
        {
            using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(bytes));
        }

        static void CheckPath(string path)
        {
            try {
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Unexpected link at " + path);
            } catch (FileNotFoundException) {} catch (DirectoryNotFoundException) {}
        }

        string Shortcut(string path, bool create)
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
            try {
                dynamic item = shell.CreateShortcut(path);
                try {
                    if (create) {
                        item.TargetPath = app;
                        item.WorkingDirectory = folder;
                        item.IconLocation = app + ",0";
                        item.Description = "Orpuff";
                        item.Save();
                    }
                    if (!String.IsNullOrEmpty((string)item.Arguments)) return "";
                    return (string)item.TargetPath;
                } finally { Marshal.FinalReleaseComObject(item); }
            } finally { Marshal.FinalReleaseComObject(shell); }
        }

        static void Put(string path, byte[] bytes)
        {
            if (bytes == null) { File.Delete(path); return; }
            string temp = path + "." + Guid.NewGuid().ToString("N");
            try {
                File.WriteAllBytes(temp,bytes);
                if (File.Exists(path)) File.Replace(temp,path,null);
                else File.Move(temp,path);
            } finally { File.Delete(temp); }
        }

        public void Apply(bool remove, bool? startup, string source)
        {
            if (busy()) throw new IOException("Exit Orpuff from the tray before continuing.");
            var prior = reg.Read();
            object previous = reg.Startup;
            string oldFolder=prior==null ? null : (string)prior["InstallLocation"];
            if(!String.Equals(registered,oldFolder,StringComparison.OrdinalIgnoreCase))
                throw new IOException("Installation changed. Reopen setup.");
            bool moving=oldFolder!=null && oldFolder!=folder;
            bool legacy=Legacy(prior);
            string oldApp=Path.Combine(oldFolder ?? folder,legacy?"Kiki.exe":"Orpuff.exe");
            string oldLink=legacy?legacyLink:link;
            if(legacy) {
                CheckPath(oldApp);
                CheckPath(oldLink);
                if(remove || File.Exists(app) || File.Exists(link))
                    throw new IOException("Conflicting Orpuff installation. No files changed.");
            }
            string oldSetup=Path.Combine(oldFolder ?? folder,"Setup.exe");
            if(moving) {
                if(remove) throw new IOException("Uninstall must use the registered location.");
                Available(oldFolder);
                for(string dir=oldFolder;dir!=null;dir=Path.GetDirectoryName(dir)) CheckPath(dir);
                CheckPath(oldApp);
                CheckPath(oldSetup);
                if(Directory.Exists(folder) && Directory.GetFileSystemEntries(folder).Length!=0)
                    throw new IOException("Choose a new or empty folder to move Orpuff.");
            }
            bool ours = StartupLink.IsOurs(previous,oldApp);
            if (!remove && startup == true && previous != null && !ours)
                throw new IOException("Another copy owns the sign-in entry.");
            string version = typeof(Installation).Assembly.GetName().Version.ToString(3);
            for(string dir=folder;dir!=null;dir=Path.GetDirectoryName(dir)) CheckPath(dir);
            if(!remove && Available(folder)<Required) throw new IOException("Insufficient free disk space.");
            bool ownedDesktop=DesktopOwned(prior);
            bool addDesktop=!remove && DesktopSelected;
            if(legacy && ownedDesktop) CheckPath(legacyDesktop);
            if(addDesktop && (desktop==null || ((legacy || !ownedDesktop) && File.Exists(desktop))))
                throw new IOException("Desktop shortcut unavailable or already in use.");
            if(addDesktop || ownedDesktop) CheckPath(desktop);
            if(File.Exists(folder)) throw new IOException("Choose a folder, not a file.");
            CheckPath(Path.GetDirectoryName(folder));
            foreach (string path in new[]{app,setup,link}) CheckPath(path);
            bool existed = Directory.Exists(folder);
            if (prior == null) {
                if (remove || (existed && Directory.GetFileSystemEntries(folder).Length!=0) || File.Exists(link))
                    throw new IOException("Missing installation record or conflicting folder or shortcut. No changes made.");
            } else {
                if (!prior.ContainsKey("Owner") || !Owner.Equals(prior["Owner"]) ||
                    !oldFolder.Equals(prior["InstallLocation"]) ||
                    new Version((string)prior["DisplayVersion"]) > new Version(version))
                    throw new IOException("Different or newer installation detected.");
                if (File.Exists(oldLink) && !oldApp.Equals(Shortcut(oldLink,false),StringComparison.OrdinalIgnoreCase))
                    throw new IOException("The Start Menu shortcut belongs to another app.");
                foreach (string path in new[]{oldApp,oldSetup})
                    if (File.Exists(path) && !Hash(File.ReadAllBytes(path)).Equals(prior[Path.GetFileName(path)+"Hash"]))
                        throw new IOException("Changed file. Check before continuing: " + path);
            }
            var undo = new Stack<Action>();
            try {
                if (!existed) {
                    Directory.CreateDirectory(folder);
                    undo.Push(delegate { Directory.Delete(folder,false); });
                }
                byte[] binary = null, installer = null;
                if (!remove) {
                    using (var input = typeof(Installation).Assembly.GetManifestResourceStream("Orpuff.exe"))
                    using (var output = new MemoryStream()) {
                        input.CopyTo(output);
                        binary = output.ToArray();
                    }
                    installer = File.ReadAllBytes(source);
                }
                Replace(app,binary,undo);
                Replace(setup,installer,undo);
                byte[] shortcut = null;
                if (!remove) {
                    string temp = Path.Combine(Path.GetDirectoryName(link), Guid.NewGuid()+".lnk");
                    try {
                        Shortcut(temp,true);
                        if (!app.Equals(Shortcut(temp,false),StringComparison.OrdinalIgnoreCase))
                            throw new IOException("Cannot verify shortcut.");
                        shortcut = File.ReadAllBytes(temp);
                    } finally { File.Delete(temp); }
                }
                Replace(link,shortcut,undo);
                if(addDesktop || ownedDesktop && !legacy) Replace(desktop,addDesktop ? shortcut : null,undo);
                if(legacy) {
                    if(File.Exists(oldLink)) Replace(oldLink,null,undo);
                    if(ownedDesktop) Replace(legacyDesktop,null,undo);
                    if(!moving && File.Exists(oldApp)) Replace(oldApp,null,undo);
                }
                if ((moving || legacy) && ours || ours && (remove || startup == false) || !remove && startup == true && !ours) {
                    if (!Object.Equals(previous,reg.Startup)) throw new IOException("Startup setting changed. Retry.");
                    reg.Startup = remove || startup == false ? null : StartupLink.Command(app);
                    undo.Push(delegate { reg.Startup = previous; });
                }
                undo.Push(delegate { reg.Write(prior); });
                reg.Write(remove ? null : new Dictionary<string,object> {
                    {"DesktopHash",addDesktop ? Hash(shortcut) : ""},
                    {"KeepFolder",prior==null || moving ? (existed ? 1 : 0) : (prior.ContainsKey("KeepFolder") ? prior["KeepFolder"] : 0)},
                    {"Owner",Owner},{"DisplayName","Orpuff"},{"Publisher","Orpuff"},
                    {"DisplayVersion",version},{"DisplayIcon",StartupLink.Command(app)+",0"},
                    {"InstallLocation",folder},{"UninstallString",StartupLink.Command(setup)+" /uninstall"},
                    {"NoModify",1},{"NoRepair",1},{"Orpuff.exeHash",Hash(binary)},{"Setup.exeHash",Hash(installer)}
                });
                if(moving) {
                    if(File.Exists(oldApp)) Replace(oldApp,null,undo);
                    if(File.Exists(oldSetup)) Replace(oldSetup,null,undo);
                }
                registered=remove ? null : folder;
            } catch (Exception error) {
                var failures = new List<Exception>{error};
                while (undo.Count > 0) {
                    try { undo.Pop()(); } catch (Exception ex) { failures.Add(ex); }
                }
                if (failures.Count > 1) throw new AggregateException("Incomplete rollback. Check installed files.",failures);
                throw;
            }
            if ((remove || moving) && (!prior.ContainsKey("KeepFolder") || !Equals(prior["KeepFolder"],1))) {
                // Never remove a nonempty directory or undo a completed move over cleanup alone.
                try { Directory.Delete(oldFolder,false); }
                catch(IOException) {} catch(UnauthorizedAccessException) {}
            }
        }

        static void Replace(string path, byte[] data, Stack<Action> undo)
        {
            byte[] before = File.Exists(path) ? File.ReadAllBytes(path) : null;
            Put(path,data);
            undo.Push(delegate { Put(path,before); });
        }
    }
}
