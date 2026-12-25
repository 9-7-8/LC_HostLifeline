using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace HostLifelineMod
{
    /// <summary>Host Lifeline: keeps the lobby together when a player's game, above all the host's, stops for a while (out of
    /// memory, a long load). Everyone stays connected longer, friends see a warning while the host is silent, the host is
    /// warned when memory runs low, unused memory is freed in orbit, and every freeze is written down. Install on every player.</summary>
    [BepInPlugin(Guid, Name, Version)]
    [BepInDependency(LethalConfigSupport.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(LobbyCompat.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "nine78.hostlifeline", Name = "Host Lifeline", Version = "0.2.5";
        internal const string Description = "Keeps the lobby together when the host's game freezes for a while: everyone stays connected longer, friends see a warning, the host gets a low-memory warning, and freezes are recorded.";
        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled, HostWarning, MemoryWarning, FreeInOrbit, Record, MathProblems, FreezeGuests;
        internal static ConfigEntry<int> WaitForHostSeconds, WaitForGuestSeconds, LowMemoryMB;
        internal static ConfigEntry<float> WarnAfterSeconds, FreezeSeconds, MathSeconds;

        internal static bool On => Enabled == null || Enabled.Value;

        /// <summary>MathSeconds' default in the first versions that had it.</summary>
        const float OldMathSeconds = 30f;

        void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Enabled", true,
                "The mod's main switch.");
            WaitForHostSeconds = Config.Bind("Connection", "WaitForHostSeconds", 60, new ConfigDescription(
                "When you're a guest: how long your game stays connected while the host's game says nothing, in seconds. The game's own wait is 10 s over Steam and 30 s over LAN, so a host whose game freezes longer than that drops the whole lobby. Takes effect at the next join.",
                new AcceptableValueRange<int>(10, 300)));
            WaitForGuestSeconds = Config.Bind("Connection", "WaitForGuestSeconds", 10, new ConfigDescription(
                "When you're the host: how long a guest whose game says nothing stays in the lobby, in seconds. 10 is the game's own wait over Steam, so a guest whose game crashed leaves the lobby quickly. Only time your own game is running counts, so your own freezes don't drop anyone. Takes effect at the next host.",
                new AcceptableValueRange<int>(5, 300)));
            HostWarning = Config.Bind("Warnings", "HostNotRespondingWarning", true,
                "When you're a guest and the host's game goes silent, show a warning pop-up (the game's own red tip) saying the host is having trouble and to hang on, and another when the host is back.");
            WarnAfterSeconds = Config.Bind("Warnings", "WarnAfterSeconds", 5f, new ConfigDescription(
                "How long the host must be silent before guests see the warning, in seconds. The host sends something at least once a second, so a few seconds of silence means its game has stopped.",
                new AcceptableValueRange<float>(2f, 30f)));
            MathProblems = Config.Bind("WhileHostIsFrozen", "MathProblems", false,
                "When you're a guest and the host's game has stopped (after WarnAfterSeconds of silence), show math problems at the top of the screen to pass the time: single-digit multiplication, a single digit to a single-digit power, or division that comes out whole (a one- to three-digit number divided by 2-12). Every answer is a whole number of at most three digits (999 or less). Each shows for MathSeconds, then its answer. They stop when the host is back.");
            MathSeconds = Config.Bind("WhileHostIsFrozen", "MathSeconds", 5f, new ConfigDescription(
                "How long each math problem shows before its answer, in seconds.", new AcceptableValueRange<float>(5f, 120f)));
            // 30 s was the default once. A cfg still holding it moves to today's default, so old installs get the faster problems.
            if (Mathf.Approximately(MathSeconds.Value, OldMathSeconds)) { MathSeconds.Value = 5f; Logger.LogInfo("MathSeconds was the old default (30 s); now 5 s."); }
            FreezeGuests = Config.Bind("WhileHostIsFrozen", "FullFreeze", false,
                "When you're a guest and the host's game has stopped (after WarnAfterSeconds of silence), freeze your side of the game so nobody can die or get hurt while waiting: your player stands still (no walking, falling, jumping or using items; the menu still opens), no damage or death can happen to you (fall damage, monsters, traps), and your side of the monsters, turrets and spike traps stands still. It lets go the moment the host's game sends again. Nothing the host knows about is changed, so nothing gets out of step.");
            MemoryWarning = Config.Bind("Warnings", "LowMemoryWarning", true,
                "Show a warning pop-up when the computer is low on free memory (RAM). Running out of memory is the most common reason a heavily modded game freezes. Closing other programs (a web browser, for example) helps.");
            LowMemoryMB = Config.Bind("Warnings", "LowMemoryMB", 1500, new ConfigDescription(
                "Free memory, in MB, below which the low-memory warning shows and unused memory is freed in orbit.",
                new AcceptableValueRange<int>(256, 8192)));
            FreeInOrbit = Config.Bind("Memory", "FreeMemoryInOrbit", true,
                "When memory is low and the ship is in orbit, free the game's unused memory once (unloads assets nothing uses any more). It can take a second, which is why it only happens in orbit.");
            Record = Config.Bind("Recorder", "RecordFreezes", true,
                "Write every freeze of your game to BepInEx/HostLifeline-freezes.txt: when, how long, free memory, and the last log lines before it, so the cause can be found.");
            FreezeSeconds = Config.Bind("Recorder", "FreezeSeconds", 3f, new ConfigDescription(
                "How long your game must stop before it counts as a freeze, in seconds.", new AcceptableValueRange<float>(1f, 30f)));

            LethalConfigSupport.TryRegister(Config, Description, Logger,
                "General/Enabled", "Warnings/HostNotRespondingWarning", "Warnings/WarnAfterSeconds",
                "WhileHostIsFrozen/MathProblems", "WhileHostIsFrozen/MathSeconds", "WhileHostIsFrozen/FullFreeze", "Warnings/LowMemoryWarning", "Warnings/LowMemoryMB", "Memory/FreeMemoryInOrbit", "Recorder/RecordFreezes", "Recorder/FreezeSeconds");
            LobbyCompat.TryRegister(Logger);

            var harmony = new Harmony(Guid);
            harmony.PatchAll(typeof(Connection));
            Connection.PatchSteamEnd(harmony);
            Freeze.Patch(harmony);
            Recorder.Start();
            var go = new GameObject("HostLifeline") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<Watch>();
#if DEBUG
            SelfTest.Start(go);
#endif
            Logger.LogInfo($"{Name} {Version} loaded");
        }
    }
}
