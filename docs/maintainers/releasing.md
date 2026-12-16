# CI 与预发布流程

[文档首页](../README.md) · [构建前提](development.md) · [Actions](https://github.com/Jmmt-mingrui/Spire2Voice/actions) · [Releases](https://github.com/Jmmt-mingrui/Spire2Voice/releases)

## 自动化边界

| 入口 | 执行内容 | 权限 |
| --- | --- | --- |
| [CI](../../.github/workflows/ci.yml) | 推送 main、提交 PR、手动执行和预发布流程都会触发。Windows、Linux 运行核心 C# 测试、模拟 Steam 收发与 Python 测试，Linux 额外模拟 30 分钟 Opus 流量 | 只读 |
| [本机打包](../../tools/release.py) | 从本地游戏目录引用程序集，完整编译，运行实时模拟，校验包内文件、许可证、版本与提交号，创建预发布草稿 | 维护者的 GitHub CLI 登录 |
| [Prerelease](../../.github/workflows/prerelease.yml) | 手动从 main 运行，重跑 CI，下载草稿并复核。默认只验证，明确选择发布才公开 | 仅验证草稿和发布的任务具有 contents 写权限 |

托管 CI 不具备游戏程序集，仅对接模拟接口编译 `src/Game/SteamLink.cs`，无法完整构建游戏端、启动游戏或验证真实联机。严禁上传游戏 DLL、账号凭据和完整游戏日志。发布检查会读取托管程序集元数据，不能证明二进制来自可信构建环境。生成包的电脑和本地提交都需要维护者核实。

## 创建一个测试版本

1. 在发布提交中同步 `Directory.Build.props` 与 `src/Spire2Voice.json` 的版本。测试包标签为 `v<模组版本>-test.<正整数>`。即使只更新打包内容也要使用新序号，保持旧版本可追溯。
2. 在 `docs/releases/<标签>.md` 撰写双语发布说明，列出游戏测试版本、多人验证状态、独立档案、安装与回退方式。同步两份 README、[文档入口](../README.md)、构建示例和测试结果。确认[发布阻断项](../design/plan.md)没有已知未处理的问题，标出未测场景。
3. 提交并推送 main，等待 CI 通过。在装有游戏的可信机器上使用干净的 main 工作树，按[开发说明](development.md)设置 `GameDir` 或 `GameData`。确保 GitHub CLI 已登录并有仓库写权限。在仓库根目录执行下列命令，示例标签仅用于说明。

```powershell
gh auth status
python tools/release.py stage v0.1.1-test.3
```

脚本核对远端 main 的提交号，重新编译并创建含 ZIP 与 SHA-256 文件的草稿。记下终端打印的本地摘要。打包白名单为安装前说明、清单、模组 DLL、固定哈希的 Concentus DLL 和两份许可证。单独运行 `tools/package.py` 只在本地生成包。

## 复核与公开

在 Actions → Prerelease → Run workflow 选择 main，填写标签和本地生成的 64 位小写 SHA-256。保留 `publish=false` 可演练而不公开。也可以复制 stage 输出的命令。确定要公开时用同一组输入勾选 `publish`，或执行下列命令，将变量替换为本次实际值。

```powershell
$tag = 'v0.1.1-test.3'
$hash = (Get-FileHash .\artifacts\Spire2Voice-0.1.1-test.3.zip -Algorithm SHA256).Hash.ToLowerInvariant()
gh workflow run prerelease.yml --ref main -f tag=$tag -f sha256=$hash -f publish=true
gh run list --workflow prerelease.yml
```

发布前会核对草稿目标、说明、附件、SHA-256、清单和 DLL 内的版本与提交号。成功时仅公开为 **Pre-release**，不设为 Latest，不提交工坊。随后从公开页面重新下载 ZIP 和校验文件，对比本地摘要，并核对标签指向的提交。不能用自动化通过代替[实机验收](../testing/checklist.md)。

## 失败与回退

- 检查失败先看 Actions 具体步骤。网络波动可对同一草稿重试。提交变动、附件错误或版本不符时重新构建并使用新标签，清理旧草稿前核对归属。
- 若已发布版本有问题，在发布说明顶部标出已知问题并引导用户卸载或使用旧包。保留原始校验值，新修复另发版本。只有明确完成正式版验收后才另行决定正式渠道。
