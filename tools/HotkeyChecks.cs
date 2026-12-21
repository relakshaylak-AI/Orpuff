// Runs against the extracted assembly. No Program.Main, RegisterHotKey or registry calls.
using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

internal static class HotkeyChecks
{
    const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
    static int failures, total;
    static MethodInfo parser;

    static void Check(bool success, string description)
    {
        total++;
        if (!success) { failures++; Console.WriteLine("FAIL " + description); }
    }

    static void Parse(string text, bool valid, uint mask = 0, uint key = 0)
    {
        object[] args = { text, 0u, 0u };
        bool accepted = (bool)parser.Invoke(null, args);
        Check(accepted == valid && (!valid || ((uint)args[1] == mask && (uint)args[2] == key)),
            "input [" + text + "] accepted=" + accepted + " modifiers=" + args[1] + " key=" + args[2]);
    }

    static void Capture(Assembly asm)
    {
        var config = Activator.CreateInstance(asm.GetType("RadialWheel.WheelConfig", true));
        // Save requires at least one app. This in-memory entry is never launched.
        var group = config.GetType().GetMethod("EnsureGroup").Invoke(config, new object[] { "Example" });
        var apps = (System.Collections.IList)group.GetType().GetField("Apps").GetValue(group);
        apps.Add(Activator.CreateInstance(asm.GetType("RadialWheel.AppItem", true), "Example", "ms-settings:"));
        var type = asm.GetType("RadialWheel.SettingsForm", true);
        string received = null;
        bool saved = false;
        Func<string,string> simulate = delegate(string key) { received = key; return null; };
        Action<object,bool> save = delegate(object c, bool startup) {
            saved = !startup && (bool)c.GetType().GetField("HotkeyChosen").GetValue(c)
                && (string)c.GetType().GetField("Hotkey").GetValue(c) == "Alt+Q";
        };
        using (var form = (Form)Activator.CreateInstance(type, config, false, simulate, save))
        {
            var begin = type.GetMethod("StartCapture", Hidden);
            var input = type.GetMethod("OnKeyDown", Hidden);
            var pending = type.GetField("pendingHotkey", Hidden);
            begin.Invoke(form, null);
            input.Invoke(form, new object[]{new KeyEventArgs(Keys.Escape)});
            Check((string)pending.GetValue(form) == "Ctrl+Alt+Space", "cancel capture");
            begin.Invoke(form, null);
            foreach (Keys vk in new[] { Keys.ShiftKey, Keys.LControlKey, Keys.RMenu, Keys.LWin })
            {
                input.Invoke(form, new object[]{new KeyEventArgs(Keys.Control | vk)});
                Check((bool)type.GetField("capturing", Hidden).GetValue(form), "ignore " + vk);
            }
            input.Invoke(form, new object[]{new KeyEventArgs(Keys.Alt | Keys.Q)});
            Check((string)pending.GetValue(form) == "Alt+Q", "capture Alt+Q");
            if ((string)pending.GetValue(form) == "Alt+Q")
            {
                type.GetMethod("Save", Hidden).Invoke(form, null);
                Check(saved && received == "Alt+Q", "save to in-memory callbacks");
            }
        }
    }

    [STAThread] static int Main(string[] args)
    {
        var asm = Assembly.LoadFile(Path.GetFullPath(args[0]));
        parser = asm.GetType("RadialWheel.WheelForm", true).GetMethod("ParseHotkey",
            BindingFlags.Static | BindingFlags.NonPublic);
        Parse("Ctrl+Shift", false);
        Parse("Alt+999", false);
        if (args.Length == 1)
        {
            foreach (var text in new[] { null, "", " ", "Alt", "Shift", "Control", "Ctrl+Alt", "Shift+Win",
                "Alt+Menu", "Ctrl+ShiftKey", "Alt+ControlKey", "Ctrl+LShiftKey", "Alt+RShiftKey",
                "Alt+LControlKey", "Alt+RControlKey", "Win+LMenu","Win+RMenu", "Ctrl+LWin","Ctrl+RWin",
                "Ctrl+16", "Alt+17", "Alt+18", "Alt+91", "Alt+92", "Ctrl+160", "Alt+165",
                "Alt+255", "Ctrl+256", "Shift+-1", "Alt+65536", "Alt+9999999999999999",
                "Alt+00", "None", "Ctrl+KeyCode", "Alt+Modifiers", "Ctrl+A,B", "Alt+NoSuchKey",
                "Bad+Q", "Alt+", "Ctrl++Q" }) Parse(text,false);
            Parse("Alt+Q", true,1,81);
            Parse("Ctrl+Alt+Space",true,3,32);
            Parse("Ctrl+Shift+F11",true,6,122);
            Parse(" Control + aLt + q ",true,3,81);
            Parse("Win+Shift+S",true,12,83);
            Parse("Windows+F24",true,8,135);
            Parse("F8",true,0,119);
            Parse("Alt+0",true,1,48);
            Parse("Ctrl+9",true,2,57);
            Parse("Shift+NumPad1",true,4,97);
            Parse("Alt+81",true,1,81);
            Parse("Alt+Esc",true,1,27);
            Parse("Ctrl+Enter",true,2,13);
            Parse("Shift+Backspace",true,4,8);
            Parse("Alt+OemPlus",true,1,187);
            Capture(asm);
        }
        Console.WriteLine("Hotkey validation and simulated capture: " + (total-failures) + "/" + total);
        return failures;
    }
}
