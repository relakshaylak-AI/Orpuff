using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

namespace RadialWheel
{
    internal static partial class ConfigManager
    {
        // An embedded baseline works in a single-file install. A profile can extend
        // it with plain names; neither catalog can supply a command to execute.
        private static Dictionary<string,string> Products;
        private static string catalogStamp;
        private static void ReadCatalog(TextReader input, Dictionary<string,string> result)
        {
            string line;
            while((line=input.ReadLine())!=null) {
                if(line.StartsWith("#") || line.Length>8192) continue;
                string[] fields=line.Split('\t');
                if(fields.Length!=2 || Array.IndexOf(GroupOrder,fields[0])<0 || fields[0]=="My Apps") continue;
                foreach(string name in fields[1].Split('|')) {
                    string key=NameKey(name);
                    if(key.Length>0 && key.Length<=120) result[key]=fields[0];
                }
            }
        }
        private static void RefreshCatalog()
        {
            string file=Path.Combine(ConfigDirectory,"AppCatalog.tsv");
            string stamp=file;
            try { stamp+=File.GetLastWriteTimeUtc(file).Ticks; } catch(IOException) {}
            if(stamp==catalogStamp && Products!=null) return;
            var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            using(var input=new StreamReader(typeof(ConfigManager).Assembly.GetManifestResourceStream("Orpuff.AppCatalog.tsv")))
                ReadCatalog(input,result);
            try {
                if(File.Exists(file) && new FileInfo(file).Length<=262144)
                    using(var input=new StreamReader(file)) ReadCatalog(input,result);
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
            Products=result;
            catalogStamp=stamp;
        }

        internal static readonly string[] Interests={"Web","Code","AI","Office & Work","Chat","Games","Game_Launchers",
            "Music & Media","Video & Photo","3D & Animation","Files & System","Windows Tools"};
        internal sealed class Option
        {
            public string Name, Path, Group, Reason, Target;
            public int Score;
            public string Confidence { get { return Score>=80 ? "High" : Score>=45 ? "Medium" : "Low"; } }
        }
        internal sealed class Evidence
        {
            public string Product="", Publisher="", Category="", Registered="";
        }
#if DISCOVERY_TESTS
        internal static readonly Dictionary<string,Evidence> TestEvidence=new Dictionary<string,Evidence>(StringComparer.OrdinalIgnoreCase);
        internal static readonly List<AppItem> TestRegistry=new List<AppItem>();
        internal static readonly HashSet<string> TestSteam=new HashSet<string>();
#endif
        private static bool LocalPath(string path)
        {
            if(String.IsNullOrEmpty(path) || path.Length<4 || path[1]!=':' || path[2]!='\\') return false;
            try {
                var drive=new DriveInfo(path.Substring(0,3));
                return drive.DriveType==DriveType.Fixed || drive.DriveType==DriveType.Removable;
            } catch(Exception) {return false;}
        }

        // Check a real PE header rather than trusting an .exe suffix. Command-line
        // utilities don't belong on the wheel unless they are interactive shells.
        private static bool UsableExe(string path)
        {
            if(!LocalPath(path) || !path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)) return false;
            try {
                var info=new FileInfo(path);
                if(!info.Exists || (info.Attributes & FileAttributes.Offline)!=0) return false;
#if DISCOVERY_TESTS
                if(info.Length==0 && path.StartsWith(Path.GetFullPath(Path.GetTempPath()),StringComparison.OrdinalIgnoreCase))
                    return true; // synthetic shortcut fixtures, never executed
#endif
                using(var reader=new BinaryReader(File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))) {
                    if(reader.ReadUInt16()!=0x5a4d) return false;
                    reader.BaseStream.Position=60;
                    int pe=reader.ReadInt32();
                    if(pe<64 || pe>reader.BaseStream.Length-94) return false;
                    reader.BaseStream.Position=pe;
                    if(reader.ReadUInt32()!=0x4550) return false;
                    reader.BaseStream.Position=pe+22;
                    int flags=reader.ReadUInt16();
                    if((flags&0x2002)!=2) return false;
                    int magic=reader.ReadUInt16();
                    if(magic!=0x10b && magic!=0x20b) return false;
                    reader.BaseStream.Position=pe+24+68;
                    int subsystem=reader.ReadUInt16();
                    return subsystem==2 || (subsystem==3 && Regex.IsMatch(Path.GetFileName(path),
                        @"^(cmd|powershell|pwsh|wt|wsl|git-bash|ubuntu)\.exe$",RegexOptions.IgnoreCase));
                }
            } catch(IOException) {return false;} catch(UnauthorizedAccessException) {return false;}
        }

