using System;
using System.Collections.Generic;
using HarmonyLib;
using Netcode.Transports.Facepunch;
using Steamworks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using NetworkDriver = Unity.Networking.Transport.NetworkDriver;
using UnityEngine;

namespace HostLifelineMod
{
    /// <summary>The connection side. A frozen or crashed game sends nothing, and the other side gives up after a while: Steam's
    /// networking after 10 s by default (SteamNetworkingUtils.Timeout, "TimeoutConnected"; the game's Facepunch transport never
    /// changes it), Unity's LAN transport after 30 s (UnityTransport.DisconnectTimeoutMS). Just before this game joins, the wait
    /// is raised to WaitForHostSeconds (a guest waits out a frozen host); just before it hosts, it is set to WaitForGuestSeconds
    /// (a crashed guest leaves the lobby quickly). Steam's value is one for the whole game, but a host's game only holds
    /// connections to guests and a guest's only the one to the host, so each role gets its own wait without anything more.
    /// The drop itself is the transport's own timeout, so it goes through the game's own disconnect path.
    /// The wait counts only while the host's game runs: Steam's keep-alives run on Steam's own thread, and the LAN transport's
    /// clock is held to at most 1 s per frame (NetworkDriver maxFrameTimeMS), so a host freeze doesn't drop its guests.
    /// And every message that arrives is timed, so a guest knows how long the host has been silent (the host sends a time sync
    /// at least once a second: Netcode's NetworkTimeSystem), and a guest held by the full freeze (Freeze) lets go as soon as
    /// the host speaks again.</summary>
    internal static class Connection
    {
        /// <summary>Time.realtimeSinceStartup of the last message from anyone (a guest only hears the host).</summary>
        internal static float LastHeard;
        internal static int SteamTimeoutSet = -1, LanTimeoutSet = -1;
        internal static int GuestsDropped;
        /// <summary>A host: when each guest (by transport id) was last heard from.</summary>
        static readonly Dictionary<ulong, float> heardFrom = new Dictionary<ulong, float>();
        /// <summary>A host over Steam: guests whose connection Steam ended because it heard nothing for the wait.</summary>
        static readonly HashSet<ulong> steamTimedOut = new HashSet<ulong>();

        const int MsPerSecond = 1000;
        /// <summary>The LAN transport's clock moves at most this far per frame (see <see cref="LanClock"/>).</summary>
        const int LanMaxFrameMs = 1000;
        /// <summary>Over LAN the transport doesn't say why a guest went: silent for this share of the wait counts as dropped.</summary>
        const float LanSilentShare = 0.8f;

        static int HostMs => Mathf.Clamp(Plugin.WaitForHostSeconds.Value, 10, 300) * MsPerSecond;
        static int GuestMs => Mathf.Clamp(Plugin.WaitForGuestSeconds.Value, 5, 300) * MsPerSecond;

