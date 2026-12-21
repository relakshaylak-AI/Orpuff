using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Reflection;
using System.Windows.Forms;

[assembly:AssemblyTitle("Radial Wheel Setup")]
[assembly:AssemblyProduct("Radial Wheel Setup")]
[assembly:AssemblyCompany("Radial Wheel")]
[assembly:AssemblyVersion("1.4.0.0")]
[assembly:AssemblyInformationalVersion("1.4.0")]

namespace RadialWheel
{
    internal static class Setup
    {
        const string Caption = "Radial Wheel Setup 1.4.0";
        static bool Running()
        {
            var copies = Process.GetProcessesByName("RadialWheel");
            foreach (var p in copies) p.Dispose();
            return copies.Length != 0;
        }
        static bool Confirm(string message)
        {
            return MessageBox.Show(message,Caption,MessageBoxButtons.YesNo,MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }
        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            try {
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                if (local.Length == 0 || !Directory.Exists(programs)) throw new IOException("User profile is unavailable.");
                string folder = Path.Combine(local,@"Programs\Radial Wheel");
                string self = Application.ExecutablePath;
                bool remove = args.Length == 1 && args[0] == "/uninstall";
                if (args.Length != 0 && !remove) return 2;
                if (Path.GetFullPath(Path.GetDirectoryName(self)).Equals(folder,StringComparison.OrdinalIgnoreCase)) {
                    if (!remove) throw new IOException("Run the original setup package from outside the installation folder.");
                    // Release the installed Setup.exe before removing it.
                    string worker = Path.Combine(Path.GetTempPath(),"RadialWheel-Remove-"+Guid.NewGuid()+".exe");
                    File.Copy(self,worker);
                    Process.Start(new ProcessStartInfo(worker,"/uninstall") {
                        WorkingDirectory = Path.GetTempPath(), UseShellExecute = false
                    }).Dispose();
                    return 0;
                }
                var reg = new WindowsRegistration();
                var engine = new Installation(folder,programs,reg,Running);
                bool upgrade = reg.Read() != null;
                bool? startup = null;
                if (remove) {
                    if (!Confirm("Uninstall Radial Wheel for this user?\n\nYour groups, shortcuts and preferences will be kept.")) return 1;
                } else {
                    if (!Confirm((upgrade ? "Update or repair" : "Install") + " Radial Wheel for this user?\n\n" +
                        folder + "\n\nA Start Menu entry will be added. Opening the app uses the same settings as portable copies." +
                        (engine.Foreign ? "\n\nAnother copy's sign-in entry will be left unchanged." : ""))) return 1;
                    if (!engine.Foreign && !engine.Enabled)
                        startup = Confirm("Start Radial Wheel automatically when you sign in?\n\nYou can change this later in the app.") ? (bool?)true : null;
                }
                bool created;
                using (var guard = new Mutex(false,@"Local\RadialWheel.SingleInstance",out created)) {
                    if (!created) throw new IOException("Exit Radial Wheel and any other setup window first.");
                    engine.Apply(remove,startup,self);
                }
                MessageBox.Show(remove ? "Radial Wheel was uninstalled." :
                    "Installation complete. Open Radial Wheel from Start.",Caption);
                return 0;
            } catch (Exception ex) {
                MessageBox.Show(ex.Message,Caption,MessageBoxButtons.OK,MessageBoxIcon.Error);
                return 1;
            }
        }
    }
}
