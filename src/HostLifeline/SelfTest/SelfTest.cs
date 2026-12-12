#if DEBUG
using System;
using System.Collections;
using System.Linq;
using System.Threading;
using Unity.Netcode;
using UnityEngine;

namespace HostLifelineMod
{
    /// <summary>Game test, Debug builds only. --hostlifeline-test turns it on; lines start "HL FACT" / "HL PASS|FAIL".
    /// --hl-freeze=N: the host stops its own game for N seconds (Thread.Sleep on the main thread, as a memory stall would)
    /// 20 s after landing. Run with two game copies over LAN: the guest must stay connected past the LAN transport's own
    /// 30 s, see "host not responding" and "host is back", and the host's recorder must write the freeze.
    /// --hl-lowmem: the low-memory line is raised to 8192 MB, so the warning and the orbit clean-up happen.</summary>
    internal static class SelfTest
    {
        static string Arg(string name) => Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith(name))?.Substring(name.Length);
        static void Fact(string k, object v) => Plugin.Log.LogInfo($"HL FACT {k} = {v}");
        static void Check(string k, bool ok, string d) => Plugin.Log.LogInfo($"HL {(ok ? "PASS" : "FAIL")} {k}: {d}");

        internal static void Start(GameObject go)
        {
            if (!Environment.GetCommandLineArgs().Contains("--hostlifeline-test")) return;
            if (Environment.GetCommandLineArgs().Contains("--hl-lowmem")) Plugin.LowMemoryMB.Value = 8192;
            go.AddComponent<Runner>();
            Plugin.Log.LogInfo("HL test on");
        }

        sealed class Runner : MonoBehaviour
        {
            bool started;
            void Update()
            {
                var sor = StartOfRound.Instance;
                if (!started && sor != null && sor.shipHasLanded && GameNetworkManager.Instance?.localPlayerController != null) { started = true; StartCoroutine(Run(sor)); }
            }

            IEnumerator Run(StartOfRound sor)
            {
                var nm = NetworkManager.Singleton;
                bool host = nm.IsServer;
                Fact("role", host ? "host" : "guest");
                Fact("transport", nm.NetworkConfig.NetworkTransport.GetType().Name);
                Fact("timeouts", $"Steam {Connection.SteamTimeoutSet} ms, LAN {Connection.LanTimeoutSet} ms");
                Check("connection_wait", Math.Max(Connection.SteamTimeoutSet, Connection.LanTimeoutSet) >= Plugin.StayConnectedSeconds.Value * 1000,
                    $"Steam {Connection.SteamTimeoutSet} ms, LAN {Connection.LanTimeoutSet} ms, wanted {Plugin.StayConnectedSeconds.Value * 1000} ms");
                Fact("free_mb", Recorder.FreeMB());
                Check("free_memory_read", Recorder.FreeMB() > 0, $"{Recorder.FreeMB()} MB");

                int.TryParse(Arg("--hl-freeze=") ?? "0", out int freeze);
                if (freeze > 0)
                {
                    yield return new WaitForSecondsRealtime(20f);
                    if (host)
                    {
                        int before = Recorder.Written;
                        Plugin.Log.LogInfo($"HL freezing the host for {freeze} s");
                        Thread.Sleep(freeze * 1000);
                        yield return new WaitForSecondsRealtime(3f);
                        Check("recorded", Recorder.Written >= before + 2, $"{Recorder.Written - before} entries written to {Recorder.File}");
                        Check("own_freeze_tip", Watch.Instance.OwnFreezeTips > 0, $"{Watch.Instance.OwnFreezeTips} pop-ups");
                        Check("guests_still_here", nm.ConnectedClientsIds.Count >= 2, $"{nm.ConnectedClientsIds.Count} connected (host included)");
                    }
                    else
                    {
                        yield return new WaitForSecondsRealtime(freeze + 10f);
                        Fact("longest_silence", $"{Watch.Instance.LongestSilence:0.0} s");
                        Check("still_connected", nm.IsConnectedClient && !nm.ShutdownInProgress, $"connected {nm.IsConnectedClient}");
                        Check("host_silent_tip", Watch.Instance.HostSilentTips > 0, $"{Watch.Instance.HostSilentTips} pop-ups");
                        Check("host_back_tip", Watch.Instance.HostBackTips > 0, $"{Watch.Instance.HostBackTips} pop-ups");
                    }
                }

                if (Environment.GetCommandLineArgs().Contains("--hl-lowmem"))
                {
                    yield return new WaitForSecondsRealtime(6f);
                    Check("memory_tip", Watch.Instance.MemoryTips > 0, $"{Watch.Instance.MemoryTips} pop-ups at {Watch.Instance.FreeMB} MB free");
                    // the smoke test takes off later; wait for orbit and the clean-up
                    float until = Time.realtimeSinceStartup + 400f;
                    while (!sor.inShipPhase && Time.realtimeSinceStartup < until) yield return new WaitForSecondsRealtime(1f);
                    yield return new WaitForSecondsRealtime(12f);
                    Check("freed_in_orbit", Watch.Instance.Frees > 0, $"{Watch.Instance.Frees} clean-ups (in orbit: {sor.inShipPhase})");
                }
                Plugin.Log.LogInfo("HL done");
            }
        }
    }
}
#endif
