# Dirt Town More Players

A lightweight, runtime-only memory patcher for **Dirt Town** that raises the multiplayer session cap from **4 players** up to **8 players** (the maximum supported by Dirt Town's internal networking/walker slots).

## Credits & Maintenance

- **Original Creator:** **PSYCHO** (created the original Dirt Town More Players mod through `v1.2.0`).
- **Update (`v1.3.0`):** Updated by **rmavalli96** to keep the mod working after the **December 10, 2026** Dirt Town game update (all credit for creating the original mod goes to PSYCHO).

---

## Important: December 10, 2026 Update Compatibility

Starting with the December 10, 2026 Dirt Town update, the game validates the 4-player cap **on the joining client** as well as the host:
- When receiving the host's `welcome` packet, an unmodded client rejects any assigned player slot above 4 (`player_id >= 4`) with:
  > `"the host's game is modified, and this game cannot join it"`
- Therefore, **both the host and joining players** (especially anyone joining slots 5–8) must keep `DirtTownMorePlayers.exe` running while playing.

---

## How to Use

1. Download **`DirtTownMorePlayers-v1.3.0.zip`** from [Releases](../../releases) (or use `DirtTownMorePlayers.exe` directly) and extract it anywhere (e.g., Desktop).
2. Double-click `DirtTownMorePlayers.exe` (nothing to install).
   - If Windows SmartScreen appears, click **More info** -> **Run anyway**.
3. Leave the app open (minimised is fine) on **both the host and joining PCs**.
4. Start Dirt Town and host or join a game as normal.
5. Pick the session cap (**4** to **8** players) in the app.

- **No game files are modified on disk.** Closing the app and restarting Dirt Town restores the normal 4-player limit.
- **Supported builds:** Dirt Town `0.1.0`, staging/beta, and the `2026-12-10` update (with automatic pattern-search fallback for minor updates).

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
    AssemblyInfo.cs            # Assembly metadata & version (1.3.0)
    app.manifest               # DPI awareness, asInvoker UAC, Windows 10/11 support
    build.ps1                  # Reproducible build script
release/
  DirtTownMorePlayers-v1.3.0.zip
  RELEASE_NOTES.md
  SHA256SUMS.txt
```

---

## Building from Source

Requires Windows with **.NET Framework 4.8** runtime and either Visual Studio Build Tools (Roslyn `csc.exe`) or the built-in .NET Framework 4.x `csc.exe`:

```powershell
pwsh -File src\DirtTownMorePlayers\build.ps1
```

This compiles `DirtTownMorePlayers.exe` in the repository root.

