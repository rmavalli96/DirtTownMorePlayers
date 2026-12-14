DIRT TOWN MORE PLAYERS - originally created by PSYCHO
=====================================================
Updated to v1.4.1 by rmavalli96 to keep the mod working after the
December 10, 2026 Dirt Town update and add a permanent rain toggle
(all original creation credits belong to PSYCHO).
v1.5.0 adds support for the December 13, 2026 Dirt Town update (0.2.0).

Lets you play Dirt Town with up to 8 players instead of 4, and
optionally lock rain Normal / Off / On while playing.

IMPORTANT (after the December 10, 2026 Dirt Town update):
- BOTH the person HOSTING and friends JOINING need this running when playing
  with 5 to 8 players.
- Dirt Town now checks the 4-player cap on the client when receiving the host's
  welcome packet ("the host's game is modified, and this game cannot join it"),
  so unmodded joiners are turned away if assigned slot 5 to 8.


HOW TO USE
1. Unzip this and put DirtTownMorePlayers.exe anywhere (Desktop is fine).
2. Double-click it. Nothing else to install.
   - If a blue "Windows protected your PC" box shows up:
     click "More info", then "Run anyway". It only asks the first time.
3. Leave the app open (minimised is fine) on the host and on joining PCs.
4. Start Dirt Town and host or join a game like normal.

Pick how many players (4 to 8) and the Rain override (Normal, Off, or On):
- Normal: default game weather.
- Off: forces rain rate to 0.0 mm/h on every simulation tick (no rain).
- On: forces rain rate to 10.0 mm/h on every simulation tick (continuous rain).
- Applied purely in memory while running (takes effect on unpaused simulation
  ticks). In multiplayer, the host syncs weather for the session, so the host
  should set the rain mode (joiners can keep Normal or match the host).

It doesn't change any game files. Close the app and restart the game
and everything is back to normal.

Works with Dirt Town 0.1.0, the staging (beta) branch, the 2026-12-10
update and the 2026-12-13 update (0.2.0). If a game update changes things too much, the app will say
"Dirt Town was updated" and won't touch the game until the mod is updated.
