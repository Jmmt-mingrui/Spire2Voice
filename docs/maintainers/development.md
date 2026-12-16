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
python tools/package.py v0.1.1-test.3
Get-FileHash artifacts/Spire2Voice-0.1.1-test.3.zip -Algorithm SHA256
```

```bash
export GameDir='/mnt/d/Steam/steamapps/common/Slay the Spire 2'
dotnet build src -c Release
dotnet run --project tests -c Release -- src/bin/Release/net9.0/Spire2Voice.dll
python3 tools/package.py v0.1.1-test.3
(cd artifacts && sha256sum -c Spire2Voice-0.1.1-test.3.zip.sha256)
```

The packager checks the expected Concentus binary, archives a bilingual profile warning, the manifest, two managed DLLs and both licenses, then compares every archived file against the build. The ZIP and checksum go to `artifacts/`. Never publish the game's DLLs.

打包脚本核对 Concentus 哈希，收录安装前的档案说明、模组清单、两个托管 DLL 和两份许可，并逐个核对解压后的内容。输出在 `artifacts/`，不要分发游戏程序集。

## Core checks / 独立测试

```sh
dotnet run --project tests -c Release
dotnet run --project tests -c Release -- --realtime
dotnet run --project tests -c Release -- --stress
python -m unittest discover -s tests
```

The default run compiles the same SteamLink source as the mod. Test doubles supply lobby data and packet delivery. It does not start Steam or verify a real connection.

默认运行会把游戏端的 SteamLink 源码编进测试项目，使用[模拟 Steam 接口](../../tests/Transport/SimulatedSteam.cs)检查混装时的收发、过滤和清理。测试替身只在 tests 项目内生效，不随模组打包。

The 12-second `--realtime` check runs the actual encoder and decoder workers with different test tones for four clients, simulated jitter and packet loss. Each of the twelve receive streams must identify its sender’s tone on at least 95% of decoded frames.

`--realtime` 在四个模拟客户端上按真实节拍运行编解码线程，加入抖动和丢包，逐路核对主频及码率恢复。每路至少要解码 420 帧，主频匹配率至少 95%。

The optional stress run simulates 90,000 20 ms frames per sender with four senders and twelve receive streams. It runs as fast as possible. For real network, timing and game stability tests see [in-game checklist](../testing/checklist.md).

压力测试模拟每人 90,000 帧，四路编码、十二路解码，尽快运行完毕。模拟时间不能用于证明实机稳定性或游戏帧率。

The Python tests check log redaction and the offline frame-time and latency calculations. See [E1 and E2](../testing/checklist.md#复核-e1-和-e2-的测量值) for CSV formats and commands. Keep raw data in the ignored `artifacts/` folder.

Python 测试覆盖日志脱敏、帧时间和端到端延迟统计。[E1、E2 复核说明](../testing/checklist.md#复核-e1-和-e2-的测量值)提供 CSV 格式与命令。测量文件建议保存在不受 Git 跟踪的 `artifacts/` 目录。

## Diagnostics / 日志

See [troubleshooting](../troubleshooting.md) for temporary Steam launch flags. In PowerShell, show just this mod's diagnostics with the following command.

启动选项见[故障排查](../troubleshooting.md)。在 PowerShell 中只筛选本模组的日志，不要上传含账号、路径等信息的完整游戏日志。

```powershell
Select-String -Path "$env:APPDATA\SlayTheSpire2\logs\godot.log" -SimpleMatch '[Spire2Voice]'
```

- `local check` reports 20 ms capture blocks, encoder and decoder times, and the playback queue. During local testing, `peak` is the largest absolute input sample. A nonzero value alone does not prove intelligibility.
- `Steam self test` reports control packets and synthetic Opus frames returned to the same Steam account. Separate `expired`, `unknown` and `invalid` counters distinguish local queue age, sender or envelope mismatch, and protocol rejection.
- `probe` logs the lobby size including yourself and the number of compatible peers excluding yourself. In probe mode, `mediaSent` and `captured` should remain zero.
- 若出现 `input unavailable`，检查 Windows 桌面应用麦克风权限和默认设备。若出现 `voice disabled`，退出游戏，确认游戏版本和安装包，再带脱敏日志报告。切勿用启动参数长期自动开麦。

## Check one run / 检查单次运行

Run the matching command after the game reaches its main menu or the selected test ends. Windows defaults to the current game log. Pass a path after the mode to inspect a previous run. The script prints only selected counters.

在主菜单加载完成或对应测试结束后运行。Windows 默认读取当前游戏日志。也可在模式后指定历史日志文件路径。命令只输出指定的计数，不转发原始日志。

```powershell
python tools/check_log.py profile
python tools/check_log.py normal
python tools/check_log.py self
python tools/check_log.py probe
```

- `profile` reports the last profile type initialized in this run. `vanilla` means the original profile and `modded` means its separate modded counterpart. This diagnostic reads only the log and never opens save files.
- `profile` 识别本次启动最后初始化的档案类型。`vanilla` 表示原版，`modded` 表示模组，`unknown` 表示未能识别。只看日志，不打开存档。此处的 PASS 只表示成功识别类型。
- `normal` 检查普通语音模式加载和房间监听器启动。
- `self` 检查探针收发统计和 250 个合成包的解码，过期探针单列。只证明当前账号自测。
- `probe` 需要多人房间中收到其他安装者的消息，检查采集、媒体发送、发送错误计数为零。每台安装模组的电脑都要检查，单端通过不能证明双向互通。
- `INCOMPLETE` 表示证据缺失或条件不满足，退出码为 1。`PASS` 只涵盖对应检查，不能据此勾选整套实机清单。引擎告警另行统计。
