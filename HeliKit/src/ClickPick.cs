using System.Collections.Generic;
using UnityEngine;

namespace HeliKit
{
    /// <summary>Which control of the cockpit a line of sight meets. Knows nothing of the game: the test (UH60\tools\clicktest) runs the very same code.</summary>
    internal static class ClickPick
    {
        /// <summary>A flat rectangle (X, Y: its axes, Half: half its sides) or, with Ball, a ball of radius Half.x. Places in model space; on a moving piece, as it stands at rest.</summary>
        internal sealed class Spot { internal string Rides; internal Vector3 At, X = Vector3.right, Y = Vector3.up; internal Vector2 Half; internal bool Ball; internal int Act, Which, Page, Key = -1, On = -1, While;      // On, While: only there while that display shows that page
            internal System.Func<bool> If;      // only there while this holds; null: always
            internal bool Here(int[] shown) => (If == null || If()) && (On < 0 || On < shown.Length && shown[On] == While); }
        internal static readonly List<Spot> Spots = new List<Spot>();

        /// <summary>How far the line passes by the spot's edge, and by its middle: both as a share of the distance, so times the picture's focal length they are pixels. Infinite: behind the eye, or seen edge on.</summary>
        internal static float Away(Vector3 eye, Vector3 to, Vector3 at, Vector3 x, Vector3 y, Vector2 half, bool ball, out float middle)
        {
            middle = float.PositiveInfinity; Vector3 d = at - eye;
            if (ball)
            {
                float t = Vector3.Dot(d, to); if (t <= 0.05f) return middle; float off = (to * t - d).magnitude; middle = off / t; return Mathf.Max(off - half.x, 0f) / t;
            }
            Vector3 n = Vector3.Cross(x, y); float toward = Vector3.Dot(to, n); if (toward > -0.1f && toward < 0.1f) return middle; float far = Vector3.Dot(d, n) / toward; if (far <= 0.05f) return middle;
            Vector3 p = to * far - d; float px = Mathf.Abs(Vector3.Dot(p, x)), py = Mathf.Abs(Vector3.Dot(p, y)); middle = Mathf.Sqrt(px * px + py * py) / far;
            float ox = Mathf.Max(px - half.x, 0f), oy = Mathf.Max(py - half.y, 0f); return Mathf.Sqrt(ox * ox + oy * oy) / far;
        }

        /// <summary>Whether one of these triangles lies between the eye and the place. Corners: three for each.</summary>
        internal static bool Covered(Vector3[] corners, Vector3 eye, Vector3 at)
        {
            Vector3 d = at - eye;
            for (int i = 0; i + 2 < corners.Length; i += 3)
            {
                Vector3 a = corners[i], e = corners[i + 1] - a, f = corners[i + 2] - a, p = Vector3.Cross(d, f); float k = Vector3.Dot(e, p); if (k > -1e-12f && k < 1e-12f) continue;
                Vector3 s = eye - a; float u = Vector3.Dot(s, p) / k; if (u < 0f || u > 1f) continue; Vector3 q = Vector3.Cross(s, e); float v = Vector3.Dot(d, q) / k; if (v < 0f || u + v > 1f) continue;
                float t = Vector3.Dot(f, q) / k; if (t > 0f && t < 0.98f) return true;
            }
            return false;
        }

        /// <summary>
        /// The spot that counts as pointed at, or -1. A spot the line really meets wins. Otherwise the nearest within reach, and the one held so far stays until another is clearly nearer: a head is never quite still.
        /// All in pixels.
        /// </summary>
        internal static int Choose(float[] away, float[] middle, int count, int held, float reach, float cling)
        {
            int best = -1; for (int i = 0; i < count; i++) if (away[i] <= reach && (best < 0 || away[i] < away[best] || away[i] == away[best] && middle[i] < middle[best])) best = i;
            if (held < 0 || held >= count || held == best) return best;
            if (away[held] <= 0f) return held;
            if (best < 0) return away[held] <= reach + cling ? held : -1;
            return away[best] > 0f && away[held] <= away[best] + cling ? held : best;
        }
    }
}
