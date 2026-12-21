using System;
using System.IO;
using System.Drawing;
using System.ComponentModel;
using System.Threading;
using System.Diagnostics;
using System.Reflection;
using System.Windows.Forms;

[assembly:AssemblyTitle("Kiki Setup")]
[assembly:AssemblyProduct("Kiki Setup")]
[assembly:AssemblyCompany("Kiki")]
[assembly:AssemblyVersion("1.5.0.0")]
[assembly:AssemblyInformationalVersion("1.5.0")]

namespace RadialWheel
{
    internal static class Setup
    {
        const string Caption = "Kiki Setup 1.5.0";
        static bool Running()
        {
            foreach (string name in new[]{"Kiki","RadialWheel"}) {
            var copies = Process.GetProcessesByName(name);
            foreach (var p in copies) p.Dispose();
            if (copies.Length != 0) return true;
            }
            return false;
        }
        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            try {
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                if (local.Length == 0 || !Directory.Exists(programs)) throw new IOException("User profile is unavailable.");
                string folder = Path.Combine(local,@"Programs\Kiki");
                string self = Application.ExecutablePath;
                bool remove = args.Length == 1 && args[0] == "/uninstall";
                if (args.Length != 0 && !remove) return 2;
                if (Path.GetFullPath(Path.GetDirectoryName(self)).Equals(folder,StringComparison.OrdinalIgnoreCase)) {
                    if (!remove) throw new IOException("Run the original setup package from outside the installation folder.");
                    // Release the installed Setup.exe before removing it.
                    string worker = Path.Combine(Path.GetTempPath(),"Kiki-Remove-"+Guid.NewGuid()+".exe");
                    File.Copy(self,worker);
                    Process.Start(new ProcessStartInfo(worker,"/uninstall") {
                        WorkingDirectory = Path.GetTempPath(), UseShellExecute = false
                    }).Dispose();
                    return 0;
                }
                var reg = new WindowsRegistration();
                var engine = new Installation(folder,programs,reg,Running);
                using (var wizard = new Wizard(folder,remove,reg.Read()!=null,engine,delegate(bool? startup) {
                    bool created;
                    using (var guard = new Mutex(false,@"Local\RadialWheel.SingleInstance",out created)) {
                        if (!created) throw new IOException("Exit Kiki or Radial Wheel from the tray and close other setup windows first.");
                        engine.Apply(remove,startup,self);
                    }
                })) return wizard.ShowDialog() == DialogResult.OK ? 0 : 1;
            } catch (Exception ex) {
                MessageBox.Show(ex.Message,Caption,MessageBoxButtons.OK,MessageBoxIcon.Error);
                return 1;
            }
        }
    }

    public sealed class Wizard : Form
    {
        readonly Button next = new Button(), back = new Button(), cancel = new Button();
        readonly Label title = new Label(), body = new Label(), note = new Label();
        readonly CheckBox startup = new CheckBox();
        readonly ProgressBar progress = new ProgressBar();
        readonly Action<bool?> apply;
        readonly string folder, verb;
        readonly bool remove, foreign, enabled;
        int page;
        public Wizard(string path, bool uninstall, bool upgrade, Installation engine, Action<bool?> operation)
        {
            folder=path;
            apply=operation;
            remove=uninstall;
            foreign=engine.Foreign;
            enabled=engine.Enabled;
            verb=remove ? "Uninstall" : upgrade ? "Update or repair" : "Install";
            Text="Kiki Setup";
            Icon=Icon.ExtractAssociatedIcon(typeof(Wizard).Assembly.Location);
            StartPosition=FormStartPosition.CenterScreen;
            FormBorderStyle=FormBorderStyle.FixedDialog;
            MaximizeBox=false;
            Font=new Font("Segoe UI",10);
            BackColor=Color.White;
            ForeColor=Color.FromArgb(27,31,55);
            AutoScaleMode=AutoScaleMode.Dpi;
            AutoScaleDimensions=new SizeF(96,96);
            ClientSize=new Size(620,422);
            var banner=new Panel { BackColor=Color.FromArgb(30,28,67),Height=86,Dock=DockStyle.Top };
            banner.Controls.Add(new PictureBox { Image=Icon.ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom,
                Bounds=new Rectangle(30,21,44,44) });
            banner.Controls.Add(new Label {Text="Kiki",ForeColor=Color.White,Font=new Font("Segoe UI",21,FontStyle.Bold),
                Bounds=new Rectangle(88,18,170,50)});
            banner.Controls.Add(new Label {Text="WINDOWS    /    1.5.0",ForeColor=Color.Lavender,
                TextAlign=ContentAlignment.MiddleRight,Bounds=new Rectangle(390,21,198,44)});
            Controls.Add(banner);
            title.Font=new Font("Segoe UI Semibold",17);
            title.SetBounds(28,106,566,46);
            body.SetBounds(31,162,555,80);
            body.AutoEllipsis=true;
            startup.SetBounds(32,244,555,32);
            startup.Text="Start Kiki when I sign in to Windows";
            startup.Checked=enabled;
            startup.Enabled=!foreign;
            note.SetBounds(31,283,555,60);
            note.ForeColor=Color.FromArgb(79,84,112);
            progress.SetBounds(32,249,550,7);
            progress.Style=ProgressBarStyle.Marquee;
            next.SetBounds(432,357,156,39);
            next.BackColor=Color.FromArgb(83,61,198);
            next.ForeColor=Color.White;
            next.FlatStyle=FlatStyle.Flat;
            back.SetBounds(315,357,105,39);
            back.Text="Back";
            cancel.SetBounds(29,357,105,39);
            cancel.Text="Cancel";
            cancel.DialogResult=DialogResult.Cancel;
            Controls.AddRange(new Control[]{title,body,startup,note,progress,back,cancel,next});
            AcceptButton=next;
            CancelButton=cancel;
            back.Click+=delegate { ShowPage(0); };
            next.Click+=delegate {
                if (page==0) ShowPage(1);
                else if (page==1) RunOperation();
                else if (page==3) DialogResult=DialogResult.OK;
            };
            FormClosing+=delegate(object sender,FormClosingEventArgs e) { if(page==2) e.Cancel=true; };
            ShowPage(0);
        }

        void ShowPage(int step)
        {
            page=step;
            progress.Visible=step==2;
            startup.Visible=step==1 && !remove;
            back.Visible=step==1;
            cancel.Visible=step<2;
            next.Enabled=step!=2;
            next.Text=step==0 ? "Next" : step==3 ? "Finish" : verb;
            if(step==0) {
                title.Text=remove ? "Remove Kiki" : "Welcome to Kiki";
                body.Text=remove ? "This wizard removes Kiki and its Start Menu shortcut for your Windows account." :
                    "Keep your apps one shortcut away. Setup adds Kiki to your Start Menu for this Windows account only.";
                note.Text="Exit Kiki or Radial Wheel from the tray before continuing. Both versions share your groups, shortcuts and preferences.";
            } else if(step==1) {
                title.Text=verb+" Kiki";
                body.Text=(remove ? "Remove installed files from" : "Installation folder for your account") + Environment.NewLine + folder;
                note.Text=remove ? "Your groups, preferences and personal files will stay on this PC." :
                    foreign ? "Another copy manages sign-in. Its startup entry will stay unchanged." :
                    "You can change this option later in Kiki settings.";
            } else if(step==2) {
                title.Text=remove ? "Removing Kiki..." : "Setting up Kiki...";
                body.Text="Updating files and the Start Menu shortcut.";
                note.Text="";
            } else {
                title.Text=remove ? "Kiki was removed" : "Kiki is ready";
                body.Text=remove ? "Your personal settings have been kept." :
                    "Open Kiki from the Start Menu. Use your saved keyboard shortcut or choose one on first launch.";
                note.Text="Select Finish to close setup.";
            }
            if(next.Enabled) next.Focus();
        }

        void RunOperation()
        {
            bool? choice=remove || foreign || enabled==startup.Checked ? (bool?)null : startup.Checked;
            ShowPage(2);
            var worker=new BackgroundWorker();
            worker.DoWork+=delegate {
                Exception error=null;
                var thread=new Thread(new ThreadStart(delegate {
                    try { apply(choice); } catch(Exception e) { error=e; }
                }));
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                thread.Join();
                if(error!=null) throw error;
            };
            worker.RunWorkerCompleted+=delegate(object sender,RunWorkerCompletedEventArgs e) {
                worker.Dispose();
                if(e.Error==null) ShowPage(3);
                else {
                    ShowPage(1);
                    MessageBox.Show(this,e.Error.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);
                }
            };
            worker.RunWorkerAsync();
        }
    }
}