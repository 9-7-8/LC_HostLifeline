# Host Lifeline: every test run

Game v81, Debug build, two game copies over LAN on one PC (Modpack Builder's lan.py: Core essentials + Blame Finder), Experimentation.

| Date | Run | What | Result | Errors from Host Lifeline |
|---|---|---|---|---|
| 2026-12-12 | LAN 1 | host stops its main thread for 40 s (--hl-freeze=40) | host 5 of 5, guest 5 of 5: guest stayed connected (40.2 s silence), 5 "host not responding" + 1 "host is back" pop-ups, freeze recorded | none |
| 2026-12-12 | LAN control | same, StayConnectedSeconds 10 (so the game's own 30 s wait stays) | guest dropped at about 30 s ("The server host disconnected"): the test can fail | none |
| 2026-12-12 | LAN 2 (final build) | 40 s freeze + low-memory line raised (--hl-lowmem) | host 7 of 7, guest 7 of 7, incl. low-memory pop-up and memory freed in orbit; start-up loading no longer recorded | none |
| 2026-12-12 | LAN 3 (0.2.1) | 40 s freeze, guest with MathProblems and FullFreeze on (--hl-waiting) | host and guest: every check passed (17 kinds): 4 math problems shown, 3 answered; held still 0.000 m in 5 s; health 100 -> 100 with 1 hit blocked; no death while held, allowed after; let go when the host came back; 10,000 problems all whole 0-999 (biggest 729). 3 scrap-count differences, the same as LAN 1 and 2 (the test's own item); Blame Finder: nothing in Host Lifeline |

Not tested: the Steam path with two real players; a real out-of-memory freeze.
