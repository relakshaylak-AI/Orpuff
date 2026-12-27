using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("Orpuff")]
[assembly: System.Reflection.AssemblyProduct("Orpuff")]
[assembly: System.Reflection.AssemblyDescription("Radial app launcher for Windows")]
[assembly: System.Reflection.AssemblyCompany("Orpuff")]
[assembly: System.Reflection.AssemblyVersion("2.1.4.0")]
[assembly: System.Reflection.AssemblyFileVersion("2.1.4.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("2.1.4")]

namespace RadialWheel
{
    internal class AppItem
    {
        public string Name;
        public string Path;
        public string Category="";

        public AppItem(string name, string path)
        {
            Name = name;
            Path = path;
        }
    }

    internal class AppGroup
    {
        public string AutoCategory;
        public string Name;
        public List<AppItem> Apps = new List<AppItem>();

        public AppGroup(string name)
        {
            Name = name;
        }
    }

    internal class WheelConfig
    {
        public bool AdaptiveNames;
        public bool LightSettings;
        public AppGroup CategoryGroup(string category)
        {
            return Groups.Find(g=>g.AutoCategory==category) ?? FindGroup(category);
        }
        public string Hotkey = "Ctrl+Alt+Space";
        public bool HotkeyChosen;
        public bool AutoUpdate = true;
        public HashSet<string> Excluded=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> Pinned=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public string Theme = "Orbital Glass";
        public string Layout = "Galaxy Burst";
        public bool Animations = true;
        public List<AppGroup> Groups = new List<AppGroup>();

        public int TotalApps
        {
            get
            {
                int total = 0;
                foreach (AppGroup group in Groups) total += group.Apps.Count;
                return total;
            }
        }

        public AppGroup FindGroup(string name)
        {
            foreach (AppGroup group in Groups)
                if (string.Equals(group.Name, name, StringComparison.OrdinalIgnoreCase))
                    return group;
            return null;
        }

        public AppGroup EnsureGroup(string name)
        {
            AppGroup group = FindGroup(name);
            if (group == null)
            {
                group = new AppGroup(name);
                Groups.Add(group);
            }
            return group;
        }

        public WheelConfig Clone()
        {
            WheelConfig copy = new WheelConfig();
            copy.AdaptiveNames=AdaptiveNames;
            copy.LightSettings=LightSettings;
            copy.Hotkey = Hotkey;
            copy.HotkeyChosen = HotkeyChosen;
            copy.AutoUpdate = AutoUpdate;
            copy.Excluded.UnionWith(Excluded);
            copy.Pinned.UnionWith(Pinned);
            copy.Theme = Theme;
            copy.Layout = Layout;
            copy.Animations = Animations;
            foreach (AppGroup group in Groups)
            {
                AppGroup groupCopy = new AppGroup(group.Name);
                groupCopy.AutoCategory=group.AutoCategory;
                foreach (AppItem app in group.Apps)
                    groupCopy.Apps.Add(new AppItem(app.Name, app.Path));
                copy.Groups.Add(groupCopy);
            }
            return copy;
        }
    }

    internal static partial class ConfigManager
    {
        public static readonly string[] GroupOrder = new string[]
        {
            "3D & Animation",
            "Video & Photo",
            "Web",
            "Code",
            "AI",
            "Music & Media",
            "Chat",
            "Games",
            "Game_Launchers",
            "Office & Work",
            "Windows Tools",
            "Files & System",
            "My Apps"
        };

        #if DISCOVERY_TESTS
        internal static string TestDirectory { get; set; }
        internal static List<AppItem> TestPackages = new List<AppItem>();
#endif
        public static string ConfigDirectory
        {
            get
            {
#if DISCOVERY_TESTS
                if (TestDirectory == null) throw new InvalidOperationException("Test directory required");
                return TestDirectory;
#else
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "RadialWheel");
#endif
            }
        }

        public static string ConfigPath
        {
            get { return Path.Combine(ConfigDirectory, "config.txt"); }
        }

        public static WheelConfig LoadOrCreate(out bool created)
        {
            created = false;
            if (!File.Exists(ConfigPath))
            {
                WheelConfig fresh = new WheelConfig { AdaptiveNames=true };
                #if !DISCOVERY_TESTS
                QuickDialogs.Choose(fresh,true);
                #endif
                List<string> first;
                if(fresh.AutoUpdate) Rescan(fresh,out first,false);
                SortGroups(fresh.Groups);
                Save(fresh);
                created = true;
                return fresh;
            }
            return Load();
        }

        public static WheelConfig Load()
        {
            WheelConfig config = new WheelConfig();
            if (!File.Exists(ConfigPath))
            {
                config.Groups = DetectGroups();
                return config;
            }

            bool migratedFlatApps = false;
            string[] lines = File.ReadAllLines(ConfigPath, Encoding.UTF8);
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;

                if(line=="LightSettings=1") config.LightSettings=true;
                else if(line=="AdaptiveNames=1") config.AdaptiveNames=true;
                else if(line.StartsWith("AutoCategory=")) {
                    string[] pair=line.Substring(13).Split('|');
                    if(pair.Length==2 && config.FindGroup(pair[0])!=null && Array.IndexOf(Interests,pair[1])>=0)
                        config.FindGroup(pair[0]).AutoCategory=pair[1];
                }
                else if (line.StartsWith("Exclude=")) config.Excluded.Add(line.Substring(8));
                else if (line.StartsWith("Pinned=")) config.Pinned.Add(line.Substring(7));
                else if (line.StartsWith("Hotkey=", StringComparison.OrdinalIgnoreCase))
                {
                    string value = line.Substring(7).Trim();
                    if (value.Length > 0) config.Hotkey = value;
                }
                else if (line.StartsWith("HotkeyChosen=", StringComparison.OrdinalIgnoreCase))
                {
                    string value = line.Substring(13).Trim();
                    config.HotkeyChosen = value == "1" ||
                        string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
                }
                else if (line.StartsWith("AutoUpdate=", StringComparison.OrdinalIgnoreCase))
                {
                    string value = line.Substring(11).Trim();
                    config.AutoUpdate = !(value == "0" ||
                        string.Equals(value, "false", StringComparison.OrdinalIgnoreCase));
                }
                else if (line.StartsWith("Theme=", StringComparison.OrdinalIgnoreCase))
                {
                    string value = line.Substring(6).Trim();
                    if (value.Length > 0) config.Theme = value;
                }
                else if (line.StartsWith("Layout=", StringComparison.OrdinalIgnoreCase))
                {
                    string value = line.Substring(7).Trim();
                    if (value.Length > 0) config.Layout = value;
                }
                else if (line.StartsWith("Animations=", StringComparison.OrdinalIgnoreCase))
                {
                    string value = line.Substring(11).Trim();
                    config.Animations = !(value == "0" ||
                        string.Equals(value, "false", StringComparison.OrdinalIgnoreCase));
                }
                else if (line.StartsWith("Group=", StringComparison.OrdinalIgnoreCase))
                {
                    string name = line.Substring(6).Trim();
                    if (name.Length > 0) config.EnsureGroup(name);
                }
                else if (line.StartsWith("App=", StringComparison.OrdinalIgnoreCase))
                {
                    string value = line.Substring(4);
                    string[] parts = value.Split('|');
                    string groupName, appName, path;
                    if (parts.Length >= 3)
                    {
                        groupName = parts[0].Trim();
                        appName = parts[1].Trim();
                        path = string.Join("|", parts, 2, parts.Length - 2).Trim();
                    }
                    else if (parts.Length == 2)
                    {
                        // v0.1 flat format: put the app in a group by type.
                        appName = parts[0].Trim();
                        path = parts[1].Trim();
                        groupName = Categorize(appName);
                        migratedFlatApps = true;
                    }
                    else
                    {
                        continue;
                    }

                    if (groupName.Length == 0 || appName.Length == 0 || path.Length == 0)
                        continue;
                    AppGroup group = config.EnsureGroup(groupName);
                    group.Apps.Add(new AppItem(appName, path));
                }
            }

            if (migratedFlatApps) SortGroups(config.Groups);
            // An intentionally empty wheel stays empty until discovery or manual additions.
            return config;
        }

        public static void Save(WheelConfig config)
        {
            Directory.CreateDirectory(ConfigDirectory);
            StringBuilder text = new StringBuilder();
            text.AppendLine("# Orpuff settings");
            if(config.AdaptiveNames) text.AppendLine("AdaptiveNames=1");
            if(config.LightSettings) text.AppendLine("LightSettings=1");
            text.AppendLine("# Easier: right-click the tray icon and choose Settings.");
            text.AppendLine("# Hotkey examples: Ctrl+Alt+Space, F8, Ctrl+Shift+Space");
            text.AppendLine("# Apps are grouped by type: App=Group|Name|C:\\Path\\To\\App.exe");
            text.AppendLine();
            foreach(string item in config.Excluded) text.AppendLine("Exclude="+item);
            foreach(string item in config.Pinned) text.AppendLine("Pinned="+item);
            text.AppendLine("Hotkey=" + config.Hotkey);
            text.AppendLine("HotkeyChosen=" + (config.HotkeyChosen ? "1" : "0"));
            text.AppendLine("AutoUpdate=" + (config.AutoUpdate ? "1" : "0"));
            text.AppendLine("Theme=" + config.Theme);
            text.AppendLine("Layout=" + config.Layout);
            text.AppendLine("Animations=" + (config.Animations ? "1" : "0"));
            foreach (AppGroup group in config.Groups)
            {
                text.AppendLine();
                text.AppendLine("Group=" + group.Name);
                if(group.AutoCategory!=null) text.AppendLine("AutoCategory="+group.Name+"|"+group.AutoCategory);
                foreach (AppItem app in group.Apps)
                    text.AppendLine("App=" + group.Name + "|" + app.Name + "|" + app.Path);
            }
            string temp = Path.Combine(ConfigDirectory, Path.GetRandomFileName());
            try
            {
                File.WriteAllText(temp, text.ToString(), Encoding.UTF8);
                if (File.Exists(ConfigPath)) File.Replace(temp, ConfigPath, null);
                else File.Move(temp, ConfigPath);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        // Match whole client names, never a publisher substring in a game's title.
        private static string LauncherId(string name)
        {
            switch (Regex.Replace(NameKey(name), @"[\s._-]", ""))
            {
                case "steam": case "steamclient": return "steam";
                case "riotclient": case "riotclientservices": return "riot";
                case "epicgames": case "epicgameslauncher": return "epic";
                case "xbox": case "xboxapp": case "microsoftxbox": return "xbox";
                case "eaapp": case "eadesktop": case "ealauncher": return "ea";
                case "origin": return "origin";
                case "battlenet": case "blizzardbattlenet": case "battlenetlauncher": return "bnet";
                case "ubisoftconnect": case "ubisoftgamelauncher": case "uplay": return "ubisoft";
                case "goggalaxy": case "galaxyclient": return "gog";
                case "rockstargameslauncher": return "rockstar";
                case "minecraftlauncher": return "minecraft";
                default: return null;
            }
        }

        // Keep the original .lnk for launching. Only the comparison key is normalized.
        private static string GamingKey(string name, string target)
        {
            string[] parts = target.Split(new char[] {'|'}, 2);
            string file = parts[0];
            string args = parts.Length == 2 ? parts[1].ToLowerInvariant() : "";
            if (file.Contains(@"\microsoft.xboxgamingoverlay_")) return "tool:gamebar";
            if (file.Contains(@"\microsoft.gamingapp_")) return "launcher:xbox";
            string client = file.EndsWith(".exe") ?
                LauncherId(Path.GetFileNameWithoutExtension(file)) : null;
            if (client == null) client = LauncherId(name);
            if (client == "riot")
            {
                Match product = Regex.Match(args, @"--launch-product[=\s]+[""']?([\w.-]+)");
                if (product.Success)
                {
                    Match patch = Regex.Match(args, @"--launch-patchline[=\s]+[""']?([\w.-]+)");
                    return "game:riot:" + product.Groups[1].Value + ":" +
                        (patch.Success ? patch.Groups[1].Value : "live");
                }
            }
            if (client == "steam" || file.StartsWith("steam://"))
            {
                Match id = Regex.Match(file.StartsWith("steam://") ? file : args,
                    @"(?:-applaunch\s+|steam://(?:run|rungameid)/)(\d+)");
                if (id.Success) return "game:steam:" + id.Groups[1].Value;
            }
            if (client != null && Regex.IsMatch(args,
                @"(?:-launchgame\b|--exec[=\s]|-gameid\b|/gameid=|com\.epicgames\.launcher://apps/|uplay://launch/|origin2?://game/|--launch-product[=\s])"))
                return "game:" + client + ":" + args;
            if (client != null) return "launcher:" + client;
            if (file.Contains(@"\steamapps\common\")) return "game:" + target;
            return null;
        }

        // Match complete product names. A word like "office" in a utility name
        // or the name of its parent folder is not reliable evidence.
        public static string Categorize(string appName)
        {
            if(Products==null) RefreshCatalog();
            string name=NameKey(appName);
            if(LauncherId(name)!=null) return "Game_Launchers";
            string group;
            if(Products.TryGetValue(name,out group)) return group;
            name=Regex.Replace(name,@"^(?:adobe|microsoft|autodesk|jetbrains|mozilla|wondershare)\s+","");
            name=Regex.Replace(name,@"(?:\s+(?:community(?: edition)?|professional(?: edition)?|ultimate|enterprise|edition|cc|v?\d+(?:\.\d+)*|lts|x64|x86|64-bit|32-bit|\(user\)|\(system\)|- insiders))+$","");
            if(Products.TryGetValue(name,out group)) return group;
            return "My Apps";
        }

        private static bool ContainsAny(string text, params string[] needles)
        {
            foreach (string needle in needles)
                if (text.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0 &&
                    Regex.IsMatch(text, @"(?<![\p{L}\p{N}])" + Regex.Escape(needle) +
                        @"(?![\p{L}\p{N}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                    return true;
            return false;
        }

        private static void SortGroups(List<AppGroup> groups)
        {
            groups.Sort(delegate(AppGroup a, AppGroup b)
            {
                return GroupRank(a.Name).CompareTo(GroupRank(b.Name));
            });
        }

        private static int GroupRank(string name)
        {
            for (int i = 0; i < GroupOrder.Length; i++)
                if (string.Equals(GroupOrder[i], name, StringComparison.OrdinalIgnoreCase))
                    return i;
            return GroupOrder.Length;
        }

        private class Candidate
        {
            public string Group;
            public string Name;
            public string[] Paths;
            public string[] Shortcuts;
            public string Fallback;

            public Candidate(string group, string name, string[] paths, string[] shortcuts)
            {
                Group = group;
                Name = name;
                Paths = paths;
                Shortcuts = shortcuts;
            }

            public Candidate(string group, string name, string[] paths,
                string[] shortcuts, string fallback)
            {
                Group = group;
                Name = name;
                Paths = paths;
                Shortcuts = shortcuts;
                Fallback = fallback;
            }
        }

        private static Candidate C(string group, string name,
            string[] paths, string[] shortcuts)
        {
            return new Candidate(group, name, paths, shortcuts);
        }

        private static Candidate CF(string group, string name,
            string[] paths, string[] shortcuts, string fallback)
        {
            return new Candidate(group, name, paths, shortcuts, fallback);
        }

        private static List<Candidate> GetCandidates()
        {
            List<Candidate> candidates = new List<Candidate>();

            // 3D & Animation
            candidates.Add(C("3D & Animation", "Blender",
                new string[] { @"%ProgramFiles%\Blender Foundation\Blender*\blender.exe" },
                new string[] { "Blender" }));
            candidates.Add(C("3D & Animation", "Maya",
                new string[] { @"%ProgramFiles%\Autodesk\Maya*\bin\maya.exe" },
                new string[] { "Autodesk Maya", "Maya" }));
            candidates.Add(C("3D & Animation", "Cinema 4D",
                new string[] { @"%ProgramFiles%\Maxon Cinema 4D*\Cinema 4D.exe",
                               @"%ProgramFiles%\Maxon\Cinema 4D*\Cinema 4D.exe" },
                new string[] { "Cinema 4D" }));
            candidates.Add(C("3D & Animation", "Houdini",
                new string[] { @"%ProgramFiles%\Side Effects Software\Houdini*\bin\houdini.exe" },
                new string[] { "Houdini" }));
            candidates.Add(C("3D & Animation", "ZBrush",
                new string[] { @"%ProgramFiles%\Pixologic\ZBrush*\ZBrush.exe",
                               @"%ProgramFiles%\Maxon\ZBrush*\ZBrush.exe" },
                new string[] { "ZBrush" }));
            candidates.Add(C("3D & Animation", "Unreal Engine",
                new string[] { @"%ProgramFiles%\Epic Games\UE_*\Engine\Binaries\Win64\UnrealEditor.exe" },
                new string[] { "Unreal Engine" }));
            candidates.Add(C("3D & Animation", "Unity",
                new string[] { @"%ProgramFiles%\Unity\Hub\Editor\*\Editor\Unity.exe" },
                new string[] { "Unity Hub", "Unity" }));

            // Video & Photo
            candidates.Add(C("Video & Photo", "After Effects",
                new string[] { @"%ProgramFiles%\Adobe\Adobe After Effects *\Support Files\AfterFX.exe" },
                new string[] { "Adobe After Effects" }));
            candidates.Add(C("Video & Photo", "Premiere Pro",
                new string[] { @"%ProgramFiles%\Adobe\Adobe Premiere Pro *\Adobe Premiere Pro.exe" },
                new string[] { "Adobe Premiere Pro" }));
            candidates.Add(C("Video & Photo", "Photoshop",
                new string[] { @"%ProgramFiles%\Adobe\Adobe Photoshop *\Photoshop.exe" },
                new string[] { "Adobe Photoshop" }));
            candidates.Add(C("Video & Photo", "Illustrator",
                new string[] { @"%ProgramFiles%\Adobe\Adobe Illustrator *\Support Files\Contents\Windows\Illustrator.exe" },
                new string[] { "Adobe Illustrator" }));
            candidates.Add(C("Video & Photo", "DaVinci Resolve",
                new string[] { @"%ProgramFiles%\Blackmagic Design\DaVinci Resolve\Resolve.exe" },
                new string[] { "DaVinci Resolve" }));
            candidates.Add(C("Video & Photo", "OBS Studio",
                new string[] { @"%ProgramFiles%\obs-studio\bin\64bit\obs64.exe" },
                new string[] { "OBS Studio" }));
            candidates.Add(C("Video & Photo", "CapCut",
                new string[] { @"%LocalAppData%\CapCut\Apps\*\CapCut.exe" },
                new string[] { "CapCut" }));

            // Web
            candidates.Add(C("Web", "Chrome",
                new string[] { @"%ProgramFiles%\Google\Chrome\Application\chrome.exe",
                               @"%ProgramFiles(x86)%\Google\Chrome\Application\chrome.exe",
                               @"%LocalAppData%\Google\Chrome\Application\chrome.exe" },
                new string[] { "Google Chrome" }));
            candidates.Add(C("Web", "Edge",
                new string[] { @"%ProgramFiles(x86)%\Microsoft\Edge\Application\msedge.exe",
                               @"%ProgramFiles%\Microsoft\Edge\Application\msedge.exe" },
                new string[] { "Microsoft Edge" }));
            candidates.Add(C("Web", "Firefox",
                new string[] { @"%ProgramFiles%\Mozilla Firefox\firefox.exe" },
                new string[] { "Firefox" }));
            candidates.Add(C("Web", "Brave",
                new string[] { @"%ProgramFiles%\BraveSoftware\Brave-Browser\Application\brave.exe",
                               @"%LocalAppData%\BraveSoftware\Brave-Browser\Application\brave.exe" },
                new string[] { "Brave" }));

            // Code
            candidates.Add(C("AI","LM Studio",new string[] {
                @"%LocalAppData%\Programs\LM Studio\LM Studio.exe" },new string[]{"LM Studio"}));
            candidates.Add(C("AI","ChatGPT",new string[0],new string[]{"Chat GPT","OpenAI ChatGPT","ChatGPT Desktop"}));
            candidates.Add(C("AI","Claude",new string[0],new string[]{"Anthropic Claude","Claude Desktop"}));
            candidates.Add(C("AI","Codex",new string[0],new string[]{"OpenAI Codex"}));
            candidates.Add(C("AI","Gemini",new string[0],new string[]{"Google Gemini"}));
            candidates.Add(C("AI","Copilot",new string[0],new string[]{"Microsoft Copilot"}));
            candidates.Add(C("AI","Perplexity",new string[0],new string[]{"Perplexity AI"}));
            candidates.Add(C("Code", "VS Code",
                new string[] { @"%LocalAppData%\Programs\Microsoft VS Code\Code.exe",
                               @"%ProgramFiles%\Microsoft VS Code\Code.exe" },
                new string[] { "Visual Studio Code","VSCode","Visual Studio Code (User)" }));
            candidates.Add(C("Code", "Cursor",
                new string[] { @"%LocalAppData%\Programs\cursor\Cursor.exe" },
                new string[] { "Cursor" }));
            candidates.Add(C("Code", "Visual Studio",
                new string[] { @"%ProgramFiles%\Microsoft Visual Studio\*\*\Common7\IDE\devenv.exe" },
                new string[] { "Visual Studio" }));
            candidates.Add(C("Code", "Terminal",
                new string[] { @"%LocalAppData%\Microsoft\WindowsApps\wt.exe" },
                new string[] { "Windows Terminal" }));
            candidates.Add(C("Code", "GitHub Desktop",
                new string[] { @"%LocalAppData%\GitHubDesktop\GitHubDesktop.exe" },
                new string[] { "GitHub Desktop" }));

            // Music & Media
            candidates.Add(C("Music & Media", "Spotify",
                new string[] { @"%LocalAppData%\Spotify\Spotify.exe",
                               @"%ProgramFiles%\Spotify\Spotify.exe" },
                new string[] { "Spotify" }));
            candidates.Add(C("Music & Media", "VLC",
                new string[] { @"%ProgramFiles%\VideoLAN\VLC\vlc.exe",
                               @"%ProgramFiles(x86)%\VideoLAN\VLC\vlc.exe" },
                new string[] { "VLC media player", "VLC" }));
            candidates.Add(C("Music & Media", "iTunes",
                new string[] { @"%ProgramFiles%\iTunes\iTunes.exe" },
                new string[] { "iTunes" }));

            // Chat
            candidates.Add(C("Chat", "Discord",
                new string[0],
                new string[] { "Discord" }));
            candidates.Add(C("Chat", "WhatsApp",
                new string[0],
                new string[] { "WhatsApp" }));
            candidates.Add(C("Chat", "Telegram",
                new string[] { @"%AppData%\Telegram Desktop\Telegram.exe" },
                new string[] { "Telegram" }));
            candidates.Add(C("Chat", "Slack",
                new string[] { @"%LocalAppData%\slack\slack.exe" },
                new string[] { "Slack" }));
            candidates.Add(C("Chat", "Teams",
                new string[0],
                new string[] { "Microsoft Teams", "Teams" }));
            candidates.Add(C("Chat", "Zoom",
                new string[] { @"%AppData%\Zoom\bin\Zoom.exe" },
                new string[] { "Zoom" }));

            // Game clients are separate from shortcuts that launch a title.
            candidates.Add(C("Game_Launchers", "Steam",
                new string[] { @"%ProgramFiles(x86)%\Steam\steam.exe",
                               @"%ProgramFiles%\Steam\steam.exe" },
                new string[] { "Steam" }));
            candidates.Add(C("Game_Launchers", "Epic Games",
                new string[] { @"%ProgramFiles(x86)%\Epic Games\Launcher\Portal\Binaries\Win64\EpicGamesLauncher.exe" },
                new string[] { "Epic Games Launcher" }));
            candidates.Add(C("Game_Launchers", "Xbox",
                new string[0],
                new string[] { "Xbox" }));
            candidates.Add(C("Game_Launchers", "EA app",
                new string[] { @"%ProgramFiles%\Electronic Arts\EA Desktop\EA Desktop\EALauncher.exe" },
                new string[] { "EA app" }));
            candidates.Add(C("Game_Launchers", "Riot Client",
                new string[] { @"%SystemDrive%\Riot Games\Riot Client\RiotClientServices.exe" },
                new string[] { "Riot Client", "RiotClient" }));
            candidates.Add(C("Game_Launchers", "Battle.net",
                new string[] { @"%ProgramFiles(x86)%\Battle.net\Battle.net.exe" },
                new string[] { "Battle.net" }));

            // Office & Work
            candidates.Add(C("Office & Work", "Word",
                new string[] { @"%ProgramFiles%\Microsoft Office\root\Office16\WINWORD.EXE",
                               @"%ProgramFiles(x86)%\Microsoft Office\root\Office16\WINWORD.EXE" },
                new string[] { "Word" }));
            candidates.Add(C("Office & Work", "Excel",
                new string[] { @"%ProgramFiles%\Microsoft Office\root\Office16\EXCEL.EXE",
                               @"%ProgramFiles(x86)%\Microsoft Office\root\Office16\EXCEL.EXE" },
                new string[] { "Excel" }));
            candidates.Add(C("Office & Work", "PowerPoint",
                new string[] { @"%ProgramFiles%\Microsoft Office\root\Office16\POWERPNT.EXE",
                               @"%ProgramFiles(x86)%\Microsoft Office\root\Office16\POWERPNT.EXE" },
                new string[] { "PowerPoint" }));
            candidates.Add(C("Office & Work", "Outlook",
                new string[] { @"%ProgramFiles%\Microsoft Office\root\Office16\OUTLOOK.EXE",
                               @"%ProgramFiles(x86)%\Microsoft Office\root\Office16\OUTLOOK.EXE" },
                new string[] { "Outlook" }));
            candidates.Add(C("Office & Work", "OneNote",
                new string[] { @"%ProgramFiles%\Microsoft Office\root\Office16\ONENOTE.EXE" },
                new string[] { "OneNote" }));
            candidates.Add(C("Office & Work", "Notion",
                new string[] { @"%LocalAppData%\Programs\Notion\Notion.exe" },
                new string[] { "Notion" }));
            candidates.Add(C("Office & Work", "Obsidian",
                new string[] { @"%LocalAppData%\Programs\Obsidian\Obsidian.exe" },
                new string[] { "Obsidian" }));

            // Windows Tools - built-in Windows apps in their own group
            candidates.Add(CF("Windows Tools", "Snipping Tool",
                new string[] { @"%WINDIR%\System32\SnippingTool.exe" },
                new string[] { "Snipping Tool" },
                @"shell:AppsFolder\Microsoft.ScreenSketch_8wekyb3d8bbwe!App"));
            candidates.Add(CF("Windows Tools", "Paint",
                new string[] { @"%WINDIR%\System32\mspaint.exe" },
                new string[] { "Paint" },
                @"shell:AppsFolder\Microsoft.Paint_8wekyb3d8bbwe!App"));
            candidates.Add(CF("Windows Tools", "Photos",
                new string[0],
                new string[] { "Photos" },
                @"shell:AppsFolder\Microsoft.Windows.Photos_8wekyb3d8bbwe!App"));
            candidates.Add(CF("Windows Tools", "Clock",
                new string[0],
                new string[] { "Clock", "Windows Clock" },
                @"shell:AppsFolder\Microsoft.WindowsAlarms_8wekyb3d8bbwe!App"));
            candidates.Add(CF("Windows Tools", "Weather",
                new string[0],
                new string[] { "Weather", "MSN Weather" },
                @"shell:AppsFolder\Microsoft.BingWeather_8wekyb3d8bbwe!App"));
            candidates.Add(CF("Windows Tools", "Microsoft Store",
                new string[0],
                new string[] { "Microsoft Store" },
                @"shell:AppsFolder\Microsoft.WindowsStore_8wekyb3d8bbwe!App"));
            candidates.Add(CF("Windows Tools", "Media Player",
                new string[] { @"%ProgramFiles%\Windows Media Player\wmplayer.exe",
                               @"%ProgramFiles(x86)%\Windows Media Player\wmplayer.exe" },
                new string[] { "Windows Media Player", "Media Player" },
                @"shell:AppsFolder\Microsoft.ZuneMusic_8wekyb3d8bbwe!App"));
            candidates.Add(CF("Windows Tools", "Sound Recorder",
                new string[0],
                new string[] { "Sound Recorder", "Voice Recorder" },
                @"shell:AppsFolder\Microsoft.WindowsSoundRecorder_8wekyb3d8bbwe!App"));

            // Files & System
            candidates.Add(C("Files & System", "File Explorer",
                new string[] { @"%WINDIR%\explorer.exe" },
                new string[] { "File Explorer" }));
            candidates.Add(C("Files & System", "Notepad",
                new string[] { @"%WINDIR%\System32\notepad.exe", @"%WINDIR%\notepad.exe" },
                new string[] { "Notepad" }));
            candidates.Add(C("Files & System", "Task Manager",
                new string[] { @"%WINDIR%\System32\Taskmgr.exe" },
                new string[] { "Task Manager" }));
            candidates.Add(C("Files & System", "Calculator",
                new string[] { @"%WINDIR%\System32\calc.exe" },
                new string[] { "Calculator" }));

            return candidates;
        }

        private static List<AppGroup> DetectGroups()
        {
            WheelConfig config = new WheelConfig();
            List<string> added;
            Rescan(config, out added, true);

            SortGroups(config.Groups);
            return config.Groups;
        }

        private static string RemovedAppsPath
        {
            get { return Path.Combine(ConfigDirectory, "removed-apps.txt"); }
        }

        private static string NormalizePath(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            return Environment.ExpandEnvironmentVariables(path).Trim()
                .ToLowerInvariant();
        }

        private static HashSet<string> LoadPathSet(string file)
        {
            HashSet<string> set = new HashSet<string>();
            try
            {
                if (File.Exists(file))
                    foreach (string line in File.ReadAllLines(file, Encoding.UTF8))
                        if (line.Trim().Length > 0) set.Add(line.Trim());
            }
            catch
            {
                // A damaged state file should not stop the wheel.
            }
            return set;
        }

        private static void SavePathSet(string file, HashSet<string> set)
        {
            try
            {
                Directory.CreateDirectory(ConfigDirectory);
                List<string> lines = new List<string>(set);
                lines.Sort();
                File.WriteAllLines(file, lines.ToArray(), Encoding.UTF8);
            }
            catch
            {
                // State is a convenience, not worth crashing over.
            }
        }

        // Remember apps the user removed in Settings so auto-update
        // does not add them back. Re-adding an app clears its record.
        public static void RecordRemovedApps(WheelConfig before, WheelConfig after)
        {
            HashSet<string> removed = LoadPathSet(RemovedAppsPath);
            HashSet<string> afterPaths = new HashSet<string>();
            using (Links links = new Links())
            {
                foreach (AppGroup group in after.Groups)
                    foreach (AppItem app in group.Apps)
                        afterPaths.Add(NormalizePath(app.Path));

                foreach (AppGroup group in before.Groups)
                    foreach (AppItem app in group.Apps)
                        if (!afterPaths.Contains(NormalizePath(app.Path)))
                        {
                            removed.Add(NormalizePath(app.Path));
                            removed.Add("name:" + app.Name.Trim().ToLowerInvariant());
                            string target = links.Target(app.Path);
                            if (target.Length > 0) removed.Add("target:" + target);
                        }

                foreach (AppGroup group in after.Groups)
                    foreach (AppItem app in group.Apps)
                    {
                        removed.Remove(NormalizePath(app.Path));
                        removed.Remove("name:" + app.Name.Trim().ToLowerInvariant());
                        removed.Remove("target:" + links.Target(app.Path));
                    }
            }
            SavePathSet(RemovedAppsPath, removed);
        }

        private static string NameKey(string name)
        {
            return Regex.Replace(name.Trim().ToLowerInvariant(),
                @"\s*(?:\((?:x64|x86|32-bit|64-bit)\)|- shortcut)$", "").Trim();
        }

        private static bool IsJunk(string name)
        {
            return ContainsAny(name, "uninstall", "uninstaller", "readme", "read me",
                "documentation", "manual", "website", "repair", "license", "changelog",
                "update", "updater", "setup", "installer", "diagnostics", "feedback hub",
                "get started", "release notes", "help", "support", "maintenance", "crashpad", "helper", "repair tool",
                "safemode", "safe mode", "crash reporter", "remove") ||
                Regex.IsMatch(name, @"^(unins\d+|uninstall\w*|install|readme\w*)\b",
                    RegexOptions.IgnoreCase);
        }

        private static IEnumerable<string> Shortcuts(string root)
        {
            Stack<string> folders = new Stack<string>();
            folders.Push(root);
            while (folders.Count > 0)
            {
                string dir = folders.Pop();
                string[] files;
                try
                {
                    var shortcuts = new List<string>(Directory.GetFiles(dir, "*.lnk"));
                    shortcuts.AddRange(Directory.GetFiles(dir, "*.url"));
                    files = shortcuts.ToArray();
                    string[] children=Directory.GetDirectories(dir);
                    Array.Sort(children,StringComparer.OrdinalIgnoreCase);
                    Array.Reverse(children);
                    foreach (string child in children)
                    {
                        try
                        {
                            if ((File.GetAttributes(child) & FileAttributes.ReparsePoint) == 0)
                                folders.Push(child);
                        }
                        catch (IOException) { }
                        catch (UnauthorizedAccessException) { }
                    }
                }
                catch (IOException) { continue; }
                catch (UnauthorizedAccessException) { continue; }
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                foreach (string file in files) yield return file;
            }
        }

        private static void Release(object value)
        {
            if (value != null && Marshal.IsComObject(value)) Marshal.ReleaseComObject(value);
        }

        // Only packaged entries use AppsFolder paths. Desktop entries are handled
        // separately so a shell display name cannot replace a launchable link.
        private static List<AppItem> Packages()
        {
            List<AppItem> result = new List<AppItem>();
            dynamic shell = null, folder = null, items = null;
            try
            {
                shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                folder = shell.NameSpace("shell:AppsFolder");
                items = folder.Items();
                int count = items.Count;
                for (int i = 0; i < count; i++)
                {
                    dynamic item = null;
                    try
                    {
                        item = items.Item(i);
                        string id = item.Path;
                        string name = item.Name;
                        if (id != null && id.StartsWith("OpenAI.Codex_", StringComparison.OrdinalIgnoreCase) &&
                            id.EndsWith("!Skydive", StringComparison.OrdinalIgnoreCase))
                            name = "Codex";
                        if (!string.IsNullOrEmpty(id) && Regex.IsMatch(id, @"^[\w.-]+_[\w]+![\w.-]+$"))
                        {
                            var app=new AppItem(name,@"shell:AppsFolder\"+id);
                            try {
                                object category=item.ExtendedProperty("System.Category");
                                app.Category=category is string[] ? string.Join(" ",(string[])category) : Convert.ToString(category);
                            } catch(Exception) {}
                            result.Add(app);
                        }
                    }
                    catch (COMException) { }
                    finally { Release((object)item); }
                }
            }
            catch (Exception) { /* AppsFolder is optional on older Windows. */ }
            finally { Release((object)items); Release((object)folder); Release((object)shell); }
            return result;
        }

        private sealed class Links : IDisposable
        {
            internal readonly HashSet<string> Missing=new HashSet<string>();
            private dynamic shell;
            private Dictionary<string, string> cache = new Dictionary<string, string>();
            public Links()
            {
                try { shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); }
                catch (Exception) { }
            }
            public void Dispose() { Release((object)shell); }

            public string Target(string path)
            {
                string key = NormalizePath(path);
                if((key.EndsWith(".lnk") || key.EndsWith(".url") || key.EndsWith(".exe")) && !LocalPath(key)) return "";
                if (key.EndsWith(".url"))
                {
                    // Only accept local Steam game references, never general web links.
                    try
                    {
                        if (new FileInfo(key).Length > 16384) return "";
                        foreach (string line in File.ReadAllLines(key))
                        {
                            Match url = Regex.Match(line.Trim(),
                                @"^URL=(steam://(?:run|rungameid)/\d+/?)$", RegexOptions.IgnoreCase);
                            if (url.Success) return url.Groups[1].Value.ToLowerInvariant();
                        }
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                    return "";
                }
                if (!key.EndsWith(".lnk") || !File.Exists(key)) return key;
                string target;
                if (cache.TryGetValue(key, out target)) return target;
                dynamic link = null;
                target = "";
                try
                {
                    link = shell.CreateShortcut(key);
                    string file = link.TargetPath;
                    string args = link.Arguments;
                    if(LocalPath(file) && file.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) && !File.Exists(file))
                        Missing.Add(key);
                    if (!string.IsNullOrEmpty(file) && !file.StartsWith(@"\\") &&
                        LocalPath(file) && File.Exists(file) && file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
                        (!IsJunk(Path.GetFileNameWithoutExtension(file)) ||
                         (Path.GetFileName(file).Equals("Update.exe", StringComparison.OrdinalIgnoreCase) &&
                          !string.IsNullOrEmpty(args) && args.IndexOf("--processStart", StringComparison.OrdinalIgnoreCase) >= 0)))
                    {
                        target = NormalizePath(file);
                        // Games, browser apps and launchers often share an executable.
                        if (!string.IsNullOrWhiteSpace(args)) target += "|" + args.Trim();
                    }
                }
                catch (Exception) { /* Broken or partially written link. Retry next scan. */ }
                finally { Release((object)link); }
                cache[key] = target;
                return target;
            }
        }

        // Compare launch identities without changing the saved launch command.
        // Unknown arguments (including profiles, URLs and app IDs) stay significant.
        private static string LaunchKey(string target)
        {
            if (target == @"shell:appsfolder\msedge" ||
                target == @"shell:appsfolder\microsoft.microsoftedge_8wekyb3d8bbwe!microsoftedge")
                return "browser:edge";
            int split=target.IndexOf('|');
            string file=split<0 ? target : target.Substring(0,split);
            string args=split<0 ? "" : target.Substring(split+1);
            if (!file.EndsWith(@"\msedge.exe") ||
                Regex.IsMatch(file,@"\\edge (beta|dev|sxs|canary)\\"))
                return target;
            if (!Regex.IsMatch(args,@"^(?:(?:--no-first-run|--no-default-browser-check|--start-maximized|--from-installer)(?:\s+|$))*$"))
                return target;
            return "browser:edge";
        }

        private static bool RepairDuplicates(WheelConfig config, Links links)
        {
            bool changed=false;
            foreach(AppGroup group in config.Groups)
            {
                var seen=new HashSet<string>();
                for(int i=0;i<group.Apps.Count;i++)
                {
                    AppItem item=group.Apps[i];
                    string target=links.Target(item.Path);
                    string identity=LaunchKey(target.Length==0 ? NormalizePath(item.Path) : target);
                    if(identity.Length==0) continue;
                    string label=Regex.Replace(NameKey(item.Name),@"\s*(?:\(\d+\)|- copy)$","").Trim();
                    if(identity=="browser:edge" && (label=="microsoft edge" || label=="msedge"))
                        label="edge";
                    // Preserve intentionally different labels, even for the same command.
                    if(seen.Add(identity+"\n"+label)) continue;
                    group.Apps.RemoveAt(i--);
                    changed=true;
                }
            }
            return changed;
        }

        private sealed partial class Discovery
        {
            private readonly WheelConfig config;
            private readonly Links links;
            private readonly HashSet<string> taken = new HashSet<string>();
            private readonly Dictionary<string, Candidate> aliases = new Dictionary<string, Candidate>();
            public readonly List<string> Added = new List<string>();

            private string Alias(string name)
            {
                Candidate known;
                return aliases.TryGetValue(NameKey(name), out known) ? NameKey(known.Name) : NameKey(name);
            }

            private static string ProductAlias(string target)
            {
                if(target.StartsWith(@"shell:appsfolder\")) {
                    string id=target.Substring(@"shell:appsfolder\".Length).Split('_')[0];
                    switch(id) {
                        case "openai.chatgpt":return "ChatGPT";
                        case "openai.codex":return "Codex";
                        case "anthropic.claude":return "Claude";
                        case "microsoft.copilot":return "Copilot";
                        case "perplexityai.perplexity":return "Perplexity";
                        case "microsoft.visualstudiocode":return "VS Code";
                    }
                }
                if(target.EndsWith(@"\code.exe")) return "VS Code";
                if(target.EndsWith(@"\claude.exe")) return "Claude";
                if(target.EndsWith(@"\chatgpt.exe")) return "ChatGPT";
                return null;
            }

            public string Suggest(string name, string target, string category)
            {
                if(MaintenanceTool(name,target) || IsJunk(name) || ContainsAny(name,"sdk","runtime","updater","sample","samples","tutorial","debugger",
                    "developer command prompt","developer powershell","redistributable","driver","drivers","extension",
                    "extensions","agent","service","services","installer","configuration","toolchain","reporter",
                    "release notes","readme","safe mode","profiler","command line","benchmarks","documentation",
                    "troubleshooter","uninstall","console host","crash handler","about","plugin","plug-in")) return null;
                string key=GamingKey(name,target);
                if(key!=null) return key.StartsWith("game:") ? "Games" :
                    key=="tool:gamebar" ? "Windows Tools" : "Game_Launchers";
                Candidate known;
                if(aliases.TryGetValue(NameKey(name),out known)) return known.Group;
                if(category!=null) return category;
                string file=target.Split('|')[0];
                string identity=ProductAlias(target);
                if(identity!=null) return Categorize(identity);
                string result=Categorize(name);
                if(result!="My Apps") return result;
                if(!file.EndsWith(".exe")) return null;
                string exe=Path.GetFileNameWithoutExtension(file);
                if(exe=="msedge" || exe=="chrome" || exe=="firefox" || exe=="brave")
                    return target.Contains("|--profile-directory") || target.Contains("|--app=") ? "Web" : null;
                if(target.Contains("|")) return null;
                switch(exe) {
                    case "code": case "code - insiders": case "devenv": case "idea64":
                    case "pycharm64": case "webstorm64": case "studio64": case "rider64":
                    case "clion64": case "goland64": case "sublime_text": return "Code";
                    case "chatgpt": case "claude": case "codex": case "lm studio":
                    case "perplexity": case "ollama app": case "copilot": return "AI";
                    case "obs64": return "Video & Photo";
                }
                return null;
            }

            private void Remember(string name, string path)
            {
                taken.Add(NormalizePath(path));
                string target = links.Target(path);
                if (target.Length > 0) taken.Add(LaunchKey(target));
                string identity=ProductAlias(target);
                if(identity!=null) taken.Add("name:"+Alias(identity));
                string key = GamingKey(name, target);
                if (key != null) taken.Add(key);
                // A product shortcut may itself be named after the host client.
                if (key != null && key.StartsWith("game:"))
                {
                    if (LauncherId(name) == null) taken.Add("name:" + Alias(name));
                    return;
                }
                taken.Add("name:" + Alias(name));
                if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                    taken.Add("name:" + Alias(Path.GetFileNameWithoutExtension(path)));
            }

            public Discovery(WheelConfig config, Links links, List<Candidate> catalog, HashSet<string> removed)
            {
                this.config = config;
                this.links = links;
                foreach (Candidate c in catalog)
                {
                    aliases[NameKey(c.Name)] = c;
                    foreach (string alias in c.Shortcuts) aliases[NameKey(alias)] = c;
                }
                foreach (AppGroup group in config.Groups)
                    foreach (AppItem app in group.Apps) Remember(app.Name, app.Path);
                foreach (string key in removed)
                {
                    if (key.StartsWith("name:")) taken.Add("name:" + Alias(key.Substring(5)));
                    else if (key.StartsWith("target:")) Remember("", key.Substring(7));
                    else Remember("", key);
                }
                // Map known executable locations even when a user renamed the
                // app or Windows replaced its executable with a packaged alias.
                foreach (Candidate c in catalog)
                {
                    bool known = c.Fallback != null && taken.Contains(NormalizePath(c.Fallback));
                    foreach (string path in c.Paths)
                        if (taken.Contains(NormalizePath(path)) ||
                            (path.StartsWith(@"%LocalAppData%\", StringComparison.OrdinalIgnoreCase) &&
                             taken.Contains(NormalizePath(Path.Combine(Environment.GetFolderPath(
                                Environment.SpecialFolder.UserProfile), @"AppData\Local", path.Substring(@"%LocalAppData%\".Length))))))
                            known = true;
                    if (known) taken.Add("name:" + Alias(c.Name));
                }
            }

        }

        internal sealed class Suggestion
        {
            internal AppGroup Source;
            internal AppItem Item;
            internal string Destination;
            public override string ToString()
            {
                return Item.Name+"    ·    "+Source.Name+"   →   "+(Destination ?? "Hide from wheel");
            }
        }

        internal static List<Suggestion> Review(WheelConfig config)
        {
            var changes=new List<Suggestion>();
            using(var links=new Links()) {
                var scan=new Discovery(config,links,GetCandidates(),new HashSet<string>());
                foreach(var group in config.Groups) {
                    string category=group.AutoCategory ?? BaseCategory(group.Name);
                    if(GroupRank(category)==GroupOrder.Length) continue;
                    foreach(var item in group.Apps) {
                        if(config.Pinned.Contains(NormalizePath(item.Path))) continue;
                        string target=links.Target(item.Path);
                        string suggested=scan.Suggest(item.Name,target,null);
                        if(suggested!=null && config.CategoryGroup(suggested)!=null)
                            suggested=config.CategoryGroup(suggested).Name;
                        if(String.Equals(group.Name,suggested,StringComparison.OrdinalIgnoreCase)) continue;
                        changes.Add(new Suggestion {Source=group,Item=item,Destination=suggested});
                    }
                }
            }
            return changes;
        }

        internal static void ApplyReview(WheelConfig config,IEnumerable<Suggestion> selected)
        {
            var touched=new HashSet<AppGroup>();
            foreach(var change in selected) {
                if(!change.Source.Apps.Remove(change.Item)) continue;
                touched.Add(change.Source);
                if(change.Destination!=null)
                {
                    config.EnsureGroup(change.Destination).Apps.Add(change.Item);
                    config.Pinned.Add(NormalizePath(change.Item.Path));
                }
            }
            config.Groups.RemoveAll(g=>touched.Contains(g) && g.Apps.Count==0);

        }

        public static bool Rescan(WheelConfig config, out List<string> added, bool forceExistingScan)
        {
            return Gather(config,out added,null,forceExistingScan);
        }

        private static bool Gather(WheelConfig config,out List<string> added,List<Option> results,bool repair)
        {
            RefreshCatalog();
            List<Candidate> catalog=GetCandidates();
            string[] roots=StartMenuRoots();
#if DISCOVERY_TESTS
            foreach(Candidate candidate in catalog) candidate.Paths=new string[0];
            var packages=new List<AppItem>(TestPackages);
#else
            var packages=Packages();
#endif
            // Discover can explicitly restore hidden items. Ordinary scans respect removals.
            var removed=results==null ? LoadPathSet(RemovedAppsPath) : new HashSet<string>();
            using(Links links=new Links()) {
                bool repaired=repair && RepairDuplicates(config,links);
                Discovery scan=new Discovery(config,links,catalog,removed);
                if (config.Groups.Count == 0) scan.Offer("Settings", "ms-settings:", "Files & System");
                foreach (Candidate candidate in catalog)
                    foreach (string pattern in candidate.Paths)
                    {
                        string path = FindByPattern(Environment.ExpandEnvironmentVariables(pattern));
                        if (path == null) continue;
                        scan.Offer(candidate.Name, path, candidate.Group);
                        break;
                    }
                foreach (string root in roots)
                    if(LocalPath(root))
                    foreach (string path in Shortcuts(root))
                    {
                        string name = Path.GetFileNameWithoutExtension(path);
                        if (path.IndexOf(@"\Administrative Tools\", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            path.IndexOf(@"\Windows PowerShell\", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            path.IndexOf(@"\Accessibility\", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            ContainsAny(name, "administrative tools", "run", "windows tools")) continue;
                        scan.Offer(name, path, null);
                    }
                packages.Sort(delegate(AppItem a, AppItem b) {
                    return StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name);
                });
                foreach (AppItem package in packages)
                    scan.Offer(package.Name, package.Path, null,package.Category);
                if(results!=null)
                    foreach(var entry in RegisteredPrograms()) scan.Offer(entry.Name,entry.Path,null,"",true);
                scan.Finish(results);
                if(results==null) Snapshot(config,packages,links);
                added = scan.Added;
                return repaired || added.Count > 0;
            }
        }

        private static string FindByPattern(string pattern)
        {
            if (pattern.IndexOf('*') < 0)
                return File.Exists(pattern) ? pattern : null;

            string[] parts = pattern.Split('\\');
            List<string> current = new List<string>();
            current.Add(parts[0] + "\\");

            for (int i = 1; i < parts.Length; i++)
            {
                List<string> next = new List<string>();
                bool last = i == parts.Length - 1;
                foreach (string basePath in current)
                {
                    try
                    {
                        if (parts[i].IndexOf('*') >= 0)
                        {
                            if (!Directory.Exists(basePath)) continue;
                            string[] matches = last
                                ? Directory.GetFiles(basePath, parts[i])
                                : Directory.GetDirectories(basePath, parts[i]);
                            Array.Sort(matches);
                            for (int m = matches.Length - 1; m >= 0; m--)
                                next.Add(matches[m]);
                        }
                        else
                        {
                            next.Add(Path.Combine(basePath, parts[i]));
                        }
                    }
                    catch
                    {
                        // Ignore folders Windows will not let us inspect.
                    }
                }
                current = next;
                if (current.Count == 0) return null;
            }

            foreach (string candidate in current)
                if (File.Exists(candidate)) return candidate;
            return null;
        }

        public static string[] StartMenuRoots()
        {
#if DISCOVERY_TESTS
            return new string[] { Path.Combine(ConfigDirectory, "User"), Path.Combine(ConfigDirectory, "Common") };
#else
            return new string[]
            {
                Path.Combine(Environment.GetFolderPath(
                    Environment.SpecialFolder.ApplicationData),
                    @"Microsoft\Windows\Start Menu\Programs"),
                Path.Combine(Environment.GetFolderPath(
                    Environment.SpecialFolder.CommonApplicationData),
                    @"Microsoft\Windows\Start Menu\Programs")
            };
#endif
        }

        }

    internal static class IconLoader
    {
        private const string AppsFolder = @"shell:AppsFolder\";

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int GetPackagesByPackageFamily(string family, ref uint count,
            [Out] IntPtr[] names, ref uint chars, IntPtr buffer);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int GetPackagePathByFullName(string name, ref uint chars, StringBuilder path);

        private static List<string> PackageRoots(string family)
        {
            var roots = new List<string>();
            uint count = 0, chars = 0;
            const int InsufficientBuffer = 122;
            if (GetPackagesByPackageFamily(family, ref count, null, ref chars, IntPtr.Zero)
                != InsufficientBuffer || count == 0) return roots;
            var names = new IntPtr[count];
            IntPtr buffer = Marshal.AllocHGlobal(checked((int)chars * 2));
            try
            {
                if (GetPackagesByPackageFamily(family, ref count, names, ref chars, buffer) != 0)
                    return roots;
                for (int i = 0; i < count; i++)
                {
                    string name = Marshal.PtrToStringUni(names[i]);
                    uint length = 0;
                    if (GetPackagePathByFullName(name, ref length, null) != InsufficientBuffer) continue;
                    var path = new StringBuilder((int)length);
                    if (GetPackagePathByFullName(name, ref length, path) == 0) roots.Add(path.ToString());
                }
            }
            finally { Marshal.FreeHGlobal(buffer); }
            return roots;
        }

        private static Bitmap PackageIcon(string id)
        {
            string[] parts = id.Split('!');
            if (parts.Length != 2) return null;
            foreach (string root in PackageRoots(parts[0]))
            {
                try
                {
                    var xml = new System.Xml.XmlDocument { XmlResolver = null };
                    xml.Load(Path.Combine(root, "AppxManifest.xml"));
                    foreach (System.Xml.XmlElement app in xml.SelectNodes(
                        "/*[local-name()='Package']/*[local-name()='Applications']/*[local-name()='Application']"))
                    {
                        if (!app.GetAttribute("Id").Equals(parts[1], StringComparison.OrdinalIgnoreCase)) continue;
                        var visual = app.SelectSingleNode("*[local-name()='VisualElements']") as System.Xml.XmlElement;
                        if (visual == null) continue;
                        Bitmap icon = VisualLogo(root, visual);
                        if (icon != null) return icon;
                        // Sparse packages can keep their images beside the desktop executable.
                        string external = InstallDirectory(id);
                        if (!string.IsNullOrEmpty(external) && !external.StartsWith(@"\\") &&
                            !external.Equals(root, StringComparison.OrdinalIgnoreCase))
                        {
                            icon = VisualLogo(external, visual);
                            if (icon != null) return icon;
                        }
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (System.Xml.XmlException) { }
            }
            return null;
        }

        private static string InstallDirectory(string id)
        {
            dynamic shell = null, folder = null, item = null;
            try
            {
                shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                folder = shell.NameSpace("shell:AppsFolder");
                item = folder.ParseName(id);
                return item == null ? null : item.ExtendedProperty("System.AppUserModel.PackageInstallPath") as string;
            }
            finally
            {
                if (item != null) Marshal.ReleaseComObject(item);
                if (folder != null) Marshal.ReleaseComObject(folder);
                if (shell != null) Marshal.ReleaseComObject(shell);
            }
        }

        private static Bitmap VisualLogo(string root, System.Xml.XmlElement visual)
        {
            foreach (string attr in new[] { "Square44x44Logo", "SmallLogo", "Square150x150Logo", "Logo" })
            {
                Bitmap icon = LocalLogo(root, visual.GetAttribute(attr));
                if (icon != null) return icon;
            }
            return null;
        }

        private static Bitmap LocalLogo(string root, string relative)
        {
            if (string.IsNullOrWhiteSpace(relative) || relative.Contains(":")) return null;
            string full = Path.GetFullPath(Path.Combine(root, relative.TrimStart('\\', '/')));
            if (!full.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase)) return null;
            string dir = Path.GetDirectoryName(full);
            if (!Directory.Exists(dir)) return null;
            string stem = Path.GetFileNameWithoutExtension(full);
            string best = null;
            int bestScore = int.MinValue;
            foreach (string file in Directory.GetFiles(dir, stem + ".*"))
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext != ".png" && ext != ".jpg" && ext != ".jpeg") continue;
                string suffix = Path.GetFileName(file).Substring(stem.Length).ToLowerInvariant();
                if (suffix.Contains("contrast-")) continue;
                Match size = Regex.Match(suffix, @"(targetsize|scale)-(\d+)");
                int score = 0;
                if (size.Success)
                {
                    int n = int.Parse(size.Groups[2].Value);
                    bool target = size.Groups[1].Value == "targetsize";
                    int pixels = target ? n : n * 44 / 100;
                    score = (target ? 500 : 300) - Math.Abs(pixels - 64) - (pixels < 48 ? 300 : 0);
                }
                if (suffix.Contains("altform-unplated")) score += 100;
                else if (suffix.Contains("theme-light") || suffix.Contains("lightunplated")) score -= 50;
                if (score > bestScore) { bestScore = score; best = file; }
            }
            if (best == null) return null;
            using (Image source = Image.FromFile(best))
                return new Bitmap(source);
        }

        [ComImport, Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B"),
            InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItemImageFactory
        {
            [PreserveSig]
            int GetImage(Size size, uint flags, out IntPtr bitmap);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int SHCreateItemFromParsingName(string path, IntPtr context,
            ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory factory);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr obj);

        [DllImport("gdi32.dll")]
        private static extern int GetBitmapBits(IntPtr bitmap, int bytes, IntPtr pixels);

        private static Bitmap ShellIcon(string path)
        {
            IShellItemImageFactory factory = null;
            IntPtr handle = IntPtr.Zero;
            try
            {
                Guid iid = typeof(IShellItemImageFactory).GUID;
                if (SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out factory) < 0)
                    return null;
                const uint IconOnly = 4;
                if (factory.GetImage(new Size(64, 64), IconOnly, out handle) < 0 ||
                    handle == IntPtr.Zero) return null;
                // FromHbitmap discards alpha. Copy the original premultiplied pixels.
                using (Bitmap info = Image.FromHbitmap(handle))
                {
                    int w = info.Width, h = info.Height;
                    var format = System.Drawing.Imaging.PixelFormat.Format32bppPArgb;
                    Bitmap result = new Bitmap(w, h, format);
                    bool valid = false;
                    try
                    {
                        var data = result.LockBits(new Rectangle(0, 0, w, h),
                            System.Drawing.Imaging.ImageLockMode.WriteOnly, format);
                        try
                        {
                            int bytes = w * h * 4;
                            if (GetBitmapBits(handle, bytes, data.Scan0) != bytes) return null;
                        }
                        finally { result.UnlockBits(data); }
                        for (int y = 0; y < h; y += 2)
                            for (int x = 0; x < w; x += 2)
                                if (result.GetPixel(x, y).A > 0)
                                {
                                    valid = true;
                                    return result;
                                }
                        return null;
                    }
                    finally { if (!valid) result.Dispose(); }
                }
            }
            finally
            {
                if (handle != IntPtr.Zero) DeleteObject(handle);
                if (factory != null) Marshal.ReleaseComObject(factory);
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct SHFILEINFO
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
            public string szTypeName;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes,
            ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr handle);

        public static Bitmap Load(string path)
        {
            path = Environment.ExpandEnvironmentVariables(path ?? "");
            if (path.Equals("ms-settings:", StringComparison.OrdinalIgnoreCase))
                path = AppsFolder + "windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel";
            string modern = null;
            if (path.Equals(Path.Combine(Environment.SystemDirectory, "calc.exe"), StringComparison.OrdinalIgnoreCase))
                modern = "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App";
            if (path.Equals(Path.Combine(Environment.SystemDirectory, "notepad.exe"), StringComparison.OrdinalIgnoreCase))
                modern = "Microsoft.WindowsNotepad_8wekyb3d8bbwe!App";
            if (path.Equals(Path.Combine(Environment.SystemDirectory, "mspaint.exe"), StringComparison.OrdinalIgnoreCase))
                modern = "Microsoft.Paint_8wekyb3d8bbwe!App";
            if (path.Equals(Path.Combine(Environment.SystemDirectory, "SnippingTool.exe"), StringComparison.OrdinalIgnoreCase))
                modern = "Microsoft.ScreenSketch_8wekyb3d8bbwe!App";
            if (modern != null || path.StartsWith(AppsFolder, StringComparison.OrdinalIgnoreCase))
            {
                string id = modern ?? path.Substring(AppsFolder.Length);
                try
                {
                    Bitmap logo = PackageIcon(id);
                    if (logo != null) return logo;
                }
                catch (Exception) { /* Fall back to the shell on unsupported packages. */ }
            }
            try
            {
                if (path.StartsWith(AppsFolder, StringComparison.OrdinalIgnoreCase) ||
                    File.Exists(path) || Directory.Exists(path))
                {
                    Bitmap image = ShellIcon(path.StartsWith(AppsFolder, StringComparison.OrdinalIgnoreCase)
                        ? @"::{4234d49b-0245-4df3-b780-3893943456e1}\" + path.Substring(AppsFolder.Length)
                        : path);
                    if (image != null) return image;
                }
            }
            catch (Exception) { /* Legacy shell or unavailable image provider. */ }
            try
            {
                if (!string.IsNullOrEmpty(path) &&
                    (File.Exists(path) || Directory.Exists(path)))
                {
                    SHFILEINFO info = new SHFILEINFO();
                    const uint SHGFI_ICON = 0x100;
                    const uint SHGFI_LARGEICON = 0x0;
                    IntPtr result = SHGetFileInfo(path, 0, ref info,
                        (uint)Marshal.SizeOf(info), SHGFI_ICON | SHGFI_LARGEICON);
                    if (result != IntPtr.Zero && info.hIcon != IntPtr.Zero)
                    {
                        try
                        {
                            using (Icon icon = Icon.FromHandle(info.hIcon)) return icon.ToBitmap();
                        }
                        finally { DestroyIcon(info.hIcon); }
                    }
                }
            }
            catch
            {
                // Fall through to the generic app icon.
            }

            try
            {
                return SystemIcons.Application.ToBitmap();
            }
            catch
            {
                Bitmap fallback = new Bitmap(48, 48);
                using (Graphics g = Graphics.FromImage(fallback))
                    g.Clear(Color.FromArgb(70, 80, 100));
                return fallback;
            }
        }
    }

    internal class WheelForm : Form
    {
        private const int WM_HOTKEY = 0x0312;
        private const int HOTKEY_ID = 1;
        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_SHIFT = 0x0004;
        private const uint MOD_WIN = 0x0008;
        private const uint MOD_NOREPEAT = 0x4000;

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id,
            uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private List<AppGroup> groups = new List<AppGroup>();
        private List<List<Bitmap>> icons = new List<List<Bitmap>>();
        private int currentGroup = -1; // -1 = group wheel, otherwise app wheel
        private int hovered = -1;
        private string hotkeyText = "Ctrl+Alt+Space";
        private bool hotkeyRegistered;
        private string theme = "Orbital Glass";
        private string layout = "Galaxy Burst";
        private readonly Stopwatch motion = new Stopwatch();
        private readonly Stopwatch skyClock = new Stopwatch();
        private float skyX,skyY,aimX,aimY;
        private double lastSkyTime;
        private readonly Stopwatch highlight = new Stopwatch();
        private int previousHover = -1;
        private double shownEase = 1;
        // Sample once per frame so hit testing follows the displayed tiles.
        private double shownSeconds;
        private double closeOpacity;
        private bool opening;
        private System.Windows.Forms.Timer galaxyTimer;
        private bool animations = true;
        private bool closing;
        private readonly Stopwatch exitMotion = new Stopwatch();
        private Bitmap galaxyBackground;
        private Dictionary<string, Bitmap> iconCache =
            new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);

        public void SetAnimations(bool enabled)
        {
            animations = enabled;
            if (!enabled)
            {
                galaxyTimer.Stop();
                if (closing) Hide();
                closing = false;
            }
            else if (Visible) {
                if(!skyClock.IsRunning) skyClock.Restart();
                galaxyTimer.Interval=15;
                galaxyTimer.Start();
            }
            Invalidate();
        }

        private void RequestClose()
        {
            if (!Visible) return;
            if (!animations)
            {
                Hide();
                return;
            }
            if (closing) return;
            closing = true;
            closeOpacity = OpeningAlpha();
            exitMotion.Restart();
            galaxyTimer.Interval = 15;
            galaxyTimer.Stop();
            galaxyTimer.Start();
        }

        public void SetLayout(string newLayout)
        {
            layout = string.IsNullOrEmpty(newLayout) ? "Galaxy Burst" : newLayout;

            Invalidate();
        }

        private bool IsGalaxyLayout
        {
            get
            {
                return layout.IndexOf("Galaxy", StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }
        private Color labelColor = Color.FromArgb(205, 210, 220);
        private Color labelHoverColor = Color.White;

        public void SetTheme(string newTheme)
        {
            string next = string.IsNullOrEmpty(newTheme) ? "Orbital Glass" : newTheme;
            if (theme != next && galaxyBackground != null)
            {
                galaxyBackground.Dispose();
                galaxyBackground = null;
            }
            theme = next;
            if (IsLightTheme)
            {
                labelColor = Color.FromArgb(55, 65, 81);
                labelHoverColor = Color.FromArgb(17, 24, 39);
                BackColor = Color.FromArgb(242, 244, 248);
            }
            else
            {
                labelColor = Color.FromArgb(205, 210, 220);
                labelHoverColor = Color.White;
                BackColor = Color.FromArgb(11, 16, 32);
            }

            Invalidate();
        }

        private bool IsOrbitalTheme
        {
            get { return theme.IndexOf("Orbital", StringComparison.OrdinalIgnoreCase) >= 0; }
        }

        private bool IsNeonTheme
        {
            get { return theme.IndexOf("Neon", StringComparison.OrdinalIgnoreCase) >= 0; }
        }

        private bool IsLightTheme
        {
            get { return theme.IndexOf("Light", StringComparison.OrdinalIgnoreCase) >= 0; }
        }

        public WheelForm()
        {
            Text = "Orpuff";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Size = new Size(520, 520);
            BackColor = Color.FromArgb(11, 16, 32);
            KeyPreview = true;
            AutoScaleMode = AutoScaleMode.None;
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint, true);

            galaxyTimer = new System.Windows.Forms.Timer();
            galaxyTimer.Interval = 15;
            galaxyTimer.Tick += delegate
            {
                if (!Visible)
                {
                    galaxyTimer.Stop();
                    return;
                }
                if (closing &&
                    exitMotion.ElapsedMilliseconds >= 145)
                {
                    closing = false;
                    galaxyTimer.Stop();
                    Hide();
                    return;
                }
                bool settled = motion.Elapsed.TotalSeconds >=
                    (opening && IsGalaxyLayout ? BurstDuration : 0.26) &&
                    (!highlight.IsRunning || highlight.ElapsedMilliseconds >= 125);
                Invalidate();
                if (!closing && settled)
                {
                    if (IsGalaxyLayout && animations) galaxyTimer.Interval = 30;
                    else if(animations && Pro.Active) {
                        // The compact wheel can sleep between blinks.
                        galaxyTimer.Interval=Math.Max(15,(int)((nextBlink-skyClock.Elapsed.TotalSeconds)*1000));
                    }
                    else galaxyTimer.Stop();
                }
            };
        }

        // Per-pixel alpha layered window.
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x00080000; // WS_EX_LAYERED
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
                return cp;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;
            public NativePoint(int x, int y) { X = x; Y = y; }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeSize
        {
            public int Width;
            public int Height;
            public NativeSize(int width, int height)
            {
                Width = width;
                Height = height;
            }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct BlendFunction
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool UpdateLayeredWindow(IntPtr hwnd,
            IntPtr hdcDst, ref NativePoint pptDst, ref NativeSize psize,
            IntPtr hdcSrc, ref NativePoint pptSrc, int crKey,
            ref BlendFunction pblend, int dwFlags);

        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern IntPtr GetDC(IntPtr hwnd);

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern IntPtr SelectObject(IntPtr hdc, IntPtr handle);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool DeleteObject(IntPtr handle);

        // Top-down DIB shared by GDI+ and UpdateLayeredWindow.
        [StructLayout(LayoutKind.Sequential)]
        private struct BitmapHeader
        {
            public int size, width, height;
            public short planes, depth;
            public int compression, bytes, xResolution, yResolution, colors, important;
        }

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapHeader header,
            uint usage, out IntPtr pixels, IntPtr section, uint offset);

        private IntPtr frameDC, frameHandle, previousHandle;
        private Bitmap frame;

        private void ReleaseFrame()
        {
            if (frame != null) frame.Dispose();
            frame = null;
            if (previousHandle != IntPtr.Zero) SelectObject(frameDC, previousHandle);
            if (frameDC != IntPtr.Zero) DeleteDC(frameDC);
            if (frameHandle != IntPtr.Zero) DeleteObject(frameHandle);
            frameDC = frameHandle = previousHandle = IntPtr.Zero;
        }

        private bool PrepareFrame()
        {
            if (frame != null && frame.Size == Size) return true;
            ReleaseFrame();
            BitmapHeader header = new BitmapHeader {
                size = Marshal.SizeOf(typeof(BitmapHeader)), width = Width,
                height = -Height, planes = 1, depth = 32
            };
            IntPtr pixels;
            frameDC = CreateCompatibleDC(IntPtr.Zero);
            frameHandle = CreateDIBSection(frameDC, ref header, 0, out pixels, IntPtr.Zero, 0);
            if (frameDC != IntPtr.Zero && frameHandle != IntPtr.Zero)
                previousHandle = SelectObject(frameDC, frameHandle);
            if (previousHandle == IntPtr.Zero || pixels == IntPtr.Zero)
            {
                ReleaseFrame();
                return false;
            }
            frame = new Bitmap(Width, Height, Width * 4,
                System.Drawing.Imaging.PixelFormat.Format32bppPArgb, pixels);
            return true;
        }

        private void RenderGlass()
        {
            if (!IsHandleCreated || Width <= 0 || Height <= 0 || !PrepareFrame()) return;
            shownEase = GalaxyEase();
            shownSeconds = animations ? motion.Elapsed.TotalSeconds : 0;
            using (Graphics g = Graphics.FromImage(frame))
            {
                if (!IsGalaxyLayout) g.Clear(Color.Transparent);
                DrawWheel(g);
            }
            NativePoint dst = new NativePoint(Left, Top);
            NativePoint src = new NativePoint(0, 0);
            NativeSize size = new NativeSize(Width, Height);
            BlendFunction blend = new BlendFunction();
            blend.SourceConstantAlpha = (byte)(255 * CloseFade());
            blend.AlphaFormat = 1;
            UpdateLayeredWindow(Handle, IntPtr.Zero, ref dst, ref size,
                frameDC, ref src, 0, ref blend, 2);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // Layered window: nothing to erase, alpha defines the shape.
        }

        private const int PageSize = 10;
        private int groupOffset;
        private const int AppPageSize = 8;
        private int appOffset;
        private int PageItems { get { return currentGroup<0 ? groups.Count : groups[currentGroup].Apps.Count; } }
        private int PageLimit { get { return currentGroup<0 ? PageSize : AppPageSize; } }
        private int PageStart { get { return currentGroup<0 ? groupOffset : appOffset; } }
        private int PageCount { get { return (PageItems+PageLimit-1)/PageLimit; } }
        private Rectangle PageRail
        {
            get { return new Rectangle(Width-(IsGalaxyLayout ? 42 : 18),Height/2-60,16,120); }
        }
        private bool overRail;
        private void DrawPageRail(Graphics g)
        {
            if(PageCount<2) return;
            Rectangle r=PageRail;
            float h=Math.Max(12f,r.Height/(float)PageCount);
            float y=r.Y+(r.Height-h)*(PageStart/PageLimit)/(PageCount-1);
            float w=overRail ? 6 : 3;
            float x=r.X+(r.Width-w)/2;
            // A nearly invisible hit surface keeps the full layered-window target clickable.
            using(var hit=new SolidBrush(Color.FromArgb(2,90,90,100))) g.FillRectangle(hit,r);
            using(var track=RoundedRect(new RectangleF(x,r.Y,w,r.Height),w/2))
            using(var thumb=RoundedRect(new RectangleF(x,y+2,w,h-4),w/2))
            using(var shade=new SolidBrush(Color.FromArgb(overRail?72:26,150,145,185)))
            using(var accent=new SolidBrush(IsLightTheme ? Color.FromArgb(overRail?210:125,83,64,163) : Color.FromArgb(overRail?210:100,184,173,240))) {
                g.FillPath(shade,track);
                g.FillPath(accent,thumb);
            }
        }

        private void ChangePage(int direction)
        {
            if (closing || PageCount<=1) return;
            int offset=((PageStart/PageLimit+PageCount+direction)%PageCount)*PageLimit;
            if(currentGroup<0) groupOffset=offset;
            else appOffset=offset;
            hovered = -1;
            StartGalaxyAnimation();
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (e.Delta != 0) ChangePage(e.Delta < 0 ? 1 : -1);
        }

        private int CurrentCount
        {
            get
            {
                if (currentGroup < 0) return Math.Min(PageSize, groups.Count - groupOffset);
                if (currentGroup >= groups.Count) return 0;
                return Math.Min(AppPageSize,groups[currentGroup].Apps.Count-appOffset);
            }
        }

        public void SetGroups(List<AppGroup> newGroups)
        {
            Dictionary<string, Bitmap> next = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
            icons.Clear();

            groups = new List<AppGroup>(newGroups);
            groupOffset = 0;
            foreach (AppGroup group in groups)
            {
                List<Bitmap> groupIcons = new List<Bitmap>();
                foreach (AppItem app in group.Apps)
                    {
                    string key = app.Path ?? "";
                    Bitmap icon;
                    if (!next.TryGetValue(key, out icon))
                    {
                        if (!iconCache.TryGetValue(key, out icon)) icon = IconLoader.Load(key);
                        next.Add(key, icon);
                    }
                    groupIcons.Add(icon);
                }
                icons.Add(groupIcons);
            }
            foreach (var pair in iconCache)
                if (!next.ContainsKey(pair.Key)) pair.Value.Dispose();
            iconCache = next;
            currentGroup = -1;
            hovered = -1;
            Invalidate();
        }

        public bool TryRegisterHotkey(string text, out string error)
        {
#if DISCOVERY_TESTS
            throw new InvalidOperationException("Global hotkeys are disabled in tests.");
#else
            error = null;
            uint modifiers;
            uint virtualKey;
            if (!ParseHotkey(text, out modifiers, out virtualKey))
            {
                error = "Could not understand hotkey \"" + text + "\".";
                return false;
            }

            string previousText = hotkeyText;
            bool wasRegistered = hotkeyRegistered;
            if (hotkeyRegistered)
            {
                UnregisterHotKey(Handle, HOTKEY_ID);
                hotkeyRegistered = false;
            }

            if (!RegisterHotKey(Handle, HOTKEY_ID, modifiers | MOD_NOREPEAT, virtualKey))
            {
                error = "Windows would not register \"" + text +
                    "\". Another app may already use it.";
                if (wasRegistered)
                {
                    uint oldModifiers, oldKey;
                    if (ParseHotkey(previousText, out oldModifiers, out oldKey))
                        hotkeyRegistered = RegisterHotKey(Handle, HOTKEY_ID,
                            oldModifiers | MOD_NOREPEAT, oldKey);
                }
                return false;
            }

            hotkeyText = text;
            hotkeyRegistered = true;
            Invalidate();
            return true;
#endif
        }

        internal static bool IsShortcutKey(Keys key)
        {
            // Keys also defines masks and modifier flags outside the virtual-key range.
            if ((int)key < 1 || (int)key > 0xFE || !Enum.IsDefined(typeof(Keys), key))
                return false;
            switch (key)
            {
                case Keys.ShiftKey: case Keys.LShiftKey: case Keys.RShiftKey:
                case Keys.ControlKey: case Keys.LControlKey: case Keys.RControlKey:
                case Keys.Menu: case Keys.LMenu: case Keys.RMenu:
                case Keys.LWin: case Keys.RWin:
                    return false;
                default:
                    return true;
            }
        }

        private static bool ParseHotkey(string text, out uint modifiers, out uint virtualKey)
        {
            modifiers = 0;
            virtualKey = 0;
            if (string.IsNullOrEmpty(text)) return false;

            string[] parts = text.Split('+');
            if (parts.Length == 0) return false;

            for (int i = 0; i < parts.Length - 1; i++)
            {
                string part = parts[i].Trim().ToLowerInvariant();
                if (part == "ctrl" || part == "control") modifiers |= MOD_CONTROL;
                else if (part == "alt") modifiers |= MOD_ALT;
                else if (part == "shift") modifiers |= MOD_SHIFT;
                else if (part == "win" || part == "windows") modifiers |= MOD_WIN;
                else return false;
            }

            string keyName = parts[parts.Length - 1].Trim();
            if (keyName.Length == 1 && char.IsDigit(keyName[0]))
                keyName = "D" + keyName;
            else if (string.Equals(keyName, "Esc", StringComparison.OrdinalIgnoreCase))
                keyName = "Escape";
            else if (string.Equals(keyName, "Enter", StringComparison.OrdinalIgnoreCase))
                keyName = "Return";
            else if (string.Equals(keyName, "Backspace", StringComparison.OrdinalIgnoreCase))
                keyName = "Back";

            // Enum parsing alone permits arbitrary integers and comma-separated flags.
            Keys key;
            if (keyName.IndexOf(',') >= 0 || !Enum.TryParse(keyName, true, out key) ||
                !IsShortcutKey(key))
                return false;
            virtualKey = (uint)key;
            return true;
        }

        public void ToggleWheel()
        {
            if (Visible) RequestClose();
            else ShowWheel();
        }

        public void ShowWheel()
        {
            if (groups.Count == 0)
            {
                MessageBox.Show("No apps are available yet. Right-click the tray icon and choose Discover Apps or Settings.",
                    "Orpuff", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            groupOffset = 0;
            Point cursor = Cursor.Position;
            if (IsGalaxyLayout)
            {
                Rectangle bounds = Screen.FromPoint(cursor).Bounds;
                Location = bounds.Location;
                Size = bounds.Size;
            }
            else
            {
                Size = new Size(520, 520);
                Rectangle area = Screen.FromPoint(cursor).WorkingArea;
                int x = cursor.X - Width / 2;
                int y = cursor.Y - Height / 2;
                x = Math.Max(area.Left, Math.Min(x, area.Right - Width));
                y = Math.Max(area.Top, Math.Min(y, area.Bottom - Height));
                Location = new Point(x, y);
            }
            currentGroup = -1;
            hovered = -1;
            closing = false;

            // Prepare the first frame before showing a previously hidden layered window.
            PrepareFrame();
            if (IsGalaxyLayout) EnsureBackground();
            StartGalaxyAnimation(true);
            cloudPointer=PointToClient(Cursor.Position);
            RenderGlass();
            Show();
            BringToFront();
            Activate();
            Focus();
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == WM_HOTKEY && message.WParam.ToInt32() == HOTKEY_ID)
            {
                ToggleWheel();
                return;
            }
            base.WndProc(ref message);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (Visible) Hide();
        }

        private Point? keyboardPointer;

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if(animations && Pro.Active) {
                cloudPointer=e.Location;
                if(!IsGalaxyLayout) Invalidate();
            }
            if(animations && IsGalaxyLayout) {
                aimX=(e.X/(float)Math.Max(1,Width)-0.5f)*22;
                aimY=(e.Y/(float)Math.Max(1,Height)-0.5f)*16;
            }
            bool inside=PageCount>1 && PageRail.Contains(e.Location);
            if(inside!=overRail) {overRail=inside;Invalidate();}
            if (keyboardPointer == Cursor.Position) return;
            keyboardPointer = null;
            int next = IndexAt(e.Location);
            int nextHovered = next >= 0 ? next : -1;
            if (nextHovered != hovered)
            {
                ChangeHover(nextHovered);
                Invalidate();
            }
            Cursor = (next >= 0 || (next == -2 && currentGroup >= 0) || (PageCount>1 && PageRail.Contains(e.Location)))
                ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            cloudPointer=null;
            if(animations && !IsGalaxyLayout) Invalidate();
            aimX=aimY=0;
            if(overRail) {overRail=false;Invalidate();}
            if (keyboardPointer == Cursor.Position) return;
            if (hovered != -1)
            {
                ChangeHover(-1);
                Invalidate();
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button == MouseButtons.Right)
            {
                RequestClose();
                return;
            }
            if(PageCount>1 && PageRail.Contains(e.Location)) {
                int page=(e.Y-PageRail.Top)*PageCount/PageRail.Height;
                int delta=page-PageStart/PageLimit;
                if(delta!=0) ChangePage(delta);
                return;
            }
            int index = IndexAt(e.Location);
            if (index >= 0) SelectSegment(index);
            else if (index == -2 && currentGroup >= 0) GoBack();
            else RequestClose();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape || e.KeyCode == Keys.Back)
            {
                if (currentGroup >= 0) GoBack();
                else RequestClose();
            }
            else if (e.KeyCode == Keys.PageUp || e.KeyCode == Keys.PageDown)
            {
                ChangePage(e.KeyCode == Keys.PageDown ? 1 : -1);
                e.Handled = true;
            }
            else if (CurrentCount > 0 && (e.KeyCode == Keys.Right || e.KeyCode == Keys.Down ||
                e.KeyCode == Keys.Left || e.KeyCode == Keys.Up))
            {
                keyboardPointer = Cursor.Position;
                bool forward = e.KeyCode == Keys.Right || e.KeyCode == Keys.Down;
                ChangeHover(hovered < 0 ? (forward ? 0 : CurrentCount - 1)
                    : (hovered + CurrentCount + (forward ? 1 : -1)) % CurrentCount);
                Invalidate();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Enter && hovered >= 0)
            {
                SelectSegment(hovered);
            }
            else
            {
                int number = -1;
                if (e.KeyCode >= Keys.D1 && e.KeyCode <= Keys.D9)
                    number = e.KeyCode - Keys.D1;
                else if (e.KeyCode >= Keys.NumPad1 && e.KeyCode <= Keys.NumPad9)
                    number = e.KeyCode - Keys.NumPad1;
                else if (e.KeyCode == Keys.D0 || e.KeyCode == Keys.NumPad0)
                    number = 9;

                if (number >= 0 && number < CurrentCount)
                    SelectSegment(number);
            }
        }

        private void GoBack()
        {
            currentGroup = -1;
            hovered = -1;
            StartGalaxyAnimation();
            Invalidate();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible)
            {
                if (galaxyTimer != null) galaxyTimer.Stop();
                ReleaseFrame();
            }
        }

        private void SelectSegment(int index)
        {
            if (currentGroup < 0)
            {
                if (index < 0 || index >= CurrentCount) return;
                index += groupOffset;
                if (groups[index].Apps.Count == 1)
                {
                    Launch(groups[index].Apps[0]);
                    return;
                }
                currentGroup = index;
                appOffset = 0;
                hovered = -1;
                StartGalaxyAnimation();
                Invalidate();
            }
            else
            {
                if (index < 0 || index >= CurrentCount) return;
                Launch(groups[currentGroup].Apps[appOffset+index]);
            }
        }

        // Returns segment index, -2 for the center circle, -1 for outside.
        private int IndexAt(Point point)
        {
            int count = CurrentCount;
            if (count == 0) return -1;

            if (IsGalaxyLayout)
            {
                double ease = shownEase;
                List<PointF> centers = GetGalaxyCenters(count, ease);
                float orbRadius = DisplayRadius(count);
                // Check visible tiles before labels while the constellation expands.
                int nearest = -1;
                double best = double.MaxValue;
                for (int i = centers.Count - 1; i >= 0; i--)
                {
                    double odx = point.X - centers[i].X;
                    double ody = point.Y - centers[i].Y;
                    double distanceSquared = odx * odx + ody * ody;
                    if (distanceSquared < best && Math.Abs(odx) <= orbRadius + 6 && Math.Abs(ody) <= orbRadius + 6)
                    {
                        best = distanceSquared;
                        nearest = i;
                    }
                }
                if (nearest >= 0) return nearest;
                if (CaptionOpacity > 0.25)
                    for (int i = 0; i < centers.Count; i++)
                    {
                        double dyLabel = point.Y - centers[i].Y - orbRadius;
                        if (Math.Abs(point.X - centers[i].X) <= 72 && dyLabel >= 0 && dyLabel <= 32)
                            return i;
                    }
                double cdx = point.X - Width / 2.0;
                double cdy = point.Y - (Height / 2.0 - 10);
                if (Math.Abs(cdx) <= 124 && Math.Abs(cdy) <= 50 ||
                    Math.Abs(cdx)<=52 && cdy>=-10-51*Math.Min(1.65,Math.Max(0.78,(Height-360)/300.0)) && cdy<0) return -2;
                return -1;
            }
            double dx = point.X - Width / 2.0;
            double dy = point.Y - Height / 2.0;
            double distance = Math.Sqrt(dx * dx + dy * dy);
            if (distance < 100) return -2;
            if (distance > 242) return -1;

            double angle = Math.Atan2(dy, dx) * 180.0 / Math.PI + 90.0;
            if (angle < 0) angle += 360.0;
            double sweep = 360.0 / count;
            return (int)Math.Floor((angle + sweep / 2.0) / sweep) % count;
        }

        #if DISCOVERY_TESTS
        internal bool CaptureSelection=false;
        internal AppItem TestSelection;
        #endif
        private void Launch(AppItem app)
        {
            #if DISCOVERY_TESTS
            if(CaptureSelection) { TestSelection=app; return; }
            #endif
            Hide();
            try
            {
                ProcessStartInfo start = new ProcessStartInfo();
                string target = Environment.ExpandEnvironmentVariables(app.Path);
                if (target.StartsWith("shell:", StringComparison.OrdinalIgnoreCase))
                {
                    start.FileName = "explorer.exe";
                    start.Arguments = target;
                }
                else
                {
                    start.FileName = target;
                }
                start.UseShellExecute = true;
                string folder = null;
                try { folder = Path.GetDirectoryName(start.FileName); }
                catch { }
                if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
                    start.WorkingDirectory = folder;
                Process.Start(start);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not open " + app.Name + ".\n\n" + ex.Message +
                    "\n\nRight-click the tray icon, choose Settings, and check its path.",
                    "Orpuff", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

        }

        private static Color GroupColor(string groupName)
        {
            string name = groupName.ToLowerInvariant();
            if (name.Contains("3d")) return Color.FromArgb(255, 122, 26);
            if (name.Contains("video") || name.Contains("photo"))
                return Color.FromArgb(155, 110, 255);
            if (name.Contains("web")) return Color.FromArgb(66, 133, 244);
            if (name=="ai") return Color.FromArgb(156,106,255);
            if (name.Contains("code")) return Color.FromArgb(0, 178, 190);
            if (name.Contains("music") || name.Contains("media"))
                return Color.FromArgb(30, 200, 100);
            if (name.Contains("chat")) return Color.FromArgb(110, 120, 255);
            if (name.Contains("game")) return Color.FromArgb(240, 80, 110);
            if (name.Contains("office") || name.Contains("work"))
                return Color.FromArgb(235, 140, 40);
            if (name.Contains("windows") || name.Contains("tool"))
                return Color.FromArgb(0, 170, 220);
            if (name.Contains("file") || name.Contains("system"))
                return Color.FromArgb(240, 190, 50);
            if(name.Contains("browser")) return Color.FromArgb(66,133,244);
            if(name.Contains("editor") || name.Contains("development")) return Color.FromArgb(0,178,190);
            if(name.Contains("assistant") || name.Contains("design")) return Color.FromArgb(174,118,255);
            if(name.Contains("essential")) return Color.FromArgb(66,194,239);
            if(name.Contains("utilities")) return Color.FromArgb(255,185,58);
            int hash=17;
            foreach(char ch in name) hash=unchecked(hash*31+ch);
            return cloudPalette[(hash & Int32.MaxValue)%cloudPalette.Length];
        }

        private static readonly Color[] cloudPalette={Color.Coral,Color.MediumTurquoise,Color.CornflowerBlue,
            Color.Orchid,Color.SandyBrown,Color.MediumSpringGreen,Color.HotPink,Color.SkyBlue};
        private Point? cloudPointer;
        private float gazeX,gazeY;
        private double cloudTime;
        private Color cloudTint=Color.White;

        private readonly Random blinkRandom=new Random();
        private double nextBlink;
        private double Blink(double now)
        {
            if(!Pro.Active || !animations || now<nextBlink) return 0;
            double t=now-nextBlink;
            if(t>=0.20) {
                nextBlink=now+3.2+blinkRandom.NextDouble()*3.6;
                return 0;
            }
            return t<0.075 ? EaseOut(t/0.075) : 1-EaseOut(Math.Max(0,t-0.105)/0.095);
        }

        private void DrawCloud(Graphics g,float x,float y,float scale,int alpha,double now)
        {
            float blink=(float)Blink(now);
            int index=currentGroup>=0 ? currentGroup : hovered<0 ? -1 : groupOffset+hovered;
            Color target=!Pro.Active || index<0 ? Color.White : GroupColor(groups[index].Name);
            float dx=0,dy=0;
            if(Pro.Active && animations && cloudPointer.HasValue) {
                dx=cloudPointer.Value.X-x;
                dy=cloudPointer.Value.Y-y;
                float divisor=(float)Math.Max(95,Math.Sqrt(dx*dx+dy*dy));
                dx/=divisor;dy/=divisor;
            }
            float ease=animations && IsGalaxyLayout ? (float)(1-Math.Exp(-14*Math.Max(0,now-cloudTime))) : 1;
            cloudTime=now;
            gazeX+=(dx-gazeX)*ease;
            gazeY+=(dy-gazeY)*ease;
            cloudTint=Color.FromArgb(BlendChannel(cloudTint.R,target.R,ease),
                BlendChannel(cloudTint.G,target.G,ease),BlendChannel(cloudTint.B,target.B,ease));
            var saved=g.Save();
            g.TranslateTransform(x,y);
            g.ScaleTransform(scale,scale);
            g.RotateTransform(5*gazeX);
            using(var gold=new Pen(Color.FromArgb(alpha,255,185,41),3.3f))
            using(var ink=new Pen(Color.FromArgb(alpha,53,34,155),3f))
            using(var fill=new SolidBrush(Color.FromArgb(alpha,cloudTint)))
            using(var outline=new Pen(Color.FromArgb(alpha/2,156,145,242),1f))
            using(var p=new GraphicsPath()) {
                gold.StartCap=gold.EndCap=ink.StartCap=ink.EndCap=LineCap.Round;
                g.DrawLine(gold,0,-23,0,-30);
                for(int side=-1;side<=1;side+=2) {
                    g.DrawLine(gold,side*13,-19,side*17,-25);
                    g.DrawLine(gold,side*20,-9,side*27,-12);
                }
                p.AddBezier(-14,16,-28,16,-29,-2,-17,-5);
                p.AddBezier(-17,-5,-17,-14,-8,-20,1,-16);
                p.AddBezier(1,-16,9,-20,18,-14,18,-5);
                p.AddBezier(18,-5,29,-1,27,16,14,16);
                p.CloseFigure();
                g.FillPath(fill,p);
                g.DrawPath(outline,p);
                g.TranslateTransform(gazeX*4,gazeY*3);
                for(int side=-1;side<=1;side+=2) {
                    float ex=side*7;
                    if(gazeX*gazeX+gazeY*gazeY<0.04f)
                        g.DrawBezier(ink,ex-3,1,ex-1,-2+3*blink,ex+1,-2+3*blink,ex+3,1);
                    else {
                        ex+=gazeX;
                        if(blink<0.65f) g.DrawLine(ink,ex,-2+3*blink,ex,1-blink);
                        else g.DrawLine(ink,ex-2.4f*blink,0.5f,ex+2.4f*blink,0.5f);
                    }
                }
                g.DrawBezier(ink,-4,6,-2,9,2,9,4,6);
            }
            g.Restore(saved);
        }

        private static int BlendChannel(int from,int to,float ease)
        {
            int value=(int)Math.Round(from+(to-from)*ease);
            return ease>0 && value==from ? from+Math.Sign(to-from) : value;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            RenderGlass();
        }


        private void ChangeHover(int next)
        {
            previousHover = hovered;
            hovered = next;
            if (!animations || !IsGalaxyLayout || closing) return;
            highlight.Restart();
            galaxyTimer.Interval = 15;
            galaxyTimer.Start();
        }

        private void StartGalaxyAnimation(bool initial = false)
        {
            if(initial) {
                skyX=skyY=aimX=aimY=0;
                cloudPointer=null;
                cloudTime=0;
                gazeX=gazeY=0;
                cloudTint=Color.White;
                lastSkyTime=0;
                nextBlink=2.4+blinkRandom.NextDouble()*2.2;
                if(animations) skyClock.Restart();
                else skyClock.Reset();
            }
            keyboardPointer = null;
            opening = initial;
            closing = false;
            previousHover = -1;
            highlight.Reset();
            motion.Restart();
            galaxyTimer.Interval = 15;
            if (animations) galaxyTimer.Start();
        }

        private static double EaseOut(double time)
        {
            double remaining = 1 - Math.Min(1, time);
            return 1 - remaining * remaining * remaining;
        }

        private double GalaxyEase()
        {
            if (!animations) return 1;
            double entry = EaseOut(motion.Elapsed.TotalMilliseconds / 260);
            return closing ? entry * (1 - EaseOut(exitMotion.Elapsed.TotalMilliseconds / 145)) : entry;
        }

        private double OpeningAlpha()
        {
            return !animations || !opening ? 1 :
                Math.Max(0.04, EaseOut(motion.Elapsed.TotalMilliseconds / 185));
        }

        private double CloseFade()
        {
            if (!closing || !animations) return OpeningAlpha();
            double t = Math.Min(1, exitMotion.Elapsed.TotalMilliseconds / 145);
            return closeOpacity * (1 - t * t * (3 - 2 * t));
        }

        private float GalaxyOrbRadius(int count)
        {
            float size = count > 8 ? 40 : 45;
            return Math.Min(size, Math.Min(Width, Height) * 0.057f);
        }

        // The launch burst uses the same sampled clock as floating and hit testing.
        // It completes independently of the close animation, so closing never
        // replays the burst in reverse.
        private const double BurstDuration = 0.54;
        private double BurstTime
        {
            get { return animations && opening ? Math.Min(1, shownSeconds / BurstDuration) : 1; }
        }

        private double CaptionOpacity
        {
            get { return EaseOut(Math.Max(0, (BurstTime - 0.28) / 0.38)); }
        }

        private float DisplayRadius(int count)
        {
            return GalaxyOrbRadius(count) * (float)((0.91 + 0.09 * shownEase) *
                (0.16 + 0.84 * EaseOut(BurstTime)));
        }

        private List<PointF> GetGalaxyCenters(int count, double ease)
        {
            List<PointF> centers = new List<PointF>();
            float centerX = Width / 2f;
            float centerY = Height / 2f - 10f;
            double scale = count <= 4 ? 0.74 : (count <= 6 ? 0.88 : 1.0);
            double t = BurstTime;
            double travel = (0.89 + 0.11 * ease) * (0.055 + 0.945 * EaseOut(t));
            double radiusX = Math.Min(Width * 0.345, 390) * scale * travel;
            double radiusY = Math.Min(Height * 0.31, 276) * scale * travel;

            for (int i = 0; i < count; i++)
            {
                double angle = i * 2 * Math.PI / count - Math.PI / 2 - 0.24 * (1-t) * (1-t);
                float targetX = centerX + (float)(Math.Cos(angle) * radiusX);
                float targetY = centerY + (float)(Math.Sin(angle) * radiusY);
                if (animations)
                {
                    // Stagger the cycles and ease the drift in after the opening motion.
                    double phase = i * 2.4;
                    double weight = ease * EaseOut(shownSeconds / 0.85);
                    targetX += (float)(2.4 * weight * Math.Sin(shownSeconds * 0.91 + phase));
                    targetY += (float)(4.2 * weight * Math.Sin(shownSeconds * 1.26 + phase + 0.7));
                }
                centers.Add(new PointF(targetX, targetY));
            }
            return centers;
        }

        private static GraphicsPath RoundedRect(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float diameter = radius * 2;
            path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
            path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
            path.AddArc(rect.Right - diameter, rect.Bottom - diameter,
                diameter, diameter, 0, 90);
            path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        private void EnsureBackground()
        {
            if (galaxyBackground != null && galaxyBackground.Size == Size) return;
            if (galaxyBackground != null) galaxyBackground.Dispose();
            galaxyBackground = CreateGalaxyBackground();
        }

        private Bitmap CreateGalaxyBackground()
        {
            Bitmap bitmap = new Bitmap(Width, Height,
                System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                using (LinearGradientBrush bg = new LinearGradientBrush(
                    new Rectangle(0, 0, Width, Height),
                    IsLightTheme ? Color.FromArgb(249,245,248,255) :
                    IsNeonTheme ? Color.FromArgb(244,6,4,23) :
                    IsOrbitalTheme ? Color.FromArgb(216,12,18,32) : Color.FromArgb(240,22,26,33),
                    IsLightTheme ? Color.FromArgb(248,224,232,251) :
                    IsNeonTheme ? Color.FromArgb(244,37,6,61) :
                    IsOrbitalTheme ? Color.FromArgb(224,23,22,38) : Color.FromArgb(242,31,37,46),
                    LinearGradientMode.ForwardDiagonal))
                    g.FillRectangle(bg, 0, 0, Width, Height);

                Color[] nebulaColors = new Color[]
                {
                    Color.FromArgb(56, 80, 255),
                    Color.FromArgb(150, 60, 255),
                    Color.FromArgb(255, 80, 170),
                    Color.FromArgb(40, 200, 220),
                    Color.FromArgb(90, 60, 255)
                };
                if (IsNeonTheme) nebulaColors = new[] { Color.Cyan, Color.Magenta, Color.DeepPink, Color.BlueViolet, Color.DeepSkyBlue };
                int strength = IsNeonTheme ? 90 : IsLightTheme ? 22 : IsOrbitalTheme ? 46 : 0;
                float[,] nebulaSpots = new float[,]
                {
                    { 0.22f, 0.28f }, { 0.80f, 0.22f }, { 0.72f, 0.78f },
                    { 0.18f, 0.80f }, { 0.52f, 0.46f }
                };
                for (int n = 0; strength > 0 && n < nebulaColors.Length; n++)
                {
                    float nx = Width * nebulaSpots[n, 0];
                    float ny = Height * nebulaSpots[n, 1];
                    float baseRadius = Math.Min(Width, Height) * 0.34f;
                    using (GraphicsPath cloud = new GraphicsPath())
                    {
                        cloud.AddEllipse(nx - baseRadius, ny - baseRadius * 0.72f,
                            baseRadius * 2, baseRadius * 1.44f);
                        using (PathGradientBrush haze = new PathGradientBrush(cloud))
                        {
                            haze.CenterColor = Color.FromArgb(strength, nebulaColors[n]);
                            haze.SurroundColors = new Color[] { Color.FromArgb(0, nebulaColors[n]) };
                            g.FillPath(haze, cloud);
                        }
                    }
                }

                Random starRandom = new Random(1234);
                for (int s = 0; s < 78; s++)
                {
                    float sx = (float)starRandom.NextDouble() * Width;
                    float sy = (float)starRandom.NextDouble() * Height;
                    float size = 1f + (float)starRandom.NextDouble() * 2.2f;
                    int alpha = 25 + starRandom.Next(65);
                    using (SolidBrush brush = new SolidBrush(
                        IsLightTheme ? Color.FromArgb(alpha,87,91,174) : Color.FromArgb(strength==0 ? alpha/3 : alpha,220,230,255)))
                        g.FillEllipse(brush, sx, sy, size, size);
                }
            }
            return bitmap;
        }

        private void DrawStarburst(Graphics g, float cx, float cy, List<PointF> centers)
        {
            double t = BurstTime;
            if (t >= 1) return;
            float light = (float)((1 - t) * (1 - t));
            float reach = Math.Min(Height * 0.46f, Width * 0.35f);
            float glow = reach * (0.17f + 0.45f * (float)t);
            using (GraphicsPath disk = new GraphicsPath())
            {
                disk.AddEllipse(cx - glow, cy - glow, 2 * glow, 2 * glow);
                using (PathGradientBrush haze = new PathGradientBrush(disk))
                {
                    haze.CenterColor = Color.FromArgb((int)(245 * light), 218, 231, 255);
                    haze.SurroundColors = new[] { Color.FromArgb(0, 112, 86, 255) };
                    g.FillPath(haze, disk);
                }
            }

            // Tapered beams track the tiles. Their tails catch up as they settle.
            foreach (PointF tile in centers)
            {
                float dx = tile.X - cx, dy = tile.Y - cy;
                float tail = (float)(t * t);
                float x = cx + dx * tail, y = cy + dy * tail;
                if (Math.Abs(tile.X - x) + Math.Abs(tile.Y - y) < 2) continue;
                using (LinearGradientBrush ray = new LinearGradientBrush(new PointF(x, y), tile,
                    Color.FromArgb((int)(175 * light), 178, 217, 255),
                    Color.FromArgb(0, 158, 113, 255)))
                    g.FillPolygon(ray, new[] { new PointF(x, y),
                        new PointF(tile.X - dy * 0.085f, tile.Y + dx * 0.085f),
                        new PointF(tile.X + dy * 0.085f, tile.Y - dx * 0.085f) });
            }

            // Stable per-star directions and speeds prevent flicker between frames.
            using (Pen streak = new Pen(Color.White))
            using (SolidBrush spark = new SolidBrush(Color.White))
            {
                for (int i = 0; i < 96; i++)
                {
                    double angle = i * 2.399963;
                    float length = reach * (0.32f + (i * 37 % 89) / 100f);
                    float dx = (float)Math.Cos(angle) * length * 1.32f;
                    float dy = (float)Math.Sin(angle) * length;
                    float head = (float)EaseOut(t);
                    float tail = head * (1 - 0.38f * light);
                    Color hue = i % 3 == 0 ? Color.FromArgb(209, 177, 255) : Color.FromArgb(160, 220, 255);
                    streak.Color = Color.FromArgb((int)(194 * light), hue);
                    spark.Color = Color.FromArgb((int)(255 * (1 - t)), hue);
                    float x = cx + dx * head, y = cy + dy * head;
                    g.DrawLine(streak, cx + dx * tail, cy + dy * tail, x, y);
                    float r = i % 5 == 0 ? 1.8f : 1;
                    g.FillEllipse(spark, x - r, y - r, r * 2, r * 2);
                }
            }
        }

        // Keep the backdrop on its own clock across page and group transitions.
        // Only scenery responds to the pointer. Hit testing uses the original centers.
        private void DrawDrift(Graphics g,float cx,float cy,double time)
        {
            if(!animations || time<=0.28) return;
            float blend=(float)(1-Math.Exp(-6*Math.Max(0,time-lastSkyTime)));
            lastSkyTime=time;
            skyX+=(aimX-skyX)*blend;
            skyY+=(aimY-skyY)*blend;
            float fade=(float)EaseOut((time-0.28)/0.85);
            using(var dust=new SolidBrush(Color.White)) {
                for(int i=0;i<64;i++) {
                    double phase=i*2.39996323;
                    float depth=(i%5+1)/5f;
                    double angle=phase+time*(0.008+depth*0.016);
                    double orbit=0.17+0.5*((i*37)%67)/67.0;
                    float x=cx+(float)(Width*orbit*Math.Cos(angle))-depth*skyX;
                    float y=cy+(float)(Height*orbit*Math.Sin(angle))-depth*skyY;
                    float pulse=(float)(0.5+0.5*Math.Sin(phase+time*(0.65+depth)));
                    float size=1+depth*1.8f;
                    Color tint=IsLightTheme ? Color.FromArgb(100,83,199) : i%3==0 ? Color.FromArgb(147,222,255) : Color.FromArgb(209,187,255);
                    if(depth>0.7f) {
                        dust.Color=Color.FromArgb((int)(fade*(9+13*pulse)),tint);
                        g.FillEllipse(dust,x-size*2,y-size*2,size*4,size*4);
                    }
                    dust.Color=Color.FromArgb((int)(fade*(46+104*pulse)),tint);
                    g.FillEllipse(dust,x-size/2,y-size/2,size,size);
                }
            }
        }

        private void DrawGalaxy(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint =
                System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            double ease = shownEase;
            float centerX = Width / 2f;
            float centerY = Height / 2f - 10f;
            int count = CurrentCount;
            List<PointF> centers = GetGalaxyCenters(count, ease);
            float orbRadius = DisplayRadius(count);

            EnsureBackground();
            g.CompositingMode = CompositingMode.SourceCopy;
            g.DrawImageUnscaled(galaxyBackground, 0, 0);
            g.CompositingMode = CompositingMode.SourceOver;
            DrawDrift(g,centerX,centerY,skyClock.Elapsed.TotalSeconds);
            DrawStarburst(g, centerX, centerY, centers);

            double focus = animations && highlight.IsRunning
                ? EaseOut(highlight.Elapsed.TotalMilliseconds / 125) : 1;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            // App / group orbs.
            for (int i = 0; i < count; i++)
            {
                string name;
                Color accent;
                Bitmap icon = null;
                if (currentGroup < 0)
                {
                    name = groups[groupOffset + i].Name;
                    accent = GroupColor(name);
                    if (i < icons.Count && icons[groupOffset + i].Count > 0)
                        icon = icons[groupOffset + i][0];
                }
                else
                {
                    name = groups[currentGroup].Apps[appOffset+i].Name;
                    accent = GroupColor(groups[currentGroup].Name);
                    if (currentGroup < icons.Count &&
                        appOffset+i < icons[currentGroup].Count)
                        icon = icons[currentGroup][appOffset+i];
                }

                PointF orb = centers[i];
                float amount = i == hovered ? (float)focus :
                    i == previousHover ? (float)(1 - focus) : 0;
                float radius = orbRadius * (1 + 0.085f * amount);
                float y = orb.Y - 4 * amount;
                RectangleF tile = new RectangleF(orb.X - radius, y - radius, radius * 2, radius * 2);
                if(amount>0 && animations) {
                    float reach=radius*1.95f;
                    using(var glow=new GraphicsPath()) {
                        glow.AddEllipse(orb.X-reach,y-reach,reach*2,reach*2);
                        using(var halo=new PathGradientBrush(glow)) {
                            halo.CenterColor=Color.FromArgb((int)(128*amount),accent);
                            halo.SurroundColors=new[]{Color.FromArgb(0,accent)};
                            g.FillPath(halo,glow);
                        }
                    }
                }
                RectangleF shadow = tile;
                shadow.Offset(0, 4);
                using (GraphicsPath under = RoundedRect(shadow, radius * 0.52f))
                using (SolidBrush shade = new SolidBrush(Color.FromArgb(38, 0, 0, 12)))
                    g.FillPath(shade, under);
                using (GraphicsPath shape = RoundedRect(tile, radius * 0.52f))
                using (LinearGradientBrush glass = new LinearGradientBrush(tile,
                    IsLightTheme ? Color.White : IsNeonTheme ? Color.FromArgb(40,23,74) :
                        IsOrbitalTheme ? Color.FromArgb(232,67,76,100) : Color.FromArgb(55,62,74),
                        IsLightTheme ? Color.FromArgb(238,242,255) : IsNeonTheme ? Color.FromArgb(13,10,36) :
                        IsOrbitalTheme ? Color.FromArgb(235,35,40,59) : Color.FromArgb(39,44,54),
                    LinearGradientMode.Vertical))
                using (SolidBrush tint = new SolidBrush(Color.FromArgb((int)(100 * amount), accent)))
                using (Pen edge = new Pen(IsNeonTheme ? Color.FromArgb(195+(int)(60*amount),accent) :
                        IsLightTheme ? Color.FromArgb(62+(int)(155*amount),73,59,159) :
                        Color.FromArgb(56+(int)(180*amount),224,235,255),1+amount))
                {
                    g.FillPath(glass, shape);
                    g.FillPath(tint, shape);
                    g.DrawPath(edge, shape);
                }

                if (currentGroup < 0 && icons[groupOffset + i].Count > 1)
                {
                    float side = radius * 0.61f;
                    for (int j = 0; j < Math.Min(4, icons[groupOffset + i].Count); j++)
                    {
                        float x = orb.X + (j % 2 == 0 ? -0.69f : 0.08f) * radius;
                        float top = icons[groupOffset + i].Count == 2 ? y - side / 2 : y + (j < 2 ? -0.69f : 0.08f) * radius;
                        g.DrawImage(icons[groupOffset + i][j], new RectangleF(x, top, side, side));
                    }
                }
                else if (icon != null)
                {
                    float side = radius * 1.16f;
                    g.DrawImage(icon, new RectangleF(orb.X - side / 2, y - side / 2, side, side));
                }
                else DrawLabel(g, "+", orb.X, y - 14, 48, true, 16);

                DrawLabel(g, (i < 10 ? ((i + 1) % 10) + "  ·  " : "") + name,
                    orb.X, orb.Y + orbRadius + 9, 150, false, 10.5f);
            }

            int opacity = (int)(255 * CaptionOpacity);
            if (opacity == 0) return;
            string title;
            string subtitle;
            if (currentGroup < 0 && hovered >= 0)
            {
                title = groups[groupOffset + hovered].Name;
                int total = groups[groupOffset + hovered].Apps.Count;
                subtitle = total == 1 ? "Enter to open" : total + " apps  ·  Enter to explore";
            }
            else if (currentGroup < 0)
            {
                title = "";
                subtitle = "← →  Navigate     Esc  Close";
            }
            else if (hovered >= 0)
            {
                title = groups[currentGroup].Apps[appOffset+hovered].Name;
                subtitle = "Enter to open";
            }
            else
            {
                title = groups[currentGroup].Name;
                subtitle = "← →  Navigate     Esc  Back";
            }

            // The caption shares the focused tile's light. Keep its back target fixed.
            int selected=currentGroup>=0 ? currentGroup : hovered>=0 ? groupOffset+hovered : -1;
            Color hue=selected>=0 ? GroupColor(groups[selected].Name) : Color.FromArgb(160,146,255);
            RectangleF pill=new RectangleF(centerX-124,centerY-17,248,72);
            using(var pool=new GraphicsPath()) {
                pool.AddEllipse(centerX-168,centerY-83,336,166);
                using(var haze=new PathGradientBrush(pool)) {
                    haze.CenterColor=IsLightTheme ? Color.FromArgb(opacity*190/255,255,255,255) : Color.FromArgb(opacity*145/255,13,16,34);
                    haze.SurroundColors=new[]{Color.FromArgb(0,13,16,34)};
                    g.FillPath(haze,pool);
                }
            }
            using(var light=new GraphicsPath()) {
                light.AddEllipse(centerX-118,centerY-65,236,76);
                using(var bloom=new PathGradientBrush(light)) {
                    bloom.CenterColor=Color.FromArgb(opacity*(selected<0 ? 45 : 70)/255,hue);
                    bloom.SurroundColors=new[]{Color.FromArgb(0,hue)};
                    g.FillPath(bloom,light);
                }
            }
            float cloudScale=Math.Min(1.65f,Math.Max(0.78f,(Height-360)/300f));
            DrawCloud(g,centerX,centerY-10-18*cloudScale,cloudScale,opacity,skyClock.Elapsed.TotalSeconds);
            using (Font titleFont = Appearance.Type(15f, FontStyle.Bold))
            using (SolidBrush brush = new SolidBrush(Color.FromArgb(opacity, labelHoverColor)))
            using (StringFormat format = new StringFormat())
            {
                format.Alignment = StringAlignment.Center;
                format.FormatFlags = StringFormatFlags.NoWrap;
                format.Trimming = StringTrimming.EllipsisCharacter;
                g.DrawString(title, titleFont, brush,
                    new RectangleF(pill.X, pill.Y + 11, pill.Width, 29), format);
            }
            using (Font subtitleFont = Appearance.Type( 9f))
            using (SolidBrush brush = new SolidBrush(
                IsLightTheme ? Color.FromArgb(opacity,55,62,89) : Color.FromArgb(opacity,192,201,226)))
            using (StringFormat format = new StringFormat())
            {
                format.Alignment = StringAlignment.Center;
                g.DrawString(subtitle, subtitleFont, brush,
                    new RectangleF(pill.X, pill.Y + (title.Length==0 ? 21 : 43), pill.Width, 20), format);
            }
        }

        private void DrawWheel(Graphics g)
        {
            var state=g.Save();
            DrawContents(g);
            g.Restore(state);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            DrawPageRail(g);
        }

        private void DrawContents(Graphics g)
        {
            if (IsGalaxyLayout)
            {
                DrawGalaxy(g);
                return;
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint =
                System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            if (animations)
            {
                double radialEase = shownEase;
                float scale = (float)(0.88 + 0.12 * radialEase);
                g.TranslateTransform(Width / 2f, Height / 2f);
                g.ScaleTransform(scale, scale);
                g.TranslateTransform(-Width / 2f, -Height / 2f);
            }

            float centerX = Width / 2f;
            float centerY = Height / 2f;
            float outerRadius = 242f;
            float innerRadius = 100f;
            RectangleF outer = new RectangleF(centerX - outerRadius, centerY - outerRadius,
                outerRadius * 2, outerRadius * 2);
            RectangleF inner = new RectangleF(centerX - innerRadius, centerY - innerRadius,
                innerRadius * 2, innerRadius * 2);

            if (IsOrbitalTheme || IsNeonTheme)
            {
                Color top = IsNeonTheme
                    ? Color.FromArgb(8, 8, 18) : Color.FromArgb(13, 18, 38);
                Color bottom = IsNeonTheme
                    ? Color.FromArgb(22, 10, 38) : Color.FromArgb(24, 18, 52);
                using (LinearGradientBrush background = new LinearGradientBrush(
                    new Rectangle(0, 0, Width, Height), top, bottom,
                    LinearGradientMode.ForwardDiagonal))
                    g.FillEllipse(background, 2, 2, Width - 4, Height - 4);
            }
            else
            {
                Color bg = IsLightTheme
                    ? Color.FromArgb(242, 244, 248)
                    : Color.FromArgb(23, 25, 31);
                using (SolidBrush background = new SolidBrush(bg))
                    g.FillEllipse(background, 2, 2, Width - 4, Height - 4);
            }

            if (IsOrbitalTheme || IsNeonTheme)
            {
                // Frosted-glass sheen across the top half.
                using (GraphicsPath sheenPath = new GraphicsPath())
                {
                    sheenPath.AddEllipse(2, 2, Width - 4, Height - 4);
                    Region oldClip = g.Clip;
                    g.SetClip(sheenPath);
                    using (LinearGradientBrush sheen = new LinearGradientBrush(
                        new Rectangle(0, 0, Width, Height / 2),
                        Color.FromArgb(46, 255, 255, 255),
                        Color.FromArgb(0, 255, 255, 255),
                        LinearGradientMode.Vertical))
                        g.FillRectangle(sheen, 0, 0, Width, Height / 2);
                    g.Clip = oldClip;
                }
            }

            int count = CurrentCount;
            if (count > 0)
            {
                float sweep = 360f / count;
                for (int i = 0; i < count; i++)
                {
                    Color accent = currentGroup < 0
                        ? GroupColor(groups[groupOffset + i].Name)
                        : GroupColor(groups[currentGroup].Name);
                    float start = -90f + i * sweep - sweep / 2f + 2f;
                    float segmentSweep = sweep - 4f;

                    using (GraphicsPath segment = new GraphicsPath())
                    {
                        segment.AddArc(outer, start, segmentSweep);
                        segment.AddArc(inner, start + segmentSweep, -segmentSweep);
                        segment.CloseFigure();

                        if (i == hovered && (IsOrbitalTheme || IsNeonTheme))
                        {
                            // Soft glow behind the hovered segment.
                            for (int glow = 12; glow >= 4; glow -= 4)
                            {
                                using (Pen glowPen = new Pen(
                                    Color.FromArgb(28, accent), glow))
                                {
                                    glowPen.LineJoin = LineJoin.Round;
                                    g.DrawPath(glowPen, segment);
                                }
                            }
                            using (LinearGradientBrush brush = new LinearGradientBrush(
                                segment.GetBounds(),
                                Color.FromArgb(37, 99, 235),
                                Color.FromArgb(124, 58, 237),
                                LinearGradientMode.ForwardDiagonal))
                                g.FillPath(brush, segment);
                        }
                        else
                        {
                            Color fill;
                            if (IsLightTheme)
                                fill = i == hovered
                                    ? Color.FromArgb(219, 234, 254)
                                    : Color.White;
                            else if (IsOrbitalTheme)
                                fill = i == hovered
                                    ? Color.FromArgb(38, 46, 78)
                                    : Color.FromArgb(20, 26, 48);
                            else if (IsNeonTheme)
                                fill = i == hovered
                                    ? Color.FromArgb(34, 30, 58)
                                    : Color.FromArgb(16, 16, 28);
                            else
                                fill = i == hovered
                                    ? Color.FromArgb(44, 49, 62)
                                    : Color.FromArgb(31, 34, 42);
                            using (SolidBrush brush = new SolidBrush(fill))
                                g.FillPath(brush, segment);
                        }

                        Color border = IsLightTheme
                            ? Color.FromArgb(209, 213, 219)
                            : (IsOrbitalTheme || IsNeonTheme)
                                ? Color.FromArgb(110, 120, 150, 220)
                                : Color.FromArgb(44, 48, 59);
                        using (Pen pen = new Pen(border, 1f))
                            g.DrawPath(pen, segment);
                    }

                    // Colour appears only on the hovered segment.
                    if (i == hovered)
                    {
                        RectangleF rim = new RectangleF(
                            centerX - outerRadius + 3, centerY - outerRadius + 3,
                            (outerRadius - 3) * 2, (outerRadius - 3) * 2);
                        if (IsOrbitalTheme || IsNeonTheme)
                        {
                            using (Pen glowPen = new Pen(
                                Color.FromArgb(70, 96, 165, 250), 8f))
                                g.DrawArc(glowPen, rim, start, segmentSweep);
                        }
                        using (Pen rimPen = new Pen(
                            IsOrbitalTheme ? Color.FromArgb(147, 197, 253) : accent, 3f))
                            g.DrawArc(rimPen, rim, start, segmentSweep);
                    }

                    double angle = (-90.0 + i * sweep) * Math.PI / 180.0;
                    float itemRadius = (outerRadius + innerRadius) / 2f;
                    float itemX = centerX + (float)(Math.Cos(angle) * itemRadius);
                    float itemY = centerY + (float)(Math.Sin(angle) * itemRadius);

                    if (currentGroup < 0) DrawGroupItem(g, groupOffset + i, itemX, itemY);
                    else DrawAppItem(g, currentGroup, appOffset+i, itemX, itemY);
                }
            }

            Color centerFill = IsLightTheme
                ? Color.White
                : (IsOrbitalTheme || IsNeonTheme)
                    ? Color.FromArgb(16, 22, 44)
                    : Color.FromArgb(29, 32, 40);
            Color ringColor = IsLightTheme
                ? Color.FromArgb(209, 213, 219)
                : (IsOrbitalTheme || IsNeonTheme)
                    ? Color.FromArgb(59, 74, 130)
                    : Color.FromArgb(52, 57, 70);
            using (SolidBrush centerBrush = new SolidBrush(centerFill))
                g.FillEllipse(centerBrush, centerX - 88, centerY - 88, 176, 176);
            using (Pen centerPen = new Pen(ringColor, 1f))
                g.DrawEllipse(centerPen, centerX - 88, centerY - 88, 176, 176);

            if (IsOrbitalTheme)
            {
                // Thin blue-to-purple ring around the whole wheel.
                RectangleF ring = new RectangleF(4, 4, Width - 8, Height - 8);
                using (Pen bluePen = new Pen(Color.FromArgb(120, 59, 130, 246), 2f))
                    g.DrawArc(bluePen, ring, 180, 180);
                using (Pen purplePen = new Pen(Color.FromArgb(120, 168, 85, 247), 2f))
                    g.DrawArc(purplePen, ring, 0, 180);
            }
            else
            {
                using (Pen outerPen = new Pen(ringColor, 1f))
                    g.DrawEllipse(outerPen, 3, 3, Width - 6, Height - 6);
            }

            DrawCloud(g,centerX,centerY-43,1.17f,255,skyClock.Elapsed.TotalSeconds);
            string title;
            string subtitle;
            if (currentGroup < 0 && hovered >= 0)
            {
                title = groups[groupOffset + hovered].Name;
                subtitle = groups[groupOffset + hovered].Apps.Count +
                    (groups[groupOffset + hovered].Apps.Count == 1 ? " app" : " apps");
            }
            else if (currentGroup < 0)
            {
                title = "Orpuff";
                subtitle = hotkeyText;
            }
            else if (hovered >= 0)
            {
                title = groups[currentGroup].Apps[appOffset+hovered].Name;
                subtitle = groups[currentGroup].Name;
            }
            else
            {
                title = groups[currentGroup].Name;
                subtitle = "Esc = back";
            }

            float titleSize = title.Length > 15 ? 11.5f : 14f;
            using (Font titleFont = Appearance.Type( titleSize, FontStyle.Bold))
            using (SolidBrush titleBrush = new SolidBrush(labelHoverColor))
            using (StringFormat format = new StringFormat())
            {
                format.Alignment = StringAlignment.Center;
                format.LineAlignment = StringAlignment.Center;
                g.DrawString(title, titleFont, titleBrush,
                    new RectangleF(centerX - 80, centerY - 16, 160, 38), format);
            }

            using (Font subtitleFont = Appearance.Type( 8.5f))
            using (SolidBrush subtitleBrush = new SolidBrush(
                IsLightTheme ? Color.FromArgb(107, 114, 128)
                             : Color.FromArgb(140, 147, 162)))
            using (StringFormat format = new StringFormat())
            {
                format.Alignment = StringAlignment.Center;
                format.LineAlignment = StringAlignment.Near;
                g.DrawString(subtitle, subtitleFont, subtitleBrush,
                    new RectangleF(centerX - 76, centerY + 24, 152, 30), format);
            }
        }

        private void DrawGroupItem(Graphics g, int groupIndex, float itemX, float itemY)
        {
            AppGroup group = groups[groupIndex];

            // One representative icon only - calmer than a row of icons.
            if (groupIndex < icons.Count && icons[groupIndex].Count > 0 &&
                icons[groupIndex][0] != null)
            {
                g.DrawImage(icons[groupIndex][0],
                    new RectangleF(itemX - 18, itemY - 36, 36, 36));
            }

            DrawLabel(g, group.Name, itemX, itemY + 6,
                CurrentCount > 8 ? 104f : 118f,
                groupIndex == groupOffset + hovered, CurrentCount > 8 ? 8.5f : 9f);
        }

        private void DrawAppItem(Graphics g, int groupIndex, int appIndex,
            float itemX, float itemY)
        {
            if (groupIndex < icons.Count && appIndex < icons[groupIndex].Count &&
                icons[groupIndex][appIndex] != null)
            {
                g.DrawImage(icons[groupIndex][appIndex],
                    new RectangleF(itemX - 19, itemY - 34, 38, 38));
            }
            DrawLabel(g, groups[groupIndex].Apps[appIndex].Name,
                itemX, itemY + 10, 112f, appIndex == appOffset+hovered, 9f);
        }

        private void DrawLabel(Graphics g, string text, float centerX, float top,
            float width, bool bold, float size)
        {
            using (Font font = Appearance.Type( size,
                bold ? FontStyle.Bold : FontStyle.Regular))
            using (SolidBrush brush = new SolidBrush(
                IsGalaxyLayout
                    ? Color.FromArgb((int)(255 * CaptionOpacity), bold ? labelHoverColor : IsLightTheme ? labelColor : Color.FromArgb(220,226,238))
                    : (bold ? labelHoverColor : labelColor)))
            using (StringFormat format = new StringFormat())
            {
                format.Alignment = StringAlignment.Center;
                format.LineAlignment = StringAlignment.Near;
                format.Trimming = StringTrimming.EllipsisCharacter;
                if (IsGalaxyLayout) format.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(text, font, brush,
                    new RectangleF(centerX - width / 2f, top, width, 34), format);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (hotkeyRegistered)
                {
                    UnregisterHotKey(Handle, HOTKEY_ID);
                    hotkeyRegistered = false;
                }
                foreach (Bitmap icon in iconCache.Values) icon.Dispose();
                iconCache.Clear();
                icons.Clear();
                if (galaxyBackground != null)
                {
                    galaxyBackground.Dispose();
                    galaxyBackground = null;
                }
                ReleaseFrame();
                if (galaxyTimer != null) galaxyTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal class PromptForm : Form
    {
        private readonly TextBox input;

        private PromptForm(string title, string label, string initial)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(360, 130);
            Font = Appearance.Type( 10f);

            Label prompt = new Label();
            prompt.Text = label;
            prompt.SetBounds(15, 15, 330, 22);
            Controls.Add(prompt);

            input = new TextBox();
            input.Text = initial ?? "";
            input.SetBounds(15, 45, 330, 26);
            Controls.Add(input);

            Button ok = new Button();
            ok.Text = "OK";
            ok.DialogResult = DialogResult.OK;
            ok.SetBounds(190, 88, 75, 30);
            Controls.Add(ok);

            Button cancel = new Button();
            cancel.Text = "Cancel";
            cancel.DialogResult = DialogResult.Cancel;
            cancel.SetBounds(272, 88, 75, 30);
            Controls.Add(cancel);

            AcceptButton = ok;
            CancelButton = cancel;
        }

        public static string Ask(IWin32Window owner, string title,
            string label, string initial)
        {
            using (PromptForm form = new PromptForm(title, label, initial))
            {
                form.input.SelectAll();
                if (form.ShowDialog(owner) != DialogResult.OK) return null;
                string value = form.input.Text.Trim();
                return value.Length == 0 ? null : value;
            }
        }
    }

    internal class SettingsForm : Form
    {
        private readonly WheelConfig config;
        private readonly Func<string, string> applyHotkey;
        private readonly Action<WheelConfig, bool> saveConfig;

        private TextBox hotkeyBox;
        private Button captureButton;
        private ComboBox presetCombo;
        private ListBox groupList;
        private ListBox appList;
        private CheckBox startupCheck;
        private CheckBox autoUpdateCheck;
        private ComboBox themeCombo;
        private ComboBox layoutCombo;
        private CheckBox animationsCheck;
        private Label statusLabel;

        private string pendingHotkey;
        private bool capturing;
        private bool refreshing;

        public SettingsForm(WheelConfig config, bool startupEnabled,
            Func<string, string> applyHotkey,
            Action<WheelConfig, bool> saveConfig)
        {
            this.config = config;
            this.applyHotkey = applyHotkey;
            this.saveConfig = saveConfig;
            pendingHotkey = config.Hotkey;

            Text = "Orpuff Settings";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(740, 608);
            BackColor = Color.FromArgb(245, 247, 252);
            ForeColor = Color.FromArgb(25, 35, 57);
            Font = Appearance.Type( 10f);
            KeyPreview = true;

            Icon = RadialContext.CreateTrayIcon();
            using (var stream = typeof(SettingsForm).Assembly.GetManifestResourceStream("Orpuff.Header.png"))
            {
                if (stream != null)
                using (var image = Image.FromStream(stream))
                {
                    var logo = new PictureBox { Image = new Bitmap(image), SizeMode = PictureBoxSizeMode.Zoom,
                        AccessibleName = "Orpuff", Bounds = new Rectangle(20, 5, 123, 41) };
                    logo.Disposed += delegate { logo.Image.Dispose(); };
                    Controls.Add(logo);
                }
            }

            BuildHotkeySection();
            BuildGroupsSection();

            startupCheck = new CheckBox();
            startupCheck.Text = "Start Orpuff with Windows";
            startupCheck.Checked = startupEnabled;
            startupCheck.SetBounds(20, 486, 320, 24);
            Controls.Add(startupCheck);

            autoUpdateCheck = new CheckBox();
            autoUpdateCheck.Text = "Automatically add newly installed apps";
            autoUpdateCheck.Checked = config.AutoUpdate;
            autoUpdateCheck.SetBounds(20, 510, 380, 24);
            Controls.Add(autoUpdateCheck);

            animationsCheck = new CheckBox();
            animationsCheck.Text = "Animations";
            animationsCheck.Checked = config.Animations;
            animationsCheck.SetBounds(20, 534, 200, 24);
            Controls.Add(animationsCheck);

            Label themeLabel = new Label();
            themeLabel.Text = "Theme:";
            themeLabel.AccessibleDescription = "Launcher theme for both layouts. Click Save to apply.";
            themeLabel.SetBounds(430, 489, 55, 24);
            Controls.Add(themeLabel);

            themeCombo = new ComboBox();
            themeCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            themeCombo.Items.AddRange(new object[]
            {
                "Orbital Glass", "Calm Dark", "Neon", "Light Clean"
            });
            themeCombo.SetBounds(488, 486, 232, 28);
            int themeIndex = themeCombo.Items.IndexOf(config.Theme);
            themeCombo.SelectedIndex = themeIndex >= 0 ? themeIndex : 0;
            themeCombo.AccessibleName = "Launcher theme";
            Controls.Add(themeCombo);

            Label layoutLabel = new Label();
            layoutLabel.Text = "Layout:";
            layoutLabel.SetBounds(430, 515, 55, 24);
            Controls.Add(layoutLabel);

            layoutCombo = new ComboBox();
            layoutCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            layoutCombo.Items.AddRange(new object[]
            {
                "Galaxy Burst", "Radial Wheel"
            });
            layoutCombo.SetBounds(488, 512, 232, 28);
            int layoutIndex = layoutCombo.Items.IndexOf(config.Layout);
            layoutCombo.SelectedIndex = layoutIndex >= 0 ? layoutIndex : 0;
            Controls.Add(layoutCombo);

            statusLabel = new Label();
            statusLabel.Text = config.HotkeyChosen
                ? "Change anything, then click Save."
                : "First, choose the key that opens your wheel, then click Save.";
            statusLabel.ForeColor = Color.FromArgb(80, 80, 80);
            statusLabel.SetBounds(20, 562, 500, 34);
            Controls.Add(statusLabel);
            themeCombo.SelectedIndexChanged += delegate { statusLabel.Text = "Click Save to apply the theme to your launcher."; };

            Button save = MakeButton("Save", 560, 552, 80, delegate { Save(); });
            save.Font = Appearance.Type( 10f, FontStyle.Bold);
            Controls.Add(save);
            Controls.Add(MakeButton("Cancel", 648, 552, 80,
                delegate { Close(); }));

            var upgrade=MakeButton(Pro.Active?"Orpuff Pro":"Upgrade to Pro",439,9,148,delegate {Pro.Open(this);});
            upgrade.Click+=delegate {if(Pro.Active) upgrade.Text="Orpuff Pro";};
            Controls.Add(upgrade);
            Appearance.Attach(this,this,new Rectangle(598,9,122,33),save,config.LightSettings,
                delegate(bool light) {config.LightSettings=light;});
            RefreshGroups(0);
        }

        private void BuildHotkeySection()
        {
            GroupBox box = new GroupBox();
            box.Text = "Keyboard shortcut";
            box.SetBounds(20, 50, 700, 112);
            Controls.Add(box);

            Label label = new Label();
            label.Text = "Open wheel with:";
            label.SetBounds(15, 34, 125, 24);
            box.Controls.Add(label);

            hotkeyBox = new TextBox();
            hotkeyBox.ReadOnly = true;
            hotkeyBox.TabStop = false;
            hotkeyBox.BackColor = Color.White;
            hotkeyBox.ForeColor = Color.FromArgb(58, 60, 185);
            hotkeyBox.TextAlign = HorizontalAlignment.Center;
            hotkeyBox.Text = DisplayHotkey(pendingHotkey);
            hotkeyBox.Font = Appearance.Type( 11f, FontStyle.Bold);
            hotkeyBox.SetBounds(145, 30, 200, 28);
            box.Controls.Add(hotkeyBox);

            captureButton = MakeButton("Press a key...", 358, 29, 150,
                delegate { StartCapture(); });
            box.Controls.Add(captureButton);

            presetCombo = new ComboBox();
            presetCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            presetCombo.Items.AddRange(new object[]
            {
                "Ctrl+Alt+Space", "F8", "F9", "Ctrl+Shift+Space",
                "Ctrl+Alt+Q", "Ctrl+Shift+Q", "Alt+Q"
            });
            presetCombo.SetBounds(522, 30, 160, 28);
            presetCombo.Items.Insert(0, "Choose preset");
            presetCombo.SelectedIndex = 0;
            presetCombo.SelectedIndexChanged += delegate
            {
                if (presetCombo.SelectedIndex <= 0) return;
                SetPendingHotkey(presetCombo.SelectedItem.ToString(),
                    "Preset chosen. Click Save to use it.");
                presetCombo.SelectedIndex = 0;
            };
            box.Controls.Add(presetCombo);

            Label note = new Label();
            note.Text = "Record a shortcut or choose a preset. Use a function key or a combination like Ctrl + Shift + Space so you can still type normally.";
            note.ForeColor = Color.FromArgb(90, 90, 90);
            note.SetBounds(15, 68, 670, 38);
            box.Controls.Add(note);
        }

        private void BuildGroupsSection()
        {
            Label groupsLabel = new Label();
            groupsLabel.Text = "Groups";
            groupsLabel.Font = Appearance.Type( 10f, FontStyle.Bold);
            groupsLabel.SetBounds(20, 174, 300, 22);
            Controls.Add(groupsLabel);

            Label appsLabel = new Label();
            appsLabel.Text = "Apps in this group";
            appsLabel.Font = Appearance.Type( 10f, FontStyle.Bold);
            appsLabel.SetBounds(300, 174, 300, 22);
            Controls.Add(appsLabel);

            groupList = CreateList();
            groupList.SetBounds(20, 200, 250, 238);
            groupList.SelectedIndexChanged += delegate
            {
                if (!refreshing) RefreshApps(0);
            };
            groupList.DoubleClick += delegate { RenameGroup(); };
            Controls.Add(groupList);

            appList = CreateList();
            appList.SetBounds(300, 200, 420, 238);
            appList.DoubleClick += delegate { RenameApp(); };
            Controls.Add(appList);

            Controls.Add(MakeButton("Add group", 20, 448, 80,
                delegate { AddGroup(); }));
            Controls.Add(MakeButton("Rename", 106, 448, 80,
                delegate { RenameGroup(); }));
            Controls.Add(MakeButton("Remove", 192, 448, 78,
                delegate { RemoveGroup(); }));

            Controls.Add(MakeButton("Add app...", 300, 448, 95,
                delegate { AddApp(); }));
            Controls.Add(MakeButton("Rename", 398, 448, 73,
                delegate { RenameApp(); }));
            Controls.Add(MakeButton("Remove", 474, 448, 76,
                delegate { RemoveApp(); }));
            Controls.Add(MakeButton("Move", 553,448,68,delegate {
                if(SelectedGroup==null || appList.SelectedIndex<0) return;
                var dest=QuickDialogs.Destination(config,SelectedGroup.Name);
                if(ConfigManager.Move(config,SelectedGroup,appList.SelectedIndex,dest)) {
                    int index=config.Groups.IndexOf(config.FindGroup(dest.Trim()));
                    RefreshGroups(index);
                    RefreshApps(config.Groups[index].Apps.Count-1);
                    statusLabel.Text="Moved to "+dest+". Click Save to keep this choice.";
                }
            }));
            Controls.Add(MakeButton("Up", 624, 448, 41,
                delegate { MoveApp(-1); }));
            Controls.Add(MakeButton("Down", 667, 448, 53,
                delegate { MoveApp(1); }));
        }

        private ListBox CreateList()
        {
            ListBox list = new ListBox();
            list.BorderStyle = BorderStyle.None;
            list.IntegralHeight = false;
            list.DrawMode = DrawMode.OwnerDrawFixed;
            list.ItemHeight = 34;
            list.DrawItem += delegate(object sender, DrawItemEventArgs e)
            {
                if (e.Index < 0) return;
                bool active = (e.State & DrawItemState.Selected) != 0;
                using (SolidBrush fill = new SolidBrush(active ?
                    (config.LightSettings ? Color.FromArgb(228,233,255) : Color.FromArgb(65,54,119)) : list.BackColor))
                    e.Graphics.FillRectangle(fill, e.Bounds);
                if (active)
                    e.Graphics.FillRectangle(Brushes.SlateBlue, e.Bounds.Left, e.Bounds.Top, 3, e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, list.Items[e.Index].ToString(), e.Font,
                    Rectangle.Inflate(e.Bounds, -10, 0),
                    active && config.LightSettings ? Color.FromArgb(53, 53, 155) : ForeColor,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                    TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                e.DrawFocusRectangle();
            };
            return list;
        }

        private Button MakeButton(string text, int x, int y, int width,
            EventHandler handler)
        {
            Button button = new Button();
            button.Text = text;
            button.SetBounds(x, y, width, 32);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderColor = Color.FromArgb(209, 216, 231);
            button.BackColor = Color.White;
            button.ForeColor = text == "Remove" ? Color.FromArgb(177, 42, 66) : ForeColor;
            if (text == "Save")
            {
                button.BackColor = Color.FromArgb(74, 65, 205);
                button.ForeColor = Color.White;
                button.FlatAppearance.BorderSize = 0;
            }
            button.Click += handler;
            return button;
        }

        private AppGroup SelectedGroup
        {
            get
            {
                int index = groupList.SelectedIndex;
                if (index < 0 || index >= config.Groups.Count) return null;
                return config.Groups[index];
            }
        }

        private void RefreshGroups(int selectIndex)
        {
            refreshing = true;
            groupList.Items.Clear();
            foreach (AppGroup group in config.Groups)
                groupList.Items.Add(group.Name + "  (" + group.Apps.Count + ")");
            if (config.Groups.Count > 0)
                groupList.SelectedIndex = Math.Max(0,
                    Math.Min(selectIndex, config.Groups.Count - 1));
            refreshing = false;
            RefreshApps(0);
        }

        private void RefreshApps(int selectIndex)
        {
            appList.Items.Clear();
            AppGroup group = SelectedGroup;
            if (group == null) return;
            foreach (AppItem app in group.Apps)
                appList.Items.Add(app.Name);
            if (group.Apps.Count > 0)
                appList.SelectedIndex = Math.Max(0,
                    Math.Min(selectIndex, group.Apps.Count - 1));
        }

        private void StartCapture()
        {
            capturing = true;
            captureButton.Text = "Press keys now...";
            hotkeyBox.Text = "Waiting for keys...";
            statusLabel.Text = "Press the key or key combination now. Esc cancels.";
            ActiveControl = null;
            Focus();
        }

        private void StopCapture(string message)
        {
            capturing = false;
            captureButton.Text = "Press a key...";
            hotkeyBox.Text = DisplayHotkey(pendingHotkey);
            if (message != null) statusLabel.Text = message;
            ActiveControl = null;
            Focus();
        }

        private void SetPendingHotkey(string hotkey, string message)
        {
            pendingHotkey = hotkey;
            hotkeyBox.Text = DisplayHotkey(pendingHotkey);
            statusLabel.Text = message;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (capturing)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;

                if (e.KeyCode == Keys.Escape)
                {
                    StopCapture("Cancelled. Your opening key is still " +
                        DisplayHotkey(pendingHotkey) + ".");
                    return;
                }

                if (!WheelForm.IsShortcutKey(e.KeyCode))
                {
                    return; // Wait for the real key while modifiers are held.
                }

                List<string> parts = new List<string>();
                if (e.Control) parts.Add("Ctrl");
                if (e.Alt) parts.Add("Alt");
                if (e.Shift) parts.Add("Shift");
                parts.Add(CanonicalKeyName(e.KeyCode));

                pendingHotkey = string.Join("+", parts.ToArray());
                StopCapture("Key chosen: " + DisplayHotkey(pendingHotkey) +
                    ". Click Save to use it.");
                return;
            }
            base.OnKeyDown(e);
        }

        private static string CanonicalKeyName(Keys key)
        {
            if (key >= Keys.D0 && key <= Keys.D9)
                return ((int)key - (int)Keys.D0).ToString();
            if (key == Keys.Return) return "Enter";
            if (key == Keys.Back) return "Backspace";
            return key.ToString();
        }

        private static string DisplayHotkey(string hotkey)
        {
            return hotkey.Replace("+", " + ");
        }

        private bool IsRiskySingleKey(string hotkey)
        {
            if (hotkey.IndexOf('+') >= 0) return false;
            string key = hotkey.Trim();
            if (key.Length >= 2 && (key[0] == 'F' || key[0] == 'f'))
            {
                int number;
                if (int.TryParse(key.Substring(1), out number) &&
                    number >= 1 && number <= 24)
                    return false;
            }
            return true;
        }

        private void AddGroup()
        {
            string name = PromptForm.Ask(this, "Add group",
                "Group name (for example: Editing, Study, Social):", "");
            if (name == null) return;
            if (config.FindGroup(name) != null)
            {
                MessageBox.Show(this, "That group already exists.",
                    "Orpuff", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            config.Groups.Add(new AppGroup(name));
            RefreshGroups(config.Groups.Count - 1);
            statusLabel.Text = "Group added. Now add apps to it, then Save.";
        }

        private void RenameGroup()
        {
            AppGroup group = SelectedGroup;
            if (group == null) return;
            string name = PromptForm.Ask(this, "Rename group", "Group name:", group.Name);
            if (name == null) return;
            AppGroup existing = config.FindGroup(name);
            if (existing != null && existing != group)
            {
                MessageBox.Show(this, "That group already exists.",
                    "Orpuff", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            group.Name = name;
            RefreshGroups(groupList.SelectedIndex);
        }

        private void RemoveGroup()
        {
            AppGroup group = SelectedGroup;
            if (group == null) return;
            if (group.Apps.Count > 0)
            {
                DialogResult answer = MessageBox.Show(this,
                    "Remove \"" + group.Name + "\" and its " + group.Apps.Count +
                    " app(s) from the wheel? The apps themselves are not deleted.",
                    "Orpuff", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (answer != DialogResult.Yes) return;
            }
            int index = groupList.SelectedIndex;
            config.Groups.Remove(group);
            RefreshGroups(Math.Max(0, index - 1));
        }

        private void AddApp()
        {
            AppGroup group = SelectedGroup;
            if (group == null)
            {
                MessageBox.Show(this, "Add or select a group first.",
                    "Orpuff", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "Choose an app for " + group.Name;
                dialog.Filter = "Apps and shortcuts (*.exe;*.lnk)|*.exe;*.lnk|All files (*.*)|*.*";
                dialog.CheckFileExists = true;
                if (dialog.ShowDialog(this) != DialogResult.OK) return;

                string suggested = Path.GetFileNameWithoutExtension(dialog.FileName);
                if (suggested.EndsWith(" - Shortcut", StringComparison.OrdinalIgnoreCase))
                    suggested = suggested.Substring(0, suggested.Length - 11);

                string name = PromptForm.Ask(this, "Add app",
                    "Name to show on the wheel:", suggested);
                if (name == null) return;

                group.Apps.Add(new AppItem(name, dialog.FileName));
                config.Pinned.Add(dialog.FileName.Trim().ToLowerInvariant());
                RefreshGroups(groupList.SelectedIndex);
                RefreshApps(group.Apps.Count - 1);
                statusLabel.Text = name + " added to " + group.Name + ". Click Save.";
            }
        }

        private void RenameApp()
        {
            AppGroup group = SelectedGroup;
            int index = appList.SelectedIndex;
            if (group == null || index < 0 || index >= group.Apps.Count) return;
            string name = PromptForm.Ask(this, "Rename app",
                "Name to show on the wheel:", group.Apps[index].Name);
            if (name == null) return;
            config.Pinned.Add(Environment.ExpandEnvironmentVariables(group.Apps[index].Path).Trim().ToLowerInvariant());
            group.Apps[index].Name = name;
            RefreshApps(index);
        }

        private void RemoveApp()
        {
            AppGroup group = SelectedGroup;
            int index = appList.SelectedIndex;
            if (group == null || index < 0 || index >= group.Apps.Count) return;
            group.Apps.RemoveAt(index);
            RefreshGroups(groupList.SelectedIndex);
            RefreshApps(Math.Max(0, index - 1));
        }

        private void MoveApp(int direction)
        {
            AppGroup group = SelectedGroup;
            int index = appList.SelectedIndex;
            if (group == null || index < 0) return;
            int target = index + direction;
            if (target < 0 || target >= group.Apps.Count) return;
            AppItem app = group.Apps[index];
            group.Apps.RemoveAt(index);
            group.Apps.Insert(target, app);
            RefreshApps(target);
        }

        private void Save()
        {
            if (config.TotalApps == 0 && config.Groups.Count>0)
            {
                MessageBox.Show(this, "Add at least one app before saving.",
                    "Orpuff", MessageBoxButtons.OK, MessageBoxIcon.Information);
                RefreshGroups(0);
                return;
            }

            if (IsRiskySingleKey(pendingHotkey))
            {
                DialogResult answer = MessageBox.Show(this,
                    "\"" + DisplayHotkey(pendingHotkey) + "\" on its own will open " +
                    "the wheel everywhere, so that key will stop working normally " +
                    "in other apps.\n\nUse it anyway?",
                    "Orpuff", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (answer != DialogResult.Yes) return;
            }

            string error = applyHotkey(pendingHotkey);
            if (error != null)
            {
                MessageBox.Show(this, error + "\n\nPick a different key and Save again.",
                    "Orpuff", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                statusLabel.Text = "That key is taken. Choose another one.";
                return;
            }

            try
            {
                config.Hotkey = pendingHotkey;
                config.HotkeyChosen = true;
                config.AutoUpdate = autoUpdateCheck.Checked;
                if (themeCombo.SelectedItem != null)
                    config.Theme = themeCombo.SelectedItem.ToString();
                if (layoutCombo.SelectedItem != null)
                    config.Layout = layoutCombo.SelectedItem.ToString();
                config.Animations = animationsCheck.Checked;
                saveConfig(config, startupCheck.Checked);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not save settings.\n\n" + ex.Message,
                    "Orpuff", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Close();
        }
    }

    internal partial class RadialContext : ApplicationContext
    {
        private readonly WheelForm form;
        private readonly NotifyIcon tray;
        private WheelConfig config;
        private ToolStripMenuItem startupItem;
        private SettingsForm settingsForm;
        private readonly List<FileSystemWatcher> watchers =
            new List<FileSystemWatcher>();
        private System.Windows.Forms.Timer rescanTimer;
        private System.Windows.Forms.Timer debounceTimer;
        private bool pendingRescan;

        public RadialContext()
        {
            Pro.Load();
            bool created;
            config = ConfigManager.LoadOrCreate(out created);

            List<string> addedOnStartup = new List<string>();
            if (!created && config.AutoUpdate)
            {
                try
                {
                    WheelConfig updated = config.Clone();
                    if (ConfigManager.Rescan(updated, out addedOnStartup, false))
                    {
                        ConfigManager.Save(updated);
                        config = updated;
                    }
                }
                catch
                {
                    // Auto-update must never stop the wheel starting.
                }
            }

            form = new WheelForm();
            form.SetTheme(config.Theme);
            form.SetLayout(config.Layout);
            form.SetAnimations(config.Animations);
            RefreshWheel(true);
            form.CreateControl();
            IntPtr handle = form.Handle; // Forces handle creation while hidden.

            tray = new NotifyIcon();
            tray.Icon = CreateTrayIcon();
            tray.Text = "Orpuff - " + config.Hotkey;
            #if !DISCOVERY_TESTS
            tray.Visible = true;
#endif
            tray.DoubleClick += delegate { form.ShowWheel(); };
            tray.ContextMenuStrip = BuildMenu();

            rescanTimer = new System.Windows.Forms.Timer();
            rescanTimer.Interval = 10 * 60 * 1000;
            rescanTimer.Tick += delegate { RescanApps(false); };
            rescanTimer.Start();

            debounceTimer = new System.Windows.Forms.Timer();
            debounceTimer.Interval = 5000;
            debounceTimer.Tick += delegate
            {
                debounceTimer.Stop();
                RescanApps(false);
            };

            SetupWatchers();

#if !DISCOVERY_TESTS
            string error;
            if (!form.TryRegisterHotkey(config.Hotkey, out error))
            {
                MessageBox.Show(error + "\n\nChoose a different opening key in Settings.",
                    "Orpuff", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                form.BeginInvoke(new Action(delegate { OpenSettings(); }));
            }
            else if (!config.HotkeyChosen)
            {
                form.BeginInvoke(new Action(delegate { OpenSettings(); }));
            }
            else if (addedOnStartup.Count > 0)
            {
                tray.ShowBalloonTip(4000, "Orpuff updated",
                    "Added " + DescribeAdded(addedOnStartup) +
                    ". Press " + config.Hotkey + " to open your wheel.",
                    ToolTipIcon.Info);
            }
            else
            {
                tray.ShowBalloonTip(3500, "Orpuff is running",
                    "Press " + config.Hotkey + " anywhere to open your app wheel.",
                    ToolTipIcon.Info);
            }
#endif
        }

        private ContextMenuStrip BuildMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add(new ToolStripMenuItem("Orpuff " + Application.ProductVersion)
                { Enabled = false });
            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem open = new ToolStripMenuItem("Open wheel");
            open.Click += delegate { form.ShowWheel(); };
            menu.Items.Add(open);

            ToolStripMenuItem settings = new ToolStripMenuItem(
                "Settings (key && groups)...");
            settings.Click += delegate { OpenSettings(); };
            menu.Items.Add(settings);
            menu.Items.Add("Orpuff Pro...",null,delegate { Pro.Open(settingsForm!=null && !settingsForm.IsDisposed ? settingsForm : null); });
            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem rescan = new ToolStripMenuItem("Rescan for new apps");
            rescan.Click += delegate { RescanApps(true); };
            menu.Items.Add("Discover Apps...",null,delegate { BrowseQuickApps(); });
            menu.Items.Add("Quick access interests...",null,delegate { ChooseInterests(); });
            menu.Items.Add(rescan);
            menu.Items.Add("Review app groups...",null,delegate { ReviewGroups(); });

            ToolStripMenuItem edit = new ToolStripMenuItem("Edit config file");
            edit.Click += delegate { EditConfig(); };
            menu.Items.Add(edit);

            ToolStripMenuItem reload = new ToolStripMenuItem("Reload config");
            reload.Click += delegate { ReloadConfig(); };
            menu.Items.Add(reload);
            menu.Items.Add(new ToolStripSeparator());

            startupItem = new ToolStripMenuItem("Start with Windows");
            startupItem.Click += delegate
            {
                SetStartupEnabled(!IsStartupEnabled(), true);
            };
            menu.Items.Add(startupItem);

            ToolStripMenuItem exit = new ToolStripMenuItem("Exit");
            exit.Click += delegate { ExitApp(); };
            menu.Items.Add(exit);

            menu.Opening += delegate
            {
                startupItem.Checked = IsStartupEnabled();
            };
            return menu;
        }

        private bool reviewing;
        private void ReviewGroups()
        {
            if(reviewing) return;
            if(settingsForm!=null && !settingsForm.IsDisposed) {
                MessageBox.Show("Close Settings before reviewing your groups.","Orpuff");
                return;
            }
            reviewing=true;
            try {
                var updated=config.Clone();
                var choices=ConfigManager.Review(updated);
                if(choices.Count==0) {
                    MessageBox.Show("No changes suggested for the standard groups.","Orpuff");
                    return;
                }
                using(var dialog=new Form {Text="Orpuff · Review app groups",ClientSize=new Size(660,480),
                    StartPosition=FormStartPosition.CenterScreen,Font=Appearance.Type(10),MinimizeBox=false,
                    MinimumSize=new Size(600,400)}) {
                    var list=new CheckedListBox {CheckOnClick=true,HorizontalScrollbar=true,
                        Bounds=new Rectangle(18,78,624,308),Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Bottom|AnchorStyles.Right};
                    foreach(var change in choices) list.Items.Add(change,change.Destination!=null);
                    var info=new Label { Text="Review the suggested moves. Check any extra apps you want to hide.\nNothing is uninstalled. Custom groups are skipped. Orpuff saves a backup first.",
                        Bounds=new Rectangle(18,14,624,60),Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right };
                    var hide=new CheckBox { Text="Select all suggested hides",Bounds=new Rectangle(18,390,350,30),
                        Anchor=AnchorStyles.Bottom|AnchorStyles.Left };
                    hide.CheckedChanged+=delegate {
                        for(int i=0;i<choices.Count;i++) if(choices[i].Destination==null) list.SetItemChecked(i,hide.Checked);
                    };
                    var cancel=new Button {Text="Cancel",DialogResult=DialogResult.Cancel,Bounds=new Rectangle(364,426,112,36),
                        Anchor=AnchorStyles.Bottom|AnchorStyles.Right};
                    var apply=new Button {Text="Apply selected",DialogResult=DialogResult.OK,Bounds=new Rectangle(486,426,156,36),
                        Anchor=AnchorStyles.Bottom|AnchorStyles.Right};
                    dialog.Controls.AddRange(new Control[]{info,list,hide,cancel,apply});
                    dialog.CancelButton=cancel;
                    if(dialog.ShowDialog()!=DialogResult.OK || list.CheckedItems.Count==0) return;
                    var selected=new List<ConfigManager.Suggestion>();
                    foreach(ConfigManager.Suggestion item in list.CheckedItems) selected.Add(item);
                    ConfigManager.ApplyReview(updated,selected);
                    string backup=Path.Combine(ConfigManager.ConfigDirectory,"before-review-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".bak");
                    File.Copy(ConfigManager.ConfigPath,backup);
                    ConfigManager.Save(updated);
                    ConfigManager.RecordRemovedApps(config,updated);
                    config=updated;
                    RefreshWheel(true);
                    tray.ShowBalloonTip(3000,"Orpuff","Updated your groups. Backup saved beside config.txt.",ToolTipIcon.Info);
                }
            } catch(Exception ex) { MessageBox.Show(ex.Message,"Orpuff",MessageBoxButtons.OK,MessageBoxIcon.Warning); }
            finally { reviewing=false; }
        }

        private void OpenSettings()
        {
            if (reviewing) return;
            if (settingsForm != null && !settingsForm.IsDisposed)
            {
                settingsForm.BringToFront();
                settingsForm.Activate();
                return;
            }

            settingsForm = new SettingsForm(
                config.Clone(),
                IsStartupEnabled(),
                delegate(string hotkey)
                {
                    string error;
                    bool ok = form.TryRegisterHotkey(hotkey, out error);
                    return ok ? null : error;
                },
                delegate(WheelConfig saved, bool startWithWindows)
                {
                    ConfigManager.RecordRemovedApps(config, saved);
                    config = saved;
                    ConfigManager.Save(config);
                    form.SetTheme(config.Theme);
                    form.SetLayout(config.Layout);
                    form.SetAnimations(config.Animations);
                    RefreshWheel(true);
                    tray.Text = "Orpuff - " + config.Hotkey;
                    SetStartupEnabled(startWithWindows, false);
                    SetupWatchers();
                    tray.ShowBalloonTip(3000, "Orpuff saved",
                        "Press " + config.Hotkey + " to open your wheel.",
                        ToolTipIcon.Info);
                    if (config.AutoUpdate) pendingRescan = true;
                });

            settingsForm.FormClosed += delegate
            {
                settingsForm = null;
                if (pendingRescan)
                {
                    pendingRescan = false;
                    RescanApps(false);
                }
            };
            settingsForm.Show();
            settingsForm.BringToFront();
            settingsForm.Activate();
        }


        private static string DescribeAdded(List<string> added)
        {
            if (added.Count <= 3)
                return string.Join(", ", added.ToArray());
            return added[0] + ", " + added[1] + ", " + added[2] +
                " and " + (added.Count - 3) + " more";
        }

        private void RescanApps(bool manual)
        {
            if (reviewing || (!manual && !config.AutoUpdate)) return;

            if (settingsForm != null && !settingsForm.IsDisposed)
            {
                pendingRescan = true;
                if (manual)
                {
                    tray.ShowBalloonTip(2500, "Orpuff",
                        "Close Settings first, then rescan.",
                        ToolTipIcon.Info);
                }
                return;
            }

            try
            {
                List<string> added;
                WheelConfig updated = config.Clone();
                bool changed = ConfigManager.Rescan(updated, out added, manual);
                if(!changed) RefreshWheel(false);
                if (changed)
                {
                    ConfigManager.Save(updated);
                    config = updated;
                    RefreshWheel(true);
                    #if !DISCOVERY_TESTS
                    tray.ShowBalloonTip(4000, "Orpuff updated",
                        added.Count==0 ? "Removed duplicate apps from your groups." : "Added " + DescribeAdded(added) + ".",
                        ToolTipIcon.Info);
#endif
                }
                else if (manual)
                {
                    tray.ShowBalloonTip(2500, "Orpuff",
                        "No new apps found. Your wheel is up to date.",
                        ToolTipIcon.Info);
                }
            }
            catch (Exception ex)
            {
                if (manual)
                {
                    MessageBox.Show("Could not scan for new apps.\n\n" + ex.Message,
                        "Orpuff", MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
            }
        }

        private void SetupWatchers()
        {
            foreach (FileSystemWatcher watcher in watchers)
            {
                watcher.EnableRaisingEvents = false;
                watcher.Dispose();
            }
            watchers.Clear();

            if (!config.AutoUpdate) return;

            foreach (string root in ConfigManager.StartMenuRoots())
            {
                try
                {
                    if (!Directory.Exists(root)) continue;
                    FileSystemWatcher watcher = new FileSystemWatcher(root);
                    watcher.Filter = "*";
                    watcher.IncludeSubdirectories = true;
                    watcher.NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName |
                        NotifyFilters.LastWrite;
                    FileSystemEventHandler handler =
                        delegate { ScheduleRescan(); };
                    watcher.Created += handler;
                    watcher.Changed += handler;
                    watcher.Deleted += handler;
                    watcher.Renamed += delegate { ScheduleRescan(); };
                    watcher.Error += delegate { ScheduleRescan(); };
                    watcher.EnableRaisingEvents = true;
                    watchers.Add(watcher);
                }
                catch
                {
                    // The 10-minute timer still covers this folder.
                }
            }
        }

        private void ScheduleRescan()
        {
            try
            {
                if (form.IsDisposed) return;
                form.BeginInvoke(new Action(delegate
                {
                    debounceTimer.Stop();
                    debounceTimer.Start();
                }));
            }
            catch
            {
                // Form is closing; nothing to schedule.
            }
        }

        private void EditConfig()
        {
            try
            {
                if (!File.Exists(ConfigManager.ConfigPath))
                    ConfigManager.Save(config);
                Process.Start("notepad.exe", "\"" + ConfigManager.ConfigPath + "\"");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not open the config file.\n\n" + ex.Message,
                    "Orpuff", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ReloadConfig()
        {
            WheelConfig loaded = ConfigManager.Load();
            string error;
            if (!form.TryRegisterHotkey(loaded.Hotkey, out error))
            {
                MessageBox.Show(error + "\n\nKeeping the previous hotkey.",
                    "Orpuff", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                loaded.Hotkey = config.Hotkey;
            }
            config = loaded;
            form.SetTheme(config.Theme);
            form.SetLayout(config.Layout);
            form.SetAnimations(config.Animations);
            RefreshWheel(true);
            tray.Text = "Orpuff - " + config.Hotkey;
            tray.ShowBalloonTip(2500, "Orpuff reloaded",
                config.Groups.Count + " groups, " + config.TotalApps +
                " apps. Press " + config.Hotkey + " to open.",
                ToolTipIcon.Info);
        }

        private bool IsStartupEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                    StartupLink.Key, false))
                {
                    return key != null && StartupLink.IsOurs(key.GetValue(StartupLink.Name),
                        Application.ExecutablePath);
                }
            }
            catch
            {
                return false;
            }
        }

        private void SetStartupEnabled(bool enabled, bool notify)
        {
            try
            {
                using (RegistryKey key = enabled ? Registry.CurrentUser.CreateSubKey(StartupLink.Key)
                    : Registry.CurrentUser.OpenSubKey(StartupLink.Key, true))
                {
                    if (key == null) return;
                    object current = key.GetValue(StartupLink.Name);
                    if (current != null && !StartupLink.IsOurs(current, Application.ExecutablePath))
                    {
                        if (enabled) throw new InvalidOperationException(
                            "Another copy owns this startup entry. Disable startup in that copy first.");
                        return;
                    }
                    if (enabled)
                        key.SetValue(StartupLink.Name, StartupLink.Command(Application.ExecutablePath));
                    else if (current != null)
                        key.DeleteValue(StartupLink.Name, false);
                }
                if (notify)
                {
                    tray.ShowBalloonTip(2000, "Orpuff",
                        enabled
                            ? "It will now start with Windows."
                            : "It will no longer start with Windows.",
                        ToolTipIcon.Info);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not change the startup setting.\n\n" + ex.Message,
                    "Orpuff", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ExitApp()
        {
            if (rescanTimer != null) rescanTimer.Dispose();
            if (debounceTimer != null) debounceTimer.Dispose();
            foreach (FileSystemWatcher watcher in watchers)
            {
                watcher.EnableRaisingEvents = false;
                watcher.Dispose();
            }
            watchers.Clear();
            if (settingsForm != null && !settingsForm.IsDisposed)
                settingsForm.Close();
            tray.Visible = false;
            tray.Dispose();
            form.Dispose();
            ExitThread();
        }

        internal static Icon CreateTrayIcon()
        {
            return Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        }
    }

    internal static class Program
    {
        internal const string InstanceName = @"Local\RadialWheel.SingleInstance";

        // Earlier versions used a different mutex. During an upgrade, leave any
        // older process in this session alone, including its tray icon and hotkey.
        internal static bool EarlierCopyRunning()
        {
            using (Process self = Process.GetCurrentProcess())
            {
                int session = self.SessionId;
                DateTime started = self.StartTime;
                foreach (string processName in new[]{"Orpuff","Kiki","RadialWheel"})
                foreach (Process other in Process.GetProcessesByName(processName))
                {
                    using (other)
                    {
                        if (other.Id == self.Id) continue;
                        try
                        {
                            if (other.SessionId == session && other.StartTime <= started)
                                return true;
                        }
                        catch (InvalidOperationException) { /* Exited during enumeration. */ }
                        catch (System.ComponentModel.Win32Exception) { return true; }
                    }
                }
            }
            return false;
        }

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main()
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(false, InstanceName, out createdNew))
            {
                if (!createdNew || EarlierCopyRunning())
                {
                    MessageBox.Show("Another copy of Orpuff may already be running.\n\n" +
                        "Use the tray icon to open the wheel, or choose Exit there before switching versions.",
                        "Orpuff", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                try { SetProcessDPIAware(); }
                catch { }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new RadialContext());
                GC.KeepAlive(mutex);
            }
        }
    }
}
