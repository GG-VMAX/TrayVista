using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Linq;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TrayVista {
    // WPF and UI Automation are loaded only by the short-lived management window.
    internal sealed class Host : IDisposable {
        [STAThread] static int Main(string[] args) {
            try {
                if(!Setup.Installed && Setup.Bootstrap(args))return 0;
                if(args.Length==4 && args[0]=="--panel"){
                    if(!int.TryParse(args[1],out int pid)||!Guid.TryParseExact(args[2],"N",out var id) ||
                       !Channel.Send(id.ToString("N")+".child"))return 1;
                    return StartPanel(args,pid);
                }
                using(var mutex=new Mutex(true,Channel.Token,out bool owner)){
                    var action=args.Contains("--uninstall")?"uninstall":args.Contains("--settings")?"options":
                        args.Contains("--hide")?"hide":args.Contains("--exit")?"quit":args.Contains("--background")?null:"show";
                    if(!owner){
                        if(action!=null)for(int i=0;i<25 && !Channel.Send(action);i++)Thread.Sleep(40);
                        return 0;
                    }
                    try {
                        if(action=="quit" || action=="hide")return 0;
                        Application.EnableVisualStyles();
                        using(var host=new Host()){
                            if(action!=null)host.Dispatch(action);
                            Application.Run();
                        }
                    } finally {mutex.ReleaseMutex();}
                    return 0;
                }
            } catch(Exception ex){
                MessageBox.Show(ex.GetBaseException().Message,"TrayVista",MessageBoxButtons.OK,MessageBoxIcon.Error);
                return 1;
            }
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static int StartPanel(string[] args,int pid)=>TrayApp.Start(args,pid);
        readonly Control pump=new Control();
        readonly NotifyIcon tray;
        readonly Icon logo,opening;
        readonly ContextMenuStrip menu=new ContextMenuStrip{ShowImageMargin=false,ShowCheckMargin=false,
            Padding=new Padding(4),Font=new Font("Microsoft YaHei UI",10)};
        readonly Channel input;
        readonly string prefix=Guid.NewGuid().ToString("N")+".";
        Channel updates;
        IconStore store;
        IconWatcher watcher;
        string error,queued;
        Process panel;
        bool closing,ready;
        string L(string zh,string en)=>store.L(zh,en);
        Host(){
            var handle=pump.Handle;
            store=new IconStore(IconStore.DefaultKey,Setup.Data);
            input=new Channel("",name=>Post(()=>Dispatch(name)),Channel.Commands);
            updates=new Channel(prefix,name=>Post(()=>Update(name)),"child","ready","changed");
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Logo.ico"))
                logo=new Icon(stream,32,32);
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Opening.ico"))
                opening=new Icon(stream,32,32);
            tray=new NotifyIcon{Icon=logo,ContextMenuStrip=menu};
            tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)Dispatch("show");};
            tray.BalloonTipClicked+=(s,e)=>Dispatch("show");
            menu.Opening+=(s,e)=>{MakeMenu();e.Cancel=false;};
            Tooltip();
            tray.Visible=true;
            Watch();
        }
        void Post(Action action){
            if(closing)return;
            try {pump.BeginInvoke((Action)(()=>{if(!closing)action();}));}
            catch(InvalidOperationException){}
        }
        void Tooltip(){
            tray.Text=L("托盘常显","TrayVista")+" · "+(error!=null?L("需要检查","Check status"):
                store.State.Enabled?L("正在自动显示图标","Auto-show on"):L("已暂停","Paused"));
        }
        void Update(string name) {
            if(panel==null)return;
            if(name=="ready"){
                ready=true;tray.Icon=logo;Tooltip();
                var next=queued;queued=null;
                if(next!=null)Dispatch(next);
            } else if(name=="changed") {
                try {store=new IconStore(IconStore.DefaultKey,Setup.Data);Tooltip();}
                catch(Exception ex){Report(ex.Message);}
            }
        }
        void Watch(){
            IconWatcher live=null;
            live=new IconWatcher(store.KeyPath,ok=>Post(()=>{
                if(live!=watcher||panel!=null)return;
                if(!ok)Report(L("监听中断，正在重连","Reconnecting to the tray"));
                else if(store.State.Enabled)Scan(false);
                else {error=null;Tooltip();}
            }));
            watcher=live;
        }
        void Report(string issue) {
            if(issue!=error)tray.ShowBalloonTip(3200,L("托盘常显","TrayVista"),issue,ToolTipIcon.Warning);
            error=issue;Tooltip();
        }
        void Scan(bool manual){
            try {
                int n=store.Scan(store.State.Enabled,false);
                if(store.Failed!=0){Report(L("部分记录无法同步，请打开窗口检查","Open TrayVista to review unsynced items"));return;}
                error=null;Tooltip();
                if(manual)tray.ShowBalloonTip(2000,L("托盘常显","TrayVista"),
                    L("已更新 "+n+" 条设置。点击查看图标实际位置。","Updated "+n+" settings. Click to check icon positions."),ToolTipIcon.Info);
            } catch(Exception ex){Report(ex.Message);}
        }
        void Dispatch(string command){
            if(closing)return;
            if(panel!=null){
                if(!ready && command=="show")return;
                if(!ready || !Channel.Send(prefix+command))queued=command;
                return;
            }
            try{
                switch(command){
                    case "quit": closing=true; Application.ExitThread();return;
                    case "hide":return;
                    case "toggle":store.SetEnabled(!store.State.Enabled);Scan(false);return;
                    case "check":Scan(true);return;
                }
                // Only one process writes the settings file at any time. The panel
                // subscribes before its own first scan, and the host rescans on exit.
                watcher?.Dispose();watcher=null;ready=false;
                tray.Text=L("托盘常显 · 正在打开窗口…","TrayVista · Opening…");tray.Icon=opening;
                string args="--panel "+Process.GetCurrentProcess().Id+" "+prefix.TrimEnd('.')+" "+command;
                panel=Process.Start(new ProcessStartInfo(Setup.Exe,args){UseShellExecute=false,WorkingDirectory=Setup.Folder});
                panel.Exited+=(s,e)=>Post(Resume);
                panel.EnableRaisingEvents=true;
            } catch(Exception ex){ tray.Icon=logo;if(watcher==null&&panel==null)Watch();Report(ex.Message); }
        }
        void Resume(){
            int code=panel.ExitCode;
            if(!ready)tray.Icon=logo;
            panel.Dispose();panel=null;ready=false;
            var next=queued;queued=null;
            try {
                if(code==Channel.Remove)Setup.Remove();
                if(code==Channel.Remove||code==Channel.Quit||next=="quit"){Dispatch("quit");return;}
                store=new IconStore(IconStore.DefaultKey,Setup.Data);
                error=null;Tooltip();
                if(code!=0)Report(L("管理窗口意外关闭，已恢复后台运行","Panel closed unexpectedly. Monitoring resumed."));
            } catch(Exception ex){ Report(ex.Message); }
            Watch();
            if(next!=null)Dispatch(next);
        }
        void MakeMenu(){
            bool dark=store.State.Theme=="dark" || (store.State.Theme=="system" &&
                (int)Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1)==0);
            string style=store.State.Language+"."+store.State.Enabled+"."+dark;
            if(style==menu.Tag as string)return;
            menu.Tag=style;
            for(int i=menu.Items.Count-1;i>=0;i--) {
                var item=menu.Items[i];menu.Items.RemoveAt(i);item.Dispose();
            }
            menu.ForeColor=dark?Color.White:Color.FromArgb(25,42,68);
            menu.BackColor=dark?Color.FromArgb(33,43,58):Color.White;
            menu.Renderer=new ToolStripProfessionalRenderer(new MenuColors(dark)){RoundedEdges=false};
            void Item(string name,string action) {
                var item=new ToolStripMenuItem(name){Padding=new Padding(10,7,16,7)};
                item.Click+=(s,e)=>Post(()=>Dispatch(action));menu.Items.Add(item);
            }
            Item(L("打开托盘常显","Open TrayVista"),"show");
            menu.Items.Add(new ToolStripSeparator());
            Item(store.State.Enabled?L("暂停常显","Pause auto-show"):L("恢复常显","Resume auto-show"),"toggle");
            Item(store.State.Enabled?L("立即检查","Check now"):L("刷新记录","Refresh"),"check");
            Item(L("设置","Settings"),"options");
            menu.Items.Add(new ToolStripSeparator());
            Item(L("退出","Quit"),"quit");
        }
        sealed class MenuColors : ProfessionalColorTable {
            readonly bool dark;
            public MenuColors(bool dark){this.dark=dark;}
            public override Color MenuItemSelected=>dark?Color.FromArgb(52,76,115):Color.FromArgb(230,241,255);
            public override Color MenuItemBorder=>MenuItemSelected;
            public override Color MenuBorder=>dark?Color.FromArgb(64,78,102):Color.FromArgb(206,219,235);
            public override Color SeparatorDark=>MenuBorder;
            public override Color SeparatorLight=>MenuBorder;
        }
        public void Dispose(){
            closing=true;
            watcher?.Dispose(); input.Dispose();updates.Dispose();panel?.Dispose();
            tray.Visible=false;tray.Dispose();menu.Dispose();logo.Dispose();opening.Dispose();pump.Dispose();
        }
    }
}
