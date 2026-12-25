using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace HostLifelineMod
{
    /// <summary>The full freeze (setting FreezeGuests, off by default). While the host's game is stopped, a guest's own game
    /// keeps running: their player can walk, fall and get hurt by their own side of monsters and traps, although nothing
    /// they do reaches the host. So while the host is silent, on this guest only:
    /// - their player stands still: PlayerControllerB.Update (movement, gravity, look, sinking, drowning) is skipped for the
    ///   local player, and the input callbacks that use or drop items, jump, crouch or emote do nothing (the menu still opens,
    ///   so leaving still works);
    /// - nothing can hurt them: AllowPlayerDeath answers false for the local player, and DamagePlayer / KillPlayer do nothing
    ///   for the local player (fall damage, monsters, mines, turrets, spikes and modded damage all go through these);
    /// - their side of monsters and traps stands still: every EnemyAI, Turret and SpikeRoofTrap behaviour is switched off and
    ///   every enemy's NavMeshAgent stopped.
    /// Nothing is changed that the host knows about (no position, health or state is set), so there's nothing to resync. It
    /// lets go the moment the first message from the host arrives (Connection.Heard, before that message is handled), so
    /// whatever the host sends next lands on a normal game; also when the guest leaves or the setting is turned off.</summary>
    internal static class Freeze
    {
        internal static bool Active;
        static PlayerControllerB player;
        static readonly List<Behaviour> paused = new List<Behaviour>();
        static readonly List<NavMeshAgent> stopped = new List<NavMeshAgent>();
        static float since;
        internal static int Times, Blocked, BlockedInputs;

        static readonly string[] Inputs =
        {
            "Jump_performed", "Crouch_performed", "Interact_performed", "ActivateItem_performed", "Discard_performed",
            "ItemSecondaryUse_performed", "ItemTertiaryUse_performed", "QEItemInteract_performed", "ScrollMouse_performed",
            "UseUtilitySlot_performed", "InspectItem_performed", "Emote1_performed", "Emote2_performed",
        };

        internal static void Patch(Harmony harmony)
        {
            var t = typeof(PlayerControllerB);
            void Add(string method, string patch, bool postfix = false)
            {
                try
                {
                    var target = AccessTools.Method(t, method);
                    if (target == null) { Plugin.Log.LogWarning($"Full freeze: PlayerControllerB.{method} not found; left alone"); return; }
                    var hm = new HarmonyMethod(AccessTools.Method(typeof(Freeze), patch));
                    if (postfix) harmony.Patch(target, postfix: hm); else harmony.Patch(target, prefix: hm);
                }
                catch (Exception e) { Plugin.Log.LogWarning($"Full freeze: couldn't patch PlayerControllerB.{method}: {e.Message}"); }
            }
            Add("Update", nameof(SkipUpdate));
            Add("AllowPlayerDeath", nameof(NoDeath), postfix: true);
            Add("DamagePlayer", nameof(NoDamage));
            Add("KillPlayer", nameof(NoDamage));
            foreach (var m in Inputs) Add(m, nameof(NoInput));
        }

        static bool Holds(PlayerControllerB p) => Active && p != null && p == player;

        static bool SkipUpdate(PlayerControllerB __instance) => !Holds(__instance);

        static void NoDeath(PlayerControllerB __instance, ref bool __result)
        {
            if (__result && Holds(__instance)) __result = false;
        }

        static bool NoDamage(PlayerControllerB __instance)
        {
            if (!Holds(__instance)) return true;
            Blocked++;
            return false;
        }

        static bool NoInput(PlayerControllerB __instance)
        {
            if (!Holds(__instance)) return true;
            BlockedInputs++;
            return false;
        }

        /// <summary>A guest whose host has gone silent: hold this game still.</summary>
        internal static void Engage()
        {
            if (Active) return;
            try
            {
                var p = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
                // only a living player in control is held; a dead one is spectating and can't be hurt
                player = p != null && p.isPlayerControlled && !p.isPlayerDead && !p.isCameraDisabled ? p : null;
                Active = true;
                since = Time.realtimeSinceStartup;
                Times++;
                foreach (var e in UnityEngine.Object.FindObjectsOfType<EnemyAI>())
                {
                    Pause(e);
                    try
                    {
                        var a = e.agent;
                        if (a != null && a.enabled && a.isOnNavMesh && !a.isStopped) { a.isStopped = true; stopped.Add(a); }
                    }
                    catch (Exception) { /* an agent that went away mid-loop: nothing to stop */ }
                }
                foreach (var b in UnityEngine.Object.FindObjectsOfType<Turret>()) Pause(b);
                foreach (var b in UnityEngine.Object.FindObjectsOfType<SpikeRoofTrap>()) Pause(b);
                Plugin.Log.LogInfo($"Full freeze on: {(player != null ? "your player is held" : "your player isn't held (dead or not in control)")}, {paused.Count} monsters and traps paused");
            }
            catch (Exception e) { Plugin.Log.LogError("Full freeze couldn't start: " + e); Release("an error"); }
        }

        static void Pause(Behaviour b)
        {
            if (b == null || !b.enabled) return;
            b.enabled = false;
            paused.Add(b);
        }

        /// <summary>Lets everything go again. Safe to call any time, from anywhere (also from inside the network update).</summary>
        internal static void Release(string why)
        {
            if (!Active) return;
            Active = false;
            player = null;
            int back = 0;
            foreach (var b in paused)
            {
                try { if (b != null) { b.enabled = true; back++; } }
                catch (Exception) { /* one broken monster must not keep the rest paused */ }
            }
            foreach (var a in stopped)
            {
                try { if (a != null && a.enabled && a.isOnNavMesh) a.isStopped = false; }
                catch (Exception) { /* an agent that left the navmesh while held: nothing to start again */ }
            }
            paused.Clear();
            stopped.Clear();
            Plugin.Log.LogInfo($"Full freeze off ({why}) after {Time.realtimeSinceStartup - since:0.0} s: {back} monsters and traps running again; {Blocked} damage or deaths and {BlockedInputs} inputs held back so far");
        }
    }
}
