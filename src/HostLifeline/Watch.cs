using System;
using System.Collections;
using Unity.Netcode;
using UnityEngine;

namespace HostLifelineMod
{
    /// <summary>Runs every frame: beats for the recorder, tells a guest when the host has gone silent (and when it's back),
    /// warns when free memory is low, frees unused memory once per orbit while it's low, and tells you after your own game
    /// froze for a long time. Every pop-up is the game's own tip (HUDManager.DisplayTip), in its red warning look.</summary>
    internal sealed class Watch : MonoBehaviour
    {
        const float RepeatSeconds = 8f, MemoryEverySeconds = 5f, MemoryWarnGap = 300f, OwnFreezeTipSeconds = 10f, DoingEverySeconds = 1f;
        /// <summary>The main menu must have been up this long before a stop counts as a freeze (start-up loading isn't one).</summary>
        const float ArmAfterMenuSeconds = 5f;
        /// <summary>A frame longer than this means our own game was stopped, so silence during it isn't the host's.</summary>
        const float OwnStopSeconds = 1f;
        /// <summary>While the ship lands the host builds the moon and may go quiet: the warning waits this many times longer.</summary>
        const float LandingWaitFactor = 3f;
        /// <summary>The host counts as back once a message is this fresh.</summary>
        const float HeardAgainSeconds = 1f;
        internal static Watch Instance;
        bool hostSilent;
        float silentRepeatAt, memoryAt, doingAt, memoryWarnAt = -999f;
        bool freedThisOrbit;
        float menuSeen = -1f;
        internal int FreeMB = -1;
        internal int HostSilentTips, HostBackTips, MemoryTips, OwnFreezeTips, Frees;
        internal float LongestSilence;

        MathQuiz quiz;

        void Awake()
        {
            Instance = this;
            quiz = gameObject.AddComponent<MathQuiz>();
        }

        void Update()
        {
            Recorder.Beat();
            if (!Plugin.On)
            {
                Waiting(false);
                return;
            }
            float now = Time.realtimeSinceStartup, dt = Time.unscaledDeltaTime;
            var nm = NetworkManager.Singleton;
            var sor = StartOfRound.Instance;
            Recorder.Hosting = nm != null && nm.IsServer;
            // once a second, not every frame: it's only read when a freeze is written
            if (now >= doingAt) { doingAt = now + DoingEverySeconds; Recorder.Doing = Doing(sor); }
            if (!Recorder.Armed && GameNetworkManager.Instance != null)
            {
                if (menuSeen < 0f) menuSeen = now;
                else if (now - menuSeen > ArmAfterMenuSeconds) Recorder.Armed = true;
            }
            try
            {
                if (Recorder.Armed && dt > Plugin.FreezeSeconds.Value) OwnFreeze(dt);
                // our own game was stopped: it heard nothing because it wasn't listening, not because the host went quiet
                if (dt > OwnStopSeconds) Connection.OwnFreeze(dt);
                Guest(nm, sor, now);
                if (now >= memoryAt) { memoryAt = now + MemoryEverySeconds; Memory(sor); }
                if (sor != null && !sor.inShipPhase) freedThisOrbit = false;
            }
            catch (Exception e) { Plugin.Log.LogError("Host Lifeline: " + e); }
        }

        static string Doing(StartOfRound sor)
        {
            if (sor == null) return "in the menus";
            var p = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            string where = sor.inShipPhase ? "in orbit" : sor.shipHasLanded ? $"landed on {sor.currentLevel?.PlanetName}" : sor.shipIsLeaving ? "taking off" : "landing";
            string held = p != null && p.currentlyHeldObjectServer != null ? $", holding {p.currentlyHeldObjectServer.itemProperties?.itemName}" : "";
            string dead = p != null && p.isPlayerDead ? ", dead" : "";
            return where + held + dead;
        }

