using System;
using System.Collections.Generic;
using UnityEngine;

namespace HeliKit
{
    /// <summary>A piece's triangles, sorted into boxes within boxes, so that a line of sight looks at a few dozen and not at all of them. In the piece's own space, as in its file. Nothing here needs the engine running.</summary>
    internal sealed class SkinShape
    {
        private const int Leaf = 4; private readonly Vector3[] corner; private readonly List<Node> build = new List<Node>(); private readonly Node[] nodes; private readonly bool twoSided;
        private struct Node { internal Vector3 Low, High; internal int First, Count, Right; }      // Count 0: its left half is the next node, Right the other
        internal int Triangles => corner.Length / 3; internal Vector3 Low => nodes[0].Low; internal Vector3 High => nodes[0].High;

        /// <summary>twoSided: panes. Of anything else only the front of a face counts, as only that is drawn.</summary>
        internal SkinShape(Vector3[] points, int[][] triangles, bool twoSided)
        {
            this.twoSided = twoSided; int n = 0; foreach (int[] t in triangles) n += t.Length / 3; var all = new Vector3[n * 3]; int k = 0; foreach (int[] t in triangles) foreach (int i in t) all[k++] = points[i];
            var order = new int[n]; var mid = new Vector3[n]; for (int i = 0; i < n; i++) { order[i] = i; mid[i] = (all[i * 3] + all[i * 3 + 1] + all[i * 3 + 2]) / 3f; }
            Split(all, mid, order, new float[n], 0, n); nodes = build.ToArray(); build = null;
            corner = new Vector3[n * 3]; for (int i = 0; i < n; i++) for (int c = 0; c < 3; c++) corner[i * 3 + c] = all[order[i] * 3 + c];
        }

        private void Split(Vector3[] all, Vector3[] mid, int[] order, float[] key, int first, int count)
        {
            Vector3 low = Vector3.one * float.MaxValue, high = -low, a = low, b = high;
            for (int i = first; i < first + count; i++) { for (int c = 0; c < 3; c++) { Vector3 p = all[order[i] * 3 + c]; low = Vector3.Min(low, p); high = Vector3.Max(high, p); } a = Vector3.Min(a, mid[order[i]]); b = Vector3.Max(b, mid[order[i]]); }
            int me = build.Count; build.Add(new Node { Low = low, High = high, First = first, Count = count }); if (count <= Leaf) return;
            Vector3 s = b - a; int axis = s.x >= s.y && s.x >= s.z ? 0 : s.y >= s.z ? 1 : 2; for (int i = first; i < first + count; i++) key[i] = mid[order[i]][axis];
            Array.Sort(key, order, first, count); int half = count / 2; Split(all, mid, order, key, first, half); int right = build.Count; Split(all, mid, order, key, first + half, count - half);
            Node m = build[me]; m.Count = 0; m.Right = right; build[me] = m;
        }

        private static readonly int[] stack = new int[128];
        /// <summary>How far to the nearest face, or far when there is none nearer than that. Lengths in units of to.</summary>
        internal float Meet(Vector3 eye, Vector3 to, float far)
        {
            float ox = 1f / to.x, oy = 1f / to.y, oz = 1f / to.z; int n = 0; stack[n++] = 0;
            while (n > 0)
            {
                int at = stack[--n]; ref Node d = ref nodes[at]; float x1 = (d.Low.x - eye.x) * ox, x2 = (d.High.x - eye.x) * ox, y1 = (d.Low.y - eye.y) * oy, y2 = (d.High.y - eye.y) * oy, z1 = (d.Low.z - eye.z) * oz, z2 = (d.High.z - eye.z) * oz;
                float enter = Math.Max(Math.Max(Math.Min(x1, x2), Math.Min(y1, y2)), Math.Min(z1, z2)), leave = Math.Min(Math.Min(Math.Max(x1, x2), Math.Max(y1, y2)), Math.Max(z1, z2)); if (enter > leave || leave < 0f || enter >= far) continue;
                if (d.Count == 0) { stack[n++] = d.Right; stack[n++] = at + 1; continue; }
                for (int i = d.First; i < d.First + d.Count; i++)
                {
                    Vector3 a = corner[i * 3], e = corner[i * 3 + 1] - a, f = corner[i * 3 + 2] - a, p = Vector3.Cross(to, f); float k = Vector3.Dot(e, p); if (twoSided ? k == 0f : k <= 0f) continue;
                    Vector3 s = eye - a; float u = Vector3.Dot(s, p) / k; if (u < 0f || u > 1f) continue; Vector3 q = Vector3.Cross(s, e); float v = Vector3.Dot(to, q) / k; if (v < 0f || u + v > 1f) continue;
                    float t = Vector3.Dot(f, q) / k; if (t > 0f && t < far) far = t;
                }
            }
            return far;
        }

        /// <summary>Some of its corners, evenly taken, for the outline round it.</summary>
        internal void Corners(List<Vector3> into, int most)
        {
            if (some == null) { var l = new List<Vector3>(); int step = Math.Max(1, corner.Length / Math.Max(1, most)); for (int i = 0; i < corner.Length; i += step) l.Add(corner[i]); for (int i = 0; i < 8; i++) l.Add(Furthest(i)); some = l.ToArray(); }
            for (int i = 0; i < some.Length; i++) into.Add(some[i]);
        }
        private Vector3[] some;
        private Vector3 Furthest(int way) { var d = new Vector3((way & 1) == 0 ? -1f : 1f, (way & 2) == 0 ? -1f : 1f, (way & 4) == 0 ? -1f : 1f); Vector3 best = corner[0]; float far = float.MinValue; foreach (Vector3 c in corner) { float s = Vector3.Dot(c, d); if (s > far) { far = s; best = c; } } return best; }
    }
}
