# Host Lifeline

A Lethal Company (v81) mod that keeps the lobby together when the host's game freezes for a while: out of memory, a long load,
a slow disk. Without it, a host whose game stops for more than 10 seconds over Steam (30 over LAN) drops every guest at once
with "The server host disconnected".

## What you get

- **Guests wait for a frozen host.** Your game waits 60 seconds for a silent host (your choice, up to 5 minutes), so a
  frozen host comes back to the same lobby.
- **Crashed guests leave quickly.** The host still lets go of a silent guest after 10 seconds (your choice), so they can
  rejoin. The host's own freezes don't count against guests.
- **Guests see what is happening.** After 5 seconds of silence a guest gets the red tip "HOST NOT RESPONDING", and "HOST IS
  BACK" when the host's game runs again.
- **Low-memory warning.** Below 1500 MB of free memory you get the tip "LOW MEMORY", and the mod frees unused memory once
  per orbit.
- **Freeze recorder.** Every freeze of 3 seconds or more is written to `BepInEx/HostLifeline-freezes.txt`: when, how long,
  free memory, what the game was doing and the last log lines before it.
- **Math problems while waiting** (optional, off by default). Guests get a math problem on screen while the host is silent,
  then its answer.
- **Full freeze while waiting** (optional, off by default). While the host is silent, a guest's player stands still, cannot
  be hurt or die, and the monsters and traps on their screen stop. It lets go the moment the host is back.

## What it needs

- Lethal Company v81 and BepInEx 5.
- **Install it on every player.** Each player's game decides how long it waits, so a player without it waits the game's
  own time.
- Works over Steam and LAN. Optional: LethalConfig (settings in game), LobbyCompatibility (listed as client-side).

## Settings

In `BepInEx/config/nine78.hostlifeline.cfg`, or in game with LethalConfig. The ones that matter most:

| Setting | Default | What it does |
|---|---|---|
| `Connection/WaitForHostSeconds` | 60 | As a guest: how long you wait for a silent host (10 to 300). Counts from the next join |
| `Connection/WaitForGuestSeconds` | 10 | As the host: how long a silent guest stays in the lobby (5 to 300). Counts from the next time you host |
| `Warnings/WarnAfterSeconds` | 5 | Host silence before the tip |
| `Warnings/LowMemoryMB` | 1500 | Free memory below which it warns |
| `WhileHostIsFrozen/MathProblems` | off | Math problems for guests while the host is silent |
| `WhileHostIsFrozen/FullFreeze` | off | Hold a guest's player and block all damage while the host is silent |

The full table is in [DEVELOPERS.md](DEVELOPERS.md).

## Install

Download the zip from [Releases](https://github.com/9-7-8/LC_HostLifeline/releases) and import it in your mod manager, or copy
its `BepInEx` folder into the game folder. It is not on Thunderstore.

## Known limits

- It cannot un-freeze a game. When a computer runs out of memory the whole game stops. This mod keeps everyone connected
  until it comes back, tells them what is going on, and leaves a record of the cause.
- While the ship is landing the host builds the moon and may go quiet, so the "not responding" tip waits three times longer
  then.
- Start-up loading is not recorded as a freeze.

## Testing

Pre-release. Tested with two copies of the game over LAN on one computer: the host froze for 40 seconds and the guest stayed
in the lobby (without the longer wait the guest was dropped at about 30 seconds). The math problems and the full freeze were
tested the same way. Not yet played by two people over Steam, and not yet tested with a real out-of-memory freeze. Every run:
[TESTING.md](TESTING.md).

## Licence

GPL-3.0, see [LICENSE](LICENSE).

For developers (how it works, every patched game method, building): [DEVELOPERS.md](DEVELOPERS.md).
