<p align="center"><img src="docs/images/icon.png" width="72" alt=""></p>

<h1 align="center">TrayVista · 托盘常显</h1>

<p align="center"><strong>让 Windows 11 的托盘图标在应用更新后依然可见。</strong></p>
<p align="center">简体中文 · <a href="README.en.md">English</a> · <a href="https://github.com/GG-VMAX/TrayVista/releases">下载与版本</a> · <a href="CHANGELOG.md">更新记录</a> · <a href="LICENSE">MIT</a></p>

明明已经把图标拖到任务栏，软件更新后，它又回到了小箭头里。TrayVista 会在登录时检查现有图标，之后自动显示新增或被重新隐藏的图标。想让某些应用一直留在折叠区，把它们加入排除名单即可。

<p align="center">
  <a href="docs/images/home.png"><img src="docs/images/home.png" width="48%" alt="首页，可暂停常显、管理自启并查看任务栏和折叠区数量"></a>
  <a href="docs/images/icons.png"><img src="docs/images/icons.png" width="48%" alt="图标管理，按位置筛选并排除应用或移出名单"></a>
</p>
<p align="center"><sub>使用示例数据生成的界面截图 · <a href="docs/images/settings.png">深色设置页</a> · <a href="docs/images/english.png">英文界面</a></sub></p>

## 快速开始

适用于 **Windows 11 x64**。程序在当前账户下离线运行，无需管理员权限，界面支持简体中文和英文。

1. 从 [Releases](https://github.com/GG-VMAX/TrayVista/releases) 获取 `TrayVista-1.2.0-win-x64.zip` 并解压。如果尚无程序包，可以[从源码构建](#从源码构建)。
2. 从文件资源管理器运行 `TrayVista.exe`。确认安装后，默认启用自动常显和登录自启。v1.2.0 未做数字签名。
3. 单击托盘里的蓝色上箭头打开主页。点 **×** 或 **收起到托盘** 会释放管理窗口，后台继续监听。要完全退出，右键托盘图标选择 **退出**。

> 自动常显开启时，手动拖回折叠区的图标也会再次显示。想自己调整图标，可以先点 **暂停常显**。暂停状态会保留到下次登录。

## Code signing policy · 代码签名政策

**v1.2.0 尚未签名。** TrayVista 正在申请 SignPath Foundation 免费开源签名服务。当前版本可通过同一发布页的 `SHA256SUMS.txt` 核对下载包。后续只有通过签名和时间戳验证的版本才会标注为已签名。

[Code signing policy](CODE_SIGNING_POLICY.md) · [隐私政策](PRIVACY.md) · [安全反馈](SECURITY.md) · [签名工作流](.github/workflows/signpath.yml)

## 管理图标

| 想做什么 | 操作 |
| --- | --- |
| 让某个应用留在小箭头里 | 打开 **管理全部图标**，按 `Ctrl+F` 搜索应用名或进程名，点 **排除** |
| 排除还没运行过的应用 | 点 **添加排除**，选择应用的 `.exe`。仅记录文件名，不会启动该文件 |
| 恢复常显 | 在操作提示里点 **撤销**，或从首页进入 **排除名单**，点 **移出名单** |
| 查看实际位置 | 点首页的 **任务栏** 或 **折叠区**，按 `F5` 重新检测。悬停状态可查看系统保存的设置 |
| 切换语言或主题 | 在标题栏点 **English** 或 **中文**。齿轮设置页还提供浅色、深色和跟随系统三种主题 |

排除规则按进程文件名匹配，忽略目录和大小写。例如 `App\v1\Clock.exe` 升级到 `App\v2\Clock.exe` 后，原规则仍生效。其他目录下同名的程序也共用这条规则。缺少文件名时，程序会尝试使用图标 GUID 或记录编号。暂停时编辑的规则在恢复常显后生效。

## 为什么图标数量和记录数不同？

Windows 会保留已退出应用和旧版本的记录。同一应用也可能产生多个图标。**任务栏和折叠区按已确认位置的图标计数，排除名单按应用规则计数。**

| 检测结果 | 含义 |
| --- | --- |
| 任务栏 | 在任务栏上找到与该图标匹配的独立按钮 |
| 折叠区 | 图标位置指向小箭头或可识别的折叠面板 |
| 未检测到 | 没有找到对应的活动图标，可能是历史记录 |
| 未确认 | Windows 返回的信息不足以唯一判定位置 |

窗口可见时，程序约每 5 秒通过 [Shell_NotifyIconGetRect](https://learn.microsoft.com/windows/win32/api/shellapi/nf-shellapi-shell_notifyicongetrect) 和任务栏按钮的位置核对一次。最小化会暂停位置检测。关闭窗口后，后台仍会处理新增图标。

已在 Windows 11 25H2 x64 上实测。不同系统版本、第三方任务栏、访问限制或重复记录都可能影响位置检测。TrayVista 无法让已经退出的应用创建图标，也不会替你启动其他软件。

## 设置、恢复与卸载

- **恢复**　从设置选择 **恢复原来的图标设置**，程序将暂停自动常显，恢复首次修改前保存的值。已删除的记录、当前值与工具上次写入值不同的记录会跳过。
- **卸载**　选择 **卸载托盘常显**，可一并恢复图标设置。卸载程序会调用本机 Windows PowerShell，在应用退出后清理安装文件。
- **升级**　再次运行安装文件会唤起已安装版本。手动换版前，先记下排除名单，卸载旧版时勾选恢复，再运行新版。卸载会清理本地设置和备份。

<details>
<summary>程序会改动哪些内容？</summary>

程序通过 [RegNotifyChangeKeyValue](https://learn.microsoft.com/windows/win32/api/winreg/nf-winreg-regnotifychangekeyvalue) 监听 `HKCU\Control Panel\NotifyIconSettings`，并每 1.6 秒检查一次父键的修改时间和子项数。需要调整时，将对应数字子项的 `IsPromoted` 写为 DWORD 1，排除项写为 0。程序不向 Explorer 注入代码，不发送遥测。

| 内容 | 位置 |
| --- | --- |
| 主程序 | `%LOCALAPPDATA%\Programs\TrayVista\TrayVista.exe` |
| 语言、主题、排除名单、恢复数据和最近 100 条调整 | `%LOCALAPPDATA%\TrayVista\state.json` |
| 登录启动项 | `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` 下的 `TrayVista` |

备份包含原值不存在的情况。恢复前请保留 `state.json`。反馈问题时请勿上传它、注册表导出或包含个人信息的截图。

</details>

## 从源码构建

需要 Windows x64、.NET Framework 4.8 系列和 .NET 8 或更高版本的 SDK。在仓库根目录打开 64 位 PowerShell。

```powershell
.\TrayVista\Build.ps1
.\TrayVista\Build.ps1 -Tests
.\TrayVista\Build.ps1 -UiTests
```

第一条命令生成 `TrayVista\TrayVista.exe`。其余两条分别运行核心逻辑和 WPF 界面测试，均使用独立测试数据。构建无需还原 NuGet 包。

欢迎[反馈问题](https://github.com/GG-VMAX/TrayVista/issues)或参与改进。请先阅读[贡献指南](CONTRIBUTING.md)。本项目采用 [MIT 许可证](LICENSE)。