        static void Steam(bool hosting)
        {
            if (!Plugin.On) return;
            try
            {
                int before = SteamNetworkingUtils.Timeout;
                // set exactly when hosting (it may have been raised by an earlier join in this session); only raised when joining
                if (hosting) SteamNetworkingUtils.Timeout = GuestMs;
                else if (before < HostMs) SteamNetworkingUtils.Timeout = HostMs;
                SteamTimeoutSet = SteamNetworkingUtils.Timeout;
                Plugin.Log.LogInfo($"Steam connection wait for {(hosting ? "hosting (silent guests)" : "joining (a silent host)")}: {before / MsPerSecond} s -> {SteamTimeoutSet / MsPerSecond} s");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Couldn't set Steam's connection wait: " + e.Message); }
        }

        static void Lan(UnityTransport t, bool hosting)
        {
            if (!Plugin.On || t == null) return;
            try
            {
                int before = t.DisconnectTimeoutMS;
                if (hosting) t.DisconnectTimeoutMS = GuestMs;
                else if (before < HostMs) t.DisconnectTimeoutMS = HostMs;
                LanTimeoutSet = t.DisconnectTimeoutMS;
                Plugin.Log.LogInfo($"LAN connection wait for {(hosting ? "hosting (silent guests)" : "joining (a silent host)")}: {before / MsPerSecond} s -> {LanTimeoutSet / MsPerSecond} s");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Couldn't set the LAN connection wait: " + e.Message); }
        }

        // The four Start patches: the wait has to be in place before the transport opens its connection.
        [HarmonyPatch(typeof(FacepunchTransport), nameof(FacepunchTransport.StartClient)), HarmonyPrefix]
        static void SteamJoin() => Steam(false);

        [HarmonyPatch(typeof(FacepunchTransport), nameof(FacepunchTransport.StartServer)), HarmonyPrefix]
        static void SteamHost() => Steam(true);

        [HarmonyPatch(typeof(UnityTransport), nameof(UnityTransport.StartClient)), HarmonyPrefix]
        static void LanJoin(UnityTransport __instance) => Lan(__instance, false);

        [HarmonyPatch(typeof(UnityTransport), nameof(UnityTransport.StartServer)), HarmonyPrefix]
        static void LanHost(UnityTransport __instance) => Lan(__instance, true);

        /// <summary>The LAN transport checks its timeouts before it reads what arrived, by its own clock. Holding that clock to
        /// at most 1 s per frame means a frozen game's own freeze never counts as the other side's silence (without it, a host
        /// with a 10 s wait would drop every guest the moment it came back from a longer freeze).</summary>
        [HarmonyPatch(typeof(UnityTransport), nameof(UnityTransport.CreateDriver)), HarmonyPostfix]
        static void LanClock(ref NetworkDriver driver)
        {
            if (!Plugin.On) return;
            try
            {
                if (driver.m_NetworkParams.config.maxFrameTimeMS <= 0) driver.m_NetworkParams.config.maxFrameTimeMS = LanMaxFrameMs;
            }
            catch (Exception e) { Plugin.Log.LogWarning("Couldn't hold the LAN clock during freezes: " + e.Message); }
        }

        /// <summary>Every network event of both transports comes through here (Facepunch delivers by callbacks, so its
        /// PollEvent can't be timed), which makes it the one place to time the last message.</summary>
        [HarmonyPatch(typeof(NetworkConnectionManager), "HandleNetworkEvent"), HarmonyPrefix]
        static void Heard(NetworkConnectionManager __instance, NetworkEvent networkEvent, ulong transportClientId)
        {
            if (networkEvent == NetworkEvent.Data || networkEvent == NetworkEvent.Connect)
            {
                LastHeard = Time.realtimeSinceStartup;
                if (__instance.LocalClient.IsServer) heardFrom[transportClientId] = LastHeard;
                // a held guest lets go before the host's first message is handled, so it lands on a normal game
                if (Freeze.Active) Freeze.Release("the host is sending again");
            }
            else if (networkEvent == NetworkEvent.Disconnect)
            {
                if (Freeze.Active) Freeze.Release("disconnected");
                if (__instance.LocalClient.IsServer) GuestGone(__instance, transportClientId);
            }
        }

        /// <summary>A host's game was told by the transport that a guest is gone: say whether it went silent (crashed, frozen,
        /// lost its connection) or left.</summary>
        static void GuestGone(NetworkConnectionManager cm, ulong transportId)
        {
            try
            {
                float silence = heardFrom.TryGetValue(transportId, out float at) ? Time.realtimeSinceStartup - at : -1f;
                heardFrom.Remove(transportId);
                if (!cm.TransportIdToClientIdMap.TryGetValue(transportId, out ulong clientId)) return;
                string who = $"client {clientId}";
                var sor = StartOfRound.Instance;
                if (sor != null && sor.ClientPlayerList.TryGetValue(clientId, out int i) && i >= 0 && i < sor.allPlayerScripts.Length)
                    who = $"\"{sor.allPlayerScripts[i].playerUsername}\" (client {clientId}, player {i})";
                // Steam says so itself; over LAN, a guest silent for most of the wait (counting only time this game ran)
                bool steam = cm.NetworkManager.NetworkConfig.NetworkTransport is FacepunchTransport;
                bool timedOut = steam ? steamTimedOut.Remove(transportId) : silence >= Plugin.WaitForGuestSeconds.Value * LanSilentShare;
                if (timedOut)
                {
                    GuestsDropped++;
                    Plugin.Log.LogWarning($"Dropped silent guest {who}: the connection heard nothing for the {Plugin.WaitForGuestSeconds.Value} s wait (WaitForGuestSeconds; last game message {silence:0.0} s ago). Their game probably crashed or froze");
                }
                else Plugin.Log.LogInfo($"Guest {who} disconnected (last heard {silence:0.0} s ago)");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Couldn't log a guest leaving: " + e.Message); }
        }

        /// <summary>This game was stopped for <paramref name="seconds"/>: it heard nothing because it wasn't listening.</summary>
        internal static void OwnFreeze(float seconds)
        {
            LastHeard = Time.realtimeSinceStartup;
            if (heardFrom.Count == 0) return;
            foreach (var k in new List<ulong>(heardFrom.Keys)) heardFrom[k] += seconds;
        }

        /// <summary>Steam tells why a connection ended. FacepunchTransport's ISocketManager.OnDisconnected is an explicit
        /// interface method, so it is patched by name.</summary>
        internal static void PatchSteamEnd(Harmony harmony)
        {
            try
            {
                var m = AccessTools.Method(typeof(FacepunchTransport), "Steamworks.ISocketManager.OnDisconnected");
                if (m == null) { Plugin.Log.LogWarning("FacepunchTransport's OnDisconnected not found: dropped guests are logged without Steam's reason"); return; }
                harmony.Patch(m, prefix: new HarmonyMethod(typeof(Connection), nameof(SteamEnded)));
            }
            catch (Exception e) { Plugin.Log.LogWarning("Couldn't watch Steam's disconnect reasons: " + e.Message); }
        }

        static void SteamEnded(Steamworks.Data.Connection connection, Steamworks.Data.ConnectionInfo info)
        {
            try
            {
                if (info.State == Steamworks.ConnectionState.ProblemDetectedLocally || info.EndReason == NetConnectionEnd.Misc_Timeout)
                    steamTimedOut.Add(connection.Id);
            }
            catch { /* only the wording of a log line depends on this; never break Steam's own disconnect handling */ }
        }
    }
}
