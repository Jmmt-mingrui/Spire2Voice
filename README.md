# Spire2Voice — Co-op Voice Chat Mod for *Slay the Spire 2*

**English** | [简体中文](README.zh-CN.md)

> **Design stage. No installable build yet.** This repository contains only documentation and a license. Mixed lobbies, microphone capture, and voice transport over Steam still need in-game testing.

Spire2Voice aims to let pickup groups talk in-game without setting up a separate voice channel, forwarding ports, or hosting a server. The first release targets 2–4 players on the Windows Steam version of *Slay the Spire 2*.

## Who can hear me?

Here’s how we plan to handle voice in the first release.

- **Only teammates in your lobby who join voice with a compatible version can hear you.** Compatible clients will connect automatically. We aim to support unmodded hosts and teammates. If you’re the only one with the mod, it won’t capture or send your voice.
- **Push-to-talk by default.** Release the key to stop. An optional toggle mode lets you press once to speak and again to stop, with a visible indicator while the mic is live. After losing focus or disconnecting, you’ll need to activate the mic again.
- **Listen without a microphone.** Adjust each teammate’s volume (0%–200%) or mute them locally. Muting someone only changes what you hear. They may still hear you. Leave voice to stop audio in both directions.
- **Switching lobbies ends the previous call.** The mod will buffer audio in memory only and won’t save recordings. Other participants can still record or stream what they hear.

During combat, the panel will collapse to show active speakers and your mic status. The UI will follow the game language, with English and Simplified Chinese planned for launch.

## Scope

Voice chat stays in the current lobby. The project excludes matchmaking, lobby browsing, text chat, and cross-lobby calls. It won’t change cards, relics, combat, RNG, or saves.

## Roadmap

| Stage | Acceptance criteria |
| --- | --- |
| M0 · Feasibility | Verify mixed lobbies, member discovery, isolated test messages, and local mic playback in-game |
| M1 · Two-player voice | Test two-way calls, mic controls, listen-only mode, disconnects, and lobby changes |
| M2 · Four-player co-op | Test installation combinations, the HUD, per-player volume and mute, and poor network conditions |
| M3 · Release | Meet performance and stability targets, review both languages and dependency licenses, and test distribution |

Steam Workshop is the preferred channel, subject to [Workshop review](https://megacrit.com/sts2-mod-rules/). We also plan to offer manual downloads on GitHub Releases with supported game versions and SHA-256 checksums.

[Project plan (Chinese)](project.md) · [In-game test checklist (Chinese)](verification.md) · [MIT License](LICENSE)

An independent community project unaffiliated with Mega Crit.
