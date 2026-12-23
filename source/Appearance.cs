using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace RadialWheel
{
    internal static class Appearance
    {
        // GDI+ exposes different variable font faces across Windows versions.
        static string Face(string preferred,string fallback)
        {
            using(var probe=new Font(preferred,10f))
                return String.Equals(probe.Name,preferred,StringComparison.OrdinalIgnoreCase) ? preferred : fallback;
        }
        static readonly string Body=Face("Segoe UI Variable Text","Segoe UI");
        static readonly string Heading=Face("Segoe UI Variable Display",Body);
        static readonly string Medium=Face("Segoe UI Variable Text Semibold","Segoe UI Semibold");
        internal static Font Type(float size,FontStyle style=FontStyle.Regular)
        {
            if(size>=13) return new Font(Heading,size,style);
            return new Font(style==FontStyle.Bold ? Medium : Body,size,FontStyle.Regular);
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);

        static void Caption(Form form,bool light)
        {
            if(!form.IsHandleCreated) return;
            int dark=light ? 0 : 1;
            try { DwmSetWindowAttribute(form.Handle,20,ref dark,4); }
            catch(DllNotFoundException) {} catch(EntryPointNotFoundException) {}
        }

        internal static void Attach(Form window,Control bar,Rectangle bounds,Button primary,
            bool light,Action<bool> changed)
        {
            var toggle=new Button {Name="Appearance",Bounds=bounds,AccessibleName="Switch color mode"};
            bar.Controls.Add(toggle);
            Action refresh=delegate {
                window.SuspendLayout();
                try {
                    toggle.Text=light ? "Dark mode" : "Light mode";
                    window.BackColor=light ? Color.FromArgb(247,248,254) : Color.FromArgb(20,21,32);
                    window.ForeColor=light ? Color.FromArgb(32,33,54) : Color.FromArgb(239,239,252);
                    Style(window,light,primary);
                    Caption(window,light);
                    changed(light);
                } finally {window.ResumeLayout(true);}
                window.Invalidate(true);
            };
            window.HandleCreated+=delegate {Caption(window,light);};
            toggle.Click+=delegate {light=!light;refresh();};
            refresh();
        }

        static void Style(Control parent,bool light,Button primary)
        {
            Color card=light ? Color.White : Color.FromArgb(35,37,54);
            foreach(Control c in parent.Controls) {
                c.ForeColor=parent.ForeColor;
                c.BackColor=parent.BackColor;
                var b=c as Button;
                if(b!=null) {
                    b.FlatStyle=FlatStyle.Flat;
                    b.UseVisualStyleBackColor=false;
                    b.FlatAppearance.BorderSize=b==primary ? 0 : 1;
                    b.FlatAppearance.BorderColor=light ? Color.FromArgb(211,215,234) : Color.FromArgb(68,69,93);
                    b.BackColor=b==primary ? Color.FromArgb(91,66,210) : card;
                    if(b==primary) b.ForeColor=Color.White;
                    if(b.Text=="Remove") b.ForeColor=light ? Color.Firebrick : Color.LightPink;
                } else if(c is TextBox || c is ListBox || c is ComboBox) {
                    c.BackColor=card;
                    if(c is ComboBox) ((ComboBox)c).FlatStyle=FlatStyle.Flat;
                } else if(c is Panel) c.BackColor=light ? Color.FromArgb(237,235,254) : Color.FromArgb(30,29,49);
                else if(c is PictureBox) c.BackColor=Color.FromArgb(246,245,255);
                if(c is Panel || c is GroupBox) Style(c,light,primary);
            }
        }
    }
}
