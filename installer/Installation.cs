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
        const string Path = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\RadialWheel";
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
                foreach (var pair in values) key.SetValue(pair.Key,pair.Value);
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
        readonly string folder, app, setup, link;
        readonly Registration reg;
        readonly Func<bool> busy;
        const string Owner = "RadialWheel.PerUser.v1";
        public Installation(string directory, string programs, Registration registration, Func<bool> running)
        {
            folder = directory;
            app = Path.Combine(folder,"RadialWheel.exe");
            setup = Path.Combine(folder,"Setup.exe");
            link = Path.Combine(programs,"Radial Wheel.lnk");
            reg = registration;
            busy = running;
        }
        public bool Enabled { get { return StartupLink.IsOurs(reg.Startup,app); } }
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
                        item.Description = "Radial Wheel";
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
            if (busy()) throw new IOException("Exit Radial Wheel from the tray before continuing.");
            var prior = reg.Read();
            object previous = reg.Startup;
            bool ours = StartupLink.IsOurs(previous,app);
            if (!remove && startup == true && previous != null && !ours)
                throw new IOException("Another copy owns the sign-in entry.");
            string version = typeof(Installation).Assembly.GetName().Version.ToString(3);
            CheckPath(folder);
            CheckPath(Path.GetDirectoryName(folder));
            foreach (string path in new[]{app,setup,link}) CheckPath(path);
            bool existed = Directory.Exists(folder);
            if (prior == null) {
                if (remove || existed || File.Exists(link))
                    throw new IOException("Missing installation record or conflicting folder or shortcut. No changes made.");
            } else {
                if (!prior.ContainsKey("Owner") || !Owner.Equals(prior["Owner"]) ||
                    !folder.Equals(prior["InstallLocation"]) ||
                    new Version((string)prior["DisplayVersion"]) > new Version(version))
                    throw new IOException("Different or newer installation detected.");
                if (File.Exists(link) && !app.Equals(Shortcut(link,false),StringComparison.OrdinalIgnoreCase))
                    throw new IOException("The Start Menu shortcut belongs to another app.");
                foreach (string path in new[]{app,setup})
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
                    using (var input = typeof(Installation).Assembly.GetManifestResourceStream("RadialWheel.exe"))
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
                if (ours && (remove || startup == false) || !remove && startup == true && !ours) {
                    if (!Object.Equals(previous,reg.Startup)) throw new IOException("Startup setting changed. Retry.");
                    reg.Startup = ours ? null : StartupLink.Command(app);
                    undo.Push(delegate { reg.Startup = previous; });
                }
                undo.Push(delegate { reg.Write(prior); });
                reg.Write(remove ? null : new Dictionary<string,object> {
                    {"Owner",Owner},{"DisplayName","Radial Wheel"},{"Publisher","Radial Wheel"},
                    {"DisplayVersion",version},{"DisplayIcon",StartupLink.Command(app)+",0"},
                    {"InstallLocation",folder},{"UninstallString",StartupLink.Command(setup)+" /uninstall"},
                    {"NoModify",1},{"NoRepair",1},{"RadialWheel.exeHash",Hash(binary)},{"Setup.exeHash",Hash(installer)}
                });
            } catch (Exception error) {
                var failures = new List<Exception>{error};
                while (undo.Count > 0) {
                    try { undo.Pop()(); } catch (Exception ex) { failures.Add(ex); }
                }
                if (failures.Count > 1) throw new AggregateException("Incomplete rollback. Check installed files.",failures);
                throw;
            }
            if (remove && Directory.GetFileSystemEntries(folder).Length == 0) Directory.Delete(folder,false);
        }

        static void Replace(string path, byte[] data, Stack<Action> undo)
        {
            byte[] before = File.Exists(path) ? File.ReadAllBytes(path) : null;
            Put(path,data);
            undo.Push(delegate { Put(path,before); });
        }
    }
}
