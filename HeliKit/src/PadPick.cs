using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace HeliKit
{
    /// <summary>A controller, flight stick or throttle as this needs it. The D-pad's and hats' directions are buttons.</summary>
    internal interface IPad { Guid Id { get; } string Name { get; } int Buttons { get; } int Axes { get; } bool Button(int i); float Axis(int i); string Called(bool axis, int i); /* which button is the right stick pressed in; -1: not a gamepad */ int RightStick { get; } }

    /// <summary>One button, or one way of one axis, on one device. Written to the settings as: device | what it is called | b3, a2+ or a2- | the device's own number.</summary>
    internal sealed class PadInput
    {
        internal string Device, Called; internal bool IsAxis; internal int Index; internal float Sign = 1f; internal Guid Id;
        /// <summary>The setting's first value: the right stick pressed in, on any gamepad.</summary>
        internal const string RightStick = "Right stick click"; internal bool Any;
        private const float In = 0.5f, Out = 0.35f; private bool held;

        public override string ToString() => Any ? RightStick : $"{Clean(Device)} | {Clean(Called)} | {(IsAxis ? "a" : "b")}{Index}{(IsAxis ? Sign > 0f ? "+" : "-" : "")} | {Id:N}";
        private static string Clean(string s) => (s ?? "").Replace('|', '/').Replace(';', ',').Replace('\n', ' ').Replace('\r', ' ').Trim();

        internal static PadInput Read(string s)
        {
            if (string.Equals((s ?? "").Trim(), RightStick, StringComparison.OrdinalIgnoreCase)) return new PadInput { Any = true, Device = "Any gamepad", Called = "right stick click" };
            string[] p = (s ?? "").Split('|').Select(x => x.Trim()).ToArray(); if (p.Length != 4 || p[2].Length < 2 || !Guid.TryParse(p[3], out Guid id)) return null;
            bool axis = p[2][0] == 'a'; char way = p[2][p[2].Length - 1]; if (!axis && p[2][0] != 'b' || axis && way != '+' && way != '-') return null;
            string n = axis ? p[2].Substring(1, p[2].Length - 2) : p[2].Substring(1); if (!int.TryParse(n, NumberStyles.None, CultureInfo.InvariantCulture, out int i)) return null;
            return new PadInput { Device = p[0], Called = p[1], IsAxis = axis, Index = i, Sign = axis && way == '-' ? -1f : 1f, Id = id };
        }

        /// <summary>The very device; if Windows gave it another number since, the first of the same name.</summary>
        internal IPad On(List<IPad> pads)
        {
            IPad same = null; foreach (IPad p in pads) { if (Index >= (IsAxis ? p.Axes : p.Buttons)) continue; if (p.Id == Id && Id != Guid.Empty) return p; if (same == null && Clean(p.Name) == Device) same = p; }
            return same;
        }
        /// <summary>How far it is pushed its way, -1 to 1; a button is 0 or 1.</summary>
        internal float Push(List<IPad> pads) { if (Any) { foreach (IPad g in pads) if (g.RightStick >= 0 && g.Button(g.RightStick)) return 1f; return 0f; } IPad p = On(pads); return p == null ? 0f : IsAxis ? Mathf.Clamp(p.Axis(Index) * Sign, -1f, 1f) : p.Button(Index) ? 1f : 0f; }
        internal bool Held(List<IPad> pads) { float v = Push(pads); return held = v > (held ? Out : In); }
    }

    /// <summary>What moves the dot: right and up, and left and down as well where they are buttons.</summary>
    internal sealed class PadStick
    {
        private const float Dead = 0.12f; internal PadInput Right, Up, Left, Down;
        public override string ToString() => string.Join(" ; ", new[] { Right, Up, Left, Down }.Where(p => p != null).Select(p => p.ToString()));
        internal static PadStick Read(string s)
        {
            PadInput[] p = (s ?? "").Split(';').Select(PadInput.Read).ToArray(); if (p.Length < 2 || p.Any(x => x == null || x.Any)) return null;
            return p.Length == 2 && p[0].IsAxis && p[1].IsAxis ? new PadStick { Right = p[0], Up = p[1] } : p.Length == 4 ? new PadStick { Right = p[0], Up = p[1], Left = p[2], Down = p[3] } : null;
        }
        /// <summary>Slow near the middle, for small words; nothing within a worn stick's play.</summary>
        internal Vector2 Push(List<IPad> pads)
        {
            var v = Left == null ? new Vector2(Right.Push(pads), Up.Push(pads)) : new Vector2(Mathf.Max(Right.Push(pads), 0f) - Mathf.Max(Left.Push(pads), 0f), Mathf.Max(Up.Push(pads), 0f) - Mathf.Max(Down.Push(pads), 0f));
            float m = v.magnitude; if (m <= Dead) return Vector2.zero; float f = Mathf.Min((m - Dead) / (1f - Dead), 1f); return v / m * (f * f);
        }
    }

    /// <summary>Waits for the player to press what he wants. An axis counts once it has gone well away from where it was, so a throttle that is not at zero is not taken for a press.</summary>
    internal sealed class PadChoice
    {
        private const float Wait = 8f, Moved = 0.6f, Far = 0.5f, Rest = 0.3f;
        private static readonly string[] ways = { "push it RIGHT", "push it UP", "push it LEFT", "push it DOWN" };
        private readonly bool stick; private readonly List<PadInput> got = new List<PadInput>(); private readonly Dictionary<IPad, float[]> axes = new Dictionary<IPad, float[]>(); private readonly Dictionary<IPad, bool[]> buttons = new Dictionary<IPad, bool[]>();
        private float until = -1f; private PadInput release; internal bool Done, GaveUp; internal string Result;

        internal PadChoice(bool stick) { this.stick = stick; }
        internal string Asks => release != null ? "let go" : stick ? ways[got.Count] : "press the button";

        internal void Step(List<IPad> pads, float time)
        {
            if (Done || GaveUp) return; if (until < 0f) { until = time + Wait; Remember(pads); return; } if (time > until) { GaveUp = true; return; }
            if (release != null) { if (Mathf.Abs(release.Push(pads)) > Rest) return; release = null; until = time + Wait; Remember(pads); return; }
            foreach (IPad p in pads)
            {
                if (!buttons.TryGetValue(p, out bool[] was) || was.Length != p.Buttons || axes[p].Length != p.Axes) { Remember(pads); return; }      // plugged in just now
                for (int i = 0; i < was.Length; i++) { bool now = p.Button(i); if (now && !was[i]) { Take(p, false, i, 1f); return; } was[i] = now; }
                float[] at = axes[p];
                for (int i = 0; i < at.Length; i++)
                {
                    float v = p.Axis(i); if (Mathf.Abs(v - at[i]) < Moved || Mathf.Abs(v) < Far || (v > at[i]) != (v > 0f)) continue;
                    if (stick && (Mathf.Abs(at[i]) > Rest || got.Count == 1 && got[0].IsAxis && got[0].Index == i && got[0].Id == p.Id)) continue;      // a stick rests in its middle; up cannot be the axis that is right
                    Take(p, true, i, v > 0f ? 1f : -1f); return;
                }
            }
        }

        private void Remember(List<IPad> pads) { foreach (IPad p in pads) { axes[p] = Enumerable.Range(0, p.Axes).Select(p.Axis).ToArray(); buttons[p] = Enumerable.Range(0, p.Buttons).Select(p.Button).ToArray(); } }

        private void Take(IPad p, bool axis, int i, float sign)
        {
            var x = new PadInput { Device = p.Name, Called = p.Called(axis, i), IsAxis = axis, Index = i, Sign = sign, Id = p.Id }; got.Add(x);
            if (!stick) { Result = x.ToString(); Done = true; return; }
            bool two = got.Count == 2 && got.All(g => g.IsAxis); if (two || got.Count == 4) { Result = string.Join(" ; ", got.Select(g => g.ToString())); Done = true; return; }
            release = x;
        }
    }
}
