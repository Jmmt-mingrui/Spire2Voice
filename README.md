# Spire2Voice — Co-op Voice Chat Mod for *Slay the Spire 2*

**English** | [简体中文](README.zh-CN.md)

> **Status: Design & Pre-Alpha.** There is no playable release yet. Installation packages and Steam Workshop links will be published once early milestones pass live multiplayer verification.  
> Independent community open-source project — not affiliated with Mega Crit.

**Spire2Voice** is a lightweight, zero-config **in-game multiplayer voice chat mod** for *Slay the Spire 2*. Join a co-op lobby and talk right away—no external voice rooms, no friend-adding friction, and no dedicated server setup.

---

## Focus & Scope

Spire2Voice does **one thing only**: **in-game multiplayer voice chat**.

- **What it does:** Real-time co-op voice communication inside your current *Slay the Spire 2* lobby.
- **What it does NOT do:** No random matchmaking or lobby browser, no text chat, no gameplay/card/relic/RNG changes, no cross-lobby chat, no voice recording, and no self-hosted servers.

---

## Planned Core Features (v1.0)

- **Vanilla Mixed-Lobby Friendly (`affects_gameplay: false`)**  
  Players can install Spire2Voice independently. Vanilla hosts and vanilla teammates can still join, start runs, and play normally; installed teammates automatically connect with each other.
- **Zero-Config Peer-to-Peer Voice**  
  Built on Steam's multiplayer networking without requiring external servers, port forwarding, or companion apps.
- **Safe & Convenient Speaking Controls**  
  - **Push-to-Talk (PTT)** by default — stops transmitting immediately on key release, window unfocus, or leaving the lobby.
  - **Toggle Mute** shortcut for comfortable mouse-only card play.
  - Listen-only fallback if no microphone is present or permission is denied.
- **Minimal, Non-Intrusive In-Game HUD**  
  Collapsed during combat to show only active speakers and your mic status, positioned away from your hand and the End Turn button. Expandable to adjust per-player volume (0%–200%), locally mute any teammate, or leave voice chat.
- **Steam Workshop Compliant**  
  Pure C# managed code with no native DLLs (`P/Invoke`) or external processes, designed to comply with [Mega Crit's Steam Workshop Mod Rules](https://megacrit.com/sts2-mod-rules/).
- **Privacy First**  
  No audio recording, no disk storage of voice data, and automatic cleanup on lobby switch/exit to prevent cross-lobby audio leaks.
- **Bilingual UI**  
  Built-in English and Simplified Chinese UI matching your game language.

---

## Planned Distribution & Platform Support

- **Target Platform (v1.0):** Windows (Steam version), standard 4-player co-op lobbies.
- **Channels:** Steam Workshop (one-click subscribe, primary) and GitHub Releases (manual install, with SHA-256 checksums).

---

## Roadmap

| Milestone | Goal |
| --- | --- |
| **M0 · Prototype & Verification** | Verify mixed-lobby isolation (vanilla host + 2 mod users), member discovery, and independent P2P test messaging |
| **M1 · 2-Player Voice** | End-to-end mic capture, managed Opus codec, playback, PTT/mute, clean lobby disconnect |
| **M2 · 4-Player Co-op** | Full HUD, per-player volume & mute, adaptive bitrate downgrade, full compatibility matrix |
| **M3 · Workshop Release** | Performance & stability benchmarks, bilingual UI, Steam Workshop review & public release |

---

## Documentation & License

- **Product Spec, Market Analysis & Technical Boundaries:** [project.md](project.md) (Chinese)
- **License:** [MIT License](LICENSE)
