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
        SetGroups(c.Groups);
        SetLayout("Galaxy Burst");
        SetAnimations(true);
        int count = Math.Min(10,c.Groups.Count);
        foreach (int width in new[]{1280,1920})
        {
            Size = new Size(width,width*9/16);
            Call("StartGalaxyAnimation",true);
            PointF first=Sample(0,count,false);
            PointF mid=Sample(0.12,count,width==1280);
            Sample(0.24,count,width==1280);
            Sample(0.539,count,false);
            PointF end=Sample(0.54,count,width==1280);
            Check(first.Y>mid.Y && mid.Y>end.Y && first.Y>Height*0.43,"burst expansion");
            Check(end!=Sample(1.4,count,false),"floating");
            Console.WriteLine("PASS "+Size+" expansion, hit tests and floating");
        }
        SetAnimations(false);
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
    [STAThread] static int Main()
    {
        ConfigManager.TestDirectory=System.IO.Path.Combine(Environment.CurrentDirectory,"burst-fixture");
        try { using(var test=new BurstTests()) test.Run(); return 0; }
        catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
#endif
