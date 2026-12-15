# 故障排查与自测 · Troubleshooting

[中文安装](../README.zh-CN.md) · [English setup](../README.md) · [文档首页](README.md)

## 先确认发生在哪一步

| 现象 | 优先检查 |
| --- | --- |
| 解锁少了或找不到原来的对局 | 先退出，临时用 `--nomods` 启动并核对档案槽位。停止任何覆盖或同步操作。开发者可用 `python tools/check_log.py profile` 查看档案类别，工具只读游戏日志 |
| 没有语音条 | 主菜单不显示语音条。进入 Steam 合作房间，检查启用状态、安装层级、游戏版本，以及是否仍有 `--nomods` |
| 「检测中」「未发现」或「版本不兼容」 | 双方使用相同预发布包并退出自测模式，重启后确认同房。「已退出」需要本人点击加入语音。若有原版队友无法联机，全员先回原版核对 |
| 「无输入 · 仅收听」 | 检查 Windows 默认输入设备和桌面应用的麦克风权限，恢复后切换发言模式重试。设备启动可能需要一点时间 |
| 「语音已暂停」 | 音频处理超时。减轻系统负载后切换模式再试。不要靠持续按住 V 恢复 |
| 只有一个方向没声音 | 发送端看有无「正在发言」。接收端查是否静音、音量是否为 0 和默认输出设备。两端互换角色，分别做本地回放缩小范围 |
| 退房后再进无法说话 | 如果之前主动退出语音，同房重连后需重新加入。失焦或中断后先松开 V，再重新按下 |

## Quick checks

- **Missing progress** — Restart with `--nomods` and check your original slot. Leave save files untouched.
- **Missing panel or peer** — Enter a Steam co-op lobby. Check mod activation and folder depth. Use matching versions, clear test flags and restart. Select **Join voice** if you left voice earlier.
- **No input or Mic paused** — Check Windows default devices, desktop mic access and system load. Switch mic mode to retry. Release V before pressing again.
- **One-way audio** — Have the sender check **Mic live** and the listener check mute, volume and the default output. Swap roles and try local playback on each PC.

## 自测选项 · Optional diagnostics

**先戴耳机。本地回放会自动短时开麦。** 在 Steam 的游戏启动选项里一次只加一项，保留开头的 `--` 和空格，移除 `--nomods`。测试后删除该项并重启，否则不会进入正常通话模式。

**Wear headphones. Local playback automatically opens the mic briefly.** Remove `--nomods`, enter one option including the initial `--` and space, then restart. Clear the option and restart again for normal calls.

| Steam launch option | 测试内容 · Behavior |
| --- | --- |
| `-- --spire2voice-local-test` | 保持前台。10 秒倒计时内播放两声提示音，随后自动开麦并本地回放 5 秒。Esc 取消，结束后 F8 重试，无网络发送。Keep focus. Two tones play during a 10-second countdown, followed by 5 seconds of local mic playback. Esc cancels, F8 repeats. No transmission. |
| `-- --spire2voice-self-test` | 给本人 Steam 账号发送合成音频，不开麦、不播放。Synthetic packets to your own account. No microphone or playback. |
| `-- --spire2voice-probe` | 所有测试端都用探针模式，在房间里交换控制消息，不采集也不播放。Use probe mode on both test clients. Control messages only. |

两声提示音可帮助定位输出问题。只听到提示音时检查输入，连提示音都听不到时先检查默认输出和游戏音量。本地回放和账号自测都不能证明跨机语音可用。

If you hear the tones alone, check the input. If both tones are missing, check game volume and output first. Neither local playback nor a self-test confirms remote delivery.

[日志检查工具 · Log checks](maintainers/development.md) · [报告问题 · Issues](https://github.com/Jmmt-mingrui/Spire2Voice/issues)

报告时写明游戏和包版本、几人安装、房主是否安装、在哪一步出现问题、重现步骤及脱敏计数。请勿上传完整日志、Steam ID、房间码、存档或语音。

Include game and archive versions, who installed it, host role, steps and redacted counters. Omit raw logs, Steam IDs, lobby codes, saves and recordings.
