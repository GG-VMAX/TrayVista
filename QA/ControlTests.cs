using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using System.Windows.Media;
using Microsoft.Win32;
using TrayVista;

namespace TrayVista {
    // Test double. The WPF view and its handlers are the shipping sources, but
    // no Run entry, uninstall record, or external application is touched here.
    static class Setup {
        public static bool English;
        public static bool Startup { get; private set; } = true;
        public static bool DisabledInWindows => false;
        public static string Page;
        public static void SetStartup(bool enable) { Startup=enable; }
        public static void WindowsSettings(string name) { Page=name; }
        public static bool Bootstrap(string[] args) => false;
        public static string Data => throw new InvalidOperationException();
        public static void Remove() {throw new InvalidOperationException("Unexpected uninstall");}
    }
}

class ControlTests {
    static Window win;
    static string key=@"Software\TrayVistaControlTest_"+Guid.NewGuid().ToString("N");
    static string file=Path.GetFullPath(@"..\QA\ControlTest-state.json");
    static T Get<T>(string id) where T:class => (T)win.FindName(id);
    static string Label(string id) => Get<TextBlock>(id).Text;
    static bool On(string id) => Get<FrameworkElement>(id).Visibility==Visibility.Visible;
    static void Click(string id) {
        var sender=Get<ButtonBase>(id);
        if(!sender.IsEnabled || !sender.IsVisible) throw new Exception("Unavailable control "+id);
        if(sender is CheckBox check) check.IsChecked=check.IsChecked!=true;
        sender.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent,sender));
        win.UpdateLayout();
    }
    static void Assert(bool success,string name) {
        Console.WriteLine((success?"PASS ":"FAIL ")+name);
        if(!success)throw new Exception(name);
    }
    static int? Flag() {
        using(var k=Registry.CurrentUser.OpenSubKey(key+"\\218"))return (int?) k?.GetValue("IsPromoted");
    }
    static void Rule(){
        var btn=Get<StackPanel>("AllRows").Children.OfType<Grid>().Single().Children.OfType<Button>().Single();
        btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,btn));win.UpdateLayout();
    }
    static void Seed(int? flag=null) {
        using(var k=Registry.CurrentUser.CreateSubKey(key+"\\218")) {
            k.SetValue("ExecutablePath",@"C:\Example\DeskClock.exe");
            if(flag.HasValue) k.SetValue("IsPromoted",flag.Value);
        }
        for(int i=1;i<26;i++) using(var k=Registry.CurrentUser.CreateSubKey(key+"\\"+i)){
            k.SetValue("ExecutablePath",@"C:\Example\Application"+i+".exe");
            k.SetValue("IsPromoted",1);
        }
    }
    [STAThread] static int Main() {
        try {
            if(File.Exists(file))File.Delete(file);
            Seed();
            var app=(TrayApp)Activator.CreateInstance(typeof(TrayApp), BindingFlags.NonPublic|BindingFlags.Instance,null,new object[]{new string[0]},null);
            app.Store=new IconStore(key,file);
            app.Store.State.Language="zh";
            app.Scan(false);
            app.ShowPanel();
            win=app.MainWindow;win.UpdateLayout();
            Assert(Flag()==1 && win.IsVisible && On("Home") && Label("AllLabel").Contains("26"),"home and initial data");
            Click("Pause");
            Assert(!app.Store.State.Enabled && Label("PauseLabel")=="恢复常显" && On("Toast"),"pause and toast");
            Seed(0);app.Scan(false);
            Click("Check");
            Assert(Flag()==0 && Label("CheckLabel")=="刷新记录","refresh respects pause");
            Click("Pause");
            Assert(Flag()==1 && app.Store.State.Enabled && Label("PauseLabel")=="暂停常显","resume immediately shows again");
            Click("Check");
            Assert(Label("ToastText").Contains("26"),"check action and selection feedback");
            Click("Startup");Assert(!Setup.Startup && Label("StartupHint").Contains("手动"),"disable startup toggle");
            Click("Startup");Assert(Setup.Startup && Label("StartupHint").Contains("静默"),"enable startup toggle");
            Click("ShowAll");
            Assert(On("Records") && Get<ScrollViewer>("ListScroll").ScrollableHeight>0,"records view scrolls");
            Get<TextBox>("Query").Text="clock.EXE";
            Assert(Get<StackPanel>("AllRows").Children.Count==1,"case insensitive search");
            Rule();
            Assert(On("Undo") && Flag()==0 && app.Store.State.Excluded.Single()=="DeskClock.exe","exclude app and offer undo");
            Click("Undo");
            Assert(!On("Undo") && Flag()==1 && app.Store.State.Excluded.Count==0,"undo restores automatic display");
            Rule();Click("FilterExcluded");
            Click("LanguageBtn");
            Assert(Get<TextBox>("Query").Text=="clock.EXE" && Label("PageName")=="Manage icons" &&
                win.Title=="TrayVista" && Get<Button>("Undo").Content.ToString()=="Undo" && new IconStore(key,file).English,"English persists and search survives");
            Assert(Get<StackPanel>("AllRows").Children.Count==1,"one exclusion, one button");
            Rule();Assert(On("NoResult") && Flag()==1,"remove from exclusions");
            Click("ResetFilter");
            Click("LanguageBtn");
            Assert(!app.Store.English && win.Title=="托盘常显","back to Chinese");
            var obs=new Observation{At=DateTime.Now,Slots=1,Arrows=1};
            obs.Items["218"]=Where.Overflow;obs.Items["1"]=Where.Taskbar;
            app.Positions=obs;app.View.Refresh();
            Assert(Label("Last").Contains("不符") && Label("FoldedCount")=="1" && Label("ShownCount")=="1","real overflow wins over promoted flag");
            Click("FilterFolded");
            Assert(Get<StackPanel>("AllRows").Children.Count==1,"overflow drill-down");
            Click("FilterShown");Assert(Get<StackPanel>("AllRows").Children.Count==1,"taskbar filter");
            Click("FilterAll");
            app.View.AddFile("Future.exe");
            Assert(app.Store.State.Excluded.SequenceEqual(new[]{"Future.exe"}) && Get<StackPanel>("AllRows").Children.Count==1,"exclude before first tray registration");
            app.View.AddFile("future.EXE");Assert(app.Store.State.Excluded.Count==1,"duplicate app excluded once");
            Rule();Assert(app.Store.State.Excluded.Count==0,"remove a saved rule without a tray record");
            app.View.AddFile("bad.txt");Assert(app.Store.State.Excluded.Count==0,"reject non-application filenames");
            Click("FilterAll");
            Get<TextBox>("Query").Text="no_item_match";
            Assert(On("NoResult"),"no search matches");
            Click("Clear");Assert(!On("NoResult") && Get<StackPanel>("AllRows").Children.Count==51,"clear search");
            Click("Back");Click("Settings");Click("DarkTheme");
            Click("English");
            Assert(Label("PageName")=="Settings" && Get<Button>("DarkTheme").Content.ToString()=="Dark","English in settings");
            Click("Remove");Assert(Label("ConfirmTitle")=="Uninstall TrayVista?","English confirmation");Click("Cancel");
            Click("Chinese");Assert(Label("PageName")=="设置","language in settings");
            Assert(On("Options") && app.IsDark && app.Store.State.Theme=="dark","dark appearance");
            Click("LightTheme");Assert(!app.IsDark && app.Store.State.Theme=="light","light appearance");
            Click("SystemTheme");Assert(app.Store.State.Theme=="system","follow system");
            Click("Taskbar");Assert(Setup.Page=="taskbar","taskbar route");
            Click("Remove");Assert(On("ConfirmPane") && On("WithUndo"),"uninstall requires confirmation");
            Click("Cancel");Assert(!On("ConfirmPane")&&Flag()==1,"uninstall cancelled");
            Click("Restore");Click("Cancel");Assert(Flag()==1 && app.Store.State.Enabled,"restore cancelled");
            Click("Restore");Click("Confirm");
            Assert(!app.Store.State.Enabled && Flag()==null && On("Home") && !On("ConfirmPane"),"restore and pause");
            Click("Pause");Click("ToTray");
            Assert(!win.IsVisible && app.Store.State.Enabled,"close to tray");
            app.ShowPanel();Assert(win.IsVisible && On("Home"),"reopen");
            Click("CloseBtn");Assert(!win.IsVisible && !app.Quitting,"close preserves watcher");
            app.ShowPanel();Click("Settings");Click("Exit");Assert(app.Quitting,"explicit exit");
            return 0;
        } catch(Exception ex) {Console.WriteLine(ex);return 1;}
        finally {
            Registry.CurrentUser.DeleteSubKeyTree(key,false);
            if(File.Exists(file))File.Delete(file);
        }
    }
}
