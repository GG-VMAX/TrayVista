using System;
using System.Threading;
using System.Security.Principal;
using System.Collections.Generic;

namespace TrayVista {
    // Signals stay inside this Windows logon session and carry no filenames or data.
    internal sealed class Channel : IDisposable {
        public static readonly string Token=@"Local\TrayVista.v1."+WindowsIdentity.GetCurrent().User.Value;
        public const int Quit=81, Remove=82;
        public static readonly string[] Commands={"show","options","uninstall","check","toggle","hide","quit"};
        readonly List<EventWaitHandle> events=new List<EventWaitHandle>();
        readonly List<RegisteredWaitHandle> waits=new List<RegisteredWaitHandle>();
        public Channel(string prefix,Action<string> receive,params string[] names) {
            foreach(string name in names){
                var ev=new EventWaitHandle(false,EventResetMode.AutoReset,Token+"."+prefix+name);
                events.Add(ev);
                waits.Add(ThreadPool.RegisterWaitForSingleObject(ev,(state,to)=>receive(name),null,-1,false));
            }
        }
        public static bool Send(string name) {
            if(!EventWaitHandle.TryOpenExisting(Token+"."+name,out var ev))return false;
            using(ev)return ev.Set();
        }
        public void Dispose() {
            foreach(var wait in waits)wait.Unregister(null);
            foreach(var e in events)e.Dispose();
        }
    }
}
