// Inspect the real release assembly without calling its entry point or creating a tray context.
using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

class PortableChecks
{
    static void Require(bool ok, string detail)
    {
        if (!ok) throw new Exception(detail);
    }
    [STAThread] static int Main(string[] args)
    {
        try
        {
            var asm = Assembly.LoadFile(args[0]);
            Require(asm.GetName().Name == "RadialWheel" && asm.GetName().Version.ToString() == args[1] + ".0",
                "Assembly name or version");
            Require(asm.GetName().ProcessorArchitecture == ProcessorArchitecture.Amd64,"Expected x64");
            Require(asm.GetType("RadialWheel.ConfigManager").GetProperty("TestDirectory",
                BindingFlags.NonPublic | BindingFlags.Static) == null,"Test code in production build");
            var entry = asm.GetType("RadialWheel.Program");
            Require((bool)entry.GetMethod("EarlierCopyRunning",BindingFlags.NonPublic|BindingFlags.Static)
                .Invoke(null,null),"Startup guard did not see the earlier process");
            using (Icon ico = Icon.ExtractAssociatedIcon(args[0])) Require(ico != null,"App icon");
            var wheel = asm.GetType("RadialWheel.WheelForm");
            using (var f = (Form)Activator.CreateInstance(wheel))
            {
                var c = Activator.CreateInstance(asm.GetType("RadialWheel.WheelConfig"));
                c.GetType().GetMethod("EnsureGroup").Invoke(c,new object[]{"Example"});
                wheel.GetMethod("SetGroups").Invoke(f,new object[]{c.GetType().GetField("Groups").GetValue(c)});
                wheel.GetMethod("SetAnimations").Invoke(f,new object[]{false});
                foreach (string layout in new[]{"Galaxy Burst","Radial Wheel"})
                {
                    wheel.GetMethod("SetLayout").Invoke(f,new object[]{layout});
                    f.Size = layout=="Galaxy Burst" ? new Size(1280,720) : new Size(520,520);
                    using (var bitmap=new Bitmap(f.Width,f.Height))
                    using (var g=Graphics.FromImage(bitmap))
                    {
                        wheel.GetMethod("DrawWheel",BindingFlags.NonPublic|BindingFlags.Instance)
                            .Invoke(f,new object[]{g});
                        Require(bitmap.GetPixel(f.Width/2,f.Height/2).A>0,"No drawing in "+layout);
                    }
                }
                Require(!(bool)wheel.GetField("hotkeyRegistered",BindingFlags.Instance|BindingFlags.NonPublic)
                    .GetValue(f),"Unexpected hotkey registration");
            }
            Console.WriteLine("PASS extracted x64 assembly, prior-instance check and both renderers");
            return 0;
        }
        catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
