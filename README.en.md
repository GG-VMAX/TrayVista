<p align="center"><img src="docs/images/icon.png" width="72" alt=""></p>

<h1 align="center">TrayVista</h1>

<p align="center"><strong>Keep Windows 11 tray icons visible across app updates.</strong></p>
<p align="center"><a href="README.md">简体中文</a> · English · <a href="https://github.com/GG-VMAX/TrayVista/releases">Releases</a> · <a href="CHANGELOG.md">Changelog</a> · <a href="LICENSE">MIT</a></p>

An app update can send a tray icon back behind the arrow, even after you dragged it onto the taskbar. TrayVista checks existing icons at sign-in, then watches for new or hidden entries. Exclude any apps you want to keep in the hidden icons menu.

<p align="center">
  <a href="docs/images/english.png"><img src="docs/images/english.png" width="48%" alt="Home with the pause button, sign-in setting and verified icon counts"></a>
  <a href="docs/images/icons-en.png"><img src="docs/images/icons-en.png" width="48%" alt="Manage icons by location, search by name and edit exclusions"></a>
</p>
<p align="center"><sub>Screenshots use sample data · <a href="docs/images/settings-en.png">Dark settings</a> · <a href="docs/images/home.png">Chinese interface</a></sub></p>

## Quick start

TrayVista runs offline on **Windows 11 x64** under your own account. No administrator rights are required. The interface supports English and Simplified Chinese.

1. Download `TrayVista-1.2.0-win-x64.zip` from [Releases](https://github.com/GG-VMAX/TrayVista/releases) and extract it. If a binary has yet to be published, [build from source](#build-from-source).
2. Open `TrayVista.exe` in File Explorer and confirm installation. Auto-show and start at sign-in are enabled by default. Version 1.2.0 is unsigned.
3. Click the blue tray icon to open the panel. Click **×** or **Close to tray** to release the window and keep monitoring. To stop the app entirely, right-click its tray icon and choose **Quit**.

> Auto-show also brings back icons you hide manually. Choose **Pause** before arranging icons yourself. Your choice persists across sign-ins.

## Code signing policy

**v1.2.0 is unsigned.** TrayVista is applying for free code signing through SignPath Foundation. Check the current ZIP against `SHA256SUMS.txt` on the same release page. Future releases will only be described as signed after signature and timestamp verification.

[Code signing policy](CODE_SIGNING_POLICY.md) · [Privacy policy](PRIVACY.md) · [Report a security issue](SECURITY.md) · [Signing workflow](.github/workflows/signpath.yml)

## Manage icons

| Goal | Action |
| --- | --- |
| Keep an app hidden | Open **Manage icons**, press `Ctrl+F` to search by app or process name, then select **Exclude**. |
| Exclude an app before its first run | Select **Add exclusion** and choose its `.exe`. TrayVista saves the file name without launching the file. |
| Bring an app back | Click **Undo** in the notification, or open **Excluded** and choose **Remove**. |
| Check real positions | Click **Taskbar** or **Hidden** on Home. Press `F5` to refresh. Hover over a status to see the Windows preference. |
| Switch language or theme | Use the language button in the title bar. Settings also offers **System**, **Light** and **Dark** themes. |

Exclusions match executable names without regard to case or folder. A rule for `App\v1\Clock.exe` also applies to `App\v2\Clock.exe` and any other program named `Clock.exe`. If a file name is unavailable, TrayVista uses the icon GUID or record ID. Edits made while paused apply when you resume.

## Understanding the counts

Windows keeps records for older versions and apps that have exited. One app can also have several icons. **Taskbar and Hidden count verified icon positions. Excluded counts rules.**

| Status | Meaning |
| --- | --- |
| On taskbar | The icon matches an individual taskbar button. |
| Hidden | The icon points to the overflow arrow or a recognized flyout. |
| Not detected | No active icon was found for this record. It may be an old entry. |
| Unverified | Windows did not provide enough information to identify a unique position. |

While the panel is visible, TrayVista compares [Shell_NotifyIconGetRect](https://learn.microsoft.com/windows/win32/api/shellapi/nf-shellapi-shell_notifyicongetrect) results with taskbar button positions about every five seconds. Minimizing pauses these checks. Closing the panel leaves background monitoring active.

Tested on Windows 11 25H2 x64. Other Windows builds, third-party taskbars, access restrictions and duplicate records may affect detection. TrayVista cannot make an app create an icon and does not launch other apps for you.

## Restore, uninstall and upgrade

- **Restore** pauses auto-show and restores original values. It skips deleted entries and settings whose current value differs from the last value written by TrayVista.
- **Uninstall TrayVista** optionally restores the saved settings. Windows PowerShell removes the installed executable after the app closes.
- **Upgrade** by noting down your exclusions, uninstalling the previous build with restore selected and installing the new one. Opening a second copy starts the installed version. Uninstalling removes local settings and backups.

<details>
<summary>Which files and settings change?</summary>

TrayVista monitors `HKCU\Control Panel\NotifyIconSettings` using [RegNotifyChangeKeyValue](https://learn.microsoft.com/windows/win32/api/winreg/nf-winreg-regnotifychangekeyvalue). It also checks the parent key's timestamp and subkey count every 1.6 seconds. Where needed, it writes DWORD 1 to `IsPromoted` for visible entries and 0 for exclusions. It does not inject code into Explorer or send telemetry.

| Item | Location |
| --- | --- |
| Executable | `%LOCALAPPDATA%\Programs\TrayVista\TrayVista.exe` |
| Preferences, exclusions, original values and up to 100 recent changes | `%LOCALAPPDATA%\TrayVista\state.json` |
| Sign-in entry | `TrayVista` under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` |

Backups also record when a value was originally absent. Keep `state.json` until you restore. Avoid sharing it, registry exports or personal screenshots in issue reports.

</details>

## Build from source

Use Windows x64 with .NET Framework 4.8 or 4.8.1 and the .NET 8+ SDK. Open 64-bit PowerShell in the repository root.

```powershell
.\TrayVista\Build.ps1
.\TrayVista\Build.ps1 -Tests
.\TrayVista\Build.ps1 -UiTests
```

The first command builds `TrayVista\TrayVista.exe`. The remaining commands run the core and WPF control tests with isolated data. No NuGet restore is needed.

[Report an issue](https://github.com/GG-VMAX/TrayVista/issues) · [Contributing](CONTRIBUTING.md) · [MIT License](LICENSE)
