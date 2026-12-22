using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using System.Reflection;
using System.Windows;

[assembly: AssemblyTitle("托盘常显")]
[assembly: AssemblyDescription("托盘常显 · Windows 11 托盘图标管理")]
[assembly: AssemblyProduct("托盘常显")]
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
namespace TrayVista {
    static class Setup {
        const string Id="TrayVista";
        internal static bool English=System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName!="zh";
        static string L(string zh,string en)=>English?en:zh;
        const string Run=@"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Approved=@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        const string Programs=@"Software\Microsoft\Windows\CurrentVersion\Uninstall";
        static string Local => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        static string Link {
            get {
                var dir=Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                var cn=Path.Combine(dir,"托盘常显.lnk");
                var en=Path.Combine(dir,"TrayVista.lnk");
                return File.Exists(cn)?cn:File.Exists(en)?en:English?en:cn;
            }
        }
        public static string PathHere => Assembly.GetExecutingAssembly().Location;
        public static string Folder => Path.Combine(Local,"Programs",Id);
        public static string Exe => Path.Combine(Folder,"TrayVista.exe");
        public static string Data => Path.Combine(Local,Id,"state.json");
        static string Quoted => "\"" + Exe + "\"";
        public static bool Installed => string.Equals(Exe,PathHere,StringComparison.OrdinalIgnoreCase);
        static string RunValue => (string)Registry.GetValue(@"HKEY_CURRENT_USER\" + Run, Id, "");
        public static bool Startup => string.Equals(RunValue,Quoted+" --background",StringComparison.OrdinalIgnoreCase);
        public static bool DisabledInWindows {
            get {
                var flag = Registry.GetValue(@"HKEY_CURRENT_USER\"+Approved,Id,null) as byte[];
                return flag!=null && flag.Length>0 && (flag[0]==3 || flag[0]==7);
            }
        }
        public static void SetStartup(bool enabled) {
            if (!string.IsNullOrEmpty(RunValue) && !Startup)
                throw new IOException(L("同名启动项已被占用，原启动项已保留。","An existing startup entry uses this name. It was left unchanged."));
            using (var key = Registry.CurrentUser.CreateSubKey(Run)) {
                if (!enabled) key.DeleteValue(Id,false);
                else key.SetValue(Id,Quoted+" --background",RegistryValueKind.String);
            }
            if (Startup != enabled) throw new IOException(L("启动项写入失败。","Could not save the startup setting."));
        }
        static void Shortcut(bool add) {
            if (!File.Exists(Link) && !add) return;
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic link = shell.CreateShortcut(Link);
            try {
                if (File.Exists(Link) && !string.Equals((string)link.TargetPath,Exe,StringComparison.OrdinalIgnoreCase)) {
                    if (add) throw new IOException(L("已有同名的开始菜单快捷方式。","This Start menu shortcut already exists."));
                    return;
                }
                if (!add) { File.Delete(Link); return; }
                link.TargetPath = Exe;
                link.WorkingDirectory = Folder;
                link.IconLocation = Exe + ",0";
                link.Description = L("管理托盘图标和自动常显","Manage system tray icons");
                link.Save();
            } finally { Marshal.FinalReleaseComObject(link); Marshal.FinalReleaseComObject(shell); }
        }
        public static void Register(bool startAtLogon=true) {
            Shortcut(true);
            using (var k=Registry.CurrentUser.CreateSubKey(Programs+"\\"+Id)) {
                k.SetValue("DisplayName",L("托盘常显","TrayVista"));
                k.SetValue("DisplayVersion","1.2.0");
                k.SetValue("InstallLocation",Folder);
                k.SetValue("DisplayIcon",Exe);
                k.SetValue("UninstallString",Quoted+" --uninstall");
                k.SetValue("NoModify",1);
                k.SetValue("NoRepair",1);
                k.SetValue("EstimatedSize",(int)(new FileInfo(Exe).Length / 1024 + 1));
            }
            if(startAtLogon)SetStartup(true);
        }
        public static bool Bootstrap(string[] args) {
            if (Installed) return false;
            bool install = Array.IndexOf(args,"--install")>=0;
            if (!File.Exists(Exe)) {
                if (!install && MessageBox.Show(L("将托盘常显安装到当前账户，并在登录 Windows 后自动运行？\n\n现有和新增的托盘图标将设为显示。你可以随时排除应用、暂停、恢复设置或卸载。",
                    "Install TrayVista for this account and run it at sign-in?\n\nExisting and new tray icons will be set to show. You can exclude apps, pause, restore or uninstall at any time."), L("安装托盘常显","Install TrayVista"),
                    MessageBoxButton.OKCancel, MessageBoxImage.Information) != MessageBoxResult.OK) return true;
                using (var k=Registry.CurrentUser.OpenSubKey(Programs+"\\"+Id)) {
                    if (k!=null && (string)k.GetValue("InstallLocation","") != Folder)
                        throw new IOException(L("已有同名安装记录。","Another app is installed under this name."));
                }
                Directory.CreateDirectory(Folder);
                File.Copy(PathHere,Exe,false);
                try {
                    Register();
                } catch {
                    Shortcut(false);
                    using (var root = Registry.CurrentUser.OpenSubKey(Programs,true)) root?.DeleteSubKey(Id,false);
                    File.Delete(Exe);
                    throw;
                }
            }
            Start(Exe,Array.IndexOf(args,"--background")>=0 ? "--background" : "");
            return true;
        }
        static void Start(string file,string args) {
            Process.Start(new ProcessStartInfo(file,args) {UseShellExecute=true,WorkingDirectory=Folder});
        }
        public static void WindowsSettings(string page) => Start("ms-settings:"+page,"");

        // The explicit uninstall confirmation is the only call site.
        // Wait until Windows has unlocked this exact installed image before deleting it.
        public static void Remove() {
            if (!Installed) throw new InvalidOperationException();
            SetStartup(false);
            Shortcut(false);
            using (var k=Registry.CurrentUser.OpenSubKey(Programs,true)) k?.DeleteSubKey(Id,false);
            File.Delete(Data);
            File.Delete(Data+".tmp");
            try { Directory.Delete(Path.GetDirectoryName(Data),false); } catch (IOException) {}
            string ps = Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
            string cmd = "Wait-Process -Id "+Process.GetCurrentProcess().Id+" -Timeout 20 -ErrorAction SilentlyContinue; "+
                @"$file = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Programs\TrayVista\TrayVista.exe'; "+
                "if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file -Force }; "+
                "try { [IO.Directory]::Delete([IO.Path]::GetDirectoryName($file),$false) } catch {}";
            Process.Start(new ProcessStartInfo(ps,"-NoProfile -NonInteractive -Command \""+cmd+"\"") {
                UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,
                WorkingDirectory=Environment.SystemDirectory
            });
        }
    }
}
