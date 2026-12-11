# Dirt Town More Players v1.3.0

Compatibility update by **rmavalli96** to keep the mod working with the **December 10, 2026** Dirt Town update.  
Original mod created by **PSYCHO** — full creation credit belongs to PSYCHO.

## What's Changed
- Added client-side patch support (`welcome_cap`, `welcome_log`, `roster_cap`, `roster_log`) alongside the existing host-side sites (`cap`, `log`, `text`) so players 5–8 are no longer rejected by their own client with `"the host's game is modified, and this game cannot join it"`.
- Added known RVA profile `2026-12-10` for instant attach, plus full dynamic `Locate` pattern discovery for all 7 sites.
- Updated `--scan` and `--status` output to show every site (`name@RVA=raw(effective)`).
- Updated UI and `README.txt` to clarify that **both the host and joining players** need the app running after the Dec 10 update.
- Reconstructed and published the full C# (.NET Framework 4.8) source code under `src/DirtTownMorePlayers/`.

## Assets
- `DirtTownMorePlayers-v1.3.0.zip` (contains `DirtTownMorePlayers.exe` + `README.txt`)
- `SHA256SUMS.txt`