        /// <summary>A guest: the host sends at least one message a second, so silence longer than WarnAfterSeconds means its
        /// game has stopped. While the ship lands the host builds the moon and may go quiet for a while, so that wait is
        /// three times as long. While it's silent: the warning pop-ups (HostNotRespondingWarning), the math problems
        /// (MathProblems) and the full freeze (FreezeGuests), each if its setting is on.</summary>
        void Guest(NetworkManager nm, StartOfRound sor, float now)
        {
            bool any = Plugin.HostWarning.Value || Plugin.MathProblems.Value || Plugin.FreezeGuests.Value;
            if (!any || nm == null || !nm.IsClient || nm.IsServer || !nm.IsConnectedClient || HUDManager.Instance == null || sor == null)
            {
                hostSilent = false;
                Waiting(false);
                return;
            }
            float silence = now - Connection.LastHeard;
            LongestSilence = Mathf.Max(LongestSilence, silence);
            bool landing = !sor.inShipPhase && !sor.shipHasLanded;
            float warn = Plugin.WarnAfterSeconds.Value * (landing ? LandingWaitFactor : 1f);
            if (silence > warn)
            {
                if (!hostSilent || now >= silentRepeatAt)
                {
                    hostSilent = true;
                    silentRepeatAt = now + RepeatSeconds;
                    if (Plugin.HostWarning.Value)
                    {
                        HostSilentTips++;
                        Tip("HOST NOT RESPONDING", $"The host's game has stopped for {silence:0} s. Hang on, don't leave: you stay connected for up to {Plugin.WaitForHostSeconds.Value} s.");
                    }
                    Plugin.Log.LogWarning($"The host has sent nothing for {silence:0.0} s");
                }
                Waiting(true);
            }
            else if (hostSilent && silence < HeardAgainSeconds)
            {
                hostSilent = false;
                if (Plugin.HostWarning.Value)
                {
                    HostBackTips++;
                    Tip("HOST IS BACK", "The host's game is running again.", false);
                }
                Plugin.Log.LogInfo("The host is sending again");
                Waiting(false);
            }
        }

        /// <summary>The host is silent (or not any more): the full freeze and the math problems follow, each if its setting is
        /// on. The freeze also lets go by itself the moment the host's first message arrives (Connection.Heard).</summary>
        void Waiting(bool on)
        {
            if (on && Plugin.FreezeGuests.Value) Freeze.Engage();
            else if (Freeze.Active) Freeze.Release(on ? "the setting was turned off" : "the host is back or you left");
            if (quiz != null) quiz.Waiting = on && Plugin.MathProblems.Value;
        }

        void Memory(StartOfRound sor)
        {
            FreeMB = Recorder.FreeMB();
            if (FreeMB < 0 || FreeMB >= Plugin.LowMemoryMB.Value) return;
            float now = Time.realtimeSinceStartup;
            bool inGame = HUDManager.Instance != null && sor != null && GameNetworkManager.Instance?.localPlayerController != null;
            if (Plugin.MemoryWarning.Value && inGame && now >= memoryWarnAt)
            {
                memoryWarnAt = now + MemoryWarnGap;
                MemoryTips++;
                Tip("LOW MEMORY", $"Only {FreeMB} MB of memory free. The game may freeze. Close other programs, like a web browser.");
                Plugin.Log.LogWarning($"Low memory: {FreeMB} MB free");
            }
            if (Plugin.FreeInOrbit.Value && sor != null && sor.inShipPhase && !freedThisOrbit)
            {
                freedThisOrbit = true;
                StartCoroutine(Free());
            }
        }

        IEnumerator Free()
        {
            int before = Recorder.FreeMB();
            var t = Time.realtimeSinceStartup;
            yield return Resources.UnloadUnusedAssets();
            GC.Collect();
            Frees++;
            Plugin.Log.LogInfo($"Freed unused memory in orbit: {before} -> {Recorder.FreeMB()} MB free ({(Time.realtimeSinceStartup - t) * 1000f:0} ms)");
        }

        /// <summary>Our own game just ran again after a long stop. Always logged; a pop-up only when it was long (loading a
        /// moon can stop a slow computer for a few seconds, and that needs no pop-up).</summary>
        void OwnFreeze(float seconds)
        {
            int mb = Recorder.FreeMB();
            Plugin.Log.LogWarning($"Your game was stopped for {seconds:0.0} s (free memory now {mb} MB); see {Recorder.File}");
            if (seconds < OwnFreezeTipSeconds || HUDManager.Instance == null || StartOfRound.Instance == null) return;
            OwnFreezeTips++;
            Tip("YOUR GAME FROZE", $"for {seconds:0} s, with {mb} MB of memory free." + (mb >= 0 && mb < Plugin.LowMemoryMB.Value ? " Close other programs, like a web browser." : ""));
        }

        internal static void Tip(string header, string body, bool warning = true)
        {
            try { HUDManager.Instance?.DisplayTip(header, body, warning); }
            catch (Exception e) { Plugin.Log.LogWarning("Couldn't show a pop-up: " + e.Message); }
        }
    }
}
