# Changelog

## 0.2.1
- Math problems: every answer is now a whole number of at most three digits (999 or less). Powers only go as high as that allows (2^9, 3^6, 4^4, 5^4, 6^3, 7^3, 8^3, 9^3; before, up to 9^9). Multiplication and division were already within it. The three kinds still come equally often.

## 0.2.0
- Math problems while waiting (setting `MathProblems`, off by default): while the host's game is stopped, guests get a math problem on screen (single-digit multiplication, a single digit to a single-digit power, or whole-number division of a one- to three-digit number), 30 s each (`MathSeconds`), then the answer.
- Full freeze while waiting (setting `FullFreeze`, off by default): while the host's game is stopped, a guest's player holds still, can't be hurt or killed, and that guest's side of the monsters and traps stops. It lets go as soon as the host sends again; nothing the host knows about is changed.

## 0.1.0
- First version: a longer connection wait (60 s, Steam and LAN) so a frozen host no longer drops the lobby; a "host not responding" / "host is back" pop-up for guests; a low-memory warning and freeing unused memory in orbit; a freeze recorder (BepInEx/HostLifeline-freezes.txt).
