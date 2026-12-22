using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace TrayVista {
    public class Change {
        public string Id { get; set; }
        public string Name { get; set; }
        public long Utc { get; set; }
    }

    public class Preferences {
        public bool Enabled { get; set; } = true;
        public string Theme { get; set; } = "system";
        public string Language { get; set; } = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="zh"?"zh":"en";
        public List<string> Excluded { get; set; } = new List<string>();
        public Dictionary<string,int> LastSet { get; set; } = new Dictionary<string,int>();
        public Dictionary<string, int?> Originals { get; set; } = new Dictionary<string, int?>();
        public List<Change> Recent { get; set; } = new List<Change>();
    }

    internal class Entry {
        public string Id, Name, File;
        public string Path;
        public uint? Uid;
        public Guid IconGuid;
        public string Rule => string.IsNullOrWhiteSpace(File) ? (IconGuid==Guid.Empty?"#"+Id:IconGuid.ToString("B")) : File;
        public bool Excluded;
        public bool Missing;
        public int Desired => Excluded ? 0 : 1;
        public bool Visible;
        public bool Broken;
    }

    // One writer, on the UI dispatcher. Keep changes small and save the undo data
    // before each batch. Never copy tooltips, screenshots, or paths to disk.
    internal sealed class IconStore {
        public const string DefaultKey = @"Control Panel\NotifyIconSettings";
        public readonly string KeyPath;
        public readonly string DataFile;
        public Preferences State { get; private set; }
        public List<Entry> Entries { get; private set; } = new List<Entry>();
        public DateTime? Checked { get; private set; }
        public int Failed { get; private set; }
        public int Count => Entries.Count;
        public int Shown => Entries.Count(e => e.Visible);
        public static bool ValidId(string id) => !string.IsNullOrEmpty(id) && id.Length <= 24 && id.All(c => c >= '0' && c <= '9');

        public bool English => State.Language=="en";
        public string L(string zh,string en) => English?en:zh;
        public IconStore(string key, string file) {
            KeyPath = key;
            DataFile = file;
            State = File.Exists(file) ? new JavaScriptSerializer().Deserialize<Preferences>(File.ReadAllText(file)) : new Preferences();
            if (State == null || State.Originals == null || State.Recent == null ||
                State.Excluded==null || State.LastSet==null ||
                State.Originals.Keys.Any(id => !ValidId(id)) ||
                State.Recent.Any(r => r == null || !ValidId(r.Id) || r.Utc < 0 || r.Utc > DateTime.MaxValue.Ticks))
                throw new InvalidDataException("设置损坏，已保留备份。 / Invalid preferences. Your backup has been kept.");
            State.Excluded=State.Excluded.Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }
        public void Save() {
            Directory.CreateDirectory(Path.GetDirectoryName(DataFile));
            string temp = DataFile + ".tmp";
            string json = new JavaScriptSerializer().Serialize(State);
            using (var f = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var stream = new StreamWriter(f, new System.Text.UTF8Encoding(false))) {
                stream.Write(json);
                stream.Flush();
                f.Flush(true);
            }
            if (File.Exists(DataFile)) File.Replace(temp, DataFile, null);
            else File.Move(temp, DataFile);
        }
        public void SetEnabled(bool enable) {
            bool old = State.Enabled;
            State.Enabled = enable;
            try { Save(); } catch { State.Enabled = old; throw; }
        }
        public void SetTheme(string theme) {
            string old = State.Theme;
            State.Theme = theme;
            try { Save(); } catch { State.Theme = old; throw; }
        }
        public void SetLanguage(string code) {
            string old=State.Language;
            State.Language=code=="en"?"en":"zh";
            try {Save();} catch {State.Language=old;throw;}
        }
        public void Exclude(string rule, bool hide) {
            if (String.IsNullOrWhiteSpace(rule))throw new ArgumentException("Invalid app");
            var old=State.Excluded.ToList();
            State.Excluded.RemoveAll(x=>string.Equals(x,rule,StringComparison.OrdinalIgnoreCase));
            if(hide)State.Excluded.Add(rule);
            try {Save();} catch {State.Excluded=old;throw;}
        }
        public IEnumerable<Entry> RulesAndRecords() {
            foreach(var e in Entries)yield return e;
            var present=new HashSet<string>(Entries.Select(x=>x.Rule), StringComparer.OrdinalIgnoreCase);
            foreach(var file in State.Excluded.Where(f=>!present.Contains(f)))
                yield return new Entry{Id="missing:"+file,File=file,Name=Label(file,""),Missing=true,Excluded=true};
        }
        internal string Display(Entry e) {
            if(!English)return e.Name;
            switch((e.File??"").ToLowerInvariant()){
                case "trayvista.exe": return "TrayVista";
                case "securityhealthsystray.exe":return "Windows Security";
                case "explorer.exe":return "Windows Explorer";
            }
            return string.IsNullOrEmpty(e.File)?"Icon "+e.Id.Substring(Math.Max(0,e.Id.Length-5)):e.Name;
        }
        static string Leaf(string path) {
            string leaf = path.Substring(path.LastIndexOf('\\')+1).Trim();
            return leaf;
        }
        static string Label(string file, string id) {
            string name = file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? file.Substring(0,file.Length-4) : file;
            switch (name.ToLowerInvariant()) {
                case "trayvista":return "托盘常显";
                case "microsoft-rewards-desktop":return "Microsoft Rewards";
                case "securityhealthsystray":return "Windows 安全中心";
                case "shellexperiencehost":return "Windows Shell";
                case "explorer":return "Windows 资源管理器";
                case "onedrive":return "Microsoft OneDrive";
            }
            return string.IsNullOrWhiteSpace(name) ? ("图标 " + id.Substring(Math.Max(0,id.Length-5))) : name;
        }
        static int? Flag(RegistryKey k) {
            var flag = k.GetValue("IsPromoted");
            if (flag == null) return null;
            if (!(flag is int)) throw new InvalidDataException("不支持的托盘图标格式。");
            return (int)flag;
        }
        public byte[] Artwork(string id) {
            if (!ValidId(id)) return null;
            try {
                using (var k = Registry.CurrentUser.OpenSubKey(KeyPath + "\\" + id)) {
                    var bytes = k?.GetValue("IconSnapshot") as byte[];
                    return (bytes != null && bytes.Length > 24 && bytes.Length < 1048576 &&
                           bytes[0]==137 && bytes[1]==80 && bytes[2]==78 && bytes[3]==71 &&
                           bytes[16]+bytes[17]+bytes[20]+bytes[21]==0 && bytes[18]<5 && bytes[22]<5) ? bytes : null;
                }
            } catch { return null; }
        }

        public int Scan(bool apply, bool detail=true) {
            Failed = 0;
            var items = new List<Entry>();
            var pending = new List<Entry>();
            var saved = new List<string>();
            var targets=new HashSet<string>(State.Excluded,StringComparer.OrdinalIgnoreCase);
            var prior=new Dictionary<string,int?>();
            using (var root = Registry.CurrentUser.OpenSubKey(KeyPath)) {
                if (root == null) throw new IOException(L("等待 Windows 创建托盘记录。","Waiting for the Windows tray."));
                foreach (var id in root.GetSubKeyNames()) {
                    if (!ValidId(id)) continue;
                    try {
                        using (var k = root.OpenSubKey(id)) {
                            if (k == null) continue;
                            var flag = Flag(k);
                            if(!detail && targets.Count==0 && flag==1) continue;
                            string raw = k.GetValue("ExecutablePath", "", RegistryValueOptions.DoNotExpandEnvironmentNames) as string ?? "";
                            if (raw.Length == 0 && k.GetValue("IconGuid") == null && k.GetValue("UID") == null) continue;
                            string file = Leaf(raw);
                            var e = new Entry { Id = id, File = file, Name = Label(file,id),Path=raw };
                            if(detail||file.Length==0) {
                                object guid=k.GetValue("IconGuid");
                                if(guid is byte[] bytes && bytes.Length==16)e.IconGuid=new Guid(bytes);
                                else Guid.TryParse(guid as string,out e.IconGuid);
                                if(k.GetValue("UID") is int uid)e.Uid=unchecked((uint)uid);
                            }
                            e.Excluded=targets.Contains(e.Rule);
                            e.Visible = flag == 1;
                            if(detail)items.Add(e);
                            if (!apply || flag==e.Desired) continue;
                            if (!State.Originals.ContainsKey(id)) {
                                State.Originals.Add(id, flag);
                                saved.Add(id);
                            }
                            int prev;
                            if(!State.LastSet.TryGetValue(id,out prev)||prev!=e.Desired){
                                prior[id]=State.LastSet.ContainsKey(id)?(int?)prev:null;
                                State.LastSet[id]=e.Desired;
                            }
                            pending.Add(e);
                        }
                    } catch (Exception) { Failed++; }
                }
            }
            if (saved.Count > 0 || prior.Count>0) {
                try { Save(); }
                catch {
                    foreach (string id in saved) State.Originals.Remove(id);
                    foreach(var pair in prior)if(pair.Value.HasValue) State.LastSet[pair.Key]=pair.Value.Value; else State.LastSet.Remove(pair.Key);
                    throw;
                }
            }
            int changed = 0;
            foreach (var item in pending) {
                try {
                    using (var k = Registry.CurrentUser.OpenSubKey(KeyPath + "\\" + item.Id, true)) {
                        if (k == null) { items.Remove(item); continue; }
                        if (Flag(k) == item.Desired) { item.Visible = !item.Excluded; continue; }
                        k.SetValue("IsPromoted", item.Desired, RegistryValueKind.DWord);
                        if (Flag(k) != item.Desired) throw new IOException();
                        item.Visible = !item.Excluded;
                        State.Recent.RemoveAll(x => x.Id == item.Id);
                        State.Recent.Insert(0, new Change {Id=item.Id,Name=item.Name,Utc=DateTime.UtcNow.Ticks});
                        changed++;
                    }
                } catch (Exception) { item.Broken = true; Failed++; }
            }
            Entries = items;
            Checked = DateTime.Now;
            if (changed > 0) {
                if (State.Recent.Count > 100) State.Recent.RemoveRange(100, State.Recent.Count-100);
                Save();
            }
            return changed;
        }

        // If a user changed an item while paused, their more recent choice wins.
        public int Restore() {
            SetEnabled(false);
            int restored = 0;
            using (var root = Registry.CurrentUser.OpenSubKey(KeyPath)) {
                if (root == null && State.Originals.Count > 0) throw new IOException(L("托盘记录暂时不可用，已保留备份。","Tray records unavailable. Backup retained."));
            }
            foreach (var item in State.Originals.ToArray()) {
                try {
                    using (var k = Registry.CurrentUser.OpenSubKey(KeyPath + "\\" + item.Key, true)) {
                        int last=State.LastSet.TryGetValue(item.Key,out int prev)?prev:1;
                        if (k != null && Flag(k) == last) {
                            if (item.Value.HasValue) k.SetValue("IsPromoted", item.Value.Value, RegistryValueKind.DWord);
                            else k.DeleteValue("IsPromoted", false);
                            if (Flag(k) != item.Value) throw new IOException();
                            restored++;
                        }
                    }
                    State.Originals.Remove(item.Key);
                    State.LastSet.Remove(item.Key);
                    State.Recent.RemoveAll(c=>c.Id==item.Key);
                } catch { /* keep the pending backup, so a retry is possible */ }
            }
            Save();
            return restored;
        }
    }

    // Subscribe before requesting the initial scan and rearm before each further scan.
    // The delay coalesces bursts from Explorer writing an icon's several properties.
    internal sealed class IconWatcher : IDisposable {
        [DllImport("advapi32.dll")]
        static extern int RegNotifyChangeKeyValue(SafeRegistryHandle key, bool subtree, uint filter,
                                                    SafeWaitHandle evt, bool asyncMode);
        [DllImport("advapi32.dll",EntryPoint="RegQueryInfoKeyW",ExactSpelling=true)]
        static extern int RegQueryInfoKey(SafeRegistryHandle key, IntPtr cls,IntPtr cch,IntPtr reserved,
                                         out uint children,IntPtr maxName,IntPtr maxClass,IntPtr values,
                                         IntPtr valueName,IntPtr maxData,IntPtr security,out long stamp);
        // On some desktops Explorer adds an icon without signalling a subtree
        // notification. This reads only the root stamp and count, never the icons.
        static long ReadStamp(RegistryKey k,out uint children) {
            var z=IntPtr.Zero;
            int err=RegQueryInfoKey(k.Handle,z,z,z,out children,z,z,z,z,z,z,out long modified);
            if (err!=0) throw new System.ComponentModel.Win32Exception(err);
            return modified;
        }
        readonly ManualResetEvent stop = new ManualResetEvent(false);
        readonly Thread thread;
        readonly string path;
        readonly Action<bool> notify;
        public IconWatcher(string path, Action<bool> notify) {
            this.path = path;
            this.notify = notify;
            thread = new Thread(Listen) {IsBackground=true, Name="TrayVista registry watcher"};
            thread.Start();
        }
        void Listen() {
            while (!stop.WaitOne(0)) {
                try {
                    using (var signal = new AutoResetEvent(false))
                    using (var k = Registry.CurrentUser.OpenSubKey(path)) {
                        if (k == null) throw new IOException();
                        var handles = new WaitHandle[] {stop, signal};
                        while (!stop.WaitOne(0)) {
                            int error = RegNotifyChangeKeyValue(k.Handle, true, 1 | 4, signal.SafeWaitHandle, true);
                            if (error != 0) throw new System.ComponentModel.Win32Exception(error);
                            long stamp=ReadStamp(k,out uint total);
                            notify(true);
                            // Keep exactly one pending registration even across timeouts.
                            for (;;) {
                                int which=WaitHandle.WaitAny(handles,1600);
                                if (which==0) return;
                                if (which==1) {
                                    if(stop.WaitOne(260)) return;
                                    break;
                                }
                                long next=ReadStamp(k,out uint count);
                                if (next==stamp && count==total) continue;
                                stamp=next;
                                total=count;
                                if(stop.WaitOne(120)) return;
                                notify(true);
                            }
                        }
                    }
                } catch {
                    if (stop.WaitOne(0)) break;
                    notify(false);
                    if (stop.WaitOne(4000)) break;
                }
            }
        }
        public void Dispose() {
            stop.Set();
            if (thread.Join(1500)) stop.Dispose();
        }
    }
}
