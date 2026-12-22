# 参与开发 / Contributing

从仓库根目录运行下列命令。请使用普通 Windows 账户和 64 位 PowerShell。

Run these commands from the root of the repository in 64-bit PowerShell as a standard Windows user.

```powershell
.\TrayVista\Build.ps1
.\TrayVista\Build.ps1 -Tests
.\TrayVista\Build.ps1 -UiTests
```

| 文件 | 职责 |
| --- | --- |
| `TrayVista/Core.cs` | 监听、合并通知、调整显示标记、保存及恢复原值 |
| `TrayVista/Host.cs`、`Channel.cs` | 单实例、托盘菜单、后台监听和窗口进程通信 |
| `TrayVista/App.cs` | 窗口生命周期、接管监听、异步刷新及交还控制 |
| `TrayVista/Inspector.cs`、`TrayLayout.cs` | 图标的标识与矩形、任务栏槽位、折叠区和不确定位置 |
| `TrayVista/Strings.cs` | XAML 静态文本翻译和辅助功能标签 |
| `TrayVista/Setup.cs` | 当前用户的安装、自启和卸载 |
| `TrayVista/Main.xaml` 与 `Panel.cs` | WPF 窗口、主题、快捷键和交互 |
| `QA/CoreTests.cs` | 在独立测试键验证批量新增、暂停、持久化和恢复 |
| `QA/ControlTests.cs` | 使用实际界面事件，以替身接管启动项和卸载 |
| `QA/Gallery.cs` | 使用示例数据生成文档插图 |

## 监听和界面

同一时刻只有一个进程写入设置。开启窗口时后台停止监听，窗口进程订阅后扫描。窗口退出后，后台重新加载设置并再次扫描。排查问题时请检查交接期间新增的图标、窗口异常退出、重复启动、排除和恢复。位置检测必须离开 WPF 界面线程运行。

## 提交前检查

- 尽量保持改动集中。涉及显示策略时，补上旧值缺失、旧值为 0 和已有值为 1 的测试。
- 界面更改后运行 `.\TrayVista\Build.ps1 -Gallery`。检查 `docs/images`，只提交使用示例数据生成的图片。
- 如需实机验证，在测试账户中先打开带有托盘图标的应用，再启动第二个应用。展开和收起折叠区各检查一次，确认两个图标在任务栏上分别占有独立位置。
- 暂停常显并手动隐藏一个图标，验证暂停期间工具不会重新显示它。恢复后再次检查。最后用「恢复原来的图标设置」撤销改动。
- 请勿提交真实的托盘快照、注册表导出、备份文件、账户数据、二进制程序或个人路径。

## Before a pull request

Keep the change focused. Test missing, zero and already-enabled values when adjusting the display policy. For UI changes, run `.\TrayVista\Build.ps1 -Gallery` and review the synthetic screenshots in `docs/images`. Never share personal tray records or desktop captures.

For a manual check, use a test account and two apps that provide tray icons. Confirm they occupy separate slots with the overflow panel closed. Check that pausing respects a manual change, resuming promotes the icon again, and restoring undoes saved changes. The Windows workflow compiles and runs the isolated tests. It does not install the application or publish a release.
