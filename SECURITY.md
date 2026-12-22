# Security policy · 安全政策

## Supported releases

Security fixes target the [latest stable release](https://github.com/GG-VMAX/TrayVista/releases/latest) on Windows 11 x64. Use the latest patch release. Development artifacts are intended for testing. See the [code signing policy](CODE_SIGNING_POLICY.md) for verification and the status of older unsigned downloads.

## Report a suspected vulnerability

1. If **Report a vulnerability** is available in the repository's [Security tab](https://github.com/GG-VMAX/TrayVista/security), use it to send details privately.
2. If private reporting is unavailable, open a [minimal contact request](https://github.com/GG-VMAX/TrayVista/issues/new) addressed to @GG-VMAX asking for a private channel. A public request should include only a general topic and affected version. Wait for a private channel before sharing technical details.
3. In private, include the affected version, Windows build, impact, safe reproduction steps and any relevant public release URL or file digest. Redact account names and local paths. Never include secrets, private keys, full registry exports, `state.json` or unrelated tray icons.

If a release file looks altered or a claimed signature fails verification, stop using it and identify the release and file in the report. For a suspected misuse of a SignPath Foundation signature, also follow the [Foundation's reporting procedure](https://signpath.org/terms).

The maintainer reviews reports, investigates affected builds and coordinates fixes and disclosure. Please allow time to investigate before publishing details.

## 中文说明

安全修复面向 Windows 11 x64 的最新稳定版本。构建过程产生的中间文件仅供测试。

如发现安全问题，请优先使用仓库[安全页面](https://github.com/GG-VMAX/TrayVista/security)中的私密报告入口。若暂时没有该入口，请在 [Issues](https://github.com/GG-VMAX/TrayVista/issues/new) 仅说明大致类别和受影响版本，联系 @GG-VMAX 索取私密沟通方式。请勿在公开页面贴出复现细节。

私下反馈时可提供版本、影响、Windows 构建号和必要的复现步骤。请隐去账号与路径，不要发送密钥、令牌、完整注册表导出、`state.json` 或无关托盘图标。若发现安装包可疑或宣称已签名的程序验证失败，请暂停使用并提供版本链接、文件名和摘要。
