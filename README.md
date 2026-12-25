# Host Lifeline

A Lethal Company (v81) BepInEx mod that keeps the lobby together when a player's game, above all the host's, stops for a while: out of memory, a long load, a slow disk. Without it, a host whose game freezes for more than 10 seconds (Steam) or 30 seconds (LAN) drops every guest at once ("The server host disconnected").

**Install on every player.** Each side of a connection uses its own player's setting.

Version 0.2.5 (newest GitHub pre-release: 0.2.4; not on Thunderstore). Licence: see `LICENSE`.

## What it does

1. **Guests wait out a frozen host; the host lets a crashed guest go quickly.** Just before your game joins, the connection wait is raised to `WaitForHostSeconds` (60 s by default). Just before it hosts, it is set to `WaitForGuestSeconds` (10 s by default, the game's own Steam wait), so a guest whose game crashed leaves the lobby after about 10 s instead of a minute.
   - Steam: `SteamNetworkingUtils.Timeout` (Steam's "TimeoutConnected"; Steam's default is 10 s and the game's Facepunch transport never changes it), in a prefix on `FacepunchTransport.StartClient` (raised only) and `.StartServer` (set). The value is global to the game, not per connection (Facepunch only exposes the global scope), but a host's game only holds connections to guests and a guest's only the one to the host, so the role decides the wait. The host's drop is Steam's own timeout, so it takes the game's own disconnect path (Steam ends the connection, `FacepunchTransport` raises a Disconnect event, Netcode's `DisconnectEventHandler`, the game's `OnClientDisconnect`). Steam's keep-alives run on Steam's own thread, so a host whose main thread freezes keeps hearing its guests and drops nobody; and a guest standing idle (sending no game messages) is still heard, which is why the mod doesn't kick by its own message timer.
   - LAN: `UnityTransport.DisconnectTimeoutMS` (default 30 s), in a prefix on `UnityTransport.StartClient` (raised only) and `.StartServer` (set). The LAN transport runs on the main thread and checks timeouts before it reads what arrived, so a postfix on `UnityTransport.CreateDriver` sets the driver's `maxFrameTimeMS` to 1000: its clock moves at most 1 s per frame, and a game's own freeze doesn't count as the other side's silence.
   - When the host's game loses a guest, the log says which and why: `Dropped silent guest "<name>" (client N, player i): the connection heard nothing for the 10 s wait ...` (Steam: from the end reason, in a prefix on `FacepunchTransport`'s `ISocketManager.OnDisconnected`; LAN: no game message for 80% of the wait), or `Guest ... disconnected` for a normal leave.
   - `StayConnectedSeconds` (0.2.1 and before) is no longer read; old cfg files get the new keys with their defaults.
2. **Guests see when the host has stopped.** The host sends a time sync at least once a second (Netcode's `NetworkTimeSystem`, `k_TimeSyncFrequency = 1.0`). Every network event goes through `NetworkConnectionManager.HandleNetworkEvent` (both transports), so a prefix there times the last message. After `WarnAfterSeconds` (5 s) of silence, a guest gets the game's red tip "HOST NOT RESPONDING" (repeated every 8 s with the count), and "HOST IS BACK" when messages arrive again. While the ship is landing the host builds the moon and may go quiet, so that wait is three times longer. If the guest's own game was stopped, the silence doesn't count.
3. **Low-memory warning.** Every 5 s the free physical memory is read (`GlobalMemoryStatusEx`). Below `LowMemoryMB` (1500 MB), the tip "LOW MEMORY" shows (at most every 5 minutes).
4. **Freeing memory in orbit.** While memory is low and the ship is in orbit, `Resources.UnloadUnusedAssets` and a garbage collection run once per orbit.
5. **Freeze recorder.** A background thread watches the main thread (a beat every frame). When it stops for `FreezeSeconds` (3 s), the thread writes to `BepInEx/HostLifeline-freezes.txt` at once: the time, free memory, whether this game hosts, what it was doing (orbit, landed on which moon, held item, dead), and the last 25 log lines before it. Since 0.2.4 "what it was doing" is worked out once a second (so it can be up to a second old), and the log lines are kept as they came in and only put together as text when a freeze is written. When the game runs again it writes how long the freeze lasted. A freeze of 10 s or more also shows the tip "YOUR GAME FROZE" with the free memory. Start-up loading isn't recorded (the recorder starts once the main menu has been up for 5 s).

6. **Math problems while waiting (optional, off by default).** `MathProblems`: while the host is silent (the same `WarnAfterSeconds` wait as the pop-up), a guest sees a panel at the top of the screen (its own overlay canvas, the game's HUD font, hidden while the pause menu is open) with a math problem for `MathSeconds` (5 s), then its answer for 2 s, then the next. Three kinds, equally often: single-digit multiplication (2-9 x 2-9), a single digit to a single-digit power, only where the answer has at most three digits (the base 2-9 equally often, then a power from 2 up to 2^9, 3^6, 4^4, 5^4, 6^3, 7^3, 8^3 or 9^3; 27 in all, the biggest answer 729 = 3^6 = 9^3), and division that comes out whole (a one-, two- or three-digit number, each length equally often, divided by 2-12, answer at least 2). Every answer is a whole number of at most three digits (999 or less): no decimals, no fractions, nothing bigger. The same problem never comes twice in a row. When the host is back, the problem on screen shows its answer for 5 s and the panel goes away.
7. **Full freeze while waiting (optional, off by default).** Monsters and traps run on the host, so they already stop while the host's game is stopped; but a guest's own game keeps running, and the guest's player can still walk, fall and get hurt on their side. `FullFreeze`: while the host is silent, on that guest only:
   - their player stands still: `PlayerControllerB.Update` (movement, gravity, look, sinking, drowning) is skipped for the local player, and the input callbacks for jumping, crouching, emotes, interacting, using, dropping, scrolling, inspecting items do nothing. The pause menu still opens, so leaving still works.
   - nothing can hurt them: `AllowPlayerDeath` answers false for the local player, and `DamagePlayer` / `KillPlayer` do nothing for the local player (fall damage, monsters, mines, turrets, spike traps, modded damage).
   - their side of the monsters and traps stands still: every `EnemyAI`, `Turret` and `SpikeRoofTrap` behaviour is switched off and every enemy's `NavMeshAgent` stopped.
   - It lets go the moment the host's first message arrives (in the `HandleNetworkEvent` prefix, before that message is handled), so whatever the host sends next lands on a normal game; also on disconnect, leaving, or turning the setting off. Nothing the host knows about is changed (no position, health or state is set), so there is nothing to resync.
   - The modpack turns both of these on; the mod's own default is off.

What it can't do: un-freeze a game. When a computer runs out of memory, the whole game stops, not one action. This mod keeps everyone connected until it comes back, tells them what's going on, and leaves a record of the cause.

## Settings (`BepInEx/config/nine78.hostlifeline.cfg`, all in LethalConfig)

| Section | Setting | Default | What it does |
|---|---|---|---|
| General | Enabled | true | Main switch. |
| Connection | WaitForHostSeconds | 60 (10-300) | As a guest: how long a silent host is waited for. Takes effect at the next join. |
| Connection | WaitForGuestSeconds | 10 (5-300) | As the host: how long a silent guest stays in the lobby. Takes effect at the next host. |
| Warnings | HostNotRespondingWarning | true | Guests: the "host not responding" and "host is back" tips. |
| Warnings | WarnAfterSeconds | 5 (2-30) | Host silence before the tip. |
| WhileHostIsFrozen | MathProblems | false | Guests: math problems on screen while the host is silent. |
| WhileHostIsFrozen | MathSeconds | 5 (5-120) | How long each problem shows before its answer. |
| WhileHostIsFrozen | FullFreeze | false | Guests: hold your player, block all damage and death, and pause your side of monsters and traps while the host is silent. |
| Warnings | LowMemoryWarning | true | The low-memory tip. |
| Warnings | LowMemoryMB | 1500 | Free memory below which it warns and frees memory in orbit. |
| Memory | FreeMemoryInOrbit | true | Free unused memory once per orbit while memory is low. |
| Recorder | RecordFreezes | true | Write freezes to `BepInEx/HostLifeline-freezes.txt`. |
| Recorder | FreezeSeconds | 3 (1-30) | How long a stop counts as a freeze. |

## Game methods it patches

| Method | Kind | Why |
|---|---|---|
| `Netcode.Transports.Facepunch.FacepunchTransport.StartClient` / `.StartServer` | prefix | Set Steam's connection wait (guest: WaitForHostSeconds; host: WaitForGuestSeconds). |
| `Unity.Netcode.Transports.UTP.UnityTransport.StartClient` / `.StartServer` | prefix | Set the LAN connection wait. |
| `UnityTransport.CreateDriver` | postfix | LAN clock moves at most 1 s per frame, so a game's own freeze isn't counted as silence. |
| `FacepunchTransport.Steamworks.ISocketManager.OnDisconnected` (explicit interface method) | prefix | Note guests Steam dropped for silence, for the log. |
| `Unity.Netcode.NetworkConnectionManager.HandleNetworkEvent` (internal) | prefix | Time the last message received (per guest on the host); log a guest leaving; let go of the full freeze when the host speaks again. |
| `GameNetcodeStuff.PlayerControllerB.Update` | prefix | Full freeze: skipped for the held local player only. |
| `PlayerControllerB.AllowPlayerDeath` | postfix | Full freeze: false for the held local player. |
| `PlayerControllerB.DamagePlayer` / `.KillPlayer` | prefix | Full freeze: do nothing for the held local player. |
| `PlayerControllerB.Jump_performed`, `Crouch_performed`, `Interact_performed`, `ActivateItem_performed`, `Discard_performed`, `ItemSecondaryUse_performed`, `ItemTertiaryUse_performed`, `QEItemInteract_performed`, `ScrollMouse_performed`, `UseUtilitySlot_performed`, `InspectItem_performed`, `Emote1_performed`, `Emote2_performed` | prefix | Full freeze: do nothing for the held local player. |

All the full-freeze patches check one flag and do nothing unless that guest is held, so with `FullFreeze` off they change nothing.

Pop-ups use the game's own `HUDManager.DisplayTip` (red warning look). LobbyCompatibility: listed as client-side (it changes nothing in the game, only how long each side waits).

## Source files

`Plugin.cs` (settings), `Connection.cs` (connection waits, message timing), `Watch.cs` (pop-ups, memory, clean-up), `Freeze.cs` (the full freeze), `MathQuiz.cs` (the problems and their panel), `Recorder.cs` (watchdog thread, log tail, free memory), `LethalConfigSupport.cs`, `LobbyCompat.cs`. `SelfTest/SelfTest.cs` is the game test, Debug builds only (`tools/package_release.py` refuses a release DLL with test code).

## How it was tested

See `TESTING.md`. Two game copies over LAN on one PC (Modpack Builder's `lan.py`, Core essentials + Blame Finder), the host stopping its own main thread for 40 s (`--hostlifeline-test --hl-freeze=40`):
- With the mod: the guest stayed connected, saw "host not responding" 5 times and "host is back" once; the host's recorder wrote the freeze. All checks passed.
- Control, the wait left at the game's own 30 s: the guest was dropped ("The server host disconnected"), as in a real game.

Not tested yet: the Steam path with two real players (Steam allows one copy per PC), and a real out-of-memory freeze. 0.2.1's math problems and full freeze were run in game on 2026-12-12 (two copies over LAN, `--hl-waiting --hl-freeze=40`): the guest saw 4 problems and answered 3, was held still (0.000 m in 5 s), took no damage (1 hit blocked), couldn't die while held and could again after, and was let go when the host came back; every check passed on both sides (see `TESTING.md`). The problem maker was checked on its own (0.2.1: 200,000 problems from fixed seeds: every answer a whole number 0-999, every division whole, each kind about a third, all 27 powers seen, no repeats); the Debug game test also checks 10,000 problems at start-up (`math_answers_whole_0_999`).
