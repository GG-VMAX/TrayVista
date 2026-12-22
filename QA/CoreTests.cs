using System;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using System.Threading;
using TrayVista;
class CoreTests {
    static string key=@"Software\TrayVistaTest_"+Guid.NewGuid().ToString("N");
    static string file=Path.GetFullPath(@"..\QA\State-test.json");
    static void Test(bool passed,string title) {
        Console.WriteLine((passed?"PASS ":"FAIL ")+title);
        if (!passed) throw new Exception(title);
    }
    static void Add(string id, int? val) {
        using (var sub=Registry.CurrentUser.CreateSubKey(key+"\\"+id)) {
            sub.SetValue("ExecutablePath", @"C:\Dummy\test.exe");
            if(val==null) sub.DeleteValue("IsPromoted",false);
            else sub.SetValue("IsPromoted",val.Value);
        }
    }
    static int? Read(string id) {
        using(var k=Registry.CurrentUser.OpenSubKey(key+"\\"+id))
            return (int?) k?.GetValue("IsPromoted");
    }
    static int Main() {
        try {
            if (File.Exists(file)) File.Delete(file);
            Add("101",null);Add("102",0);Add("103",1);Add("NonIcon",0);
            var store=new IconStore(key,file);
            Test(store.Scan(false)==0 && store.Count==3 && store.Shown==1, "read only");
            Test(store.Scan(true)==2 && Read("101")==1 && Read("102")==1 && Read("NonIcon")==0, "missing and zero only");
            Test(store.Scan(true)==0 && store.State.Originals.Count==2,"idempotent");
            store.SetEnabled(false);
            store=new IconStore(key,file);
            Test(!store.State.Enabled && store.State.Originals["101"]==null && store.State.Originals["102"]==0,"persistence");
            Add("101",0);
            Test(store.Restore()==1 && Read("101")==0 && Read("102")==0 && Read("103")==1,"respect manual override");
            Add("101",null);
            store.SetEnabled(true);
            using(var changed=new AutoResetEvent(false))
            using(var watcher=new IconWatcher(key,ok=>{Console.WriteLine("event "+ok+" "+DateTime.Now.ToString("ss.fff"));if (ok) changed.Set();})) {
                Test(changed.WaitOne(2200),"start");
                for (int i=0;i<30;i++) Add((1000+i).ToString(),null);
                Test(changed.WaitOne(2200) && store.Scan(true)==32,"burst of new icons");
                Test(changed.WaitOne(2200),"write noticed");
                Test(store.Scan(true)==0,"no unnecessary reapply");
                if(changed.WaitOne(600)) Test(store.Scan(true)==0, "queued notifications remain a no-op");
                Test(!changed.WaitOne(760),"no write loop");
                Add("1011",0);
                Test(changed.WaitOne(2200) && store.Scan(true)==1 && Read("1011")==1,"updated icon");
                store.SetEnabled(false);
                Add("1012",0);
                Test(changed.WaitOne(2200) && store.Scan(false)==0 && Read("1012")==0,"paused");
                Registry.CurrentUser.DeleteSubKey(key+"\\1013");
                Test(store.Restore()==30 && Read("1013")==null && Read("1011")==null && Read("102")==0 && Read("1012")==0,"restore missing, deleted, custom");
                Test(store.State.Originals.Count==0,"undo empty");
            }
            store.SetEnabled(true);
            store.Exclude("TEST.EXE",true);
            store.SetLanguage("en");
            store=new IconStore(key,file);
            Test(store.English && store.State.Excluded.Count==1,"language and process rules persist");
            store.Scan(true,false);
            Test(Read("103")==0 && Read("101")==0 && store.Count==0,"background enforces exclusions with no UI records");
            using(var k=Registry.CurrentUser.CreateSubKey(key+"\\4000")){
                k.SetValue("ExecutablePath",@"D:\App\v2.0\Test.exe");
                k.SetValue("IsPromoted",1);
            }
            using(var k=Registry.CurrentUser.CreateSubKey(key+"\\4001"))
                k.SetValue("ExecutablePath",@"D:\App\v2.0\Another.exe");
            store.Scan(true,false);
            Test(Read("4000")==0 && Read("4001")==1,"new path and new icon ID retain exclusions, other app shown");
            store.Exclude("test.exe",false);store.Scan(true);
            Test(Read("103")==1 && Read("4000")==1 && store.State.Excluded.Count==0,"remove case-insensitive rule");
            store.Exclude("Test.exe",true);store.Scan(true);
            store.Restore();
            Test(Read("103")==1 && Read("4000")==1 && Read("4001")==null && Read("102")==0,"restore original promoted and unset values");
            store.Exclude("Removed.exe",true);
            Test(store.RulesAndRecords().Single(x=>x.Missing).Rule=="Removed.exe","orphan exclusions remain editable");
            File.WriteAllText(file,"{\"Enabled\":false,\"Theme\":\"dark\",\"Originals\":{\"103\":0},\"Recent\":[]}");
            store=new IconStore(key,file);
            Test(!store.State.Enabled && store.State.Theme=="dark" && store.State.Excluded.Count==0 &&
                store.State.Originals.Count==1 && store.Restore()==1 && Read("103")==0,"legacy preferences preserve backup and pause");
            var tray=new TrayLayout{Bounds=new TrayLayout.Box{L=0,T=800,R=1400,B=850}};
            var arrow=new TrayLayout.Box{L=1000,T=800,R=1032,B=850};
            var slot=new TrayLayout.Box{L=1032,T=800,R=1064,B=850};
            tray.Arrows.Add(arrow);tray.Slots.Add(slot);
            Test(Inspector.Classify(tray,arrow)==Where.Overflow && Inspector.Classify(tray,slot)==Where.Taskbar,"chevron and independent button distinguished");
            Test(Inspector.Classify(null,slot)==Where.Uncertain && Inspector.Classify(tray,new TrayLayout.Box{L=40,T=800,R=76,B=850})==Where.Uncertain,"never count arbitrary taskbar rectangles");
            return 0;
        } catch(Exception ex) {Console.Error.WriteLine(ex);return 1;}
        finally {
            Registry.CurrentUser.DeleteSubKeyTree(key,false);
            if(File.Exists(file)) File.Delete(file);
        }
    }
}
