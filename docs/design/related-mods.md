# 联机模组怎么做语音、混装和存档

[返回计划书](plan.md) · [当前验证记录](../testing/results.md) · 2026-12-16

**已经有实时语音模组。** 对 Spire2Voice 来说，最值得验证的场景是玩家照常邀请朋友开局，房主不装语音，两位客人依然能在大厅、战斗和奖励界面持续通话。下面区分作者说明、公开代码和本项目的验证结果。此次未安装这些第三方模组。

## 相近方案

| 项目 | 可以核对的做法 | 对本项目的意义 |
| --- | --- | --- |
| [Quick Match 工坊页](https://steamcommunity.com/sharedfiles/filedetails/?id=3843352549) | 组队时选择是否使用语音，默认关麦，支持单独静音和调音量。[桌面端](https://github.com/MikeMikerson/sts-mods-quickmatch-workshop/blob/2266fb2befec572a6d93c01d3b02c8cfaade1045/mod/QuickMatch/Voice/SteamVoiceDevice.cs)从 Steam 获取麦克风数据，[传输层](https://github.com/MikeMikerson/sts-mods-quickmatch-workshop/blob/2266fb2befec572a6d93c01d3b02c8cfaade1045/mod/QuickMatch/Platforms/Desktop/SteamVoiceRoom.cs)用独立通道发给其他参与者 | [作者说明](https://github.com/MikeMikerson/sts-mods-quickmatch-workshop/blob/2266fb2befec572a6d93c01d3b02c8cfaade1045/README.md#compatibility)支持原版客人加入桌面房主。[语音成员另行筛选](https://github.com/MikeMikerson/sts-mods-quickmatch-workshop/blob/2266fb2befec572a6d93c01d3b02c8cfaade1045/mod/QuickMatch/Voice/VoiceChat.cs#L34-L42)。这不能证明原版客人可以听见，也没有验证原版房主场景 |
| [AstralEmotes 工坊页](https://steamcommunity.com/sharedfiles/filedetails/?id=3799007500) | 作者称 Steam 房主可以不装，安装者彼此发送标记和表情。[消息实现](https://github.com/XinMoZ/AstralEmotes/blob/5a81219f8c8083d2a424a8ce6ce48f088ac8f11f/src/SteamLink.cs)分通道收包并检查成员 | 可以参考混装拓扑和[模拟收发测试](https://github.com/XinMoZ/AstralEmotes/blob/5a81219f8c8083d2a424a8ce6ce48f088ac8f11f/tests/TransportHarness.cs)。低频表情同步无法证明连续语音的时延和稳定性 |
| [BetterSovereignBlade](https://github.com/SparkUiX/BetterSovereignBlade/blob/0685bc5efa73d980f902807405ad8ef94be20138/Scripts/Multiplayer/SteamCosmeticSync.cs#L923-L1126) | 原版房主场景有备用路径，使用大厅成员数据发现安装者，再通过 Steam 消息同步外观 | 我们的发现途径有先例。语音还需要逐次确认接收资格、阻止旧帧进入新会话 |
| [Typing](https://github.com/Shiroim/sts2_typing/blob/13f1bb20960ec2c6d2467818b09e8e5f1217b6e8/ChatMessage.cs) 和 [ChatQAQ](https://github.com/YuWan886/Sts2-ChatQAQ/blob/main/ChatQAQCode/Networking/ChatNetworkManager.cs) | 使用游戏消息服务传文本。Typing 使用可靠广播。[Typing 清单](https://github.com/Shiroim/sts2_typing/blob/13f1bb20960ec2c6d2467818b09e8e5f1217b6e8/typing.json)和 [ChatQAQ 清单](https://github.com/YuWan886/Sts2-ChatQAQ/blob/main/ChatQAQ.json)均声明影响玩法 | 文本适合可靠投递。我们保留独立通道，丢弃超时音频，避免把媒体加入游戏消息队列 |
| [Chat Wheel](https://github.com/Jhang-Z/sts2-chat-wheel#readme) | 轮盘触发预设内容，可配置文字转语音，作者要求联机玩家安装相同版本 | 范围不同。Spire2Voice 传实时麦克风声音，不需要语音合成服务 |

## 两个容易混淆的问题

**房主不装，双方怎么建立连接？** Quick Match 显式接受通过检查的会话请求。Spire2Voice 读取同一大厅成员的版本与会话标识，双方主动发握手包。[Valve 的接口说明](https://partner.steamgames.com/doc/api/ISteamNetworkingMessages#SendMessageToUser)确认向对方发送也会隐式接受对方的连接。暂时保留这一方式。若跨账号发现成功而收不到握手，先核对双方是否都发包、是否有发送错误、当前是否仍在同一大厅，再考虑改变会话处理。

**能和原版组队，能否沿用原版进度？** 两者独立。Quick Match 也提醒有单独档案。[UnifiedSavePath](https://github.com/luojiesi/SLS2Mods/blob/master/UnifiedSavePath/UnifiedSavePathMod.cs)改写游戏对模组模式和档案目录的判断，让两种启动方式指向同一路径。[KitLib](https://github.com/WRXinYue/STS2-KitLib/blob/main/docs/pages/kitlib/progress-protection.md)在模组组合变化时备份当前进度并提供恢复。这两种方式都涉及进度管理。Spire2Voice 保留[原版启动说明](../../README.zh-CN.md)，不接管存档。

## 测试与发布取舍

- [ChatQAQ 工作流](https://github.com/YuWan886/Sts2-ChatQAQ/blob/main/.github/workflows/release.yml)从 Git 历史生成变更说明。[KitLib 工作流](https://github.com/WRXinYue/STS2-KitLib/blob/main/.github/workflows/ci.yml)做离线发布演练，并区分稳定与测试分支。我们在有游戏的本机编译，托管 CI 校验草稿和产物。只有实际验证过对应游戏版本，才在下载页声明兼容。
- [传输测试](../../tests/Transport/TransportTests.cs)编译实际的 [SteamLink](../../src/Game/SteamLink.cs)，模拟 Steam 接口与大厅观察。两名安装者互发合成测试音，检查收件人、过期帧、跨房间数据和缓冲释放。测试不运行完整游戏循环，也不验证 Steam 邀请、会话协商、网络中继或声音输出。
- 下一次实测优先做[无音频探针 A1～A4](../testing/checklist.md)。用原版房主带两名安装者，进入战斗、结束战斗、断线重连，再交换房主。分别记录原版玩家能否正常游戏、安装者是否双向收包和真实通话听感。
