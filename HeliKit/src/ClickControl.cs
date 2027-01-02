using System;
using System.Collections.Generic;
using UnityEngine;

namespace HeliKit
{
    /// <summary>A knob, light or switch that is clicked: its piece, how it moves and what it does. Spots point at it with Act = Click.Use, Which = its place in Click.Controls.</summary>
    internal sealed class ClickControl
    {
        internal string Piece;
        /// <summary>Model space, out of the panel towards the pilot: a knob turns about it, seen by him with the clock.</summary>
        internal Vector3 Axis = Vector3.up;
        /// <summary>Degrees the knob stands away from how the piece was made; null: it does not turn.</summary>
        internal Func<float> Turn;
        /// <summary>Metres it goes in while pressed; degrees it rocks about the model's x, by which half is pressed (Spot.Page 1 or -1).</summary>
        internal Vector3 In; internal float Rock;
        /// <summary>Metres it is pushed away from how the piece was made while Slid holds: a handle that is pulled and pushed.</summary>
        internal Vector3 Slide; internal Func<bool> Slid;
        /// <summary>What the label says, and what a click does: 1 on, -1 back (the other mouse button, or the other half of a rocker), and whether it starts again at the end.</summary>
        internal Func<string> Says; internal Action<int, bool> Do;
        /// <summary>It lights up with CautionLight; or with Lit, in the colour Glow.</summary>
        internal bool Lights; internal Func<bool> Lit; internal Color Glow = new Color(1f, 0.8f, 0.45f);
    }

    /// <summary>
    /// The master caution light: on with every new warning or caution, out when pressed or when nothing is wrong any more. A message that only flickers is not new again. Knows nothing of the game (test: clicktest).
    /// </summary>
    internal sealed class CautionLight
    {
        private const float Gone = 5f; private readonly Dictionary<string, float> last = new Dictionary<string, float>(); private float clock, any = -100f;
        internal bool On { get; private set; }
        /// <summary>words with a weight above 0 count. Time that nobody listened does not: looking away for a minute makes no message new.</summary>
        internal void Hear(string[] words, byte[] weight, int count, float dt)
        {
            clock += Mathf.Min(dt, 0.25f);
            for (int i = 0; i < count; i++) if (weight[i] > 0) { if (!last.TryGetValue(words[i], out float t) || clock - t > Gone) On = true; last[words[i]] = clock; any = clock; }
            if (clock - any > Gone) On = false;
        }
        internal void Press() => On = false;
    }

    /// <summary>Steps of a knob that sets a number.</summary>
    internal static class ClickSteps
    {
        /// <summary>The next step from any value; past the last one back to the first if it goes round.</summary>
        internal static float Next(float[] steps, float now, int way, bool round)
        {
            if (way > 0) { foreach (float s in steps) if (s > now + 0.001f) return s; return round ? steps[0] : steps[steps.Length - 1]; }
            for (int i = steps.Length - 1; i >= 0; i--) if (steps[i] < now - 0.001f) return steps[i]; return steps[0];
        }
        /// <summary>0 at the first step, 1 at the last, all steps equally far apart.</summary>
        internal static float Along(float[] steps, float now)
        {
            if (now <= steps[0]) return 0f; for (int i = 1; i < steps.Length; i++) if (now <= steps[i]) return (i - 1 + (now - steps[i - 1]) / (steps[i] - steps[i - 1])) / (steps.Length - 1); return 1f;
        }
    }
}
