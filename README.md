# Dirt Town More Players

A lightweight, runtime-only memory patcher for **Dirt Town** that raises the multiplayer session cap from **4 players** up to **8 players** (the maximum supported by Dirt Town's internal networking/walker slots).

## Credits & Maintenance

- **Original Creator:** **PSYCHO** (created the original Dirt Town More Players mod through `v1.2.0`).
- **Updates (`v1.3.0`–`v1.4.1`):** Updated by **rmavalli96** to keep the mod working after the **December 10, 2026** Dirt Town game update and add permanent rain control (all credit for creating the original mod goes to PSYCHO).
- **Update (`v1.5.0`):** Support for the **December 13, 2026** Dirt Town update (Steam build `27345207`, game `0.2.0`).

---

## Important: December 10, 2026 Update Compatibility

Starting with the December 10, 2026 Dirt Town update, the game validates the 4-player cap **on the joining client** as well as the host:
- When receiving the host's `welcome` packet, an unmodded client rejects any assigned player slot above 4 (`player_id >= 4`) with:
  > `"the host's game is modified, and this game cannot join it"`
- Therefore, **both the host and joining players** (especially anyone joining slots 5–8) must keep `DirtTownMorePlayers.exe` running while playing.

---

## How to Use

1. Download **`DirtTownMorePlayers-v1.5.0.zip`** from [Releases](../../releases) (or use `DirtTownMorePlayers.exe` directly) and extract it anywhere (e.g., Desktop).
2. Double-click `DirtTownMorePlayers.exe` (nothing to install).
   - If Windows SmartScreen appears, click **More info** -> **Run anyway**.
3. Leave the app open (minimised is fine) on **both the host and joining PCs**.
4. Start Dirt Town and host or join a game as normal.
5. Pick the session cap (**4** to **8** players) and optional **Rain override** (**Normal**, **Off**, or **On**) in the app.

- **Rain override (`Normal` / `Off` / `On`):**
  - **Normal:** Vanilla Dirt Town weather behavior.
  - **Off:** Keeps rain rate at `0.0 mm/h` on every active simulation tick (if the game is paused, takes effect on the first unpaused tick).
  - **On:** Keeps rain rate at `10.0 mm/h` on every active simulation tick.
  - **Multiplayer note:** The host controls and syncs session weather (`rain_rate`), so rain override should be set by the **host** (joiners can keep `Normal` or match the host).
- **No game files are modified on disk.** Closing the app and restarting Dirt Town restores vanilla players and weather.
- **Supported builds:** Dirt Town `0.1.0`, staging/beta, the `2026-12-10` update and the `2026-12-13` update (`0.2.0`) (with automatic pattern-search fallback for minor updates). Your selections are saved in `%APPDATA%\DirtTownMorePlayers\settings.txt`.

---

## CLI Usage

`DirtTownMorePlayers.exe` also exposes diagnostic and scripting flags:

```powershell
# Inspect an executable on disk without running the game
.\DirtTownMorePlayers.exe --scan "path\to\dirttown.exe"

# Force dynamic signature search instead of known RVA profiles
.\DirtTownMorePlayers.exe --scan-locate "path\to\dirttown.exe"

# Check live status against a running dirttown.exe process
.\DirtTownMorePlayers.exe --status

# Apply a player limit (2..8) to a running dirttown.exe process
.\DirtTownMorePlayers.exe --apply 8

# Set rain override (normal | off | on) on a running dirttown.exe process
.\DirtTownMorePlayers.exe --rain off
.\DirtTownMorePlayers.exe --rain on
.\DirtTownMorePlayers.exe --rain normal

# Capture a PNG screenshot of the UI window
.\DirtTownMorePlayers.exe --snapshot ui.png
```

---

## Repository Structure

```text
DirtTownMorePlayers.exe        # Ready-to-run Windows x64 (.NET Framework 4.8) binary
README.txt                     # Plain-text guide bundled inside release zip
src/
  DirtTownMorePlayers/
    Program.cs                 # Entry point, single-instance guard, CLI dispatcher
    MainForm.cs                # WinForms dark-themed UI & polling loop
    GamePatch.cs               # PE section reader, known profiles, dynamic Locate & RPM/WPM
    Native.cs                  # Win32 kernel32 P/Invoke bindings
    Theme.cs                   # UI color palette
    AssemblyInfo.cs            # Assembly metadata & version (1.5.0)
    app.manifest               # DPI awareness, asInvoker UAC, Windows 10/11 support
    build.ps1                  # Reproducible build script
release/
  DirtTownMorePlayers-v1.5.0.zip
  RELEASE_NOTES.md
  SHA256SUMS.txt
```

---

## Building from Source

Requires Windows with the **.NET Framework 4.8** runtime and Visual Studio (any edition: Build Tools, Community, Professional or Enterprise) for its Roslyn `csc.exe`. The .NET Framework's own `csc.exe` only supports C# 5 and cannot build this source:

```powershell
pwsh -File src\DirtTownMorePlayers\build.ps1
```

This compiles `DirtTownMorePlayers.exe` in the repository root.

