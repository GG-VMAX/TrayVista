using System;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Reflection;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace TrayVista {
    // The panel process owns monitoring while it is open. A hidden panel exits,
    // returning control to the notification icon's small WinForms message loop.
    internal sealed class TrayApp : Application {
        internal IconStore Store;
        internal Panel View;
        internal bool Listening=true,Quitting;
        internal string Error;
        internal Observation Positions;
        internal bool Unavailable;
        bool inspecting,pending,manualCheck;
        int generation;
        readonly DispatcherTimer refresh=new DispatcherTimer(DispatcherPriority.Background);
        IconWatcher watcher;
        Channel commands;
        Process host;
        string prefix;
        readonly string[] args;
        string L(string zh,string en)=>Store.L(zh,en);
        public static Stream Resource(string name)=>Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        internal static int Start(string[] args,int pid){
            var app=new TrayApp(args){host=Process.GetProcessById(pid),prefix=args[2]+"."};
            return app.Run();
        }
        TrayApp(string[] args){
            this.args=args;
            ShutdownMode=ShutdownMode.OnExplicitShutdown;
            refresh.Tick+=(s,e)=>{refresh.Stop();Inspect();};
        }
        void Later(Action what) {
            if(Quitting || Dispatcher.HasShutdownStarted)return;
            Dispatcher.BeginInvoke((Action)(()=>{if(!Quitting)what();}));
        }
        protected override void OnStartup(StartupEventArgs e) {
            base.OnStartup(e);
            Store=new IconStore(IconStore.DefaultKey,Setup.Data);
            host.Exited+=(s,x)=>Later(Quit);
            host.EnableRaisingEvents=true;
            commands=new Channel(prefix,name=>Later(()=>Handle(name)),Channel.Commands);
            SystemEvents.UserPreferenceChanged+=Preference;
            watcher=new IconWatcher(Store.KeyPath,ok=>Later(()=>{Listening=ok;Scan(false);}));
            Handle(args[3]);
            Channel.Send(prefix+"ready");
        }
        void Handle(string cmd) {
            switch(cmd) {
                case "quit":Quit();break;
                case "hide":View?.Hide();break;
                case "toggle":Toggle();break;
                case "check":Scan(true);break;
                case "options":ShowPanel();View.Options();break;
                default: ShowPanel(cmd=="uninstall");break;
            }
        }
        internal void Changed(){if(prefix!=null)Channel.Send(prefix+"changed");}
        void Preference(object sender,UserPreferenceChangedEventArgs e) {
            Later(()=>{if(Store.State.Theme=="system")View?.ApplyTheme();});
        }
        public bool IsDark=>Store.State.Theme=="dark" || (Store.State.Theme=="system" &&
            (int)Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1)==0);
        public void ShowPanel(bool remove=false) {
            if(Quitting)return;
            if(View==null)View=new Panel(this);
            View.Show(remove);
        }
        public void Scan(bool manual) {
            int count=0;
            var previous=Store.Entries;
            try {
                count=Store.Scan(Store.State.Enabled);
                Error=!Listening ? L("监听暂时中断，正在自动重连","Reconnecting to the tray") :
                    Store.Failed>0 ? L("有 "+Store.Failed+" 条记录暂时无法处理",Store.Failed+" entries could not be updated") : null;
            } catch(Exception ex){Error=ex.Message;}
            if(count>0 || previous.Count!=Store.Count){
                generation++;
                if(Positions!=null){
                    // Keep unaffected rows in place while Explorer animates a move.
                    var flags=previous.ToDictionary(x=>x.Id,x=>x.Visible);
                    var next=Store.Entries.ToDictionary(x=>x.Id,x=>
                        flags.TryGetValue(x.Id,out bool old)&&old==x.Visible?Positions.Get(x.Id):Where.Checking);
                    Positions.Items=next;
                }
            }
            if(View?.IsOpen==true)View.Refresh();
            if(manual){
                if(Error!=null)View?.Notify(Error,true);
                else if(host==null)View?.Notify(L("已检查 "+Store.Count+" 条记录","Checked "+Store.Count+" records"));
                else {manualCheck=true;View?.Notify(L("正在核对图标位置…","Checking icon positions…"));}
            }
            if(count>0&&!manual)manualCheck=false;
            Request(count>0?550:manual?50:280);
        }
        public void Request(int delay=100){
            if(host==null || Quitting)return;
            // Continuous updates to animated tray icons must not starve a check.
            if(refresh.IsEnabled && refresh.Interval.TotalMilliseconds<=delay)return;
            refresh.Stop();
            refresh.Interval=TimeSpan.FromMilliseconds(delay);
            refresh.Start();
        }
        async void Inspect(){
            if(Quitting || View?.OnScreen!=true)return;
            if(inspecting){pending=true;return;}
            inspecting=true;
            int version=generation;
            var entries=Store.Entries.ToArray();
            try {
                var result=await Task.Run(()=>Inspector.Inspect(entries));
                if(Quitting||version!=generation)return;
                Positions=result;Unavailable=false;
            } catch {
                if(Quitting||version!=generation)return;
                Positions=null;Unavailable=true;
            } finally {
                inspecting=false;
                Request(pending||version!=generation?400:5000);
                pending=false;
            }
            View.Refresh();
            if(manualCheck) {
                manualCheck=false;
                if(Unavailable)View.Notify(L("无法读取任务栏，稍后会自动重试","Taskbar unavailable. Retrying shortly."),true);
                else View.Notify(View.Summary());
            }
        }
        public void Toggle() {
            try {
                Store.SetEnabled(!Store.State.Enabled);
                Changed();Scan(false);
                View?.Notify(Error ?? (Store.State.Enabled ? L("已恢复常显，排除规则已生效","Auto-show resumed. Exclusions applied.") :
                    L("已暂停，保留当前图标的显示状态","Paused. Current positions are unchanged.")),Error!=null);
            } catch(Exception ex){Report(ex);}
        }
        public void Report(Exception ex)=>View?.Notify(ex.GetBaseException().Message,true);
        public void ClosePanel(){if(host!=null)Later(()=>Finish(0));}
        public void Quit()=>Finish(Channel.Quit);
        public void Uninstall()=>Finish(Channel.Remove);
        void Finish(int code){
            if(Quitting)return;
            Quitting=true;Shutdown(code);
        }
        protected override void OnExit(ExitEventArgs e) {
            Quitting=true;refresh.Stop();
            SystemEvents.UserPreferenceChanged-=Preference;
            watcher?.Dispose();commands?.Dispose();host?.Dispose();
            base.OnExit(e);
        }
    }
}
