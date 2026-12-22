using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using Box=TrayVista.TrayLayout.Box;

namespace TrayVista {
    internal enum Where { Checking, Taskbar, Overflow, Inactive, Uncertain }
    internal sealed class Observation {
        public Dictionary<string,Where> Items=new Dictionary<string,Where>();
        public int Slots,Arrows;
        public DateTime At;
        public Where Get(string id) => Items.TryGetValue(id,out Where w)?w:Where.Uncertain;
        public int Count(Where w)=>Items.Values.Count(v=>v==w);
        public bool Matched => Slots>0 && Slots==Count(Where.Taskbar);
    }
    // All calls happen on a worker in the transient panel. No names are read from UIA.
    internal static class Inspector {
        [StructLayout(LayoutKind.Sequential)] struct IconID {
            public int size; public IntPtr window; public uint id;public Guid guid;
        }
        struct Owner { public string Path; public List<IntPtr> Handles; }
        [DllImport("shell32.dll")] static extern int Shell_NotifyIconGetRect(ref IconID id,out Box rect);
        [DllImport("user32.dll")] static extern bool EnumWindows(WindowEnum ed,IntPtr arg);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr handle,out int id);
        [DllImport("user32.dll")] static extern IntPtr FindWindowEx(IntPtr root, IntPtr last,string cls,string title);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr handle,int flags,StringBuilder name,ref int count);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int rights,bool inherit,int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        delegate bool WindowEnum(IntPtr win,IntPtr arg);
        static bool TryRect(Guid guid, IntPtr h,uint uid,out Box r) {
            var id=new IconID{size=Marshal.SizeOf(typeof(IconID)),window=h,id=uid,guid=guid};
            return Shell_NotifyIconGetRect(ref id,out r)==0 && r.R>r.L && r.B>r.T;
        }
        static Dictionary<string,List<Owner>> Owners(IEnumerable<Entry> records){
            var interested=new HashSet<string>(records.Where(x=>!x.Missing).Select(x=>x.File),StringComparer.OrdinalIgnoreCase);
            var owners=new Dictionary<string,List<Owner>>(StringComparer.OrdinalIgnoreCase);
            var handles=new Dictionary<int,List<IntPtr>>();
            WindowEnum collect=(h,z)=>{
                GetWindowThreadProcessId(h,out int pid);
                if(!handles.TryGetValue(pid,out var list))handles[pid]=list=new List<IntPtr>();
                list.Add(h);return true;
            };
            EnumWindows(collect,IntPtr.Zero);
            IntPtr child=IntPtr.Zero;
            for(int i=0;i<8192;i++){
                child=FindWindowEx(new IntPtr(-3),child,null,null);
                if(child==IntPtr.Zero)break;
                collect(child,IntPtr.Zero);
            }
            var buf=new StringBuilder(2048);
            var denied=new HashSet<int>();
            foreach(var p in handles){
                IntPtr h=OpenProcess(0x1000,false,p.Key);
                if(h==IntPtr.Zero){denied.Add(p.Key);continue;}
                try {
                    int n=buf.Capacity;
                    if(!QueryFullProcessImageName(h,0,buf,ref n)){denied.Add(p.Key);continue;}
                    string path=buf.ToString(), file=Path.GetFileName(path);
                    if(!interested.Contains(file))continue;
                    if(!owners.TryGetValue(file,out var list))owners[file]=list=new List<Owner>();
                    list.Add(new Owner{Path=path,Handles=p.Value});
                } finally {CloseHandle(h);}
            }
            // Some elevated driver helpers own a tray button but deny a path query.
            // Use only the public process name plus a unique UID and a real HWND hit.
            if(denied.Count>0)foreach(var proc in Process.GetProcesses())using(proc){
                if(!denied.Contains(proc.Id))continue;
                try {
                    string file=proc.ProcessName+".exe";
                    if(!interested.Contains(file))continue;
                    if(!owners.TryGetValue(file,out var list))owners[file]=list=new List<Owner>();
                    list.Add(new Owner{Handles=handles[proc.Id]});
                } catch(InvalidOperationException){} catch(System.ComponentModel.Win32Exception){}
            }
            return owners;
        }
        static bool SamePath(string registered,string running){
            if(string.IsNullOrEmpty(registered))return false;
            if(registered[0]=='{' && registered.IndexOf('}')>0)
                return running.EndsWith(registered.Substring(registered.IndexOf('}')+1),StringComparison.OrdinalIgnoreCase);
            if(registered.IndexOf('\\')<0)return true;
            return String.Equals(registered,running,StringComparison.OrdinalIgnoreCase);
        }
        public static Where Classify(TrayLayout map,Box rect) {
            if(map==null || rect.R<=rect.L || rect.B<=rect.T)return Where.Uncertain;
            int x=(rect.L+rect.R)/2,y=(rect.T+rect.B)/2;
            if(map.Arrows.Any(s=>s.Has(x,y)))return Where.Overflow;
            if(map.Slots.Any(s=>s.Has(x,y)))return Where.Taskbar;
            // An open overflow panel gives the actual flyout cell instead of the chevron.
            if(!map.Bounds.Has(x,y) && map.Flyouts.Any(s=>s.Has(x,y)))return Where.Overflow;
            return Where.Uncertain;
        }
        public static Observation Inspect(Entry[] entries) {
            var result=new Observation();
            var hits=new Dictionary<string,Box>();
            var owners=Owners(entries);
            foreach(var e in entries){
                if(e.Missing)continue;
                bool running=owners.TryGetValue(e.File,out var candidates);
                result.Items[e.Id]=running?Where.Uncertain:Where.Inactive;
                if(e.IconGuid!=Guid.Empty) {
                    if(TryRect(e.IconGuid,IntPtr.Zero,0,out Box r))hits[e.Id]=r;
                    continue;
                }
                if(!running||!e.Uid.HasValue)continue;
                bool found=false;
                foreach(var app in candidates){
                    if(app.Path==null) {
                        if(entries.Count(x=>string.Equals(x.File,e.File,StringComparison.OrdinalIgnoreCase) && x.Uid==e.Uid)!=1)continue;
                    } else if(!SamePath(e.Path,app.Path))continue;
                    found=true;
                    foreach(var h in app.Handles)if(TryRect(Guid.Empty,h,e.Uid.Value,out Box r)) {
                        hits[e.Id]=r;break;
                    }
                    if(hits.ContainsKey(e.Id))break;
                }
                if(!found)result.Items[e.Id]=Where.Inactive;
            }
            var layout=TrayLayout.Read();
            if(layout==null)throw new InvalidOperationException("Windows tray unavailable");
            result.Slots=layout.Slots.Count;
            result.Arrows=layout.Arrows.Count;
            foreach(var group in hits.GroupBy(x=>x.Value)){
                var where=Classify(layout,group.Key);
                if(group.Count()>1 && where!=Where.Overflow)where=Where.Uncertain;
                foreach(var hit in group)result.Items[hit.Key]=where;
            }
            result.At=DateTime.Now;
            return result;
        }
    }
}
