using System;
using System.Collections.Generic;
using UnityEngine;

namespace HeliKit
{
    /// <summary>Which part of the helicopter the mouse is on. Everything that is drawn covers what is behind it, so a hidden part is never found. Knows nothing of the game.</summary>
    internal sealed class SkinPick
    {
        /// <summary>One piece as it stands now. Choice: its place in the table, -1 only covers. At, Turn: from its own space to that of the line of sight.</summary>
        internal sealed class Thing { internal string Piece; internal SkinShape Shape; internal int Choice = -1; internal bool Clear, Seen = true; internal Vector3 At; internal Quaternion Turn = Quaternion.identity; }
        /// <summary>Where a part that is off can be put on again.</summary>
        internal sealed class Foot { internal int Choice; internal bool On; internal Vector3 At; internal float Radius; }

        internal readonly List<Thing> Things = new List<Thing>(512); internal readonly List<Foot> Feet = new List<Foot>();

        /// <summary>Not Quaternion.Inverse: that is the engine's own and does not run in the test.</summary>
        private static Quaternion Back(Quaternion q) => new Quaternion(-q.x, -q.y, -q.z, q.w);

        /// <summary>What one line of sight meets first: a choice, or -1. Panes that are no choice themselves are looked through.</summary>
        internal int Line(Vector3 eye, Vector3 to, out float far) { Near(eye, to, 0f); return Meet(eye, to, out far); }

        private readonly List<Thing> near = new List<Thing>();
        /// <summary>The few pieces that lie within wide (a share of the distance) of the line: one look for all the lines round the mouse.</summary>
        private void Near(Vector3 eye, Vector3 to, float wide)
        {
            near.Clear(); foreach (Thing t in Things)
            {
                if (!t.Seen || t.Clear && t.Choice < 0) continue; Vector3 low = t.Shape.Low, high = t.Shape.High, way = t.At + t.Turn * ((low + high) * 0.5f) - eye; float r = (high - low).magnitude * 0.5f, mid = Vector3.Dot(way, to); if (mid < -r) continue;
                float reach = r + wide * (mid + r); if ((way - to * mid).sqrMagnitude <= reach * reach) near.Add(t);
            }
        }

        private int Meet(Vector3 eye, Vector3 to, out float far)
        {
            far = float.MaxValue; int found = -1;
            foreach (Thing t in near)
            {
                Quaternion back = Back(t.Turn); float d = t.Shape.Meet(back * (eye - t.At), back * to, far); if (d < far) { far = d; found = t.Choice; }
            }
            foreach (Foot f in Feet)
            {
                if (!f.On) continue; Vector3 way = f.At - eye; float mid = Vector3.Dot(way, to), off = (to * mid - way).sqrMagnitude; if (mid <= 0f || off > f.Radius * f.Radius) continue;
                // It lies on the skin or in an opening: a face just in front of its middle is the skin itself.
                float near = mid - Mathf.Min(f.Radius, 0.25f); if (near < far) { far = near; found = f.Choice; }
            }
            return found;
        }

        private static readonly float[] rings = { 5f, 10f }; private const int Round = 8; private readonly int[] votes = new int[64];

        /// <summary>
        /// The choice under the mouse, or -1. right and up: the view's own axes, a pixel long at a distance of 1. At the usual 22 m a pixel is 2 cm, so thin parts would be hard to meet: when the line itself finds nothing to change,
        /// eight round it are tried 5 pixels off, then 10. The one held so far wins there, so that it does not flicker at an edge.
        /// </summary>
        internal int Under(Vector3 eye, Vector3 to, Vector3 right, Vector3 up, float scale, int held)
        {
            Near(eye, to.normalized, rings[rings.Length - 1] * scale * right.magnitude * 1.2f); int hit = Meet(eye, to.normalized, out _); if (hit >= 0) return hit;
            foreach (float r in rings)
            {
                Array.Clear(votes, 0, votes.Length); int best = -1; bool still = false;
                for (int i = 0; i < Round; i++)
                {
                    float a = i * 2f * Mathf.PI / Round; int c = Meet(eye, (to + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * (r * scale)).normalized, out _); if (c < 0 || c >= votes.Length) continue;
                    votes[c]++; still |= c == held; if (best < 0 || votes[c] > votes[best]) best = c;
                }
                if (still) return held; if (best >= 0) return best;
            }
            return -1;
        }
    }

    /// <summary>
    /// Tells a click from everything else done with the button: down and up on the same part, hardly moved in between, nothing of the menu under the mouse, and the view not being turned (the right button) at any moment of it.
    /// </summary>
    internal sealed class SkinPress
    {
        internal const float Wander = 6f;      // pixels at 1080 lines
        private bool down = true, spoilt = true; private Vector2 from; private int on = -1;
        internal bool Down => down && !spoilt;

        /// <summary>Once a frame. The part clicked, or -1.</summary>
        internal int Step(bool held, Vector2 mouse, int over, bool menu, bool turning, float scale)
        {
            if (held && !down) { down = true; from = mouse; on = over; spoilt = menu || turning || over < 0; return -1; }
            if (down && (menu || turning || (mouse - from).magnitude > Wander * scale || held && over != on)) spoilt = true;
            if (held || !down) return -1; down = false; int was = on; on = -1; return !spoilt && over == was ? was : -1;
        }
        /// <summary>A button that is down now was pressed for something else: only the next press counts.</summary>
        internal void Forget() { down = spoilt = true; on = -1; }
    }

    /// <summary>The line round a part: the tightest ring without dents round its corners on the screen.</summary>
    internal static class SkinOutline
    {
        private static readonly List<Vector2> sorted = new List<Vector2>();
        internal static void Ring(List<Vector2> points, List<Vector2> ring)
        {
            ring.Clear(); if (points.Count < 3) return; sorted.Clear(); sorted.AddRange(points); Sort();
            for (int pass = 0; pass < 2; pass++)
            {
                int start = ring.Count; for (int k = 0; k < sorted.Count; k++)
                {
                    Vector2 p = sorted[pass == 0 ? k : sorted.Count - 1 - k]; while (ring.Count >= start + 2 && Side(ring[ring.Count - 2], ring[ring.Count - 1], p) <= 0f) ring.RemoveAt(ring.Count - 1); ring.Add(p);
                }
                ring.RemoveAt(ring.Count - 1);
            }
        }
        /// <summary>From left to right. By hand: List.Sort makes rubbish, and this runs every frame.</summary>
        private static void Sort()
        {
            int n = sorted.Count; for (int gap = n / 2; gap > 0; gap = gap == 2 ? 1 : gap * 5 / 11) for (int i = gap; i < n; i++) { Vector2 p = sorted[i]; int k = i; for (; k >= gap && (sorted[k - gap].x > p.x || sorted[k - gap].x == p.x && sorted[k - gap].y > p.y); k -= gap) sorted[k] = sorted[k - gap]; sorted[k] = p; }
        }
        private static float Side(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
        /// <summary>A little further out, so that it does not lie on the part's own edge.</summary>
        internal static void Grow(List<Vector2> ring, float by) { Vector2 m = Vector2.zero; foreach (Vector2 p in ring) m += p; if (ring.Count == 0) return; m /= ring.Count; for (int i = 0; i < ring.Count; i++) { Vector2 o = ring[i] - m; float l = o.magnitude; if (l > 0f) ring[i] = m + o * ((l + by) / l); } }
    }
}
