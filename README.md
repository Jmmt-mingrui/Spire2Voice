# Spire2Voice · Co-op voice for Slay the Spire 2

**English** · [简体中文](README.zh-CN.md) · [Download prerelease](https://github.com/Jmmt-mingrui/Spire2Voice/releases/tag/v0.1.1-test.3) · [Troubleshooting](docs/troubleshooting.md) · [Docs](docs/README.md) · [![CI](https://github.com/Jmmt-mingrui/Spire2Voice/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/Jmmt-mingrui/Spire2Voice/actions/workflows/ci.yml)

Hold **V** to talk to teammates in your Steam co-op lobby. Listen without speaking, adjust individual players or leave voice while you keep playing. No external voice channel is required.

> [!WARNING]
> **Check your profile before installing.** Enabling mods can switch the game to a separate modded profile. Unlocks, history and current runs may look different. The game may copy your original progress on the first modded launch. After that the profiles save independently. Spire2Voice never reads, migrates or synchronizes saves.
>
> **Want your original run back?** Close the game. In Steam, right-click the game → Properties → General → Launch Options. Temporarily add `--nomods` and restart. This disables all mods including voice. Check the profile slot before playing. Avoid deleting or overwriting saves. Remove the flag to use mods again. With no mods installed, launch normally. [Initial copy details](https://store.steampowered.com/news/app/2868840/view/708914425087656392)

## Is this build right for my group?

**v0.1.1-test.3 is a prerelease. Real calls between PCs and lobbies with unmodded players remain unverified.** Try a separate test run and keep a backup way to talk.

| Question | Current limits |
| --- | --- |
| Where does it run? | Targets 2–4 players on Windows Steam. In-game checks used v0.115.0. Other builds, platforms and non-Steam lobbies are untested. |
| Does only the host install it? | Everyone who wants to talk **or listen** needs a compatible copy. With just one installation, normal mode keeps the mic closed. Unmodded players cannot hear mod voice. Mixed lobby and combat compatibility are unknown. |
| What has been tested? | Earlier builds demonstrated local microphone playback in-game and synthetic packets sent to the same Steam account. Four-player and poor-network tests used simulations. Real latency, performance and long sessions are unverified. [Test record in Chinese](docs/testing/results.md) |
| What is outside the scope? | Uses default system devices and a fixed V key. No matchmaking, text chat, cross-lobby calling or Workshop build. Does not change cards or combat. |

## Install and try a call

1. Under [release assets](https://github.com/Jmmt-mingrui/Spire2Voice/releases/tag/v0.1.1-test.3), download `Spire2Voice-0.1.1-test.3.zip` and its `.zip.sha256` file. Skip GitHub's **Source code** archives. Players need no development tools.
2. In PowerShell in the download folder, compare the Hash against the first column of the checksum file, ignoring case. Stop if they differ.

   ```powershell
   Get-FileHash .\Spire2Voice-0.1.1-test.3.zip -Algorithm SHA256
   Get-Content .\Spire2Voice-0.1.1-test.3.zip.sha256
   ```

3. Close the game and read `BEFORE_INSTALL.txt`. In Steam, right-click the game → Manage → Browse local files. Extract the entire `Spire2Voice` folder under `mods`, creating `mods` if needed. Check for this layout.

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

4. Remove `--nomods` and any test flags from launch options. Start through Steam, follow the game's mod prompt and restart if asked. Confirm the selected modded profile.
5. Put on headphones and join the same Steam co-op lobby. Open the top-right voice bar. Once your teammate shows **Connected**, hold **V**, wait for **Mic live**, say a few words and release. Ask them to repeat what they heard, then swap roles. The indicator only shows local state.

## Voice controls

| Control | What happens |
| --- | --- |
| Click the mode button | Cycle through **Hold V**, **Toggle V**, **Listen only**. Changing mode closes the mic. |
| Press V | Hold to talk by default. In toggle mode press once to start and again to stop. Listen only keeps the mic off. |
| Click **Mic off** or switch windows | Stop speaking. Release V and press again after returning. |
| Adjust volume or mute | Changes one person's playback on your PC from 0% to 200%. **They may still hear you.** |
| **Leave voice** | Stop voice traffic and playback while staying in the game. Click **Join voice** to return. |

Normal mode requires a connected recipient and an explicit talk action to open the mic. The mod buffers audio in memory and saves no recordings. Others may record or stream what they hear. The optional local test opens the microphone after a countdown. See [diagnostics](docs/troubleshooting.md) before enabling it.

## Problems, updates and removal

- **No voice bar?** Enter a co-op lobby first. Check the folder layout, mod activation and launch options.
- **Not detected or silent?** Check both versions, lobby and test flags, default devices, mic permissions and volume. A missing connection alone cannot tell you whether someone installed the mod.
- **Update or remove** by closing the game, moving the old `mods/Spire2Voice` folder outside the game directory and clearing test flags. For an update, install the new folder. Other mods may still select the modded profile. Use `--nomods` for your original progress.
- [Troubleshooting and local tests](docs/troubleshooting.md) · [Report an issue](https://github.com/Jmmt-mingrui/Spire2Voice/issues). Please omit raw logs, saves, account details, lobby codes and recordings.

[Build and diagnostics](docs/maintainers/development.md) · [Test checklist](docs/testing/checklist.md) · [Project plan](docs/design/plan.md) · [CI and releases](docs/maintainers/releasing.md)

Independent project unaffiliated with Mega Crit. [MIT license](LICENSE) · [Concentus license](Concentus.LICENSE.txt)
