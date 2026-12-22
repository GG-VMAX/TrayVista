using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using Microsoft.Win32;
using TrayVista;

// A documentation-only entry point. Compiled with the Setup double from ControlTests.
// All icons, names and times come from fixtures, never from the live notification area.
internal static class Gallery {
    static byte[] Render(FrameworkElement view, int w, int h) {
        view.Measure(new Size(w,h));
        view.Arrange(new Rect(0,0,w,h));
        view.UpdateLayout();
        var bmp = new RenderTargetBitmap(w*2,h*2,192,192,PixelFormats.Pbgra32);
        bmp.Render(view);
        var enc=new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using (var data=new MemoryStream()) { enc.Save(data);return data.ToArray(); }
    }
    static byte[] DemoIcon(string from,string to,string path) {
        string markup="<Canvas xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Width='64' Height='64'>"+
            "<Rectangle Width='64' Height='64' RadiusX='16' RadiusY='16'><Rectangle.Fill><LinearGradientBrush StartPoint='0,0' EndPoint='.7,1'>"+
            "<GradientStop Color='#"+from+"' Offset='0'/><GradientStop Color='#"+to+"' Offset='1'/></LinearGradientBrush></Rectangle.Fill></Rectangle>"+
            "<Path Stroke='White' StrokeThickness='5' StrokeLineJoin='Round' StrokeStartLineCap='Round' StrokeEndLineCap='Round' Data='"+path+"'/></Canvas>";
        return Render((FrameworkElement)XamlReader.Parse(markup),64,64);
    }
    static void Add(RegistryKey root,int id,string label,byte[] png) {
        using(var sub=root.CreateSubKey(id.ToString())) {
            sub.SetValue("ExecutablePath",@"C:\Example\"+label+".exe");
            sub.SetValue("IconSnapshot",png,RegistryValueKind.Binary);
            if(id>3) sub.SetValue("IsPromoted",1);
        }
    }
    [STAThread] static int Main() {
        string token="TrayVistaGallery_"+Guid.NewGuid().ToString("N");
        string key=@"Software\"+token;
        string file=Path.Combine(Path.GetTempPath(),token+".json");
        string images=Path.GetFullPath(@"..\docs\images");
        Directory.CreateDirectory(images);
        try {
            var app=(TrayApp)Activator.CreateInstance(typeof(TrayApp),BindingFlags.NonPublic|BindingFlags.Instance,
                                                     null,new object[]{new string[0]},null);
            byte[] logo;
            using (var stream=TrayApp.Resource("Logo.xaml"))
                logo=Render((Canvas)XamlReader.Load(stream),64,64);
            var cloud=DemoIcon("53C6F4","4B5DED","M20,46 C6,46 6,27 17,26 C19,10 42,10 44,26 C58,25 59,46 46,46 Z");
            var note=DemoIcon("FEBD59","F26A3E","M17,15 H46 V38 L35,49 H17 Z M35,49 V38 H46 M25,26 H38 M25,34 H29");
            using(var root=Registry.CurrentUser.CreateSubKey(key)) {
                Add(root,1,"TrayVista",logo);
                Add(root,2,"PaperNote",note);
                Add(root,3,"BlueCloud",cloud);
                Add(root,4,"DeskClock",DemoIcon("B694F9","8056CD","M32,12 A20,20 0 1 1 31.99,12 M32,20 V33 L41,38"));
                Add(root,5,"FocusTimer",DemoIcon("13C69D","038483","M17,32 L27,42 L48,21"));
                Add(root,6,"Audio Mixer",DemoIcon("FF7392","DE4673","M16,24 V40 M27,14 V50 M38,22 V42 M49,27 V37"));
                Add(root,7,"SyncDrive",cloud);
                Add(root,8,"Quick Memo",note);
                Add(root,9,"Task List",logo);
                Add(root,10,"Desktop Calendar",note);
            }
            app.Store=new IconStore(key,file);
            app.Store.State.Theme="light";
            app.Store.State.Language="zh";
            app.Store.Exclude("PaperNote.exe",true);
            app.Scan(false);
            var time=DateTime.Today.AddHours(10).AddMinutes(28);
            foreach(var c in app.Store.State.Recent)
                c.Utc=time.AddMinutes(int.Parse(c.Id)*3-11).ToUniversalTime().Ticks;
            app.ShowPanel();
            var win=app.MainWindow;
            win.MaxHeight=716;
            var snapshot=new Observation{Slots=5,Arrows=1,At=time};
            for(int i=1;i<=10;i++)snapshot.Items[i.ToString()]=i==2?Where.Overflow:i<=6?Where.Taskbar:i==7?Where.Uncertain:Where.Inactive;
            app.Positions=snapshot;
            TextOptions.SetTextFormattingMode(win,TextFormattingMode.Ideal);
            typeof(IconStore).GetProperty("Checked").SetValue(app.Store,time);
            app.View.Refresh();
            var surface=(Grid)win.FindName("Surface");
            File.WriteAllBytes(Path.Combine(images,"icon.png"),logo);
            void Snap(string name){
                foreach(string id in new[]{"Home","Detail"})((FrameworkElement)win.FindName(id)).BeginAnimation(UIElement.OpacityProperty,null);
                File.WriteAllBytes(Path.Combine(images,name+".png"),Render(surface,646,716));
            }
            Snap("home");
            app.View.OpenRecords("All");Snap("icons");
            app.Store.State.Language="en";
            app.View.ApplyTheme();Snap("icons-en");
            ((Button)win.FindName("Back")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Snap("english");
            app.Store.State.Theme="dark";
            app.Store.State.Language="zh";
            app.View.ApplyTheme();
            app.View.Options();
            Snap("settings");
            app.Store.State.Language="en";
            app.View.ApplyTheme();Snap("settings-en");
            app.Quit();
            return 0;
        } catch(Exception ex) { Console.Error.WriteLine(ex);return 1; }
        finally {
            Registry.CurrentUser.DeleteSubKeyTree(key,false);
            if(File.Exists(file))File.Delete(file);
            if(File.Exists(file+".tmp"))File.Delete(file+".tmp");
        }
    }
}
