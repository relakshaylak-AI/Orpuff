using System;
using System.IO;
using System.Drawing;
using System.ComponentModel;
using System.Threading;
using System.Diagnostics;
using System.Reflection;
using System.Windows.Forms;

[assembly:AssemblyTitle("Orpuff Setup")]
[assembly:AssemblyProduct("Orpuff Setup")]
[assembly:AssemblyCompany("Orpuff")]
[assembly:AssemblyVersion("2.1.4.0")]
[assembly:AssemblyInformationalVersion("2.1.4")]

namespace RadialWheel
{
    internal static class Setup
    {
        const string Caption = "Orpuff Setup 2.1.4";
        static bool Running()
        {
            foreach (string name in new[]{"Orpuff","Kiki","RadialWheel"}) {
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
                string folder = Path.Combine(local,@"Programs\Orpuff");
                var reg = new WindowsRegistration();
                var engine = new Installation(folder,programs,reg,Running,
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
                folder=engine.Folder;
                string self = Application.ExecutablePath;
                bool remove = args.Length == 1 && args[0] == "/uninstall";
                if (args.Length != 0 && !remove) return 2;
                if (Path.GetFullPath(Path.GetDirectoryName(self)).Equals(folder,StringComparison.OrdinalIgnoreCase)) {
                    if (!remove) throw new IOException("Run the original setup package from outside the installation folder.");
                    // Release the installed Setup.exe before removing it.
                    string worker = Path.Combine(Path.GetTempPath(),"Orpuff-Remove-"+Guid.NewGuid()+".exe");
                    File.Copy(self,worker);
                    Process.Start(new ProcessStartInfo(worker,"/uninstall") {
                        WorkingDirectory = Path.GetTempPath(), UseShellExecute = false
                    }).Dispose();
                    return 0;
                }


                using (var wizard = new Wizard(folder,remove,reg.Read()!=null,engine,delegate(bool? startup) {
                    bool created;
                    using (var guard = new Mutex(false,@"Local\RadialWheel.SingleInstance",out created)) {
                        if (!created) throw new IOException("Exit any running launcher from the tray and close other setup windows first.");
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
        bool lightMode;
        readonly Button next = new Button(), back = new Button(), cancel = new Button();
        readonly Label title = new Label(), body = new Label(), note = new Label();
        readonly TextBox destination=new TextBox { Name="Destination" };
        readonly Button browse=new Button { Text="Browse...", Name="Browse" };
        readonly Label capacity=new Label { Name="Capacity" };
        readonly CheckBox shortcut=new CheckBox { Name="Desktop", Text="Create a desktop shortcut" };
        readonly Installation install;
        readonly CheckBox startup = new CheckBox();
        readonly ProgressBar progress = new ProgressBar();
        readonly Action<bool?> apply;
        readonly string folder, verb;
        readonly bool remove, foreign, enabled;
        int page;
        public Wizard(string path, bool uninstall, bool upgrade, Installation engine, Action<bool?> operation, Func<string> pickFolder=null)
        {
            folder=engine.Folder;
            install=engine;
            apply=operation;
            remove=uninstall;
            foreign=engine.Foreign;
            enabled=engine.Enabled;
            verb=remove ? "Uninstall" : upgrade ? "Update or repair" : "Install";
            Text="Orpuff Setup";
            Icon=Icon.ExtractAssociatedIcon(typeof(Wizard).Assembly.Location);
            StartPosition=FormStartPosition.CenterScreen;
            FormBorderStyle=FormBorderStyle.FixedDialog;
            MaximizeBox=false;
            Font=Appearance.Type(10);
            BackColor=Color.White;
            ForeColor=Color.FromArgb(27,31,55);
            AutoScaleMode=AutoScaleMode.Dpi;
            AutoScaleDimensions=new SizeF(96,96);
            ClientSize=new Size(620,502);
            var banner=new Panel { BackColor=Color.FromArgb(244,242,255),Height=86,Dock=DockStyle.Top };
            using(var stream=typeof(Wizard).Assembly.GetManifestResourceStream("Orpuff.Header.png"))
            using(var image=Image.FromStream(stream)) {
                var logo=new PictureBox { Image=new Bitmap(image),SizeMode=PictureBoxSizeMode.Zoom,
                    AccessibleName="Orpuff",Bounds=new Rectangle(29,10,198,66) };
                logo.Disposed+=delegate { logo.Image.Dispose(); };
                banner.Controls.Add(logo);
            }
            banner.Controls.Add(new Label {Text="WINDOWS    /    2.1.4",ForeColor=Color.FromArgb(40,30,100),
                TextAlign=ContentAlignment.MiddleRight,Bounds=new Rectangle(224,21,224,44)});
            Controls.Add(banner);
            title.Font=Appearance.Type(17,FontStyle.Bold);
            title.SetBounds(28,106,566,46);
            body.SetBounds(31,162,555,80);
            body.AutoEllipsis=true;
            destination.SetBounds(32,191,435,30);
            destination.Text=folder;
            destination.ReadOnly=remove;
            browse.SetBounds(477,188,110,33);
            browse.Enabled=!destination.ReadOnly;
            browse.Click+=delegate {
                using(var picker=new FolderBrowserDialog()) {
                    picker.Description="Choose an empty Orpuff folder or a parent folder. Setup adds Orpuff under a non-empty folder.";
                    if(Directory.Exists(destination.Text)) picker.SelectedPath=destination.Text;
                    if(pickFolder==null && picker.ShowDialog(this)!=DialogResult.OK) return;
                    try {
                        string chosen=pickFolder==null ? picker.SelectedPath : pickFolder();
                        if(String.IsNullOrEmpty(chosen)) return;
                        if(String.Equals(chosen,folder,StringComparison.OrdinalIgnoreCase)) { destination.Text=folder; return; }
                        if(chosen==Path.GetPathRoot(chosen) ||
                            (!String.Equals(Path.GetFileName(chosen),"Orpuff",StringComparison.OrdinalIgnoreCase) &&
                            Directory.GetFileSystemEntries(chosen).Length>0)) chosen=Path.Combine(chosen,"Orpuff");
                        destination.Text=chosen;
                    } catch(Exception error) { MessageBox.Show(this,error.Message,Text); }
                }
            };
            capacity.SetBounds(32,230,555,48);
            destination.TextChanged+=delegate { RefreshSpace(); };
            shortcut.SetBounds(32,282,555,30);
            shortcut.Enabled=engine.DesktopAvailable;
            shortcut.Checked=engine.DesktopSelected;
            if(!shortcut.Enabled) shortcut.Text+=" (unavailable or already exists)";
            startup.SetBounds(32,314,555,32);
            startup.Text="Start Orpuff when I sign in to Windows";
            startup.Checked=enabled;
            startup.Enabled=!foreign;
            note.SetBounds(31,357,555,60);
            note.ForeColor=Color.FromArgb(79,84,112);
            progress.SetBounds(32,249,550,7);
            progress.Style=ProgressBarStyle.Marquee;
            next.SetBounds(432,437,156,39);
            next.BackColor=Color.FromArgb(83,61,198);
            next.ForeColor=Color.White;
            next.FlatStyle=FlatStyle.Flat;
            back.SetBounds(315,437,105,39);
            back.Text="Back";
            cancel.SetBounds(29,437,105,39);
            cancel.Text="Cancel";
            cancel.DialogResult=DialogResult.Cancel;
            Controls.AddRange(new Control[]{title,body,destination,browse,capacity,shortcut,startup,note,progress,back,cancel,next});
            AcceptButton=next;
            CancelButton=cancel;
            back.Click+=delegate { ShowPage(0); };
            next.Click+=delegate {
                if (page==0) ShowPage(1);
                else if (page==1) RunOperation();
                else if (page==3) DialogResult=DialogResult.OK;
            };
            FormClosing+=delegate(object sender,FormClosingEventArgs e) { if(page==2) e.Cancel=true; };
            Appearance.Attach(this,banner,new Rectangle(466,25,122,36),next,false,
                delegate(bool light) {
                    lightMode=light;
                    note.ForeColor=light ? Color.FromArgb(79,84,112) : Color.FromArgb(182,183,209);
                    RefreshSpace();
                });
            ShowPage(0);
        }

        void RefreshSpace()
        {
            if(page!=1 || remove) return;
            try {
                if(verb=="Update or repair") {
                    next.Text=String.Equals(folder,destination.Text.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)
                        ? verb : "Move and update";
                }
                long available=Installation.Available(destination.Text);
                long required=Installation.Required;
                next.Enabled=available>=required;
                capacity.Text=String.Format("{0:N2} MB required including working space    /    {1:N2} GB available on {2}",
                    required/1048576.0,available/1073741824.0,destination.Text.Substring(0,2));
                if(!next.Enabled) capacity.Text+="\nNot enough space on this drive.";
            } catch(Exception error) {
                next.Enabled=false;
                capacity.Text=error.Message;
            }
            capacity.ForeColor=next.Enabled ? (lightMode ? Color.DarkSlateBlue : Color.FromArgb(196,186,255))
                : (lightMode ? Color.Firebrick : Color.LightPink);
        }

        void ShowPage(int step)
        {
            page=step;
            progress.Visible=step==2;
            destination.Visible=browse.Visible=capacity.Visible=shortcut.Visible=startup.Visible=step==1 && !remove;
            body.Height=step==1 && !remove ? 27 : 80;
            back.Visible=step==1;
            cancel.Visible=step<2;
            next.Enabled=step!=2;
            next.Text=step==0 ? "Next" : step==3 ? "Finish" : verb;
            if(step==0) {
                title.Text=remove ? "Remove Orpuff" : "Welcome to Orpuff";
                body.Text=remove ? "This wizard removes Orpuff and its Start Menu shortcut for your Windows account." :
                    "Keep your apps one shortcut away. Setup adds Orpuff to your Start Menu for this Windows account only.";
                note.Text="Exit any running launcher from the tray before continuing. Your groups, shortcuts and preferences will be kept.";
            } else if(step==1) {
                title.Text=verb+" Orpuff";
                body.Text=remove ? "Remove installed files from" + Environment.NewLine + folder :
                    verb=="Update or repair" ? "Keep this folder or browse to move Orpuff" : "Choose a new or empty installation folder";
                RefreshSpace();
                note.Text=remove ? "Your groups, preferences and personal files will stay on this PC." :
                    foreign ? "Another copy manages sign-in. Its startup entry will stay unchanged." :
                    "You can change this option later in Orpuff settings.";
            } else if(step==2) {
                title.Text=remove ? "Removing Orpuff..." : "Setting up Orpuff...";
                body.Text="Updating files and the Start Menu shortcut.";
                note.Text="";
            } else {
                title.Text=remove ? "Orpuff was removed" : "Orpuff is ready";
                body.Text=remove ? "Your personal settings have been kept." :
                    "Open Orpuff from the Start Menu. Use your saved keyboard shortcut or choose one on first launch.";
                note.Text="Select Finish to close setup.";
            }
            if(next.Enabled) next.Focus();
        }

        void RunOperation()
        {
            try {
                if(!remove) {
                    install.SetFolder(destination.Text);
                    install.DesktopSelected=shortcut.Checked;
                }
            } catch(Exception error) { MessageBox.Show(this,error.Message,Text); return; }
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
