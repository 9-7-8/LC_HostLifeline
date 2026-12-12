using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using BepInEx;
using BepInEx.Logging;

namespace HostLifelineMod
{
    /// <summary>The freeze recorder. A background thread watches the game's main thread (Watch beats once a frame); when it
    /// stops for FreezeSeconds, the thread writes to BepInEx/HostLifeline-freezes.txt at once (so the record exists even
    /// if the game never comes back): the time, free memory, whether this game hosts, what it was doing, and the last log
    /// lines before it. When the game runs again, how long it was stopped.</summary>
    internal static class Recorder
    {
        static long lastBeat = DateTime.UtcNow.Ticks;
        internal static volatile string Doing = "starting";
        internal static volatile bool Hosting;
        /// <summary>Set once the main menu has been up for a few seconds: start-up loading isn't a freeze.</summary>
        internal static volatile bool Armed;
        static readonly Queue<string> tail = new Queue<string>();
        const int TailLines = 25;
        internal static string File => Path.Combine(Paths.BepInExRootPath, "HostLifeline-freezes.txt");
        internal static int Written;

        internal static void Beat() => Interlocked.Exchange(ref lastBeat, DateTime.UtcNow.Ticks);

        internal static void Start()
        {
            Logger.Listeners.Add(new Tail());
            new Thread(Run) { IsBackground = true, Name = "HostLifeline watchdog" }.Start();
        }

        static void Run()
        {
            bool stuck = false;
            while (true)
            {
                Thread.Sleep(500);
                try
                {
                    double s = TimeSpan.FromTicks(DateTime.UtcNow.Ticks - Interlocked.Read(ref lastBeat)).TotalSeconds;
                    bool on = Armed && Plugin.On && Plugin.Record.Value;
                    if (!stuck && on && s > Plugin.FreezeSeconds.Value)
                    {
                        stuck = true;
                        var sb = new StringBuilder();
                        sb.Append($"{DateTime.Now:yyyy-MM-dd HH:mm:ss} the game stopped (no frame for {s:0.0} s). Free memory {FreeMB()} MB. ")
                          .Append(Hosting ? "Hosting. " : "Not hosting. ").Append("Doing: ").Append(Doing).Append('\n')
                          .Append("  Last log lines before it:\n");
                        lock (tail) foreach (var l in tail) sb.Append("    ").Append(l).Append('\n');
                        Append(sb.ToString());
                    }
                    else if (stuck && s < 1.0)
                    {
                        stuck = false;
                        Append($"{DateTime.Now:yyyy-MM-dd HH:mm:ss} running again. Free memory {FreeMB()} MB.\n\n");
                    }
                }
                catch { }
            }
        }

        static void Append(string text)
        {
            System.IO.File.AppendAllText(File, text);
            Interlocked.Increment(ref Written);
        }

        sealed class Tail : ILogListener
        {
            public void LogEvent(object sender, LogEventArgs e)
            {
                string line = $"[{e.Level,-7}:{e.Source.SourceName}] {e.Data}";
                if (line.Length > 300) line = line.Substring(0, 300) + "...";
                lock (tail) { tail.Enqueue(line.Replace('\n', ' ').Replace('\r', ' ')); while (tail.Count > TailLines) tail.Dequeue(); }
            }
            public void Dispose() { }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct MemoryStatus
        {
            public uint Length, Load;
            public ulong TotalPhys, AvailPhys, TotalPageFile, AvailPageFile, TotalVirtual, AvailVirtual, AvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

        /// <summary>Free physical memory in MB, or -1 when the system won't say.</summary>
        internal static int FreeMB()
        {
            try
            {
                var m = new MemoryStatus { Length = (uint)Marshal.SizeOf(typeof(MemoryStatus)) };
                return GlobalMemoryStatusEx(ref m) ? (int)(m.AvailPhys / (1024 * 1024)) : -1;
            }
            catch { return -1; }
        }
    }
}
