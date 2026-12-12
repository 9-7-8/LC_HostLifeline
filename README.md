# Host Lifeline

A Lethal Company (v81) BepInEx mod that keeps the lobby together when a player's game, above all the host's, stops for a while: out of memory, a long load, a slow disk. Without it, a host whose game freezes for more than 10 seconds (Steam) or 30 seconds (LAN) drops every guest at once ("The server host disconnected").

**Install on every player.** Each side of a connection uses its own player's setting.

Version 0.1.0 (GitHub pre-release 2026-12-12; not on Thunderstore). Licence: see `LICENSE`.

## What it does

1. **Everyone stays connected longer.** Just before your game hosts or joins, the connection wait is raised to `StayConnectedSeconds` (60 s by default):
   - Steam: `SteamNetworkingUtils.Timeout` (Steam's "TimeoutConnected", global; Steam's default is 10 s and the game's Facepunch transport never changes it), in a prefix on `FacepunchTransport.StartClient` and `.StartServer`.
   - LAN: `UnityTransport.DisconnectTimeoutMS` (default 30 s), in a prefix on `UnityTransport.StartClient` and `.StartServer`.
   - It only ever raises the wait, never lowers it.
2. **Guests see when the host has stopped.** The host sends a time sync at least once a second (Netcode's `NetworkTimeSystem`, `k_TimeSyncFrequency = 1.0`). Every network event goes through `NetworkConnectionManager.HandleNetworkEvent` (both transports), so a prefix there times the last message. After `WarnAfterSeconds` (5 s) of silence, a guest gets the game's red tip "HOST NOT RESPONDING" (repeated every 8 s with the count), and "HOST IS BACK" when messages arrive again. While the ship is landing the host builds the moon and may go quiet, so that wait is three times longer. If the guest's own game was stopped, the silence doesn't count.
3. **Low-memory warning.** Every 5 s the free physical memory is read (`GlobalMemoryStatusEx`). Below `LowMemoryMB` (1500 MB), the tip "LOW MEMORY" shows (at most every 5 minutes).
4. **Freeing memory in orbit.** While memory is low and the ship is in orbit, `Resources.UnloadUnusedAssets` and a garbage collection run once per orbit.
5. **Freeze recorder.** A background thread watches the main thread (a beat every frame). When it stops for `FreezeSeconds` (3 s), the thread writes to `BepInEx/HostLifeline-freezes.txt` at once: the time, free memory, whether this game hosts, what it was doing (orbit, landed on which moon, held item, dead), and the last 25 log lines before it. When the game runs again it writes how long the freeze lasted. A freeze of 10 s or more also shows the tip "YOUR GAME FROZE" with the free memory. Start-up loading isn't recorded (the recorder starts once the main menu has been up for 5 s).

What it can't do: un-freeze a game. When a computer runs out of memory, the whole game stops, not one action. This mod keeps everyone connected until it comes back, tells them what's going on, and leaves a record of the cause.

## Settings (`BepInEx/config/nine78.hostlifeline.cfg`, all in LethalConfig)

| Section | Setting | Default | What it does |
|---|---|---|---|
| General | Enabled | true | Main switch. |
| Connection | StayConnectedSeconds | 60 (10-300) | How long a silent connection is kept open. Takes effect at the next host or join. |
| Warnings | HostNotRespondingWarning | true | Guests: the "host not responding" and "host is back" tips. |
| Warnings | WarnAfterSeconds | 5 (2-30) | Host silence before the tip. |
| Warnings | LowMemoryWarning | true | The low-memory tip. |
| Warnings | LowMemoryMB | 1500 | Free memory below which it warns and frees memory in orbit. |
| Memory | FreeMemoryInOrbit | true | Free unused memory once per orbit while memory is low. |
| Recorder | RecordFreezes | true | Write freezes to `BepInEx/HostLifeline-freezes.txt`. |
| Recorder | FreezeSeconds | 3 (1-30) | How long a stop counts as a freeze. |

## Game methods it patches

| Method | Kind | Why |
|---|---|---|
| `Netcode.Transports.Facepunch.FacepunchTransport.StartClient` / `.StartServer` | prefix | Raise Steam's connection wait. |
| `Unity.Netcode.Transports.UTP.UnityTransport.StartClient` / `.StartServer` | prefix | Raise the LAN connection wait. |
| `Unity.Netcode.NetworkConnectionManager.HandleNetworkEvent` (internal) | prefix | Time the last message received. |

Pop-ups use the game's own `HUDManager.DisplayTip` (red warning look). LobbyCompatibility: listed as client-side (it changes nothing in the game, only how long each side waits).

## Source files

`Plugin.cs` (settings), `Connection.cs` (connection waits, message timing), `Watch.cs` (pop-ups, memory, clean-up), `Recorder.cs` (watchdog thread, log tail, free memory), `LethalConfigSupport.cs`, `LobbyCompat.cs`. `SelfTest/SelfTest.cs` is the game test, Debug builds only (`tools/package_release.py` refuses a release DLL with test code).

## How it was tested

See `TESTING.md`. Two game copies over LAN on one PC (Modpack Builder's `lan.py`, Core essentials + Blame Finder), the host stopping its own main thread for 40 s (`--hostlifeline-test --hl-freeze=40`):
- With the mod: the guest stayed connected, saw "host not responding" 5 times and "host is back" once; the host's recorder wrote the freeze. All checks passed.
- Control, the wait left at the game's own 30 s: the guest was dropped ("The server host disconnected"), as in a real game.

Not tested yet: the Steam path with two real players (Steam allows one copy per PC), and a real out-of-memory freeze.
