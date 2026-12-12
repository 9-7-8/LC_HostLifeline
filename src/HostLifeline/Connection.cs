using System;
using HarmonyLib;
using Netcode.Transports.Facepunch;
using Steamworks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace HostLifelineMod
{
    /// <summary>The connection side. A frozen game sends nothing, and the other side gives up after a while: Steam's
    /// networking after 10 s by default (SteamNetworkingUtils.Timeout, "TimeoutConnected"; the game's Facepunch
    /// transport never changes it), Unity's LAN transport after 30 s (UnityTransport.DisconnectTimeoutMS). Both are raised to
    /// StayConnectedSeconds just before this game hosts or joins. And every message that arrives is timed, so a guest knows how
    /// long the host has been silent (the host sends a time sync at least once a second: Netcode's NetworkTimeSystem), and a
    /// guest held by the full freeze (Freeze) lets go as soon as the host speaks again.</summary>
    internal static class Connection
    {
        /// <summary>Time.realtimeSinceStartup of the last message from anyone (a guest only hears the host).</summary>
        internal static float LastHeard;
        internal static int SteamTimeoutSet = -1, LanTimeoutSet = -1;

        static int Ms => Mathf.Clamp(Plugin.StayConnectedSeconds.Value, 10, 300) * 1000;

        static void Steam(string how)
        {
            if (!Plugin.On) return;
            try
            {
                int before = SteamNetworkingUtils.Timeout;
                if (before < Ms) SteamNetworkingUtils.Timeout = Ms;
                SteamTimeoutSet = SteamNetworkingUtils.Timeout;
                Plugin.Log.LogInfo($"Steam connection wait for {how}: {before / 1000} s -> {SteamTimeoutSet / 1000} s");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Couldn't lengthen Steam's connection wait: " + e.Message); }
        }

        static void Lan(UnityTransport t, string how)
        {
            if (!Plugin.On || t == null) return;
            try
            {
                int before = t.DisconnectTimeoutMS;
                if (before < Ms) t.DisconnectTimeoutMS = Ms;
                LanTimeoutSet = t.DisconnectTimeoutMS;
                Plugin.Log.LogInfo($"LAN connection wait for {how}: {before / 1000} s -> {LanTimeoutSet / 1000} s");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Couldn't lengthen the LAN connection wait: " + e.Message); }
        }

        [HarmonyPatch(typeof(FacepunchTransport), nameof(FacepunchTransport.StartClient)), HarmonyPrefix]
        static void SteamJoin() => Steam("joining");

        [HarmonyPatch(typeof(FacepunchTransport), nameof(FacepunchTransport.StartServer)), HarmonyPrefix]
        static void SteamHost() => Steam("hosting");

        [HarmonyPatch(typeof(UnityTransport), nameof(UnityTransport.StartClient)), HarmonyPrefix]
        static void LanJoin(UnityTransport __instance) => Lan(__instance, "joining");

        [HarmonyPatch(typeof(UnityTransport), nameof(UnityTransport.StartServer)), HarmonyPrefix]
        static void LanHost(UnityTransport __instance) => Lan(__instance, "hosting");

        [HarmonyPatch(typeof(NetworkConnectionManager), "HandleNetworkEvent"), HarmonyPrefix]
        static void Heard(NetworkEvent networkEvent)
        {
            if (networkEvent == NetworkEvent.Data || networkEvent == NetworkEvent.Connect)
            {
                LastHeard = Time.realtimeSinceStartup;
                // a held guest lets go before the host's first message is handled, so it lands on a normal game
                if (Freeze.Active) Freeze.Release("the host is sending again");
            }
            else if (networkEvent == NetworkEvent.Disconnect && Freeze.Active) Freeze.Release("disconnected");
        }
    }
}
