using System;
using UnityEngine;

namespace HeliKit
{
    /// <summary>The rope as it is drawn, with a man's boots pushing it out. Points p from the middle mid, one every link metres from the eye down. Nothing in here needs the engine: UH60\tools\ropeload tries it.</summary>
    internal static class RopeBend
    {
        private const float Half = (float)Rope.Thick * 0.5f, Fist = 0.25f;      // m from the upper hand to under the lower one: down to there it runs as it did

        /// <summary>The point s metres down, on the smooth curve RopeTube draws through the points.</summary>
        internal static Vector3 At(Vector3[] p, float link, float s)
        {
            int n = p.Length - 1; float q = s / link; if (q <= 0f) return p[0]; if (q >= n) return p[n]; int i = Math.Min((int)q, n - 1); float f = q - i, f2 = f * f, f3 = f2 * f; Vector3 b = p[i], c = p[i + 1], a = i > 0 ? p[i - 1] : b - (c - b), d = i < n - 1 ? p[i + 2] : c + (c - b);
            return 0.5f * (2f * b + (c - a) * f + (2f * a - 5f * b + 4f * c - d) * f2 + (3f * b - a - 3f * c + d) * f3);
        }

        /// <summary>From the eye to where it first lies on the ground, or its whole length.</summary>
        internal static float Free(Vector3[] p, Vector3 mid, Rope.Face floor, float link)
        {
            const float lies = Half + 0.03f; float above = -1f; int n = p.Length - 1;
            for (int i = 3; i <= n; i++) { if (!floor.Has[i]) { above = -1f; continue; } float h = High(p[i] + mid, floor, i); if (h <= lies) return (above > lies ? i - 1 + (above - lies) / (above - h) : i) * link; above = h; }
            return n * link;
        }
        private static float High(Vector3 q, Rope.Face f, int i) => (float)(f.Nx[i] * q.x + f.Ny[i] * q.y + f.Nz[i] * q.z - f.At[i]);

        /// <summary>How much of a push at metre at is felt at s: nothing before from and after to. above, below: 1 where it is taut on that side of him and runs straight, 0 where it is free to bow.</summary>
        internal static float Share(float s, float from, float at, float to, float above = 0f, float below = 0f) { if (s <= from || s >= to) return 0f; float w = s < at ? (s - from) / (at - from) : (to - s) / (to - at), k = s < at ? above : below; return w * (k + (1f - k) * w * (3f - 2f * w)); }
        internal const float Tight = 0.6f;     // how straight it runs between his fists and his knees: his hands have their own small bend in it
        internal const float Above = 1.2f;      // m above his fists over which the rope bends towards them, when he stands and holds it off its way

        /// <summary>A man who has it in two places: his fists take it along by fist at hands (nothing as long as he hangs from it), and lower down, at metres from the eye, his boots or his knees keep it by off its way. taut: 1 when it runs straight between those two and lies loose on the ground under him, 0 in the slide. drawn: 1 when it runs straight above his boots though it bows below them, in the slide. next: as in Push.</summary>
        internal static void Hold(Vector3[] p, Vector3 mid, Rope.Face floor, float link, float hands, Vector3 fist, float at, Vector3 by, float free, float next, float taut, float drawn = 0f)
        {
            if (fist.x != 0f || fist.y != 0f || fist.z != 0f) Bend(p, mid, floor, link, Mathf.Max(0f, hands - Above), hands, Mathf.Max(at, hands + 0.5f), fist, 0f, taut);
            // Then nothing hangs on it below him: what lies on the ground comes along a little, or it would have a corner under his knees.
            Push(p, mid, floor, link, hands, at, by, free, next, taut, drawn);
        }

        /// <summary>Bends it so that it runs through at + by, at metres down: from just under his hands, and back to its own way below him, before it reaches the ground (free) or the next man's hands (next) where there is room for that.</summary>
        internal static void Push(Vector3[] p, Vector3 mid, Rope.Face floor, float link, float hands, float at, Vector3 by, float free, float next, float loose = 0f, float drawn = 0f)
        {
            float far = Mathf.Sqrt(by.x * by.x + by.y * by.y + by.z * by.z); if (far < 1e-4f) return; Bend(p, mid, floor, link, From(hands, at), at, at + (1f - loose) * Mathf.Max(0.6f, Mathf.Min(Mathf.Max(1f, 3f * far), Mathf.Min(free, next) - at)) + loose * 1.3f, by, Mathf.Max(loose, drawn), 0f); if (drawn <= 0f) return;
            // He stands on it: what it waved there before is pulled out of it.
            float from = From(hands, at); Vector3 top = At(p, link, from), foot = At(p, link, at); for (int i = (int)(from / link) + 1; i * link < at && i < p.Length; i++) p[i] = Vector3.Lerp(p[i], Vector3.Lerp(top, foot, (i * link - from) / (at - from)), drawn);
        }
        internal static float From(float hands, float at) => Mathf.Min(hands + Fist, at - 0.35f);
        private static void Bend(Vector3[] p, Vector3 mid, Rope.Face floor, float link, float from, float at, float to, Vector3 by, float above, float below)
        {
            int n = p.Length - 1;
            for (int i = Math.Max(1, (int)(from / link)); i <= n; i++)
            {
                float s = i * link; if (s <= from) continue; if (s >= to) break; Vector3 q = p[i] + by * Share(s, from, at, to, above, below);
                // Never pushed into the ground; one that was in it by a hair stays as it was.
                if (floor.Has[i]) { float was = High(p[i] + mid, floor, i) - Half, now = High(q + mid, floor, i) - Half, low = Mathf.Min(was, 0f); if (now < low) q += new Vector3((float)floor.Nx[i], (float)floor.Ny[i], (float)floor.Nz[i]) * (low - now); }
                p[i] = q;
            }
        }
    }
}
