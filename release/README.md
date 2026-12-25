# Host Lifeline

**Stop losing the whole lobby when the host's game hitches.**

You're deep in a run, the host picks something up, their game freezes for fifteen seconds, and everyone gets kicked back to the main menu with "The server host disconnected." The ship, the scrap, the run: gone. In a heavy modpack, on a computer short on memory, it can happen a few times a night.

Host Lifeline keeps everyone together:

- **Nobody gets kicked for a freeze.** The game normally gives up on a silent host after 10 seconds over Steam (30 over LAN). Host Lifeline waits 60 seconds (your choice, up to 5 minutes), so a frozen host comes back to the same lobby.
- **Crashed friends don't linger.** The host still lets go of a guest whose game crashed after 10 seconds (your choice), so they vanish from the lobby quickly and can rejoin. The host's own freezes don't count.
- **Friends know what's happening.** When the host's game stops, guests see a red pop-up: *HOST NOT RESPONDING, hang on, don't leave*. When it runs again: *HOST IS BACK*.
- **A warning before it happens.** Low on memory, the most common cause of freezes in big modpacks? You get a pop-up telling you to close other programs, and the mod frees unused memory while the ship is in orbit.
- **Something to do while you wait (optional).** Turn on `MathProblems` and guests get a math problem on screen while the host is frozen: times tables, powers, clean division. Five seconds to solve it (your choice), then the answer.
- **Nobody dies while the host is frozen (optional).** Turn on `FullFreeze` and a guest's side of the game holds still while the host is frozen: you can't move or fall, nothing can hurt you, and the monsters and traps on your screen stop. It lets go the moment the host is back, and nothing gets out of step.
- **Find the cause.** Every freeze is written to `BepInEx/HostLifeline-freezes.txt`: when, how long, free memory, and what the game was doing.

**Everyone in the lobby should install it**: each player's game decides how long it waits.

Needs Lethal Company v81 and BepInEx 5. All settings are in the BepInEx config file and in **LethalConfig**. Pop-ups use the game's own tips.

It cannot un-freeze a game: it keeps everyone connected until the host's game comes back, and leaves a record of the cause.

## Testing

Tested with two copies of the game over LAN: the host froze for 40 seconds and the guest stayed in the lobby (without the mod, the guest was kicked at 30 seconds). The math problems and the full freeze were tested the same way: the guest got the problems, was held still and couldn't be hurt until the host came back. Not yet played by two people over Steam. Not yet tested with a real out-of-memory freeze.

For developers: [developer notes](https://github.com/9-7-8/LC_HostLifeline/blob/HEAD/DEVELOPERS.md). Licence: [GPL-3.0](https://github.com/9-7-8/LC_HostLifeline/blob/HEAD/LICENSE).
