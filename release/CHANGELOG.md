# Changelog

## 0.2.5
- Code clean-up; no change in behaviour.

## 0.2.4
- Lighter while nothing is wrong: the freeze recorder no longer builds a line of text every frame and for every log line the game writes. It keeps what it needs and writes the text only when a freeze is recorded. The freeze file reads the same; "what the game was doing" can be up to a second old.

## 0.2.3
- Math problems come faster: a new problem every 5 s instead of 30 s (`MathSeconds` default 5), and its answer shows for 2 s instead of 6. A config still holding the old default of 30 moves to 5 by itself once.

## 0.2.2
- A guest whose game crashed now leaves the lobby after about 10 s instead of a minute. The one connection wait is split in two: `WaitForHostSeconds` (60 s, how long a guest waits for a silent host) and `WaitForGuestSeconds` (10 s, the game's own Steam wait: how long the host keeps a silent guest). New keys, so existing cfg files get these defaults; the old `StayConnectedSeconds` is no longer used.
- The host's own freezes don't count toward a guest's wait (over Steam, Steam's own thread keeps hearing the guests; over LAN, the transport's clock now moves at most 1 s per frame).
- The host's log names each guest dropped for silence ("Dropped silent guest ...").

## 0.2.1
- Math problems: every answer is now a whole number of at most three digits (999 or less). Powers only go as high as that allows (2^9, 3^6, 4^4, 5^4, 6^3, 7^3, 8^3, 9^3; before, up to 9^9). Multiplication and division were already within it. The three kinds still come equally often.

## 0.2.0
- Math problems while waiting (setting `MathProblems`, off by default): while the host's game is stopped, guests get a math problem on screen (single-digit multiplication, a single digit to a single-digit power, or whole-number division of a one- to three-digit number), 30 s each (`MathSeconds`), then the answer.
- Full freeze while waiting (setting `FullFreeze`, off by default): while the host's game is stopped, a guest's player holds still, can't be hurt or killed, and that guest's side of the monsters and traps stops. It lets go as soon as the host sends again; nothing the host knows about is changed.

## 0.1.0
- First version: a longer connection wait (60 s, Steam and LAN) so a frozen host no longer drops the lobby; a "host not responding" / "host is back" pop-up for guests; a low-memory warning and freeing unused memory in orbit; a freeze recorder (BepInEx/HostLifeline-freezes.txt).
