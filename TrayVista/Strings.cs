using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Markup;

namespace TrayVista {
    // Capture only static XAML labels, before building the dynamic list.
    internal sealed class Strings {
        static readonly Dictionary<string,string> English=new Dictionary<string,string>{
            {"托盘常显","TrayVista"},{"设置","Settings"},{"最小化","Minimize"},
            {"关闭窗口，保留托盘运行","Close the window and keep running in the tray"},
            {"关闭到托盘","Close to tray"},{"开机自启","Start at sign-in"},{"最近调整","Recent changes"},
            {"查看全部托盘记录","Manage tray icons"},{"还没有需要调整的图标","No recent changes"},
            {"返回主页","Back to home"},{"返回 (Esc)","Back (Esc)"},{"重新检测","Check again"},{"重新检测 (F5)","Check again (F5)"},
            {"搜索应用名称或进程名","Search by app or process name"},{"清除搜索","Clear search"},
            {"查看全部图标","Show all icons"},{"外观","Appearance"},{"跟随系统","System"},{"浅色","Light"},{"深色","Dark"},
            {"界面语言","Language"},{"打开 Windows 任务栏设置","Open Windows taskbar settings"},
            {"Windows 任务栏设置","Windows taskbar settings"},{"图标与运行","Icons and app"},
            {"恢复原来的图标设置","Restore original icon settings"},{"退出托盘常显","Quit TrayVista"},
            {"卸载托盘常显","Uninstall TrayVista"},{"托盘常显  1.2.0","TrayVista  1.2.0"},
            {"设置与恢复记录只保存在本机。关闭窗口后，单击托盘图标可重新打开。","Settings and backups stay on this PC. Click the tray icon to reopen the window."},
            {"关闭窗口，继续在系统托盘运行","Close the window and keep running in the tray"},
            {"收起到托盘","Close to tray"},{"撤销","Undo"},{"同时恢复工具修改过的图标设置","Also restore the original icon settings"},{"取消","Cancel"}
        };
        readonly List<Action<bool>> translate=new List<Action<bool>>();
        public Strings(Window window){
            Visit(window);
            translate.Add(en=>{
                window.Title=en?"TrayVista":"托盘常显";
                window.Language=XmlLanguage.GetLanguage(en?"en-US":"zh-CN");
            });
        }
        void Capture(object value,Action<string> set){
            if(value is string zh && English.TryGetValue(zh,out string en))
                translate.Add(isEnglish=>set(isEnglish?en:zh));
        }
        void Visit(DependencyObject item){
            if(item is TextBlock text)Capture(text.Text,x=>text.Text=x);
            if(item is ContentControl control)Capture(control.Content,x=>control.Content=x);
            if(item is FrameworkElement element)Capture(element.ToolTip,x=>element.ToolTip=x);
            Capture(AutomationProperties.GetName(item),x=>AutomationProperties.SetName(item,x));
            foreach(var child in LogicalTreeHelper.GetChildren(item))if(child is DependencyObject d)Visit(d);
        }
        public void Apply(bool english){foreach(var action in translate)action(english);}
    }
}
