using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Security.Cryptography;

namespace RadialWheel {
    internal static class Pro {
        internal static bool Active {get; private set;}
        internal static string Checkout {get; private set;}
        static string modulus;
        internal static bool CanImport {get{return modulus!=null;}}
        static string FileName {get{return Path.Combine(ConfigManager.ConfigDirectory,"OrpuffPro.orpuff");}}
        internal static void Load() {
            Active=false;
            try {
                Checkout=null;
                using(var offline=typeof(Pro).Assembly.GetManifestResourceStream("Orpuff.LicensePublic"))
                if(offline!=null) {
                    using(var reader=new StreamReader(offline)){
                        var key=reader.ReadToEnd().Trim();
                        if(Convert.FromBase64String(key).Length<256)return;
                        modulus=key;
                    }
                } else
                using(var stream=typeof(Pro).Assembly.GetManifestResourceStream("Orpuff.Merchant"))
                if(stream!=null) using(var reader=new StreamReader(stream)) {
                    string url=reader.ReadLine();
                    string key=reader.ReadLine();
                    if(new Uri(url).Scheme!="https" || Convert.FromBase64String(key).Length<256) return;
                    modulus=key;
                    Checkout=url;
                }
                string saved=File.Exists(FileName)?FileName:Path.Combine(ConfigManager.ConfigDirectory,"KikiPro.kiki"); if(modulus!=null && File.Exists(saved)) Active=Valid(Read(saved));
            } catch(Exception) {Active=false;}
        }
#if DISCOVERY_TESTS
        internal static void Fixture(string key) {modulus=key;Active=false;}
#endif
        static string Read(string file) {
            using(var input=File.OpenRead(file)) {
                if(input.Length>4096) return "";
                using(var r=new StreamReader(input)) return r.ReadToEnd().Trim();
            }
        }
        internal static bool Valid(string ticket) {
            if(modulus==null || ticket.Length>4096) return false;
            string[] parts=ticket.Split('.');
            if(parts.Length!=2 || !Regex.IsMatch(parts[0],@"\A(?:ORPUFF|KIKI)-PRO-INR4500-V1-[0-9a-f]{64}\z")) return false;
            try {
                using(var rsa=new RSACryptoServiceProvider(new CspParameters(24){Flags=CspProviderFlags.CreateEphemeralKey})) {
                    rsa.PersistKeyInCsp=false;
                    rsa.ImportParameters(new RSAParameters {Modulus=Convert.FromBase64String(modulus),Exponent=new byte[]{1,0,1}});
                    return rsa.VerifyData(Encoding.ASCII.GetBytes(parts[0]),"SHA256",Convert.FromBase64String(parts[1]));
                }
            } catch(FormatException){return false;} catch(CryptographicException){return false;}
        }
        internal static bool Import(string file) {
            string ticket=Read(file);
            if(!Valid(ticket)) return false;
            Directory.CreateDirectory(ConfigManager.ConfigDirectory);
            string temp=FileName+"."+Guid.NewGuid().ToString("N");
            try {
                File.WriteAllText(temp,ticket,Encoding.ASCII);
                if(File.Exists(FileName)) File.Replace(temp,FileName,null);
                else File.Move(temp,FileName);
                Active=true;
                return true;
            } finally {if(File.Exists(temp)) File.Delete(temp);}
        }
        internal static void Open(IWin32Window owner) {
            using(var dialog=new Upgrade()) dialog.ShowDialog(owner);
        }
    }

