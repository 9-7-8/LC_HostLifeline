# Host Lifeline: every test run

Game v81, Debug build, two game copies over LAN on one PC (Modpack Builder's lan.py: Core essentials + Blame Finder), Experimentation.

| Date | Run | What | Result | Errors from Host Lifeline |
|---|---|---|---|---|
| 2026-12-12 | LAN 1 | host stops its main thread for 40 s (--hl-freeze=40) | host 5 of 5, guest 5 of 5: guest stayed connected (40.2 s silence), 5 "host not responding" + 1 "host is back" pop-ups, freeze recorded | none |
| 2026-12-12 | LAN control | same, StayConnectedSeconds 10 (so the game's own 30 s wait stays) | guest dropped at about 30 s ("The server host disconnected"): the test can fail | none |
| 2026-12-12 | LAN 2 (final build) | 40 s freeze + low-memory line raised (--hl-lowmem) | host 7 of 7, guest 7 of 7, incl. low-memory pop-up and memory freed in orbit; start-up loading no longer recorded | none |

Not tested: the Steam path with two real players; a real out-of-memory freeze.