        private static bool SteamInstalled(string key)
        {
#if DISCOVERY_TESTS
            return TestSteam.Contains(key);
#else
            try {
                string id=key.Substring("game:steam:".Length);
                using(var game=Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam\Apps\"+id))
                using(var handler=Registry.ClassesRoot.OpenSubKey(@"steam\shell\open\command")) {
                    if(game==null || !Equals(game.GetValue("Installed"),1) || handler==null) return false;
                    var match=Regex.Match(Convert.ToString(handler.GetValue(null)),@"^""?([^""]+?\.exe)""?(?:\s|$)",RegexOptions.IgnoreCase);
                    return match.Success && UsableExe(match.Groups[1].Value);
                }
            } catch(Exception) {return false;}
#endif
        }

        private static IEnumerable<AppItem> RegisteredPrograms()
        {
#if DISCOVERY_TESTS
            return TestRegistry;
#else
            var programs=new List<AppItem>();
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})
            foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32}) {
                try {
                    using(var root=RegistryKey.OpenBaseKey(hive,view))
                    using(var keys=root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths")) {
                        if(keys==null) continue;
                        foreach(string sub in keys.GetSubKeyNames()) {
                            try {
                                using(var key=keys.OpenSubKey(sub)) {
                                    if(key==null) continue;
                                    string path=Convert.ToString(key.GetValue(null)).Trim().Trim('"');
                                    if(!LocalPath(path) || !path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) ||
                                        !seen.Add(path) || !File.Exists(path)) continue;
                                    programs.Add(new AppItem(Path.GetFileNameWithoutExtension(path),path));
                                }
                            } catch(Exception) { /* An individual protected key is optional. */ }
                        }
                    }
                } catch(Exception) { /* App Paths can be disabled by policy. */ }
            }
            return programs;
