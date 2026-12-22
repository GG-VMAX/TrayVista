# 版本记录 / Changelog

## 1.2.0

- 加入应用排除名单，支持按进程名跨目录匹配、提前选取应用、移出名单和撤销。
- 从 Windows 托盘按钮的位置核对应用图标。首页和列表分开展示任务栏、折叠区及排除名单。无法确认的记录单独标注。
- 支持即时切换简体中文与英文，保留搜索和筛选条件。托盘菜单跟随界面语言。
- 分离后台监听与管理窗口。收起到托盘后释放界面和位置检测所用的进程。兼容旧版偏好和原值备份。

Added per-app exclusions, verified taskbar and overflow positions, live language switching, and a lightweight background host. Closing the window releases its UI and inspection process. Existing preferences and backups remain readable.

## 1.1.0

- 将图标条目的反馈改成「已设置」，区分已写入的偏好与任务栏上真实可见的图标。
- 提供简体中文面板、应用搜索、最近调整、暂停、登录自启和恢复。支持浅色、深色与跟随系统。
- 在 Windows 11 25H2 x64 的桌面账户中，验证新注册的图标能独立显示，并在重新隐藏后恢复。
- 暂无单应用排除功能。更新程序前需先卸载旧版。

The interface distinguishes saved preferences from visible icons. The watcher handles new and hidden entries. The Chinese WPF panel includes search, recent changes, pause, sign-in startup, restore and three appearance options. Manual desktop checks covered new and re-hidden icons on Windows 11 25H2 x64. Per-app exclusions and in-place upgrades are not available.
