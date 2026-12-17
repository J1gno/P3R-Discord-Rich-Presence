# Persona 3 Reload Discord Rich Presence (`p3rpc.rpc`)

A customizable [Reloaded-II](https://github.com/Reloaded-Project/Reloaded-II) Discord Rich Presence mod for **Persona 3 Reload (PC / Steam)** (`P3R.exe`) — supporting both the **Main Story** and **Episode Aigis -The Answer-**, ported with full feature parity from my other mod [J1gno/P5R-Discord-Rich-Presence](https://github.com/J1gno/P5R-Discord-Rich-Presence).

## Features
- **Works Out of the Box:** Just install via Reloaded-II / GameBanana 1-Click Install and play — no Discord setup required.
- **Beginner-Friendly Configuration Menu:** Customize everything live in-game inside Reloaded-II's **Configure Mod** UI with plain-English checkboxes and dropdowns (no editing code or format strings required):
  - **Display Style Presets:** `Standard` (respects every checkbox cleanly), `Detailed` (adds Moon Phase in Tartarus/Velvet Room & Date/Time in Battles), `Minimal` (location + date/time only), or `Custom` (optional `{Token}` templates for power users).
  - **Date Format Dropdown:** Pick `04/18 (Sat)`, `18/04 (Sat)`, `Apr 18 (Sat)`, or `04/18`.
  - **Hide Story Spoilers:** Masks late-game Tartarus blocks (`Harabah`, `Adamah`, `Top of Tartarus`), January–March endgame dates, late Episode Aigis doors (`Judecca`, `Empyrean`, `Colosseo Purgatorio`), and story bosses.
  - **One-Click Toggles:** Show or hide Tatsumi Port Island locations, Tartarus & Abyss of Time block/floor details, Date & Time, Moon Phase, Battle Status, Protagonist's Name (updates automatically on save switch), Protagonist's Level (Makoto / Aigis), Yen (`¥`), Playtime Timer, Battle Timer, and Logo.
- **Passive, Crash-Safe Native State Reader:** Reads live Unreal Engine 4.27 game state directly via verified AOB scans + Win32 `ReadProcessMemory` with dynamic struct-offset extraction (auto-adapts across Steam, Game Pass/UWP, and Base/Astrea builds without heavy UE toolkit dependencies):
  - **Main Story:** Gekkoukan High, Iwatodai Dorm, Paulownia Mall & Shops, Port Island Station, Iwatodai Strip Mall, Naganaki Shrine, Yakushima, Kyoto, Velvet Room, Full Moon Operations, all 6 Tartarus blocks & floors (2F–264F), Social Link scenes, Anime Cutscenes, Battles, Moon Phase, Makoto's Level, and Yen.
  - **Episode Aigis -The Answer-:** Desert of Doors, Iwatodai Dorm, all 7 Abyss of Time doors (`Malebolge`, `Cocytus`, `Caina`, `Antenora`, `Ptolomea`, `Judecca`, `Empyrean`), `Colosseo Purgatorio`, Aigis's Level, and Yen.
- **GameBanana 1-Click Install Compatible:** Automatically downloads lightweight required dependencies (`reloaded.sharedlib.hooks`, `Reloaded.Memory.SigScan.ReloadedII`, `SharedScans.Reloaded`).

## Installation
1. Install [Reloaded-II](https://github.com/Reloaded-Project/Reloaded-II) and add **Persona 3 Reload** (`P3R.exe`).
2. Install this mod via **GameBanana 1-Click Install**, drag the release `.7z` onto Reloaded-II, or build from source.
3. Enable **Persona 3 Reload Rich Presence** and launch P3R.

## Building from Source
Requires the **.NET 8+ SDK** and `RELOADEDIIMODS` pointing to your Reloaded-II `Mods` folder.

```powershell
# Build & deploy straight to $(RELOADEDIIMODS)/p3rpc.rpc
dotnet build p3rpc.rpc\p3rpc.rpc.csproj -c Release

# Run unit, flow, and stress tests
dotnet test p3rpc.rpc.sln

# Build a GameBanana 1-Click Install release package
.\Publish.ps1
```

## Credits
- [J1gno/P5R-Discord-Rich-Presence](https://github.com/J1gno/P5R-Discord-Rich-Presence) — original P5R mod
- [rirurin/p3rpc.nativetypes](https://github.com/rirurin/p3rpc.nativetypes) — P3R Unreal Engine struct references
- [Lachee/discord-rpc-csharp](https://github.com/Lachee/discord-rpc-csharp) — managed Discord IPC client
- [Sewer56/Reloaded-II](https://github.com/Reloaded-Project/Reloaded-II) — mod loader framework
