#if DISCOVERY_TESTS
// Copy config.txt into a local burst-fixture folder before running.
// Compile with RadialWheel.cs /define:DISCOVERY_TESTS /main:BurstTests.
using System;
using System.Drawing;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;
using RadialWheel;

class BurstTests : WheelForm
{
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    FieldInfo Field(string name) { return typeof(WheelForm).GetField(name, Flags); }
    object Call(string name, params object[] args)
    {
        return typeof(WheelForm).GetMethod(name, Flags).Invoke(this, args);
    }
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    PointF Sample(double t, int count, bool save)
    {
        double ease = 1 - Math.Pow(Math.Max(0, 1 - t / 0.26), 3);
        Field("shownSeconds").SetValue(this, t);
        Field("shownEase").SetValue(this, ease);
        using (Bitmap b = new Bitmap(Width, Height))
        {
            using (Graphics g = Graphics.FromImage(b)) Call("DrawWheel",g);
            if (save)
                using (Bitmap small = new Bitmap(b,640,360)) small.Save("burst"+(int)(t*1000)+".png");
        }
        var pts = (List<PointF>)Call("GetGalaxyCenters", count, ease);
        for (int i=0; i<count; i++)
            Check((int)Call("IndexAt",Point.Round(pts[i]))==i,"tile hit test "+i+" at "+t);
        return pts[0];
    }
    void Run()
    {
        WheelConfig c = ConfigManager.Load();
        CheckLicense();
        using(var body=RadialWheel.Appearance.Type(10))
        using(var heading=RadialWheel.Appearance.Type(15,FontStyle.Bold))
        using(var medium=RadialWheel.Appearance.Type(10,FontStyle.Bold)) {
            Check(body.Name.StartsWith("Segoe UI") && heading.Name.StartsWith("Segoe UI") &&
                medium.Name.StartsWith("Segoe UI"),"Windows font family");
            Console.WriteLine("PASS fonts "+body.Name+", "+heading.Name+", "+medium.Name);
        }
        var draft=c.Clone();
        string theme=draft.Theme;
        using(var settings=new SettingsForm(draft,false,null,null)) {
            settings.Opacity=0;
            settings.ShowInTaskbar=false;
            settings.Show();
            Check(settings.BackColor.R<50,"dark settings default");
            ((Button)settings.Controls["Appearance"]).PerformClick();
            Check(draft.LightSettings && settings.BackColor.R>220 && draft.Theme==theme,"independent light settings");
            settings.Close();
        }
        ConfigManager.Save(draft);
        Check(ConfigManager.Load().LightSettings,"saved light mode");
        ConfigManager.Save(c);
        Console.WriteLine("PASS settings colors, persistence and unchanged launcher theme");
        SetGroups(c.Groups);
        SetAnimations(false);
        Field("shownSeconds").SetValue(this,1.5);
        Field("shownEase").SetValue(this,1.0);
        foreach(string view in new[]{"Galaxy Burst","Radial Wheel"}) {
            SetLayout(view);
            bool galaxy=view=="Galaxy Burst";
            Size=galaxy?new Size(1280,720):new Size(540,540);
            var colors=new HashSet<int>();
            foreach(string style in new[]{"Orbital Glass","Calm Dark","Neon","Light Clean"}) {
                var copy=c.Clone();
                copy.Theme=style;copy.Layout=view;
                ConfigManager.Save(copy);
                var restored=ConfigManager.Load();
                Check(restored.Theme==style && restored.Layout==view,"saved theme");
                SetTheme(restored.Theme);
                if(galaxy)Check(Field("galaxyBackground").GetValue(this)==null,"obsolete background");
                using(var frame=new Bitmap(Width,Height)) {
                    using(var gfx=Graphics.FromImage(frame)) Call("DrawWheel",gfx);
                    Color sample=frame.GetPixel(Width/2,galaxy?12:18);
                    Check(sample.A>180 && colors.Add(sample.ToArgb()),"distinct "+view+" "+style);
                    Check((sample.GetBrightness()>.7f)==(style=="Light Clean"),"contrast "+style);
                    if(galaxy) {
                        object cached=Field("galaxyBackground").GetValue(this);
                        SetTheme(style);
                        Check(cached!=null && cached==Field("galaxyBackground").GetValue(this),"cache reused");
                    }
                }
                Console.WriteLine("PASS theme save, reload and render: "+view+" / "+style);
            }
        }
        SetTheme(c.Theme);
        ConfigManager.Save(c);
        SetLayout("Galaxy Burst");
        SetAnimations(true);
        int count = Math.Min(10,c.Groups.Count);
        foreach (int width in new[]{1280,1920})
        {
            Size = new Size(width,width*9/16);
            Call("StartGalaxyAnimation",true);
            double blink=(double)Field("nextBlink").GetValue(this);
            Check((double)Call("Blink",blink-0.1)==0 && (double)Call("Blink",blink+0.09)>0.99 &&
                (double)Call("Blink",blink+0.21)==0 && (double)Field("nextBlink").GetValue(this)>blink+3,
                "blink closes, reopens and schedules a pause");
            Console.WriteLine("PASS timed cloud blink and pause");
            PointF first=Sample(0,count,false);
            PointF mid=Sample(0.12,count,width==1280);
            Sample(0.24,count,width==1280);
            Sample(0.539,count,false);
            PointF end=Sample(0.54,count,width==1280);
            Check((int)Call("IndexAt",new Point(Width/2,Height/2-10))==-2,"center hit area");
            Field("hovered").SetValue(this,0);
            Field("cloudPointer").SetValue(this,new Point(Width-1,0));
            using(var bmp=new Bitmap(160,160))
            using(var gfx=Graphics.FromImage(bmp)) {
                Call("DrawCloud",gfx,80f,80f,1f,255,1.0);
                Check((float)Field("gazeX").GetValue(this)>0 && (float)Field("gazeY").GetValue(this)<0,"cloud looks up right");
                Color firstTint=(Color)Field("cloudTint").GetValue(this);
                Field("hovered").SetValue(this,1);
                Field("cloudPointer").SetValue(this,new Point(0,Height));
                Call("DrawCloud",gfx,80f,80f,1f,255,2.0);
                Check((float)Field("gazeX").GetValue(this)<0 && (float)Field("gazeY").GetValue(this)>0,"cloud looks down left");
                Check(firstTint.ToArgb()!=((Color)Field("cloudTint").GetValue(this)).ToArgb(),"group tint changes");
                Field("hovered").SetValue(this,0);
                Field("cloudPointer").SetValue(this,new Point(Width/2,0));
                Call("DrawCloud",gfx,Width/2f,Height/2f,1f,255,3.0);
            }
            Sample(0.8,count,width==1280);
            Field("hovered").SetValue(this,-1);
            Check(first.Y>mid.Y && mid.Y>end.Y && first.Y>Height*0.43,"burst expansion");
            Check(end!=Sample(1.4,count,false),"floating");
            Console.WriteLine("PASS "+Size+" expansion, hit tests and floating");
        }
        SetAnimations(false);
        Check((double)Call("Blink",(double)Field("nextBlink").GetValue(this)+0.09)==0,"no blink with motion off");
        using(var sky=new Bitmap(Width,Height))
        using(var g=Graphics.FromImage(sky)) {
            Call("DrawCloud",g,80f,80f,1f,255,4.0);
            Check((float)Field("gazeX").GetValue(this)==0 && (float)Field("gazeY").GetValue(this)==0 &&
                ((Color)Field("cloudTint").GetValue(this)).ToArgb()==Color.White.ToArgb(),"static cloud and neutral reset");
            Console.WriteLine("PASS pointer gaze, group tint and static cloud");
            g.Clear(Color.Transparent);
            Call("DrawDrift",g,Width/2f,Height/2f,2.0);
            Check(!HasDust(sky),"disabled sky");
            SetAnimations(true);
            Call("DrawDrift",g,Width/2f,Height/2f,2.0);
            Check(HasDust(sky),"animated sky");
            SetAnimations(false);
            Console.WriteLine("PASS atmospheric drift respects animation switch");
        }
        Call("StartGalaxyAnimation",true);
        Check(Sample(0.3,count,false)==Sample(1.4,count,false),"disabled motion");
        Check(!((Timer)Field("galaxyTimer").GetValue(this)).Enabled,"disabled timer");
        Check((double)typeof(WheelForm).GetProperty("BurstTime",Flags).GetValue(this,null)==1,"disabled burst");
        SetAnimations(true);
        Call("StartGalaxyAnimation",false);
        Check(Sample(0,count,false).Y<Height*0.32,"normal navigation transition");
        Check(!(bool)Field("hotkeyRegistered").GetValue(this),"hotkey");
        Console.WriteLine("PASS disabled animation, navigation and no hotkey");
    }
    void CheckLicense()
    {
        Pro.Load();
        using(var bmp=new Bitmap(180,180))
        using(var g=Graphics.FromImage(bmp)) {
            Field("cloudPointer").SetValue(this,new Point(177,5));
            Call("DrawCloud",g,80f,80f,1f,255,1.0);
            Check(!Pro.Active && (float)Field("gazeX").GetValue(this)==0 && (double)Call("Blink",0.09)==0,"free cloud stays still");
        }
        using(var dialog=new Upgrade())
        using(var shot=new Bitmap(dialog.Width,dialog.Height)) {
            dialog.Opacity=0;
            dialog.ShowInTaskbar=false;
            dialog.Show();
            dialog.DrawToBitmap(shot,new Rectangle(Point.Empty,dialog.Size));
            shot.Save("pro-screen.png",System.Drawing.Imaging.ImageFormat.Png);
            dialog.Close();
        }
        string[] fixture=System.IO.File.ReadAllLines("fixture.txt");
        Pro.Fixture(fixture[0]);
        string ticket=fixture[1];
        Check(!Pro.Valid(ticket.Replace("4500","0000")) && !Pro.Valid(ticket+"z") && !Pro.Valid("invalid"),"bad licenses");
        System.IO.File.WriteAllText("activation.orpuff",ticket);
        Check(Pro.Import("activation.orpuff") && Pro.Active,"activation");
        Pro.Fixture(fixture[0]);
        Pro.Load();
        Check(Pro.Active,"offline reload");
        System.IO.File.WriteAllText("activation.orpuff","bad");
        Check(!Pro.Import("activation.orpuff") && Pro.Active,"invalid replacement");
        Console.WriteLine("PASS Free cloud, activation from signed file, offline reload and invalid license protection");
    }
    static bool HasDust(Bitmap sky)
    {
        for(int y=0;y<sky.Height;y+=4)
            for(int x=0;x<sky.Width;x+=4)
                if(sky.GetPixel(x,y).A>0) return true;
        return false;
    }
    [STAThread] static int Main()
    {
        ConfigManager.TestDirectory=System.IO.Path.Combine(Environment.CurrentDirectory,"burst-fixture");
        try { using(var test=new BurstTests()) test.Run(); return 0; }
        catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
#endif