#endif
        }

        private static Evidence Inspect(string file)
        {
#if DISCOVERY_TESTS
            Evidence sample;
            if(TestEvidence.TryGetValue(file,out sample)) return sample;
#endif
            var result=new Evidence();
            try {
                var v=FileVersionInfo.GetVersionInfo(file);
                result.Product=v.ProductName ?? "";
                result.Publisher=v.CompanyName ?? "";
                result.Registered=v.FileDescription ?? "";
            } catch(Exception) {}
            return result;
        }

        private static bool BackgroundItem(string label)
        {
            if(String.IsNullOrEmpty(label)) return false;
            return IsJunk(label) || Regex.IsMatch(label,
                @"(?i)(?:unins\d*|uninstall|bootstrap|crashpad|crashreport|updater|installer|setup|helper|webview2|telemetry|backgroundtask|elevationservice|daemon|\.proxy$|service$|svc$|broker$|notificationhost$|squirrel$|redist|maintenance|diagnostic|(?:^|\W)(?:sdk|runtime|agent|driver|service|sample|support|debugger|extension|utility|host|plugin|documentation|tutorial|console host|configuration|command line|developer command prompt|developer powershell|uninstaller|troubleshooter|profiler|toolchain|safe mode|reporter|benchmark|benchmarks|about|plug-in|samples|drivers|services|extensions)(?:$|\W))");
        }

        internal static string SuggestedLabel(string category,List<AppItem> apps)
        {
            var tags=new List<string>();
            foreach(var app in apps) {
                string n=app.Name;
                string tag=null;
                switch(category) {
                    case "Code": tag=ContainsAny(n,"terminal","bash","powershell","ubuntu")?"Shells":
                        ContainsAny(n,"DBeaver","DataGrip","SQL","MySQL")?"Databases":
                        ContainsAny(n,"VS Code","Visual Studio Code","Cursor","Sublime Text","VSCodium","Notepad++","Windsurf","Zed")?"Editors":"Development";break;
                    case "AI": tag=ContainsAny(n,"Ollama","LM Studio","GPT4All","Jan AI")?"Local AI":
                        ContainsAny(n,"ComfyUI","Midjourney","Stable Diffusion","Firefly")?"AI Art":"Assistants";break;
                    case "Video & Photo": tag=ContainsAny(n,"Premiere","DaVinci","CapCut","OBS","Clipchamp","Filmora","Shotcut","After Effects")?"Video":
                        ContainsAny(n,"Photoshop","Lightroom","GIMP","Paint.NET","Affinity Photo")?"Photos":"Design";break;
                    case "Music & Media": tag=ContainsAny(n,"Netflix","Prime Video","Disney+","YouTube")?"Streaming":
                        ContainsAny(n,"Spotify","Music","SoundCloud","Tidal","iTunes","FL Studio","Ableton")?"Music":"Media";break;
                    case "Office & Work": tag=ContainsAny(n,"Notion","Obsidian","OneNote","Evernote","Notes")?"Notes":
                        ContainsAny(n,"Google Drive","Dropbox","OneDrive")?"Cloud":"Documents";break;
                    case "Chat": tag=ContainsAny(n,"Zoom","Teams","Meet","Skype")?"Calls":"Messages";break;
                    case "Web": return "Browsers";
                    case "Game_Launchers": return "Game Launchers";
                    case "Windows Tools": return "Essentials";
                    case "Files & System": return "Utilities";
                    case "3D & Animation": return "3D Studio";
                }
                if(tag!=null && !tags.Contains(tag)) tags.Add(tag);
            }
            tags.Sort(StringComparer.Ordinal);
            string label=String.Join(" & ",tags.ToArray());
            return tags.Count==0 || tags.Count>2 || label.Length>18 ? category : label;
        }

        private static string BaseCategory(string name)
        {
            string plain=Regex.Replace(name,@" (?:[2-9]|\d{2,})$","");
            int rank=GroupRank(plain);
            return rank<GroupOrder.Length ? GroupOrder[rank] : name;
        }
        private static readonly Regex Maintenance = new Regex(
            @"\b(?:iscsi\w*|icsci\w*|odbc\w*|administrative tools|component services|computer management|system configuration|disk cleanup|disk management|task scheduler|event viewer|performance monitor|resource monitor|registry editor|windows memory diagnostic|windows defender firewall|defragment and optimize drives|character map|steps recorder|windows backup|windows security|windows tools|dfrgui|msconfig|comexp|perfmon|secpol|eventvwr|charmap|psr|mmc|regedit|radial wheel|kiki|orpuff)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static bool MaintenanceTool(string name,string target)
        {
            string file=target.Split('|')[0];
            return Maintenance.IsMatch(name) || Maintenance.IsMatch(Path.GetFileNameWithoutExtension(file));
        }

        private static bool Interactive(string name,string file,string args)
        {
            if(MaintenanceTool(name,file) || BackgroundItem(name)) return false;
            if(Regex.IsMatch(args,@"(?i)(?:^|\s)[-/]+(?:silent|hidden|background|no-startup-window|startup|autostart|uninstall|update|service|tray|minimized|headless)(?:[=\s]|$)")) return false;
            if(!file.EndsWith(".exe")) return true;
            string exe=Path.GetFileNameWithoutExtension(file);
            if(exe=="update") return Regex.IsMatch(args,@"(?i)^--processStart\s+""?[\w .-]+\.exe""?$");
            if(BackgroundItem(exe)) return false;
            if(Regex.IsMatch(exe,@"^(msiexec|regsvr32|rundll32|wscript|cscript|mshta|dllhost|conhost|taskhostw|svchost|unwise|msbuild|regedit|charmap|mmc|odbcad32|cleanmgr|control|reg|winsat)$")) return false;
            if(args!="" && Regex.IsMatch(exe,@"^(cmd|powershell|pwsh|explorer|wsl|wt)$")) return false;
            return true;
        }
        private static string GroupHint(string category)
        {
            if(String.IsNullOrWhiteSpace(category)) return null;
            if(ContainsAny(category,"development","developer tools","programming","jetbrains")) return "Code";
            if(ContainsAny(category,"artificial intelligence","ai tools","machine learning")) return "AI";
            if(ContainsAny(category,"productivity","office suite")) return "Office & Work";
            if(ContainsAny(category,"photo & video","photography","design")) return "Video & Photo";
            if(ContainsAny(category,"social","communication")) return "Chat";
            if(ContainsAny(category,"games","gaming")) return "Games";
            if(ContainsAny(category,"music","entertainment")) return "Music & Media";
            return null;
        }


        private sealed partial class Discovery
        {
            private readonly List<Option> pending=new List<Option>();
            private readonly Dictionary<string,Evidence> metadata=new Dictionary<string,Evidence>();
            private readonly Dictionary<string,bool> verified=new Dictionary<string,bool>();

            public void Offer(string name,string path,string category,string hint="",bool registered=false)
            {
                if(String.IsNullOrWhiteSpace(name) || name.IndexOfAny(new[]{'|','\r','\n'})>=0 ||
                    taken.Contains(NormalizePath(path)) || BackgroundItem(name)) return;
                string target=links.Target(path);
                if(target.Length==0 || taken.Contains(LaunchKey(target))) return;
                string[] parts=target.Split(new[]{'|'},2);
                string file=parts[0], args=parts.Length>1 ? parts[1] : "";
                if(!Interactive(name,file,args) || file.EndsWith(@"\kiki.exe") || file.EndsWith(@"\orpuff.exe") || file.EndsWith(@"\radialwheel.exe")) return;
                bool package=file.StartsWith(@"shell:appsfolder\");
                string game=GamingKey(name,target);
                if(game!=null && game.StartsWith("game:steam:") && !SteamInstalled(game)) return;
                var data=new Evidence();
                if(!package && !file.StartsWith("steam://") && file!="ms-settings:") {
                    bool usable;
                    if(!verified.TryGetValue(file,out usable)) verified[file]=usable=UsableExe(file);
                    if(!usable) return;
                    if(!metadata.TryGetValue(file,out data)) metadata[file]=data=Inspect(file);
                    if(BackgroundItem(data.Registered) && !file.EndsWith(@"\update.exe")) return;
                }
#if DISCOVERY_TESTS
                if(package && TestEvidence.ContainsKey(file)) data=TestEvidence[file];
#endif
                string identity=ProductAlias(target);
                string group=Suggest(name,target,category);
                string product=Categorize(data.Product);
                string description=Categorize(data.Registered);
                string exeGroup=file.EndsWith(".exe") ? Categorize(Path.GetFileNameWithoutExtension(file)) : "My Apps";
                bool host=Regex.IsMatch(file,@"\\(?:chrome|msedge|firefox|brave|update|steam|riotclientservices)\.exe$") && args!="";
                if(host) product=description=exeGroup="My Apps";
                string proof=description!="My Apps" ? description : product!="My Apps" ? product : exeGroup;
                string vendor=ContainsAny(data.Publisher,"Anthropic","OpenAI","Perplexity AI") ? "AI" :
                    ContainsAny(data.Publisher,"JetBrains","GitHub, Inc") ? "Code" : null;
                string directory=file.EndsWith(".exe") ? Path.GetFileName(Path.GetDirectoryName(file)) : "";
                string location=Categorize(directory);
                string weak=GroupHint(hint) ?? GroupHint(data.Category) ?? vendor ??
                    (location!="My Apps" ? location : GroupHint(directory));
                int score=20;
                string reason="Unclassified";
                if(game!=null || category!=null || identity!=null) {
                    score=98; reason=game!=null ? "Game or client" : "Known app";
                } else if(group!=null) {
                    score=90; reason="Catalog match";
                    if(proof!="My Apps" && proof!=group) { score=60;reason="Mixed signals"; }
                } else if(proof!="My Apps") {
                    group=proof;
                    score=product==group && (vendor==group || exeGroup==group) ? 85 : 65;
                    reason="Local product details";
                } else if(weak!=null) {
                    group=weak; score=50; reason="Suggested category";
                }
                if(score>=80 && (Categorize(name)=="Games" || Alias(name)=="vs code" ||
                    Alias(name)=="chatgpt" || Alias(name)=="claude" || Alias(name)=="codex")) score+=5;
                score=Math.Min(100,score);
                if(group==null || group=="My Apps") score=Math.Min(score,40);
                if(ContainsAny(name,"Control Panel","Remote Desktop Connection","Quick Assist","Windows PowerShell","Command Prompt")) {
                    score=Math.Min(score,70);
                    reason="Optional system tool";
                }
                if(registered) {
                    // Registry-only tools need review. Never launch uninstall strings or DisplayIcon.
                    score=Math.Min(score,70);
                    reason="Registered app";
                    if(!String.IsNullOrWhiteSpace(data.Registered) && data.Registered.IndexOfAny(new[]{'|','\r','\n'})<0)
                        name=data.Registered;
                }
                if(identity!=null && Categorize(name)=="My Apps") name=identity;
                if(group=="Game_Launchers")
                    foreach(var existing in config.Groups)
                        if(Regex.IsMatch(existing.Name,@"^games?[\s_-]*launchers?$",RegexOptions.IgnoreCase)) {
                            group=existing.Name;break;
                        }
                pending.Add(new Option {Name=name,Path=path,Group=group ?? "My Apps",Score=score,Reason=reason,Target=target});
            }

            public void Finish(List<Option> results)
            {
                var created=new Dictionary<string,AppGroup>();
                pending.Sort(delegate(Option a,Option b) {
                    int priority=b.Score.CompareTo(a.Score);
                    if(priority!=0) return priority;
                    int order=StringComparer.OrdinalIgnoreCase.Compare(a.Name,b.Name);
                    return order!=0 ? order : StringComparer.OrdinalIgnoreCase.Compare(a.Path,b.Path);
                });
                foreach(var entry in pending) {
                    string key=GamingKey(entry.Name,entry.Target);
                    string alias=ProductAlias(entry.Target);
                    if(taken.Contains(LaunchKey(entry.Target)) || taken.Contains(NormalizePath(entry.Path)) ||
                        (key!=null && taken.Contains(key)) ||
                        (alias!=null && taken.Contains("name:"+Alias(alias))) ||
                        ((key==null || !key.StartsWith("game:")) && taken.Contains("name:"+Alias(entry.Name)))) continue;
                    Remember(entry.Name,entry.Path);
                    if(results!=null) {
                        var destination=config.CategoryGroup(entry.Group);
                        if(destination!=null) entry.Group=destination.Name;
                        results.Add(entry);continue;
                    }
                    if(entry.Score<80) continue;
                    var group=config.CategoryGroup(entry.Group);
                    int count=0;
                    foreach(var existing in config.Groups)
                        if(existing==group || String.Equals(BaseCategory(existing.Name),entry.Group,StringComparison.OrdinalIgnoreCase)) {
                            count+=existing.Apps.Count;
                            if(group==null) group=existing;
                        }
                    string interest=key!=null && key.StartsWith("launcher:") ? "Game_Launchers" : entry.Group;
                    if(config.Excluded.Contains(interest)) continue;
                    if(group==null && config.Groups.Count>=10 || count>=8) continue;
                    if(group==null) {
                        group=config.EnsureGroup(entry.Group);
                        if(config.AdaptiveNames) {
                            group.AutoCategory=entry.Group;
                            created[entry.Group]=group;
                        }
                    }
                    group.Apps.Add(new AppItem(entry.Name,entry.Path));
                    Added.Add(entry.Name+" to "+group.Name);
                }
                foreach(var pair in created) {
                    string label=SuggestedLabel(pair.Key,pair.Value.Apps);
                    if(config.FindGroup(label)!=null) continue;
                    pair.Value.Name=label;
                    for(int i=0;i<Added.Count;i++)
                        if(Added[i].EndsWith(" to "+pair.Key,StringComparison.Ordinal))
                            Added[i]=Added[i].Substring(0,Added[i].Length-pair.Key.Length)+label;
                }
            }
        }

        // Availability is a view, never a deletion from the saved profile.
        // Refresh it at scan time, not in the hotkey/animation handler.
        private static HashSet<string> packageSnapshot;
        private static HashSet<string> unavailable=new HashSet<string>();
        private static void Snapshot(WheelConfig config,List<AppItem> packages,Links links)
        {
            var next=new HashSet<string>();
            var ids=new HashSet<string>();
            foreach(var pkg in packages) ids.Add(NormalizePath(pkg.Path));
            packageSnapshot=ids;
            foreach(var group in config.Groups)
                foreach(var app in group.Apps) {
                    string path=NormalizePath(app.Path);
                    if(path.EndsWith(".lnk") && LocalPath(path) && File.Exists(path) && links.Missing.Contains(path))
                        next.Add(path);
                    string key=GamingKey(app.Name,links.Target(path));
                    if(key!=null && key.StartsWith("game:steam:") && !SteamInstalled(key)) next.Add(path);
                }
            unavailable=next;
        }

        internal static List<AppGroup> AvailableGroups(WheelConfig config)
        {
            var result=new List<AppGroup>();
            foreach(var source in config.Groups) {
                // Merge legacy pages in the wheel only. Keep the saved profile intact.
                string category=BaseCategory(source.Name);
                bool builtIn=GroupRank(category)<GroupOrder.Length;
                foreach(var item in source.Apps) {
                    string path=NormalizePath(item.Path);
                    if(unavailable.Contains(path)) continue;
                    if(path.StartsWith(@"shell:appsfolder\") && packageSnapshot!=null &&
                        packageSnapshot.Count>0 && !packageSnapshot.Contains(path)) continue;
                    if((path.EndsWith(".exe") || path.EndsWith(".lnk") || path.EndsWith(".url")) &&
                        LocalPath(path) && !File.Exists(path)) continue;
                    string destination=category;
                    if(builtIn && !config.Pinned.Contains(path)) {
                        if(MaintenanceTool(item.Name,path) || BackgroundItem(item.Name)) continue;
                        if(category!=source.Name || category=="My Apps") {
                            string known=Categorize(item.Name);
                            if(known!="My Apps") {
                                var mapped=config.CategoryGroup(known);
                                destination=mapped==null ? known : mapped.Name;
                            }
                        }
                    }
                    var group=result.Find(g=>String.Equals(g.Name,destination,StringComparison.OrdinalIgnoreCase));
                    if(group==null) {group=new AppGroup(destination);result.Add(group);}
                    if(!group.Apps.Exists(a=>NormalizePath(a.Path)==path)) group.Apps.Add(item);
                }
            }
            return result;
        }

        internal static List<Option> Discover(WheelConfig config)
        {
            var choices=new List<Option>();
            List<string> ignored;
            Gather(config.Clone(),out ignored,choices,false);
            return choices;
        }

        internal static bool Pin(WheelConfig config,Option item,string group)
        {
            if(String.IsNullOrWhiteSpace(group) || group.IndexOfAny(new[]{'|','\r','\n'})>=0) return false;
            using(var links=new Links()) {
                string target=links.Target(item.Path);
                if(target!=item.Target || String.IsNullOrEmpty(target)) return false;
                string file=target.Split('|')[0];
                if(file.EndsWith(".exe") && !UsableExe(file)) return false;
                string game=GamingKey(item.Name,target);
                if(game!=null && game.StartsWith("game:steam:") && !SteamInstalled(game)) return false;
                if(file.StartsWith(@"shell:appsfolder\")) {
#if DISCOVERY_TESTS
                    var packages=TestPackages;
#else
                    var packages=Packages();
#endif
                    if(!packages.Exists(p=>NormalizePath(p.Path)==file)) return false;
                }
                foreach(var g in config.Groups)
                    foreach(var a in g.Apps)
                        if(LaunchKey(links.Target(a.Path))==LaunchKey(target)) return false;
            }
            config.EnsureGroup(group.Trim()).Apps.Add(new AppItem(item.Name,item.Path));
            config.Pinned.Add(NormalizePath(item.Path));
            return true;
        }
        internal static bool Move(WheelConfig config,AppGroup source,int index,string destination)
        {
            if(source==null || index<0 || index>=source.Apps.Count || String.IsNullOrWhiteSpace(destination) ||
                destination.IndexOfAny(new[]{'|','\r','\n'})>=0) return false;
            var group=config.EnsureGroup(destination.Trim());
            if(group==source) return false;
            var item=source.Apps[index];
            source.Apps.RemoveAt(index);
            group.Apps.Add(item);
            config.Pinned.Add(NormalizePath(item.Path));
            return true;
        }
    }


    internal static class QuickDialogs
    {
        static Form Window(string title,int width,int height)
        {
            return new Form { Text="Orpuff  /  "+title, Font=Appearance.Type(10),
                BackColor=Color.FromArgb(248,248,254),ForeColor=Color.FromArgb(34,30,69),
                ClientSize=new Size(width,height),StartPosition=FormStartPosition.CenterScreen,
                FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false };
        }
        static Button ActionButton(string text,int left,int top,int width)
        {
            return new Button {Text=text,Bounds=new Rectangle(left,top,width,38),
                FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(77,51,201),ForeColor=Color.White};
        }
        static ComboBox Groups(WheelConfig config,string initial,Rectangle rect)
        {
            var group=new ComboBox {Bounds=rect,DropDownStyle=ComboBoxStyle.DropDown};
            foreach(var g in config.Groups) group.Items.Add(g.Name);
            foreach(var name in ConfigManager.Interests) if(config.CategoryGroup(name)==null) group.Items.Add(name);
            group.Text=initial;
            return group;
        }
        public static string Destination(WheelConfig config,string initial)
        {
            using(var window=Window("Move app",396,180)) {
                var group=Groups(config,initial,new Rectangle(20,57,355,32));
                var save=ActionButton("Move",255,112,120);
                save.DialogResult=DialogResult.OK;
                window.Controls.AddRange(new Control[]{new Label{Text="Choose a group or type a new name",Bounds=new Rectangle(20,19,355,30)},group,save});
                window.AcceptButton=save;
                return window.ShowDialog()==DialogResult.OK ? group.Text.Trim() : null;
            }
        }
        public static bool Choose(WheelConfig config,bool first)
        {
            using(var window=Window("Quick access",552,443)) {
                var title=new Label {Text=first ? "What do you want close at hand?" : "Quick access interests",
                    Font=Appearance.Type(17,FontStyle.Bold),Bounds=new Rectangle(22,18,515,46)};
                var note=new Label {Bounds=new Rectangle(25,72,504,60),
                    Text="Choose groups for automatic additions. Orpuff fills one page per group. Use Discover Apps for more. Saved apps stay where you put them."};
                var boxes=new List<CheckBox>();
                int i=0;
                foreach(string interest in ConfigManager.Interests) {
                    var box=new CheckBox {Text=interest.Replace("&","&&").Replace('_',' '),Tag=interest,
                        Checked=first ? i<5 : !config.Excluded.Contains(interest),
                        Bounds=new Rectangle(28+(i%2)*247,137+(i/2)*36,238,32)};
                    boxes.Add(box);window.Controls.Add(box);i++;
                }
                var save=ActionButton(first ? "Create my wheel" : "Save interests",340,378,186);
                save.DialogResult=DialogResult.OK;
                var cancel=new Button {Text=first ? "Manual setup" : "Cancel",Bounds=new Rectangle(24,378,142,38),DialogResult=DialogResult.Cancel};
                window.Controls.AddRange(new Control[]{title,note,save,cancel});
                window.AcceptButton=save;window.CancelButton=cancel;
                if(window.ShowDialog()!=DialogResult.OK) {
                    if(first) config.AutoUpdate=false;
                    return false;
                }
                config.Excluded.Clear();
                foreach(var box in boxes) if(!box.Checked) config.Excluded.Add((string)box.Tag);
                return true;
            }
        }
        public static bool Browse(WheelConfig config,List<ConfigManager.Option> options)
        {
            using(var window=Window("Discover Apps",736,558)) {
                var title=new Label {Text="Discover Apps",Font=Appearance.Type(18,FontStyle.Bold),Bounds=new Rectangle(19,14,480,43)};
                var search=new TextBox {Bounds=new Rectangle(24,72,430,30),AccessibleName="Search apps"};
                var filter=new CheckBox {Text="Include unclassified apps",Bounds=new Rectangle(473,69,247,32)};
                var list=new ListView {View=View.Details,Bounds=new Rectangle(24,113,688,256),
                    FullRowSelect=true,MultiSelect=false,HideSelection=false,ShowItemToolTips=true};
                list.Columns.Add("App",200);list.Columns.Add("Suggested group",155);
                list.Columns.Add("Match",90);list.Columns.Add("Source",210);
                var target=new Label {Bounds=new Rectangle(24,376,688,48),AutoEllipsis=true,UseMnemonic=false};
                var group=Groups(config,"",new Rectangle(24,442,345,34));
                var pin=ActionButton("Add to group",381,434,150);
                var status=new Label {Bounds=new Rectangle(24,496,416,52),Text="Select an app. Choose a group or type a new name."};
                var save=ActionButton("Save",578,492,134);
                var cancel=new Button {Text="Cancel",Bounds=new Rectangle(461,492,105,38),DialogResult=DialogResult.Cancel};
                save.DialogResult=DialogResult.OK;save.Enabled=false;
                window.CancelButton=cancel;
                Action redraw=delegate {
                    list.BeginUpdate(); list.Items.Clear();
                    foreach(var app in options) {
                        if(app.Score<45 && !filter.Checked) continue;
                        if((app.Name+" "+app.Group).IndexOf(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)<0) continue;
                        list.Items.Add(new ListViewItem(new[]{app.Name,app.Group,app.Confidence,app.Reason}) {Tag=app,ToolTipText=app.Target});
                    }
                    list.EndUpdate();
                    target.Text=list.Items.Count==0 ? "No matches. Try including unclassified apps." : "Select an app to see its launch target.";
                    pin.Enabled=false;
                };
                search.TextChanged+=delegate {redraw();};filter.CheckedChanged+=delegate {redraw();};
                list.SelectedIndexChanged+=delegate {
                    pin.Enabled=list.SelectedItems.Count==1;
                    if(!pin.Enabled) return;
                    var option=(ConfigManager.Option)list.SelectedItems[0].Tag;
                    target.Text=option.Target;group.Text=option.Group;
                };
                pin.Click+=delegate {
                    if(list.SelectedItems.Count!=1) return;
                    var app=(ConfigManager.Option)list.SelectedItems[0].Tag;
                    if(!ConfigManager.Pin(config,app,group.Text)) {
                        status.Text="Check the group name. This app may be unavailable or already pinned.";return;
                    }
                    status.Text="Added "+app.Name+". Select Save to keep your changes.";
                    if(!group.Items.Contains(group.Text.Trim())) group.Items.Add(group.Text.Trim());
                    save.Enabled=true;options.Remove(app);redraw();
                };
                window.Controls.AddRange(new Control[]{title,search,filter,list,target,group,pin,status,save,cancel});
                redraw();
                return window.ShowDialog()==DialogResult.OK;
            }
        }
    }

    internal partial class RadialContext
    {
        private string visiblePaths="";
        private void RefreshWheel(bool force)
        {
            var groups=ConfigManager.AvailableGroups(config);
            var token=new StringBuilder();
            foreach(var group in groups)
                foreach(var app in group.Apps) token.AppendLine(app.Path);
            string state=token.ToString();
            if(force || state!=visiblePaths) form.SetGroups(groups);
            visiblePaths=state;
        }
        private void BrowseQuickApps() { RunQuickDialog(false); }
        private void ChooseInterests() { RunQuickDialog(true); }
        private void RunQuickDialog(bool interests)
        {
            if(reviewing || (settingsForm!=null && !settingsForm.IsDisposed)) {
                MessageBox.Show("Close the other Orpuff window first.","Orpuff"); return;
            }
            reviewing=true;
            try {
                var draft=config.Clone();
                if(interests) {
                    if(!QuickDialogs.Choose(draft,false)) return;
                    if(draft.AutoUpdate) {
                        List<string> added;
                        ConfigManager.Rescan(draft,out added,false);
                    }
                } else {
                    List<ConfigManager.Option> options;
                    Cursor prior=Cursor.Current;
                    try { Cursor.Current=Cursors.WaitCursor;options=ConfigManager.Discover(draft); }
                    finally { Cursor.Current=prior; }
                    if(!QuickDialogs.Browse(draft,options)) return;
                }
                ConfigManager.Save(draft);
                ConfigManager.RecordRemovedApps(config,draft);
                config=draft;
                RefreshWheel(true);
            } catch(Exception ex) { MessageBox.Show(ex.Message,"Orpuff",MessageBoxButtons.OK,MessageBoxIcon.Warning); }
            finally {reviewing=false;}
        }
    }
}

