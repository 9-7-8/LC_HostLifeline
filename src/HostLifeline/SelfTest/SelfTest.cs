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
    /// --hl-lowmem: the low-memory line is raised to 8192 MB, so the warning and the orbit clean-up happen.
    /// --hl-waiting (with --hl-freeze, on the guest): the math problems (5 s each) and the full freeze are turned on; the
    /// guest checks it was held still, that damage did nothing while held, that problems and answers showed, and that it let
    /// go when the host came back.</summary>
    internal static class SelfTest
    {
        static string Arg(string name) => Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith(name))?.Substring(name.Length);
        static void Fact(string k, object v) => Plugin.Log.LogInfo($"HL FACT {k} = {v}");
        static void Check(string k, bool ok, string d) => Plugin.Log.LogInfo($"HL {(ok ? "PASS" : "FAIL")} {k}: {d}");

        internal static void Start(GameObject go)
        {
            if (!Environment.GetCommandLineArgs().Contains("--hostlifeline-test")) return;
            if (Environment.GetCommandLineArgs().Contains("--hl-lowmem")) Plugin.LowMemoryMB.Value = 8192;
            if (Environment.GetCommandLineArgs().Contains("--hl-waiting"))
            {
                Plugin.MathProblems.Value = true;
                Plugin.FreezeGuests.Value = true;
                Plugin.MathSeconds.Value = 5f;
            }
            go.AddComponent<Runner>();
            Plugin.Log.LogInfo("HL test on");
        }

        /// <summary>10,000 problems from fixed seeds: every answer a whole number 0-999, every division whole, each kind
        /// about a third.</summary>
        static void CheckProblems()
        {
            int bad = 0, n = 0;
            var kinds = new int[3];
            long biggest = 0;
            for (int seed = 1; seed <= 10; seed++)
            {
                var r = new System.Random(seed);
                Problem last = default;
                for (int i = 0; i < 1000; i++, n++)
                {
                    var p = Problems.Next(r, last);
                    last = p;
                    kinds[(int)p.Kind]++;
                    biggest = Math.Max(biggest, p.Answer);
                    bool ok = p.Answer >= 0 && p.Answer <= Problems.MaxAnswer
                        && (p.Kind != Problem.Op.Divide || (p.B != 0 && p.A <= 999 && p.A % p.B == 0 && p.A / p.B == p.Answer));
                    if (!ok) { bad++; Fact("bad_problem", MathQuiz.Plain(p)); }
                }
            }
            bool fair = kinds.All(k => k > n / 3 - n / 20 && k < n / 3 + n / 20);
            Check("math_answers_whole_0_999", bad == 0 && fair,
                $"{n} problems, {bad} out of range, biggest answer {biggest}, kinds {string.Join("/", kinds)}");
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
                Check("connection_wait", Math.Max(Connection.SteamTimeoutSet, Connection.LanTimeoutSet) >= (nm.IsServer ? Plugin.WaitForGuestSeconds.Value : Plugin.WaitForHostSeconds.Value) * 1000,
                    $"Steam {Connection.SteamTimeoutSet} ms, LAN {Connection.LanTimeoutSet} ms, wanted {(nm.IsServer ? Plugin.WaitForGuestSeconds.Value : Plugin.WaitForHostSeconds.Value) * 1000} ms");
                Fact("free_mb", Recorder.FreeMB());
                Check("free_memory_read", Recorder.FreeMB() > 0, $"{Recorder.FreeMB()} MB");
                CheckProblems();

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
                        bool waiting = Environment.GetCommandLineArgs().Contains("--hl-waiting");
                        var me = GameNetworkManager.Instance.localPlayerController;
                        float until = Time.realtimeSinceStartup + freeze + 10f, heldAt = -1f;
                        Vector3 heldPos = default;
                        bool sampled = false;
                        while (Time.realtimeSinceStartup < until)
                        {
                            if (waiting && Freeze.Active && heldAt < 0f) { heldAt = Time.realtimeSinceStartup; heldPos = me.transform.position; }
                            if (waiting && Freeze.Active && !sampled && heldAt > 0f && Time.realtimeSinceStartup - heldAt > 5f)
                            {
                                sampled = true;
                                float drift = Vector3.Distance(heldPos, me.transform.position);
                                Check("held_still", drift < 0.05f, $"moved {drift:0.000} m in 5 s while held");
                                int hp = me.health;
                                me.DamagePlayer(20);
                                Check("damage_blocked", me.health == hp && !me.isPlayerDead, $"health {hp} -> {me.health}, {Freeze.Blocked} blocked");
                                Check("death_not_allowed", !me.AllowPlayerDeath(), "AllowPlayerDeath while held");
                            }
                            yield return null;
                        }
                        if (waiting)
                        {
                            Check("freeze_engaged", Freeze.Times > 0 && sampled, $"{Freeze.Times} freezes");
                            Check("freeze_released", !Freeze.Active, "let go after the host came back");
                            Check("death_allowed_again", me.isPlayerDead || me.AllowPlayerDeath(), "AllowPlayerDeath after");
                            Check("math_shown", MathQuiz.Instance != null && MathQuiz.Instance.Shown > 0, $"{MathQuiz.Instance?.Shown} problems");
                            Check("math_answered", MathQuiz.Instance != null && MathQuiz.Instance.Answered > 0, $"{MathQuiz.Instance?.Answered} answers");
                        }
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
