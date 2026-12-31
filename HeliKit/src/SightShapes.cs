using System.Collections.Generic;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// The lines of the fixed guns' and the rockets' sight on the head-up display, in milliradians about their middle, and where the rounds of a fixed gun go. Knows nothing of the game (test: UH60\tools\hudtest).
    /// Guns: the reticle of the Cobra's M76 HUD, which stood where the rounds land (MIL-S-70442: centre cross 0.7 mrad, arms from 5 to 25 with ticks at 10 and 20, a bar 2.5 to either side at each inner end).
    /// Rockets: the Apache's steering cursor, a capital I that is laid over the open cross on the target (TM 1-1520-238-10, figure 4-17; proportions measured there, the size in milliradians is ours).
    /// Broken lines: not now. Whole ones: shoot. Never a change of colour alone, and nothing flashes.
    /// </summary>
    internal static class SightShapes
    {
        internal const float Line = 1.2f, Tall = 34f, Wide = 20f, Cross = 17f;

        internal static void Gun(List<Vector3> to, bool whole)
        {
            Bar(to, -1.2f, 0f, 1.2f, 0f, Line, true); Bar(to, 0f, -1.2f, 0f, 1.2f, Line, true);
            for (int i = 0; i < 4; i++)
            {
                float x = i == 0 ? 1f : i == 2 ? -1f : 0f, y = i == 1 ? 1f : i == 3 ? -1f : 0f; Bar(to, x * 5f, y * 5f, x * 25f, y * 25f, Line, whole);
                Bar(to, x * 5f - y * 2.5f, y * 5f - x * 2.5f, x * 5f + y * 2.5f, y * 5f + x * 2.5f, Line, true);
                if (whole) for (int k = 10; k <= 20; k += 10) Bar(to, x * k - y * 1.5f, y * k - x * 1.5f, x * k + y * 1.5f, y * k + x * 1.5f, Line, true);
            }
        }

        /// <summary>The I, with a small mark in the middle: these pods cannot tip, so the nose has to be right in height too.</summary>
        internal static void Rockets(List<Vector3> to, bool whole)
        {
            const float h = Tall * 0.5f, w = Wide * 0.5f; Bar(to, 0f, 3f, 0f, h, Line, whole); Bar(to, 0f, -3f, 0f, -h, Line, whole); Bar(to, -w, h, w, h, Line, whole); Bar(to, -w, -h, w, -h, Line, whole); Bar(to, -0.8f, 0f, 0.8f, 0f, 1.6f, true);
        }

        /// <summary>The open cross on the target while the laser is on it.</summary>
        internal static void Target(List<Vector3> to)
        {
            const float o = Cross, i = 6f; Bar(to, i, 0f, o, 0f, Line, true); Bar(to, -i, 0f, -o, 0f, Line, true); Bar(to, 0f, i, 0f, o, Line, true); Bar(to, 0f, -i, 0f, -o, Line, true);
        }

        /// <summary>Four corners for each piece, clockwise as seen by the eye. Broken: pieces of 3 with gaps of 2.5, one at either end.</summary>
        private static void Bar(List<Vector3> to, float x0, float y0, float x1, float y1, float thick, bool whole)
        {
            float dx = x1 - x0, dy = y1 - y0, l = Mathf.Sqrt(dx * dx + dy * dy); dx /= l; dy /= l; float sx = -dy * thick * 0.5f, sy = dx * thick * 0.5f; int n = whole ? 1 : Mathf.Max(2, Mathf.RoundToInt((l + 2.5f) / 5.5f)); float piece = whole ? l : (l + 2.5f) / n - 2.5f;
            for (int i = 0; i < n; i++)
            {
                float a = n == 1 ? 0f : i * (l - piece) / (n - 1), b = a + piece; to.Add(new Vector3(x0 + dx * a + sx, y0 + dy * a + sy)); to.Add(new Vector3(x0 + dx * b + sx, y0 + dy * b + sy)); to.Add(new Vector3(x0 + dx * b - sx, y0 + dy * b - sy)); to.Add(new Vector3(x0 + dx * a - sx, y0 + dy * a - sy));
            }
        }

        // --- where the rounds go

        /// <summary>One step of a round, exactly as the game's BulletSim takes it: first the speed, then the way.</summary>
        internal static void Step(ref Vector3 at, ref Vector3 speed, float dt, float drag, float muzzle, float gravity)
        {
            speed.y -= 9.81f * dt * gravity; speed -= speed.magnitude * speed * (drag * dt / muzzle); at += speed * dt;
        }

        /// <summary>The place, measured from the muzzle, where a round is after so many metres, less the way the target goes meanwhile: laid on a target, however it moves, the round meets it. took: seconds.</summary>
        internal static Vector3 After(float far, Vector3 speed, Vector3 target, float drag, float muzzle, float gravity, out float took)
        {
            Vector3 at = Vector3.zero, was = at; took = 0f; const float dt = 0.02f;
            for (int i = 0; i < 400; i++)
            {
                was = at; Step(ref at, ref speed, dt, drag, muzzle, gravity); float m = (at - target * (took + dt)).magnitude, before = (was - target * took).magnitude;
                if (m >= far) { float k = Mathf.Clamp01((far - before) / Mathf.Max(m - before, 1e-4f)); took += k * dt; return Vector3.Lerp(was, at, k) - target * took; }
                took += dt; if (speed.sqrMagnitude < muzzle * muzzle * 0.02f) break;
            }
            return at - target * took;
        }
    }
}
