using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HostLifelineMod
{
    /// <summary>A math problem, made by <see cref="Problems"/>. Kind: Times (A × B), Power (A to the power B), Divide (A ÷ B).</summary>
    internal struct Problem
    {
        internal enum Op { Times, Power, Divide }
        internal Op Kind;
        internal int A, B;
        internal long Answer;
    }

    /// <summary>The problems (no Unity in here, so they can be checked on their own): one of three kinds, equally often.
    /// - single-digit multiplication: 2-9 × 2-9;
    /// - a single digit to a single-digit power, only where the answer has at most three digits (at most 999): the base
    ///   2-9 equally often, then a power from 2 up to that base's largest (2^9, 3^6, 4^4, 5^4, 6^3, 7^3, 8^3, 9^3);
    /// - division that comes out whole: a one-, two- or three-digit number (each length equally often) divided by 2-12,
    ///   the answer a whole number of at least 2.
    /// Every answer is a whole number from 0 to 999 (<see cref="MaxAnswer"/>): no decimals, nothing past three digits.
    /// The same problem never comes twice in a row.</summary>
    internal static class Problems
    {
        /// <summary>The largest answer any problem may have: three digits.</summary>
        internal const int MaxAnswer = 999;

        /// <summary>For each base (index 2-9): the largest power whose answer is at most <see cref="MaxAnswer"/>.</summary>
        static readonly int[] MaxPower = MakeMaxPower();
        static int[] MakeMaxPower()
        {
            var m = new int[10];
            for (int a = 2; a <= 9; a++)
            {
                int b = 1, v = a;
                while (b < 9 && v * a <= MaxAnswer) { v *= a; b++; }
                m[a] = b;
            }
            return m;
        }

        internal static Problem Next(System.Random r, Problem last = default)
        {
            for (int tries = 0; ; tries++)
            {
                var p = Make(r);
                if (tries > 20 || p.Kind != last.Kind || p.A != last.A || p.B != last.B) return p;
            }
        }

        static Problem Make(System.Random r)
        {
            switch (r.Next(3))
            {
                case 0:
                    {
                        int a = r.Next(2, 10), b = r.Next(2, 10);
                        return new Problem { Kind = Problem.Op.Times, A = a, B = b, Answer = a * b };
                    }
                case 1:
                    {
                        int a = r.Next(2, 10), b = r.Next(2, MaxPower[a] + 1);
                        long v = 1;
                        for (int i = 0; i < b; i++) v *= a;
                        return new Problem { Kind = Problem.Op.Power, A = a, B = b, Answer = v };
                    }
                default:
                    {
                        int digits = r.Next(1, 4);
                        int lo = digits == 1 ? 1 : digits == 2 ? 10 : 100, hi = lo * 10 - 1;
                        if (digits == 1) hi = 9;
                        while (true)
                        {
                            int d = r.Next(2, 13);
                            int qMin = Math.Max(2, (lo + d - 1) / d), qMax = hi / d;
                            if (qMin > qMax) continue;
                            int q = r.Next(qMin, qMax + 1);
                            return new Problem { Kind = Problem.Op.Divide, A = d * q, B = d, Answer = q };
                        }
                    }
            }
        }
    }

    /// <summary>The math problems (setting MathProblems, off by default): while the host's game is stopped, a guest sees a
    /// problem at the top of the screen for MathSeconds (5 s), then its answer for a few seconds, then the next one. When the
    /// host is back, the problem on screen shows its answer and the panel goes away. Its own overlay canvas, in the game's HUD
    /// font; hidden while the pause menu is open.</summary>
    internal sealed class MathQuiz : MonoBehaviour
    {
        const float AnswerSeconds = 2f, BackSeconds = 5f;
        internal static MathQuiz Instance;
        /// <summary>Set by Watch every frame: the host is silent and the setting is on.</summary>
        internal bool Waiting;
        internal int Shown, Answered;

        readonly System.Random random = new System.Random();
        GameObject canvas;
        TextMeshProUGUI text;
        Problem problem;
        bool showing, answering, hostBack;
        float phaseEnds;
        string times = "×", divide = "÷";

        void Awake() => Instance = this;

        void Update()
        {
            try { Step(Time.realtimeSinceStartup); }
            catch (Exception e)
            {
                Plugin.Log.LogError("Math problems: " + e);
                Hide();
            }
        }

        void Step(float now)
        {
            if (Waiting && (!showing || hostBack))
            {
                hostBack = false;
                if (!Build()) return;
                Ask(now);
            }
            if (!showing) return;
            if (!Waiting && !hostBack)
            {
                // the host is back: show this problem's answer, then go
                hostBack = true;
                answering = true;
                phaseEnds = now + BackSeconds;
            }
            if (now >= phaseEnds)
            {
                if (hostBack) { Hide(); return; }
                if (!answering) { answering = true; Answered++; phaseEnds = now + AnswerSeconds; }
                else Ask(now);
            }
            var hud = HUDManager.Instance;
            var menu = GameNetworkManager.Instance?.localPlayerController?.quickMenuManager;
            canvas.SetActive(hud != null && !(menu != null && menu.isMenuOpen));
            text.text = Render(now);
        }

        void Ask(float now)
        {
            problem = Problems.Next(random, problem);
            showing = true;
            answering = false;
            phaseEnds = now + Mathf.Clamp(Plugin.MathSeconds.Value, 5f, 120f);
            Shown++;
            Plugin.Log.LogInfo($"Math problem {Shown}: {Plain(problem)}");
        }

        string Render(float now)
        {
            string q;
            switch (problem.Kind)
            {
                case Problem.Op.Times: q = $"{problem.A} {times} {problem.B}"; break;
                case Problem.Op.Power: q = $"{problem.A}<sup>{problem.B}</sup>"; break;
                default: q = $"{problem.A} {divide} {problem.B}"; break;
            }
            int left = Mathf.Max(0, Mathf.CeilToInt(phaseEnds - now));
            string head = "<size=26>WHILE THE HOST'S GAME CATCHES UP</size>";
            if (!answering)
                return $"{head}\n<size=76>{q} = ?</size>\n<size=26>answer in {left} s</size>";
            string foot = hostBack ? "the host is back" : $"next one in {left} s";
            return $"{head}\n<size=76>{q} = <color=#FFFFFF>{problem.Answer:N0}</color></size>\n<size=26>{foot}</size>";
        }

        internal static string Plain(Problem p) =>
            p.Kind == Problem.Op.Times ? $"{p.A} x {p.B} = {p.Answer}" : p.Kind == Problem.Op.Power ? $"{p.A}^{p.B} = {p.Answer}" : $"{p.A} / {p.B} = {p.Answer}";

        void Hide()
        {
            showing = answering = hostBack = false;
            if (canvas != null) canvas.SetActive(false);
        }

        /// <summary>The overlay, made the first time it's needed (the game's HUD font only exists once a game has loaded).</summary>
        bool Build()
        {
            if (canvas != null) return true;
            var hud = HUDManager.Instance;
            if (hud == null) return false;
            canvas = new GameObject("HostLifelineMath");
            DontDestroyOnLoad(canvas);
            var c = canvas.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 50;
            var scaler = canvas.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var panel = new GameObject("Panel", typeof(RectTransform));
            panel.transform.SetParent(canvas.transform, false);
            var pr = (RectTransform)panel.transform;
            pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 1f);
            pr.pivot = new Vector2(0.5f, 1f);
            pr.anchoredPosition = new Vector2(0f, -90f);
            pr.sizeDelta = new Vector2(760f, 230f);
            panel.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.72f);

            var t = new GameObject("Text", typeof(RectTransform));
            t.transform.SetParent(panel.transform, false);
            var tr = (RectTransform)t.transform;
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = new Vector2(20f, 10f);
            tr.offsetMax = new Vector2(-20f, -10f);
            text = t.AddComponent<TextMeshProUGUI>();
            var font = hud.tipsPanelBody != null ? hud.tipsPanelBody.font : null;
            if (font != null) text.font = font;
            text.alignment = TextAlignmentOptions.Center;
            text.enableWordWrapping = false;
            text.richText = true;
            text.color = new Color(1f, 0.5f, 0.12f);
            text.fontSize = 26f;
            // the HUD font may not have the × and ÷ signs: then x and /
            try
            {
                var f = text.font;
                if (f != null && !f.HasCharacter('×', true)) times = "x";
                if (f != null && !f.HasCharacter('÷', true)) divide = "/";
            }
            catch (Exception) { times = "x"; divide = "/"; }   // a font that can't be asked: the plain signs always exist
            canvas.SetActive(false);
            return true;
        }

        void OnDestroy()
        {
            if (canvas != null) Destroy(canvas);
        }
    }
}