    internal sealed class Upgrade : Form {
        readonly Color gold=Color.FromArgb(255,202,94);
        readonly Color muted=Color.FromArgb(203,200,226);
        readonly Label note;
        Label Line(string text,int y,int height,float size,Color color,bool bold=false) {
            var label=new Label{Text=text,Bounds=new Rectangle(20,y,440,height),BackColor=Color.Transparent,
                ForeColor=color,TextAlign=ContentAlignment.MiddleCenter,
                Font=Appearance.Type(size,bold?FontStyle.Bold:FontStyle.Regular)};
            Controls.Add(label);return label;
        }
        Button ActionButton(string text,int y,bool primary) {
            var b=new Button{Text=text,Bounds=new Rectangle(54,y,372,44),FlatStyle=FlatStyle.Flat,
                Font=Appearance.Type(11,FontStyle.Bold),ForeColor=primary?BackColor:Color.White,
                BackColor=primary?gold:Color.FromArgb(45,40,69),Cursor=Cursors.Hand};
            b.FlatAppearance.BorderSize=0;Controls.Add(b);return b;
        }
        internal Upgrade() {
            Text="Orpuff Pro"; ClientSize=new Size(480,550);DoubleBuffered=true;
            StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedDialog;
            MaximizeBox=MinimizeBox=false;BackColor=Color.FromArgb(22,20,39);
            AutoScaleMode=AutoScaleMode.Dpi;
            Line("Orpuff Pro",146,48,24,Color.White,true);
            Line(Pro.Active?"Activated  ·  Lifetime access":Pro.Checkout==null?"Purchases are paused":"₹45  ·  One-time purchase",195,32,14,gold,true);
            Line("Your cloud follows your cursor, blinks and\\nchanges color as you explore each group.".Replace("\\n","\n"),238,64,11,muted);
            Line("Works offline after activation. No subscription.",302,32,10,Color.White);
            var buy=ActionButton(Pro.Active?"Done":Pro.Checkout==null?"Purchases unavailable":"Pay ₹45 with Razorpay",354,true);
            buy.Enabled=Pro.Active || Pro.Checkout!=null;
            buy.Click+=delegate {
                if(Pro.Active){Close();return;}
                if(Pro.Checkout==null)return;
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Pro.Checkout){UseShellExecute=true}); }
                catch(Exception){note.Text="Could not open your default browser.";}
            };
            var restore=ActionButton("Activate with a license file",407,false);
            restore.Visible=!Pro.Active;
            restore.Enabled=Pro.CanImport;
            restore.Click+=delegate {
                using(var picker=new OpenFileDialog {Filter="Orpuff Pro license|*.orpuff;*.kiki",CheckFileExists=true}) {
                    if(picker.ShowDialog(this)!=DialogResult.OK) return;
                    try {
                        if(!Pro.Import(picker.FileName)){note.Text="This license could not be verified.";return;}
                        MessageBox.Show(this,"Orpuff Pro is active. Keep your license file for reinstalls.","Orpuff Pro");
                        Close();
                    } catch(Exception){note.Text="Could not read or save the license. Check file access.";}
                }
            };
            note=Line(Pro.Active?"Keep your license file private for future reinstalls.":
                Pro.Checkout==null?(Pro.CanImport?"Already have a Pro license? Activate it offline above.":"Purchases are unavailable in this build."):"After payment, download your .orpuff file in the browser, then activate it here.",456,54,10,muted);
            var cancel=ActionButton("Continue with Free",505,false);
            cancel.Height=32;cancel.DialogResult=DialogResult.Cancel;cancel.Visible=!Pro.Active;
            CancelButton=cancel;
        }
        protected override void OnPaintBackground(PaintEventArgs e) {
            base.OnPaintBackground(e);
            Graphics g=e.Graphics;
            var state=g.Save();
            g.SmoothingMode=SmoothingMode.AntiAlias;
            float s=ClientSize.Width/480f;
            g.ScaleTransform(s,s);
            using(var pool=new GraphicsPath()){
                pool.AddEllipse(24,-100,432,365);
                using(var glow=new PathGradientBrush(pool)){
                    glow.CenterColor=Color.FromArgb(107,72,162);
                    glow.SurroundColors=new[]{BackColor};
                    g.FillPath(glow,pool);
                }
            }
            using(var stars=new SolidBrush(gold)){
                for(int i=0;i<24;i++) g.FillEllipse(stars,36+(i*107)%408,15+(i*53)%118,2+i%3,2+i%3);
            }
            g.TranslateTransform(240,94);g.ScaleTransform(2.35f,2.35f);
            using(var rays=new Pen(gold,2.6f))
            using(var ink=new Pen(Color.FromArgb(69,34,119),3))
            using(var path=new GraphicsPath())
            using(var fill=new LinearGradientBrush(new RectangleF(-26,-18,52,35),Color.FromArgb(255,244,177),Color.FromArgb(255,170,41),90f)){
                rays.StartCap=rays.EndCap=ink.StartCap=ink.EndCap=LineCap.Round;
                g.DrawLine(rays,0,-30,0,-23);
                path.AddBezier(-14,16,-28,16,-29,-2,-17,-5);
                path.AddBezier(-17,-5,-17,-14,-8,-20,1,-16);
                path.AddBezier(1,-16,9,-20,18,-14,18,-5);
                path.AddBezier(18,-5,29,-1,27,16,14,16);
                path.CloseFigure();g.FillPath(fill,path);
                for(int i=-1;i<=1;i+=2){
                    g.DrawLine(rays,13*i,-19,17*i,-25);
                    g.DrawLine(rays,20*i,-9,27*i,-12);
                    int x=i*7;g.DrawBezier(ink,x-3,1,x-1,-2,x+1,-2,x+3,1);
                }
                g.DrawBezier(ink,-4,6,-2,9,2,9,4,6);
            }
            g.Restore(state);
        }
    }
}
