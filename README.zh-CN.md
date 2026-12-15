# Spire2Voice · 《杀戮尖塔 2》联机语音

[English](README.md) · **简体中文** · [下载预发布版](https://github.com/Jmmt-mingrui/Spire2Voice/releases/tag/v0.1.1-test.3) · [故障排查](docs/troubleshooting.md) · [全部文档](docs/README.md) · [![CI](https://github.com/Jmmt-mingrui/Spire2Voice/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/Jmmt-mingrui/Spire2Voice/actions/workflows/ci.yml)

在同一个 Steam 合作房间里按住 **V** 和队友说话。可以只听、单独调节某位队友的音量，或退出语音继续打牌。无需另建语音频道。

> [!WARNING]
> **安装前先看档案。** 启用任何模组都可能让游戏切换到独立的模组档案。解锁、历史和进行中的对局可能和原版不同。游戏首次启用模组时可能复制原版进度，此后两边分别保存。Spire2Voice 不读写、迁移或同步存档。
>
> **想继续原版对局？** 退出游戏，在 Steam 库右键游戏 → 属性 → 通用 → 启动选项，临时加入 `--nomods` 再启动。它会停用所有模组，包括语音。核对档案槽位，切勿删除或覆盖进度。恢复模组模式时移除该参数。没有安装任何模组时正常启动即可。[首次复制说明](https://store.steampowered.com/news/app/2868840/view/708914425087656392)

## 适合我和队友吗？

**v0.1.1-test.3 是预发布版。真实多人通话和原版混装均未验证。** 建议约好队友单独开测试局，重要对局保留备用语音方式。

| 你关心的事 | 当前边界 |
| --- | --- |
| 哪些人能用 | 目标为 Windows Steam 版 2～4 人合作。游戏内测试环境为 v0.115.0，其他版本、平台和非 Steam 房间未验证 |
| 只有房主安装行吗 | 每个想说话或收听的人都要安装兼容版本。只有一人安装时，普通模式不会开麦。原版队友不能使用此语音，混装能否正常开局、战斗仍待实测 |
| 已经验证了什么 | 早期版本在游戏内听到本机回放，单账号收到合成音频包。四人及弱网测试使用模拟数据。跨机听感、延迟、帧率和长局稳定性见[验证记录](docs/testing/results.md) |
| 有哪些限制 | 使用系统默认音频设备，发言键固定为 V。没有匹配、文字聊天、跨房间通话或工坊版本。不会修改卡牌和战斗逻辑 |

## 安装和首次通话

1. 在[发布页](https://github.com/Jmmt-mingrui/Spire2Voice/releases/tag/v0.1.1-test.3)的 **Assets** 下载 `Spire2Voice-0.1.1-test.3.zip` 和 `.zip.sha256`。跳过自动生成的 Source code 源码包。玩家无需安装开发工具。
2. 在下载目录打开 PowerShell，运行下方命令。将输出的 Hash 与校验文件第一列对比，忽略大小写。不同就停止安装。

   ```powershell
   Get-FileHash .\Spire2Voice-0.1.1-test.3.zip -Algorithm SHA256
   Get-Content .\Spire2Voice-0.1.1-test.3.zip.sha256
   ```

3. 退出游戏，阅读包内 `BEFORE_INSTALL.txt`。在 Steam 右键游戏 → 管理 → 浏览本地文件。把 ZIP 里的整个 `Spire2Voice` 文件夹解压到游戏目录的 `mods` 下，没有就新建。检查路径，避免多套一层文件夹。

   ```text
   Slay the Spire 2/
   └── mods/
       └── Spire2Voice/
           ├── Spire2Voice.json
           ├── Spire2Voice.dll
           ├── Concentus.dll
           ├── LICENSE
           └── Concentus.LICENSE.txt
   ```

4. 确认启动选项里没有 `--nomods` 或自测参数。通过 Steam 启动，按游戏提示启用模组并在需要时重启。先确认当前是你想用的模组档案。
5. 双方戴好耳机，进入同一 Steam 合作房间。点击右上角语音条，等队友显示「已连接」。按住 **V**，看见「正在发言」后说一句话，松开，再请对方复述。交换方向确认两边都能听见。指示灯只能说明本机状态。

## 控制麦克风和队友音量

| 操作 | 效果 |
| --- | --- |
| 点击发言模式 | 在「按住 V 发言」「V 开关麦」「仅收听」间切换。切换会关麦 |
| 按 V | 默认按住说、松开停。开关麦模式按一下开启，再按一下关闭。仅收听时不会开麦 |
| 点击「关麦」或切出窗口 | 停止发言。回到游戏先松开 V，再按键 |
| 拖动音量或点击「静音」 | 仅影响你听到的该队友，范围 0%～200%。**对方仍可能听到你** |
| 点击「退出语音」 | 停止语音收发和播放，保留游戏连接。点「加入语音」恢复 |

普通模式需要有已连接的接收者并由你主动发言才会采集。音频在内存里短暂处理，模组不保存录音。队友仍可能录制或直播。单独启动本地回放测试会倒计时后自动开麦，详见[排查步骤](docs/troubleshooting.md)。

## 遇到问题或想卸载

- **没看到语音条**　先进入合作房间，再查安装层级、模组是否启用以及启动参数。
- **未发现或听不到**　确认双方版本、房间和模式一致，检查系统默认设备、麦克风权限及对方音量。「未发现」不能证明队友没装。
- **更新或卸载**　退出游戏，把旧的 `mods/Spire2Voice` 整个移出游戏目录，移除自测参数。更新时再放入新文件夹。其他模组仍可能启用模组档案，回原版请用 `--nomods`。
- [更多排查和安全自测](docs/troubleshooting.md) · [报告问题](https://github.com/Jmmt-mingrui/Spire2Voice/issues) · 请勿上传原始日志、存档、账号、房间码或录音。

[开发与构建](docs/maintainers/development.md) · [测试清单](docs/testing/checklist.md) · [项目计划](docs/design/plan.md) · [CI 与发布](docs/maintainers/releasing.md)

独立社区项目，与 Mega Crit 无隶属关系。代码采用 [MIT 许可证](LICENSE)，Concentus 遵循[第三方许可](Concentus.LICENSE.txt)。
