# Dirt Town More Players v1.5.0

Compatibility update for the **December 13, 2026** Dirt Town update (Steam build `27345207`, game `0.2.0`, `3c3449b46d64`).
Original mod created by **PSYCHO**; v1.3.0 to v1.4.1 by **rmavalli96**.

## What's Changed in v1.5.0
- Added known profile `2026-12-13` for all 7 player-cap sites (`cap@BC567E`, `log@BCA9CC`, `text@BCA9F5`, `welcome_cap@BA1AB0`, `welcome_log@BA1D44`, `roster_cap@BC4CE5`, `roster_log@BC4CEB`) and the rain hook (`step@CDAC60`, `calls=F5189A/F554DD`, `cave@1C25C00`).
- `Locate` now recognises the new code shapes, so the search fallback keeps working:
  - Host `cap`: the game now tests `cmp r, N-1 ; jle ok ; test r8, r8 ; jne full` instead of `cmp r, N-1 ; jg full`.
  - `text`: the count for "the game is full: N players are in" is now `mov edx, N ; mov rcx, reg ; call fullText` (the call is checked to reference that string).
- Rain hook: this build's `.text` has no tail padding on disk (`VirtualSize == SizeOfRawData`), so the cave is placed in the zero-filled rest of `.text`'s last mapped page. `--scan` models the loader's zero fill so it reports the same result as a live attach.
- `build.ps1` finds Roslyn `csc.exe` in any Visual Studio edition (Community/Professional/Enterprise/Build Tools); the .NET Framework's C# 5 compiler can't build this source.

Verified against the 2026-12-13 `dirttown.exe` offline: both the known profile and `--scan-locate` find all sites; applying 6 players rewrites exactly the 7 cap bytes (`cmp r10d,5`, `cmp eax,4`, `cmp r12d,5`, three `6` counts); rain Off installs `sub rsp,28h; call StepWeather; mov dword [rbx+850h],0; add rsp,28h; ret`; restoring to 4 players and Normal rain gives back a byte-identical image.

---

# Dirt Town More Players v1.4.1

Updated by **rmavalli96** (crash fix for Win64 ABI stack frame in the `Rain override` hook).  
Original mod created by **PSYCHO** — full creation credit belongs to PSYCHO.

## What's Fixed in v1.4.1
- Fixed an access violation crash (`0xC0000005` on `StepWeather` weather/RNG transitions) caused by missing Win64 32-byte shadow space and 16-byte stack alignment in the rain code-cave stub.
- Expanded the `.text` tail-padding stub from 16 to **24 bytes** (`sub rsp, 28h; call StepWeather; mov dword ptr [rbx+0x850], imm32; add rsp, 28h; ret`), preventing `StepWeather` home-space spills (`mov [rsp+0C0h], rdx`) from overwriting the stub return address.
- Updated `LocateRain`, `ReadStubMode`, and `ApplyRainSites` to validate and restore all 24 bytes cleanly.

## Assets
- `DirtTownMorePlayers-v1.4.1.zip` (contains `DirtTownMorePlayers.exe` + `README.txt`)
- `SHA256SUMS.txt`

---

# Dirt Town More Players v1.4.0

Updated by **rmavalli96** (compatibility with the **December 10, 2026** Dirt Town update + permanent rain toggle).  
Original mod created by **PSYCHO** — full creation credit belongs to PSYCHO.

## What's Changed in v1.4.0
- Added reversible in-memory **Rain override** (`Normal`, `Off` = `0.0 mm/h`, `On` = `10.0 mm/h`) via a `.text` tail code-cave hook wrapping `StepWeather(sim)` (`sim + 0x850`).
- Added known `2026-12-10` rain profile (`step@C728E0`, `calls=EE859A/EEC1DD`, `cave@1BACE40`) plus dynamic `.rdata` + `.pdata` + `.text` discovery (`LocateRain`), decoupled from player-cap patching.
- Added `Rain override` buttons (`Normal`, `Off`, `On`) to the UI and `rain=normal|off|on` persistence in `%APPDATA%\DirtTownMorePlayers\settings.txt`.
- Added `--rain <normal|off|on>` and `--help` CLI options, plus rain status/sites reporting in `--scan`, `--scan-locate`, and `--status`.
- Documented memory-only tick behavior and host sync in multiplayer across `README.md` and `README.txt`.

---

# Dirt Town More Players v1.3.0

Compatibility update by **rmavalli96** to keep the mod working with the **December 10, 2026** Dirt Town update.  
Original mod created by **PSYCHO** — full creation credit belongs to PSYCHO.

## What's Changed in v1.3.0
- Added client-side patch support (`welcome_cap`, `welcome_log`, `roster_cap`, `roster_log`) alongside the existing host-side sites (`cap`, `log`, `text`) so players 5–8 are no longer rejected by their own client with `"the host's game is modified, and this game cannot join it"`.
- Added known RVA profile `2026-12-10` for instant attach, plus full dynamic `Locate` pattern discovery for all 7 sites.
- Updated `--scan` and `--status` output to show every site (`name@RVA=raw(effective)`).
- Updated UI and `README.txt` to clarify that **both the host and joining players** need the app running after the Dec 10 update.
- Reconstructed and published the full C# (.NET Framework 4.8) source code under `src/DirtTownMorePlayers/`.

