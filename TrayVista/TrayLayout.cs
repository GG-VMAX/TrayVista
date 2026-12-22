using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Automation;

namespace TrayVista {
    // Read only the bounds and types of taskbar buttons. No names or tooltip text.
    internal sealed class TrayLayout {
        [StructLayout(LayoutKind.Sequential)] internal struct Box {
            public int L,T,R,B;
            public bool Has(int x,int y) => x>=L && y>=T && x<R && y<B;
            public override string ToString()=> $"{L},{T} {R-L}x{B-T}";
        }
        [DllImport("user32.dll")] static extern IntPtr FindWindowEx(IntPtr root,IntPtr prev,string cls,string title);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w,out Box b);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
        public Box Bounds;
        public List<Box> Flyouts = new List<Box>();
        public List<Box> Slots = new List<Box>(), Arrows = new List<Box>();
        public static TrayLayout Read() {
            var layout=new TrayLayout();
            var generic=new List<Box>();
            var task=FindWindowEx(IntPtr.Zero,IntPtr.Zero,"Shell_TrayWnd",null);
            if(task==IntPtr.Zero || !GetWindowRect(task,out layout.Bounds))return null;
            var tray=FindWindowEx(task,IntPtr.Zero,"TrayNotifyWnd",null);
            if(tray==IntPtr.Zero || !GetWindowRect(tray,out var zone))return null;
            var area=AutomationElement.FromHandle(task);
            var cache=new CacheRequest {TreeScope=TreeScope.Element,AutomationElementMode=AutomationElementMode.None};
            cache.Add(AutomationElement.BoundingRectangleProperty);
            cache.Add(AutomationElement.ClassNameProperty);
            cache.Add(AutomationElement.AutomationIdProperty);
            cache.Add(AutomationElement.IsOffscreenProperty);
            using(cache.Activate()) {
                var els=area.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.IsOffscreenProperty,false));
                foreach(AutomationElement el in els) {
                    var v=el.Cached.BoundingRectangle;
                    if(v.IsEmpty||v.Width<=0||v.Height<=0||!zone.Has((int)(v.X+v.Width/2),(int)(v.Y+v.Height/2)))continue;
                    var r=new Box{L=(int)v.Left,T=(int)v.Top,R=(int)v.Right,B=(int)v.Bottom};
                    string cls=el.Cached.ClassName??"",id=el.Cached.AutomationId??"";
                    if(cls.IndexOf("Chevron",StringComparison.OrdinalIgnoreCase)>=0 ||
                       id.IndexOf("Chevron",StringComparison.OrdinalIgnoreCase)>=0) layout.Arrows.Add(r);
                    else if(cls=="SystemTray.NotifyIconView" || id=="NotifyItemIcon")layout.Slots.Add(r);
                    else if(cls=="SystemTray.NormalButton" && id=="SystemTrayIcon")generic.Add(r);
                }
            }
            // Windows 11 25H2 exposes the overflow button as a generic system
            // button on the outer edge. The language switcher can share its type.
            bool left=zone.L-layout.Bounds.L>layout.Bounds.R-zone.R;
            if(layout.Arrows.Count==0)foreach(var b in generic){
                if(Math.Abs(left?b.L-zone.L:b.R-zone.R)>2 || b.R-b.L>b.B-b.T)continue;
                if(layout.Slots.Count>0 && !layout.Slots.Any(s=>Math.Abs(left?s.L-b.R:b.L-s.R)<=2))continue;
                layout.Arrows.Add(b);
            }
            foreach(string cls in new[]{"TopLevelWindowForOverflowXamlIsland","NotifyIconOverflowWindow"}){
                var h=FindWindowEx(IntPtr.Zero,IntPtr.Zero,cls,null);
                if(h!=IntPtr.Zero && IsWindowVisible(h) && GetWindowRect(h,out var rect))layout.Flyouts.Add(rect);
            }
            return layout.Slots.Count+layout.Arrows.Count+layout.Flyouts.Count>0?layout:null;
        }
    }
}
