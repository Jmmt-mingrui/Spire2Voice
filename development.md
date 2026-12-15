# Building and testing Spire2Voice / 开发与诊断

Use a .NET 9 SDK, Python 3.10+ for packaging, and a local Windows Steam installation of *Slay the Spire 2*. The game assemblies stay on the developer's machine. The core tests need only the SDK and a NuGet restore.

需要 .NET 9 SDK，打包使用 Python 3.10 以上。完整构建需要本机 Windows Steam 游戏目录。核心测试可独立运行，首次还原依赖需要连接 NuGet。

## Build / 构建

Run in the repository root. Replace the example path with your game folder. If the data folder has a different name, set `GameData` to the directory containing `sts2.dll` instead.

在仓库根目录运行，替换示例游戏路径。若数据目录不同，可直接设置环境变量 `GameData` 指向包含 `sts2.dll` 的文件夹。

```powershell
$env:GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Slay the Spire 2'
dotnet build src -c Release
dotnet run --project tests -c Release -- src/bin/Release/net9.0/Spire2Voice.dll
python tools/package.py
Get-FileHash artifacts/Spire2Voice-0.1.0-test.zip -Algorithm SHA256
```

```bash
export GameDir='/mnt/d/Steam/steamapps/common/Slay the Spire 2'
dotnet build src -c Release
dotnet run --project tests -c Release -- src/bin/Release/net9.0/Spire2Voice.dll
python3 tools/package.py
(cd artifacts && sha256sum -c Spire2Voice-0.1.0-test.zip.sha256)
```

The packager checks the expected Concentus binary, archives the manifest, two managed DLLs and both licenses, then compares every archived file against the build. The ZIP and checksum go to `artifacts/`. Never publish the game's DLLs.

打包脚本核对 Concentus 哈希，只收录模组清单、两个托管 DLL 和两份许可，并逐个核对解压后的内容。输出在 `artifacts/`，不要分发游戏程序集。

## Core checks / 独立测试

```sh
dotnet run --project tests -c Release
dotnet run --project tests -c Release -- --stress
```

The optional stress run simulates 90,000 20 ms frames per sender with four senders and twelve receive streams. It runs as fast as possible. For real network, timing and game stability tests see [verification.md](verification.md).

压力测试模拟每人 90,000 帧，四路编码、十二路解码，尽快运行完毕。模拟时间不能用于证明实机稳定性或游戏帧率。

## Diagnostics / 日志

See [English](README.md) or [中文](README.zh-CN.md) for temporary Steam launch flags. In PowerShell, show just this mod's diagnostics with the following command.

启动选项见上方说明。在 PowerShell 中只筛选本模组的日志，不要上传含账号、路径等信息的完整游戏日志。

```powershell
Select-String -Path "$env:APPDATA\SlayTheSpire2\logs\godot.log" -SimpleMatch '[Spire2Voice]'
```

- `local check` reports 20 ms capture blocks, encoder and decoder times, and the playback queue. During local testing, `peak` is the largest absolute input sample. A nonzero value alone does not prove intelligibility.
- `Steam self test` reports control packets and synthetic Opus frames returned to the same Steam account. Separate `expired`, `unknown` and `invalid` counters distinguish local queue age, sender or envelope mismatch, and protocol rejection.
- `probe` logs the lobby size including yourself and the number of compatible peers excluding yourself. In probe mode, `mediaSent` and `captured` should remain zero.
- 若出现 `input unavailable`，检查 Windows 桌面应用麦克风权限和默认设备。若出现 `voice disabled`，退出游戏，确认游戏版本和安装包，再带脱敏日志报告。切勿用启动参数长期自动开麦。
