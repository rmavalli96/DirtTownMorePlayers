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

