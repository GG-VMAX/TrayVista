# Privacy policy · 隐私政策

This policy covers the Windows desktop application distributed by [GG-VMAX/TrayVista](https://github.com/GG-VMAX/TrayVista). [中文说明](#中文说明)

## What happens on your PC

TrayVista runs under the current Windows account. The application has no analytics, advertising, automatic crash uploads, update checks or sign-in service. This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.

| Purpose | Information used |
| --- | --- |
| Manage icons | Windows notification area records, executable names and paths, icon identifiers and the `IsPromoted` preference under `HKCU\Control Panel\NotifyIconSettings`. Automatic display uses 1 and exclusions use 0. |
| Display and verify positions | The panel reads cached icon artwork from Windows, matches process names or paths and window handles, and compares icon coordinates with taskbar button types and rectangles. Position checks run while the panel is visible. |
| Keep preferences and enable restore | `%LOCALAPPDATA%\TrayVista\state.json` contains language, appearance, pause state, exclusion rules, original values, the last values applied and up to 100 recent changes with icon IDs, names and times. |
| Install and start at sign-in | A per-user installation, Start menu shortcut, uninstall record and optional `TrayVista` value in `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. |

The app does not save desktop screenshots, window contents or a process inventory. Executable paths used for matching are not copied into the preferences file. Adding an exclusion from disk stores the file name without launching the selected program. If Windows lacks a name, a rule can use an icon GUID or record ID.

## Choices and retention

Use **Pause** to suspend automatic changes or turn off **Start at sign-in** on Home. Closing the management window ends position checks. **Quit** ends the background watcher. Removing an exclusion removes the rule. Backups and recent entries can remain until restored or uninstalled.

Use **Restore original icon settings** before removing the settings file if you want to undo changes. **Uninstall TrayVista** offers restoration and removes app-managed preferences and backups. Windows may keep its own tray history. Files you downloaded or copied yourself remain under your control.

## Websites and releases

Visiting the project or downloading a release is a separate interaction with [GitHub](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement). If SignPath signing is enabled for a release, the build service submits the project's executable and build information to [SignPath](https://signpath.io/privacy-policy). End users' settings and tray records are not part of that build. See the [code signing policy](CODE_SIGNING_POLICY.md).

For questions use [GitHub Issues](https://github.com/GG-VMAX/TrayVista/issues) without posting personal details, settings files or registry exports. For suspected data exposure follow [SECURITY.md](SECURITY.md).

## 中文说明

托盘常显在当前 Windows 账户下运行，没有账号登录、遥测、广告、自动崩溃报告或自动更新检查。除非用户、安装者或操作者明确要求，应用不会向其他联网系统传输信息。

- **图标管理**　读取 Windows 通知区域记录、程序路径、文件名、图标标识和显示偏好。应用会将需要调整的 `IsPromoted` 值设为 1，排除的应用设为 0。
- **位置检测**　窗口可见时读取系统缓存的图标，结合进程信息、窗口句柄、图标位置和任务栏按钮边界判断显示状态。应用不保存桌面截图、窗口内容或进程清单。
- **本地保存**　`%LOCALAPPDATA%\TrayVista\state.json` 保存偏好、排除规则、图标原值、上次写入值，以及最近 100 条调整的名称、标识和时间。选择程序添加排除规则时只保存文件名，不会启动该程序。缺少名称时可用图标 GUID 或记录编号匹配。
- **用户控制**　可暂停自动调整、关闭登录自启、移除排除规则或退出。恢复前请保留设置文件。卸载时可以恢复原设置，随后清理应用维护的设置和备份。Windows 自身的托盘历史以及自行保存的下载文件可能仍会保留。

访问仓库和下载程序由 GitHub 提供服务。签名流程启用后，构建服务向 SignPath 提交项目程序及构建信息，不包含最终用户的托盘记录和设置。反馈时请勿公开个人信息，涉及安全问题请阅读[安全政策](SECURITY.md)。
