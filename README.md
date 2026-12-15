# Spire2Voice — Co-op Voice Chat Mod for *Slay the Spire 2*

**English** | [简体中文](README.zh-CN.md)

> **0.1.1 test build · Windows Steam v0.115.0**
> Local microphone playback has been tested in-game. Calls between separate machines and mixed lobbies with unmodded players still need verification. There is no public Workshop release.

Spire2Voice aims to let 2–4 players talk in their current co-op lobby without setting up an external channel. It doesn't change cards or combat. Matchmaking and text chat are outside its scope.

## Check your profile before installing

**The game uses a separate profile when mods are enabled.** Even if Spire2Voice is your only mod, unlocks, history, and ongoing runs may look different. Spire2Voice does not read or write progress files. The game selects the profile independently of `affects_gameplay: false`.

- [Mega Crit's patch notes](https://store.steampowered.com/news/app/2868840/view/708914425087656392) describe an initial copy of unmodded saves on the first modded launch. Progress then diverges. Reinstalling a mod may leave an existing modded profile unchanged.
- **To resume original progress**, close the game, temporarily set the Steam launch options to `--nomods`, and start the game. This skips all mods, including Spire2Voice. Remove the flag to enable mods again. If no mods are installed, launch normally.
- If progress looks different, check the launch mode and profile slot before taking any action. Avoid deleting, overwriting, or merging saves. The [log checker](development.md) can identify the active profile with its `profile` command.

## Install or remove

1. [Build from source](development.md) or obtain a test archive. Check the ZIP's SHA-256 and close the game.
2. Browse local files in Steam. Extract the entire `Spire2Voice` folder under `mods` in the game directory. Create `mods` if needed. Check that `mods/Spire2Voice/` directly contains `Spire2Voice.json`, `Spire2Voice.dll`, and `Concentus.dll`.
3. Launch through Steam. Read the game's mod warning, decide whether to enable the mod, and restart if prompted. Use the game's modded profiles and leave existing saves in place.
4. To uninstall, close the game, move the `mods/Spire2Voice` folder out of the game directory, and remove any test launch options.

## Talk and listen

Open the top-right status bar in a Steam co-op lobby. The mod looks for compatible teammates in the same lobby. In normal use it won't open the mic if you're the only one with the mod or no peers are connected.

| Control | Action |
| --- | --- |
| Hold **V** | Talk while held, release to stop |
| Click the mic mode | Cycle through toggle with V, listen only, and hold to talk. Changing modes closes the mic |
| Click Mic off or switch windows | Stop speaking. Release V and press again after regaining focus |
| Adjust a player's volume or mute | Change local playback from 0% to 200%. Muted players can still hear you |
| Leave voice | Stop all voice traffic and playback while staying in the game. Click Join voice to return |

Use the default system devices. Headphones are recommended. Allow a moment for mic startup. If input is unavailable, check OS permissions and the default microphone, then change modes to retry. The panel follows the game language and supports English and Simplified Chinese.

Audio is buffered in memory only. Other people may record or stream what they hear. A connection indicator cannot confirm that a teammate heard you.

## Diagnostics

Temporarily set one of these Steam launch options, including the initial `--`. **Remove it and restart to return to normal voice mode.**

| Option | Behavior |
| --- | --- |
| `-- --spire2voice-local-test` | Wear headphones and keep the window focused. Two tones play during a 10-second countdown, then the mic plays back locally for 5 seconds. Esc cancels and F8 repeats after the test. No network transmission |
| `-- --spire2voice-self-test` | Send control messages and synthetic audio packets to your own Steam account. No mic or sound output |
| `-- --spire2voice-probe` | Exchange control messages between compatible lobby members. No mic or playback. Use 0.1.1 probe mode on every test client |

[Build and diagnostics](development.md) · [Test results (Chinese)](results.md) · [In-game checklist (Chinese)](verification.md) · [Plan (Chinese)](project.md) · [MIT License](LICENSE)

Independent project unaffiliated with Mega Crit. Concentus is distributed under its [own license](Concentus.LICENSE.txt).
