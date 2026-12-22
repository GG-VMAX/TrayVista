# Code signing policy

[中文说明](#中文说明) · [Privacy policy](PRIVACY.md) · [Security policy](SECURITY.md) · [Official releases](https://github.com/GG-VMAX/TrayVista/releases)

**Release status** — [v1.2.0](https://github.com/GG-VMAX/TrayVista/releases/tag/v1.2.0) is unsigned. Its original files remain available for checksum verification. TrayVista is seeking free signing through the SignPath Foundation program. This application does not imply approval.

The following credit applies **only to future releases explicitly identified as signed through this program**.

> Free code signing provided by [SignPath.io](https://signpath.io/), certificate by [SignPath Foundation](https://signpath.org/).

The certificate identifies the Foundation. It can be revoked. A valid signature helps establish the publisher and integrity of a file. It cannot guarantee the absence of bugs or prevent every Windows warning.

## People and responsibilities

| Role | Responsible account | Responsibility |
| --- | --- | --- |
| Committer | [GG-VMAX](https://github.com/GG-VMAX) | Maintain the source, build scripts and release workflow. |
| Reviewer | [GG-VMAX](https://github.com/GG-VMAX) | Review outside contributions, including changes to dependencies, scripts and CI. |
| Approver | [GG-VMAX](https://github.com/GG-VMAX) | Review the exact release commit, tag, run, input artifact and version in SignPath before approving each production request. |

These roles currently belong to one repository maintainer. Each participant must use multi-factor authentication for GitHub and SignPath before participating in signing. The CI identity may submit requests only. It cannot approve them.

## Release procedure

1. The maintainer reviews the changes on `main`, updates version metadata and pushes a new stable `vMAJOR.MINOR.PATCH` tag referencing a commit in that history. Existing releases are never silently replaced.
2. The [release workflow](.github/workflows/signpath.yml) builds the x64 executable from source and runs the core and WPF tests on GitHub-hosted Windows runners. It checks the product and file versions and uploads only `TrayVista.exe` as its unsigned signing input. Ordinary branch builds and manual rehearsals cannot request a signature.
3. Once the program has approved this project and the integration is enabled, a separate job submits the workflow artifact ID to SignPath. The production policy must require **manual approval for every request**. Only the project's own executable qualifies. Arbitrary uploads and third-party executables are excluded.
4. After approval, a fresh runner checks the returned executable's metadata, Authenticode trust status, timestamp, code-signing certificate usage and publisher. It builds a ZIP containing the verified executable, license and quick start guide, checks its contents, then generates `SHA256SUMS.txt`.
5. Only the final publishing job can write release assets. It checks the GitHub tag and ZIP digest again. Missing configuration, denial, timeout or failed verification stops publication. There is no unsigned fallback.

This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it. See the [privacy policy](PRIVACY.md) for local storage and the separate release process.

## Verify a download

Use the assets from the same [official release](https://github.com/GG-VMAX/TrayVista/releases). Replace the file name below with your downloaded version. Compare the ZIP digest with `SHA256SUMS.txt`. Extract the archive before inspecting the EXE.

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath .\TrayVista-1.2.0-win-x64.zip
Get-Content -LiteralPath .\SHA256SUMS.txt
Get-AuthenticodeSignature -LiteralPath .\TrayVista.exe |
    Format-List Status,SignatureType,SignerCertificate,TimeStamperCertificate
```

Expect `NotSigned` for v1.2.0. For a Foundation-signed release, expect `Valid`, an Authenticode signature, a timestamp and the SignPath Foundation publisher. If a release claims a signature and these checks fail, do not run the executable. Follow the [security reporting instructions](SECURITY.md).

## Maintainer setup after acceptance

1. Follow [SignPath's GitHub integration guide](https://docs.signpath.io/trusted-build-systems/github). Limit access to `GG-VMAX/TrayVista`. Link the GitHub.com trusted build system, restrict production signing to this repository's release workflow and approved version tags, and require manual release approval.
2. Review [the artifact configuration](eng/signpath.xml) with SignPath. Its ZIP has one PE file, `TrayVista.exe`. The bilingual project’s embedded product name is `托盘常显`. File and product versions must equal the required four-part `version` parameter. Require a trusted timestamp. Validate the certificate identity against the [packaging checks](eng/Release.ps1) before enabling production.
3. Restrict a GitHub environment named `signpath` to release tags. Store the submitter-only token as the environment secret `SIGNPATH_API_TOKEN`. Set `SIGNPATH_ORGANIZATION_ID`, `SIGNPATH_PROJECT_SLUG`, `SIGNPATH_SIGNING_POLICY_SLUG` and `SIGNPATH_ARTIFACT_CONFIGURATION_SLUG` as environment variables. Never commit tokens, passwords, certificates with private keys or approval credentials.
4. Run **SignPath release** manually on `main` for a build-only rehearsal. Review the run and the unsigned artifact. Confirm the SignPath policy and test integration with the provider. Only then set the **repository** variable `SIGNPATH_ENABLED` to `true`. Leave it unset to keep submission and automatic publication off.
5. For each new version, use a new tag and review the signing request within the workflow's one-hour approval window. Cancel suspicious requests and investigate before retrying. If a signing incident occurs, disable the gate, suspend the token and contact SignPath about affected signatures.

## 中文说明

[v1.2.0](https://github.com/GG-VMAX/TrayVista/releases/tag/v1.2.0) 未签名，原下载包和校验值保持不变。项目正在申请 SignPath Foundation 免费签名服务。只有后续明确标注已签名且能通过验证的版本才使用基金会签名。

[GG-VMAX](https://github.com/GG-VMAX) 负责代码提交、外部贡献审查和正式签名批准。参与签名的成员须在 GitHub 和 SignPath 启用多因素认证。每次签名由维护人核对版本、代码和构建产物后人工批准。自动化账号只能发起请求。

主分支更新和手动演练只构建、测试并生成未签名的输入文件。正式签名须先获批和配置，再推送全新版本标签。流水线核对签名、时间戳、发布者和版本信息后才会打包、生成校验文件并发布。审批被拒、超时或校验失败时停止发布。

下载后可按上面的 PowerShell 示例检查 ZIP 和解压出的程序。若标为已签名的版本无法验证，请停止运行并按照[安全政策](SECURITY.md)反馈。详见[隐私政策](PRIVACY.md)。
