using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using System.Windows.Input;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Shapes;
using System.Globalization;
using Microsoft.Win32;


namespace TrayVista {
 internal sealed class Panel {
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr handle,int attribute,ref int value,int bytes);
    readonly Window win;
    readonly TrayApp app;
    IconStore store => app.Store;
    public bool IsOpen => win.IsVisible;
    readonly DispatcherTimer timer=new DispatcherTimer{ Interval=TimeSpan.FromSeconds(3) };
    readonly Dictionary<string,ImageSource> icons=new Dictionary<string,ImageSource>();
    bool dialog, disposing;
    readonly Strings strings;
    string filter="All";
    string L(string zh,string en)=>store.L(zh,en);
    public bool OnScreen=>IsOpen && win.WindowState!=WindowState.Minimized;
    Action undo;
    static readonly string[] Filters={"All","Shown","Folded","Excluded"};
    string page="", lastRows, lastRecent;
    IInputElement before;
    T Find<T>(string key) where T:class => (T)win.FindName(key);
    FrameworkElement El(string key)=>Find<FrameworkElement>(key);
    TextBlock Text(string key)=>Find<TextBlock>(key);
    Button Button(string key)=>Find<Button>(key);
    CheckBox Box(string key)=>Find<CheckBox>(key);
    void ShowIf(string key,bool yes) => El(key).Visibility=yes?Visibility.Visible:Visibility.Collapsed;
    void Label(string key,string text) => Text(key).Text=text;
    void Command(string key,Action a) {
        Button(key).Click+=(s,e)=>{
            try { a(); } catch(Exception ex) {app.Report(ex);}
        };
    }
    static T Load<T>(string name) where T:class {
        using (var data=TrayApp.Resource(name)) return (T)XamlReader.Load(data);
    }
    public Panel(TrayApp app) {
        this.app=app;
        win=Load<Window>("Main.xaml");
        strings=new Strings(win);
        Find<Viewbox>("AppLogo").Child=Load<Canvas>("Logo.xaml");
        Find<Viewbox>("Art").Child=Load<Canvas>("Artwork.xaml");
        using (var s=TrayApp.Resource("Logo.ico")) win.Icon=BitmapFrame.Create(s,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
        win.MaxHeight=Math.Max(350,SystemParameters.WorkArea.Height-10);
        win.MaxWidth=Math.Max(500,SystemParameters.WorkArea.Width-10);
        win.StateChanged+=(s,e)=>{if(OnScreen)app.Request();};
        win.SourceInitialized+=(s,e)=>{
            int rounded=2;
            DwmSetWindowAttribute(new WindowInteropHelper(win).Handle,33,ref rounded,4);
            Caption();
        };
        win.Closing+=(s,e)=>{ if(!app.Quitting){ e.Cancel=true; if(dialog) Dismiss(); else Hide(); }};
        win.Activated+=(s,e)=>{ Startup(); if(store.State.Theme=="system" && themeDark!=app.IsDark) ApplyTheme(); };
        win.PreviewKeyDown+=(s,e)=>{
            if(e.Key==Key.Escape){
                if(dialog) Dismiss();
                else if(page=="records" && Find<TextBox>("Query").Text.Length>0) Find<TextBox>("Query").Clear();
                else if(page!="") Go("");
                else Hide();
                e.Handled=true;
            } else if(e.Key==Key.F5 && !dialog){Check();e.Handled=true;}
            else if(e.Key==Key.F && Keyboard.Modifiers==ModifierKeys.Control && !dialog){
                if(page!="records")OpenRecords("All");Find<TextBox>("Query").Focus(); e.Handled=true;
            }
        };
        El("TitleBar").MouseLeftButtonDown+=(s,e)=>{ if(!dialog && e.ButtonState==MouseButtonState.Pressed) win.DragMove(); };
        Command("CloseBtn",Hide);
        Command("ToTray",Hide);
        Command("MinBtn",()=>win.WindowState=WindowState.Minimized);
        Command("Settings",()=>Go(page=="settings"?"":"settings"));
        Command("Back",()=>Go(""));
        Command("ShowAll",()=>OpenRecords("All"));
        Command("ListCheck",Check);
        Command("AddRule",BrowseApp);
        Command("LanguageBtn",()=>Language(store.English?"zh":"en"));
        Command("Chinese",()=>Language("zh"));
        Command("English",()=>Language("en"));
        Command("Undo",()=>{var a=undo;undo=null;a?.Invoke();});
        Command("ResetFilter",()=>OpenRecords("All"));
        foreach(string id in Filters){
            Command("Filter"+id,()=>{filter=id;Find<ScrollViewer>("ListScroll").ScrollToTop();RenderRows();});
            if(id!="All")Command(id+"Btn",()=>OpenRecords(id));
        }
        Command("Check",Check);
        Command("Pause",app.Toggle);
        Command("Taskbar",()=>Setup.WindowsSettings("taskbar"));
        Command("SystemTheme",()=>SetTheme("system"));
        Command("LightTheme",()=>SetTheme("light"));
        Command("DarkTheme",()=>SetTheme("dark"));
        Command("Exit",app.Quit);
        Command("Restore",()=>Confirm(false));
        Command("Remove",()=>Confirm(true));
        Command("Confirm",DoConfirm);
        Command("Cancel",Dismiss);
        Box("Startup").Click+=(s,e)=>{
            bool requested=Box("Startup").IsChecked==true;
            try {
                if(requested && Setup.DisabledInWindows) {
                    if(!Setup.Startup) Setup.SetStartup(true);
                    Setup.WindowsSettings("startupapps");
                    Notify(L("请在 Windows 启动应用中启用托盘常显。","Enable TrayVista in Windows startup apps."),true);
                } else {
                    Setup.SetStartup(requested);
                    Notify(requested?L("已开启自启，下次登录时在后台运行","TrayVista will run at sign-in."):L("已关闭自启，本次仍会继续运行","Startup disabled. TrayVista is still running."));
                }
            } catch(Exception ex){ app.Report(ex); }
            Startup();
        };
        var search=Find<TextBox>("Query");
        Command("Clear",()=>{search.Clear();search.Focus();});
        search.TextChanged+=(s,e)=>{
            ShowIf("Clear",search.Text.Length>0);
            ShowIf("Hint",search.Text.Length==0);
            Find<ScrollViewer>("ListScroll").ScrollToTop();
            RenderRows();
        };
        search.GotKeyboardFocus+=(s,e)=>Find<Border>("SearchBorder").SetResourceReference(Border.BorderBrushProperty,"Accent");
        search.LostKeyboardFocus+=(s,e)=>Find<Border>("SearchBorder").SetResourceReference(Border.BorderBrushProperty,"Thin");
        timer.Tick+=(s,e)=>{timer.Stop();ShowIf("Toast",false);};
        ApplyTheme();
    }
    bool themeDark;
    void Caption(){
        var hwnd=new WindowInteropHelper(win).Handle;
        int dark=app.IsDark?1:0;
        if(hwnd!=IntPtr.Zero) DwmSetWindowAttribute(hwnd,20,ref dark,4);
    }
    void SetTheme(string name) { store.SetTheme(name); app.Changed();ApplyTheme(); }
    void Language(string code){
        if(store.State.Language==code)return;
        store.SetLanguage(code);app.Changed();
        ShowIf("Toast",false);ApplyTheme();
        if(app.Error!=null)app.Scan(false);
    }
    void Select(Button btn,bool chosen){
        btn.Background=chosen?Get("Card"):Brushes.Transparent;
        btn.Foreground=Get(chosen?"Accent":"Secondary");
        btn.FontWeight=chosen?FontWeights.SemiBold:FontWeights.Normal;
        AutomationProperties.SetHelpText(btn,chosen?L("已选择","Selected"):"");
    }
    Brush Get(string name)=>(Brush)win.Resources[name];
    static SolidColorBrush BrushOf(string value){
        var brush=(SolidColorBrush)new BrushConverter().ConvertFromString("#"+value);
        brush.Freeze();return brush;
    }
    void Palette(string name,string light,string dark) {
        win.Resources[name]=BrushOf(themeDark?dark:light);
    }
    public void ApplyTheme() {
        themeDark=app.IsDark;
        Palette("AppBg","F5F7FB","121923"); Palette("Card","FFFFFF","1D2634");
        Palette("Ink","12223B","F2F6FF"); Palette("Secondary","586982","B3C2D7");
        Palette("Description","425878","C6D9F2"); Palette("Edge","DFE6F0","303E52");
        Palette("Rule","ECF0F6","2D3A4C"); Palette("Thin","CCD8E8","40516A");
        Palette("Solid","1663DE","2269DE"); Palette("Accent","125DCE","89BBFF");
        Palette("Focus","328BFD","7EC8FF"); Palette("Danger","B02035","FFA0A6");
        Palette("Warning","915201","FFD388"); Palette("Ok","04785D","62EBBF");
        Palette("Hover","10134EAB","1BFCFDFF"); Palette("Pale","E9F2FF","223E63");
        Palette("SwitchOff","72829B","627796"); Palette("ToastBg","1A2A43","EBF2FF");
        Palette("ToastFg","FFFFFF","17263B"); Palette("HeroEdge","CCE1FF","354F70");
        Caption();
        Button("Settings").Foreground=Get(page=="settings"?"Accent":"Ink");
        strings.Apply(store.English);
        Setup.English=store.English;
        Label("LanguageLabel",L("English","中文"));
        AutomationProperties.SetName(Button("LanguageBtn"),L("Switch to English","切换为简体中文"));
        Button("LanguageBtn").ToolTip=L("Switch to English","切换为简体中文");
        foreach(var key in new[]{"System","Light","Dark"})Select(Button(key+"Theme"),key.ToLowerInvariant()==store.State.Theme);
        Select(Button("English"),store.English);Select(Button("Chinese"),!store.English);
        lastRows=null; lastRecent=null;
        Refresh();
    }
    bool animations=>SystemParameters.ClientAreaAnimation;
    void Appear(FrameworkElement target) {
        if(!animations) return;
        target.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.45,1,TimeSpan.FromMilliseconds(155)){FillBehavior=FillBehavior.Stop});
    }
    public void Notify(string msg,bool problem=false,Action rollback=null) {
        undo=rollback;ShowIf("Undo",undo!=null);
        timer.Stop();
        Label("ToastIcon",problem?"\uE7BA":"\uE73E");
        Label("ToastText",msg);
        AutomationProperties.SetName(El("Toast"),msg);
        ShowIf("Toast",true);
        Appear(El("Toast"));
        timer.Interval=TimeSpan.FromSeconds(problem||undo!=null?6:2.9);timer.Start();
        var peer=UIElementAutomationPeer.FromElement(El("Toast"));
        peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
    public void Show(bool remove) {
        if(!win.IsVisible) Go("");
        app.Scan(false);
        win.Show();Refresh();
        if(win.WindowState==WindowState.Minimized) win.WindowState=WindowState.Normal;
        win.Activate();
        if (remove) Confirm(true);

    }
    public void Hide() {
        if(dialog) Dismiss();
        timer.Stop();
        ShowIf("Toast",false);
        win.Hide();
        page="";
        Find<StackPanel>("AllRows").Children.Clear();
        lastRows=null;icons.Clear();
        Find<TextBox>("Query").Clear();
        app.ClosePanel();
    }
    public void OpenRecords(string target){filter=target;Go("records");}
    public void Options() {if(!dialog)Go("settings");}
    void Go(string target) {
        if (dialog) return;
        page=target;
        bool home=page=="";
        ShowIf("Home",home);
        ShowIf("Detail",!home);
        ShowIf("Records",page=="records");
        ShowIf("Options",page=="settings");
        ShowIf("ListCheck",page=="records");
        ShowIf("AddRule",page=="records");
        Button("Settings").Foreground=Get(page=="settings"?"Accent":"Ink");
        ShowIf("Toast",false);
        if (home) Find<ScrollViewer>("Home").ScrollToTop();
        if(page=="records") {Find<TextBox>("Query").Clear();Find<ScrollViewer>("ListScroll").ScrollToTop();}
        if(page=="settings") Find<ScrollViewer>("Options").ScrollToTop();
        Refresh();
        if(win.IsVisible) Appear(El(home?"Home":"Detail"));
    }
    void Check() {
        if (animations) {
            var spinner=(RotateTransform)El("RefreshGlyph").RenderTransform;
            spinner.BeginAnimation(RotateTransform.AngleProperty,new DoubleAnimation(0,360,TimeSpan.FromMilliseconds(450)){ FillBehavior=FillBehavior.Stop,DecelerationRatio=.5 });
        }
        app.Scan(true);
    }
    void Startup(){
        bool enabled=Setup.Startup && !Setup.DisabledInWindows;
        Box("Startup").IsChecked=enabled;
        Label("StartupHint",enabled?L("登录 Windows 后在托盘静默运行","Run quietly in the tray when you sign in."):
            Setup.DisabledInWindows?L("已被 Windows 禁用，点击前往启动设置","Disabled by Windows. Open startup settings."):L("下次登录时需要手动打开","Open TrayVista manually after sign-in."));
        Label("QuitHint",enabled?L("结束本次运行，下次登录时自动启动","Start again the next time you sign in."):L("结束本次运行，直到你再次打开","Stop until you open the app again."));
    }
    Where Position(Entry e)=>e.Missing?Where.Inactive:app.Positions?.Get(e.Id)??(app.Unavailable?Where.Uncertain:Where.Checking);
    bool Checking=>app.Positions==null||app.Positions.Items.ContainsValue(Where.Checking);
    string Metric(string id){
        if(id=="Excluded")return store.State.Excluded.Count.ToString();
        return Checking?"—":app.Positions.Count(id=="Shown"?Where.Taskbar:Where.Overflow).ToString();
    }
    string FilterName(string id){
        switch(id){
            case "Shown":return L("任务栏","Taskbar");
            case "Folded":return L("折叠区","Hidden");
            case "Excluded":return L("已排除","Excluded");
            default:return L("全部","All");
        }
    }
    public string Summary()=>L("已确认   任务栏 "+Metric("Shown")+"   ·   折叠区 "+Metric("Folded"),
        "Verified   "+Metric("Shown")+" on taskbar   ·   "+Metric("Folded")+" hidden");
    public void Refresh(){
        Startup();
        var active=store.State.Enabled;
        bool trouble=app.Error!=null;
        win.Resources["Signal"]=Get(trouble?"Danger":active?"Ok":"Warning");
        var start=themeDark?"182B46":"F1F7FF";
        var end=themeDark?"1D4B7E":"C5E2FF";
        if(!active||trouble){ start=themeDark?"302924":"FFFAEE";end=themeDark?"4A3D34":"FFEDCD"; }
        win.Resources["Sky"]=new LinearGradientBrush(BrushOf(start).Color,BrushOf(end).Color,18);
        El("Art").Opacity=(!active||trouble)?.55:1;
        Label("PageName",page=="settings"?L("设置","Settings"):L("图标管理","Manage icons"));
        Label("AddLabel",L("添加排除","Add exclusion"));
        AutomationProperties.SetName(Button("AddRule"),Text("AddLabel").Text);
        Button("AddRule").ToolTip=L("选择 .exe 文件，提前排除还没有托盘记录的应用","Choose an .exe even if it has no tray record yet");
        Label("RunState",trouble?L("需要检查","Needs attention"):active?L("运行中","Running"):L("已暂停","Paused"));
        Label("Headline",trouble?L("暂时无法同步","Sync unavailable"):active?L("已开启自动常显","Auto-show is on"):L("已暂停自动常显","Auto-show is paused"));
        Label("Explain",trouble?L("点击检查重试，原有的恢复记录会保留。","Check again. Your backups are safe."):
            active?L("自动显示新增和更新的图标，排除的应用留在折叠区。","Show new and updated icons except excluded apps."):
            L("保持当前位置，恢复常显后再应用排除规则。","Exclusions will apply when you resume."));
        Label("PauseIcon",active?"\uE769":"\uE768");
        Label("PauseLabel",active?L("暂停常显","Pause"):L("恢复常显","Resume"));
        Label("CheckLabel",active?L("立即检查","Check now"):L("刷新记录","Refresh"));
        AutomationProperties.SetName(Button("Pause"),Text("PauseLabel").Text);
        AutomationProperties.SetName(Button("Check"),Text("CheckLabel").Text);
        Label("AllLabel",L("管理全部图标","Manage icons")+"  ("+store.Count+")");
        foreach(string id in Filters.Skip(1)){
            Label(id+"Label",id=="Excluded"?L("排除名单","Excluded"):FilterName(id));Label(id+"Count",Metric(id));
            var btn=Button(id+"Btn");
            AutomationProperties.SetName(btn,FilterName(id)+" "+Metric(id));
            btn.ToolTip=id=="Excluded"?L("管理按进程名排除的应用","Manage excluded process names"):
                L("查看实际检测到的图标","Show verified icons");
        }
        int n=store.State.Originals.Count;
        Label("UndoHint",n==0?L("暂无需要恢复的记录","No settings to restore"):
            L("暂停常显并恢复修改前的设置，有 "+n+" 条备份","Pause and restore backed-up settings ("+n+")."));
        Button("Restore").IsEnabled=n>0;
        Status();RenderRecent();
        if(page=="records") RenderRows();
    }
    void Status(){
        var obs=app.Positions;
        string message=app.Error;
        bool warn=message!=null||app.Unavailable;
        if(message==null && app.Unavailable)message=L("无法读取任务栏，稍后自动重试","Taskbar unavailable. Retrying shortly.");
        if(message==null && Checking)message=L("正在核对图标实际位置…","Checking icon positions…");
        if(message==null){
            int diff=store.Entries.Count(e=>e.Excluded?Position(e)==Where.Taskbar:Position(e)==Where.Overflow);
            string prefix=obs.At.ToString("HH:mm:ss")+"    ·    ";
            if(diff>0 && store.State.Enabled){
                warn=true;message=prefix+L(diff+" 个图标位置与设置不符，点击检查重试",diff+" positions differ from settings. Check again.");
            } else if(obs.Arrows>0 && obs.Count(Where.Overflow)==0){
                warn=true;message=prefix+L("检测到折叠区，暂时无法匹配其中的图标","Hidden icons found but not identified.");
            } else if(!obs.Matched){
                warn=true;message=prefix+L("已匹配 "+Metric("Shown")+" / "+obs.Slots+" 个任务栏图标",
                    "Matched "+Metric("Shown")+" of "+obs.Slots+" taskbar icons");
            } else message=prefix+L("已核对 "+obs.Slots+" 个任务栏图标","Verified "+obs.Slots+" taskbar icons");
        }
        Label("Mark",warn?"\uE7BA":Checking?"\uE895":"\uE930");
        Label("Last",message);
        Text("Mark").Foreground=Get(warn?"Warning":"Ok");
        Text("Last").MaxWidth=425;Text("Last").TextTrimming=TextTrimming.CharacterEllipsis;
        Text("Last").ToolTip=message+"\n"+L("只统计可核对的位置，不含未检测到的历史记录。","Counts include only verified icon positions.");
    }
    ImageSource Icon(string id) {
        if(icons.TryGetValue(id,out var old)) return old;
        try {
            var bytes=store.Artwork(id);
            if(bytes!=null) {
                var img=new BitmapImage();
                using (var stream=new MemoryStream(bytes)){
                    img.BeginInit();img.StreamSource=stream;
                    img.CacheOption=BitmapCacheOption.OnLoad;
                    img.DecodePixelWidth=40;img.EndInit();img.Freeze();
                    return icons[id]=img;
                }
            }
        } catch { }
        return null;
    }
    static string Time(long utc) {
        var local=new DateTime(utc,DateTimeKind.Utc).ToLocalTime();
        return local.ToString(local.Date==DateTime.Today?"HH:mm:ss":"MM/dd HH:mm");
    }
    TextBlock Note(string value,string color,double size) {
        var t=new TextBlock {Text=value,FontSize=size,VerticalAlignment=VerticalAlignment.Center,
                            TextTrimming=TextTrimming.CharacterEllipsis,Foreground=Get(color)};
        return t;
    }
    string Location(Where w){
        switch(w){
            case Where.Taskbar:return L("任务栏","On taskbar");
            case Where.Overflow:return L("折叠区","Hidden");
            case Where.Checking:return L("检测中","Checking");
            case Where.Inactive:return L("未检测到","Not detected");
            default:return L("未确认","Unverified");
        }
    }
    void BrowseApp(){
        var pick=new OpenFileDialog{Title=L("选择要排除的应用（只记录文件名）","Exclude an app by file name"),
            Filter=L("应用程序 (*.exe)|*.exe","Applications (*.exe)|*.exe"),Multiselect=false,CheckFileExists=true,
            AddExtension=false,RestoreDirectory=true};
        if(pick.ShowDialog(win)!=true)return;
        AddFile(pick.SafeFileName);
    }
    internal void AddFile(string file){
        if(string.IsNullOrWhiteSpace(file)||!file.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||
            file.Length<=4||file.IndexOfAny(System.IO.Path.GetInvalidFileNameChars())>=0){
            Notify(L("请选择应用的 .exe 文件","Choose an .exe file."),true);return;
        }
        OpenRecords("Excluded");
        if(store.State.Excluded.Contains(file,StringComparer.OrdinalIgnoreCase)){
            Notify(L("已在排除名单中","Already excluded"));return;
        }
        ChangeRule(file,file,true);
    }
    void ChangeRule(string rule,string name,bool hide,bool canUndo=true){
        try {
            store.Exclude(rule,hide);
            app.Scan(false);
            if(app.Error!=null){Notify(app.Error,true);return;}
            string text=hide?L("已排除 "+name,"Excluded "+name):L("已移出排除名单 · "+name,"Removed "+name+" from exclusions");
            if(!store.State.Enabled)text+=L("，恢复常显后生效"," · Applies on resume");
            Action rollback=canUndo?(Action)(()=>ChangeRule(rule,name,!hide,false)):null;
            Notify(canUndo?text:L("已撤销上一次更改","Change undone"),false,rollback);
        }catch(Exception ex){app.Report(ex);}
    }
    Grid Row(Entry e,string time=null){
        string id=e.Id,name=store.Display(e),file=e.File;
        var where=Position(e);
        bool history=time!=null;
        var row=new Grid{Height=history?60:62,Margin=new Thickness(17,0,17,0)};
        foreach(var width in new[]{new GridLength(46),new GridLength(1,GridUnitType.Star),new GridLength(132),new GridLength(history?112:100)})
            row.ColumnDefinitions.Add(new ColumnDefinition{Width=width});
        var cell=new Border{Width=34,Height=34,CornerRadius=new CornerRadius(9),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,Background=Get("AppBg")};
        var image=Icon(id);
        if(image!=null) {
            var v=new Image{Source=image,Height=23,Width=23,Stretch=Stretch.Uniform};
            RenderOptions.SetBitmapScalingMode(v,BitmapScalingMode.HighQuality);cell.Child=v;
        } else {
            var initial=Note(String.IsNullOrEmpty(name)?"?":StringInfo.GetNextTextElement(name).ToUpperInvariant(),"Accent",16);
            initial.HorizontalAlignment=HorizontalAlignment.Center;initial.FontWeight=FontWeights.SemiBold;
            cell.Child=initial;
        }
        row.Children.Add(cell);
        var title=Note(name,"Ink",14.5);title.FontWeight=FontWeights.Medium;
        var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(2,0,12,0)};
        labels.ToolTip=String.IsNullOrEmpty(file)?name:file;
        labels.Children.Add(title);
        if(!history){
            var subtitle=Note(e.Missing?L("仅保留规则","Saved rule only"):String.IsNullOrEmpty(file)?e.Rule:file,"Secondary",12);
            subtitle.Margin=new Thickness(0,2,0,0);labels.Children.Add(subtitle);
        }
        Grid.SetColumn(labels,1);row.Children.Add(labels);
        var badge=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        string color=where==Where.Taskbar?"Ok":where==Where.Overflow?"Warning":"Secondary";
        var mark=Note(where==Where.Taskbar?"\uE73E":where==Where.Overflow?"\uE96D":where==Where.Checking?"\uE895":where==Where.Inactive?"\uE738":"\uE9CE",color,14);
        mark.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");mark.Margin=new Thickness(0,0,7,0);
        badge.Children.Add(mark);
        badge.Children.Add(Note(Location(where),color,13));
        badge.ToolTip=(where==Where.Inactive?L("未找到对应的活动图标，可能是历史记录。","No active icon found. This may be an old record."):
            where==Where.Uncertain?L("Windows 未返回可唯一确认的位置。","Windows did not return a unique position."):
            L("按 Windows 返回的实际位置判断。","Checked against Windows tray positions."))+
            (e.Missing?"":"\n"+(e.Visible?L("系统设置为显示","Windows setting is on"):L("系统设置为隐藏","Windows setting is off")));
        Grid.SetColumn(badge,2);row.Children.Add(badge);
        if(history) {
            var when=Note(time,"Secondary",13);when.HorizontalAlignment=HorizontalAlignment.Right;
            Grid.SetColumn(when,3);row.Children.Add(when);
        }else{
            var action=new Button{Content=e.Excluded?L("移出名单","Remove"):L("排除","Exclude"),
                Tag=id,Style=(Style)win.Resources["ButtonBase"],MinWidth=82,Height=32,HorizontalAlignment=HorizontalAlignment.Right,
                FontSize=13,Foreground=Get(e.Excluded?"Accent":"Description"),Background=Get(e.Excluded?"Pale":"AppBg")};
            AutomationProperties.SetName(action,action.Content+" "+name);
            action.ToolTip=(e.Excluded?L("移出后自动显示","Show automatically again"):L("排除后留在折叠区","Keep in the hidden icons menu"))+
                "\n"+e.Rule+L(" · 同名进程共用此规则"," · Applies to this process name");
            action.Click+=(sender,args)=>ChangeRule(e.Rule,name,!e.Excluded);
            Grid.SetColumn(action,3);row.Children.Add(action);
        }
        return row;
    }
    void Append(StackPanel box,Grid row) {
        if(box.Children.Count>0)box.Children.Add(new Border {Background=Get("Rule"),Height=1,Margin=new Thickness(18,0,18,0)});
        box.Children.Add(row);
    }
    void RenderRecent(){
        var latest=store.State.Recent.Where(c=>store.Entries.Any(e=>e.Id==c.Id)).Take(3).ToList();
        var stamp=string.Join("|",latest.Select(c=>c.Id+"."+c.Utc+"."+Position(store.Entries.First(x=>x.Id==c.Id))));
        if(lastRecent==stamp)return;
        lastRecent=stamp;
        var recent=Find<StackPanel>("Recent");
        recent.Children.Clear();
        ShowIf("Empty",latest.Count==0);
        foreach(var c in latest){
            var entry=store.Entries.First(x=>x.Id==c.Id);
            Append(recent,Row(entry,Time(c.Utc)));
        }
    }
    int Rank(Entry e){
        switch(Position(e)){
            case Where.Overflow:return 0;
            case Where.Taskbar:return 1;
            case Where.Uncertain:return 2;
            default:return 3;
        }
    }
    void RenderRows(){
        if(page!="records") return;
        string query=Find<TextBox>("Query").Text.Trim();
        foreach(string id in Filters){
            var btn=Button("Filter"+id);
            btn.Content=FilterName(id)+"  "+(id=="All"?store.Count.ToString():Metric(id));
            Select(btn,id==filter);
        }
        var source=filter=="Excluded"?store.RulesAndRecords().Where(x=>x.Excluded)
            .GroupBy(x=>x.Rule,StringComparer.OrdinalIgnoreCase).Select(g=>g.OrderBy(Rank).First()):
            store.Entries.Where(x=>filter=="All" || Position(x)==(filter=="Folded"?Where.Overflow:Where.Taskbar));
        var result=source.Where(x=>store.Display(x).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0 ||
            x.Name.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0 ||
            x.File.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0)
            .OrderBy(Rank).ThenBy(e=>store.Display(e),StringComparer.CurrentCultureIgnoreCase).ToArray();
        Label("Found",L("共 "+result.Length+(filter=="Excluded"?" 个应用":" 条记录"),"Results  "+result.Length));
        Label("ListHint",!store.State.Enabled?L("已暂停，规则将在恢复后生效","Paused · Rules apply on resume"):
            L("排除后，同名进程的图标会留在折叠区","Excluding a process hides all icons with that name."));
        Label("NoResultLabel",query!=""?L("没有找到匹配的图标","No matching icons"):
            filter=="Excluded"?L("还没有排除的应用","No excluded apps"):
            app.Unavailable?L("任务栏暂时无法读取","Taskbar unavailable"):
            Checking?L("正在检测图标位置…","Checking positions…"):
            filter=="Folded"?L("没有检测到折叠区图标","No hidden icons detected"):
            L("未检测到图标","No icons detected"));
        ShowIf("NoResult",result.Length==0);
        string stamp=string.Join("|",result.Select(x=>x.Id+"."+x.Visible+"."+x.Excluded+"."+Position(x)+"."+x.Name));
        if(stamp==lastRows)return;
        lastRows=stamp;
        var box=Find<StackPanel>("AllRows");
        var focused=box.IsKeyboardFocusWithin?(Keyboard.FocusedElement as Button)?.Tag as string:null;
        box.Children.Clear();
        Button refocus=null;
        foreach(var entry in result){
            var row=Row(entry);
            Append(box,row);
            if(entry.Id==focused)refocus=row.Children.OfType<Button>().FirstOrDefault();
        }
        if(refocus!=null)refocus.Focus();
        else if(focused!=null)Button("Filter"+filter).Focus();
    }
    void Confirm(bool remove) {
        if(dialog) return;
        if(remove) Go("settings");
        disposing=remove;
        dialog=true;
        before=Keyboard.FocusedElement;
        foreach(string s in new[]{"Home","Detail","TitleBar","ToTray"}) El(s).IsEnabled=false;
        ShowIf("Toast",false);
        Label("ConfirmTitle",remove?L("卸载托盘常显？","Uninstall TrayVista?"):L("恢复原来的图标设置？","Restore original settings?"));
        Label("ConfirmHint",remove?L("将退出程序，移除自启项、快捷方式、应用和本地备份。未勾选恢复时，会保留当前图标设置。","Quit TrayVista and remove startup, shortcut, app and local backups. Leave restore unchecked to keep current icon settings."):
            L("将暂停自动常显并恢复此前修改的图标。已删除的记录和暂停后手动更改的设置会跳过。排除名单仍保留。","Pause auto-show and restore modified icons. Deleted records and manual changes made while paused are skipped. Your exclusions are kept."));
        ShowIf("WithUndo",remove && store.State.Originals.Count>0);
        Box("WithUndo").IsChecked=store.State.Originals.Count>0;
        Button("Confirm").Content=remove?L("确认卸载","Uninstall"):L("暂停并恢复","Pause and restore");
        Button("Confirm").Background=remove?BrushOf("B02035"):Get("Solid");
        ShowIf("ConfirmPane",true);
        Appear(El("ConfirmPane"));
        Button("Cancel").Focus();
    }
    void Dismiss(){
        dialog=false;
        ShowIf("ConfirmPane",false);
        foreach(string s in new[]{"Home","Detail","TitleBar","ToTray"}) El(s).IsEnabled=true;
        if(before!=null) Keyboard.Focus(before);
    }
    void DoConfirm(){
        bool remove=disposing;
        bool rollback=!remove || Box("WithUndo").IsChecked==true;
        Dismiss();
        try {
            int n=0;
            if(rollback) {
                n=store.Restore();
                if(store.State.Originals.Count>0)
                    throw new IOException(L("有 "+store.State.Originals.Count+" 条未能恢复，已保留备份，请重试。","Some items could not be restored. Backups retained. Please retry."));
            }
            if(remove){app.Uninstall();return;}
            app.Changed();
            app.Scan(false);
            Go("");
            Notify(L("已暂停常显，并恢复 "+n+" 条图标记录","Paused. Restored "+n+" entries."));
        }catch(Exception ex){
            app.Scan(false);
            app.Report(ex);
        }
    }

 }
}
