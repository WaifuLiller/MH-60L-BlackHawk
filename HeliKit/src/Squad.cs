using UnityEngine;

namespace HeliKit
{
    /// <summary>Men who go together: each gets a place of his own round the goal, and they keep off one another on the way. Up to Most; whoever is gone is taken out by the game part.</summary>
    internal sealed class Squad
    {
        internal const int Most = 24; private const float Apart = 2.3f;      // of the places: neighbours are about 1.8 times this apart
        private readonly Roper[] men = new Roper[Most]; private readonly float[] key = new float[Most], key2 = new float[Most]; private readonly int[] order = new int[Most]; private readonly Vector3[] place = new Vector3[Most];
        internal int Count { get; private set; }
        internal void Add(Roper man) { if (Count == Most || man.Band == this) return; man.Band?.Remove(man); men[Count++] = man; man.Band = this; }
        internal void Remove(Roper man) { for (int i = 0; i < Count; i++) if (men[i] == man) { men[i] = men[--Count]; men[Count] = null; man.Band = null; return; } }

        /// <summary>All go there. near: metres from his own place that will do for each.</summary>
        internal void Move(Vector3 goal, float near = 1.5f)
        {
            if (Count == 0) return; Vector3 mid = Turn.O; for (int i = 0; i < Count; i++) mid += men[i].Spot; mid *= 1f / Count; Vector3 to = goal - mid; to.y = 0f; to = to.magnitude > 0.5f ? Pose.Unit(to) : Turn.Z; Vector3 right = new Vector3(to.z, 0f, -to.x); float lead = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            // Places like the seeds of a sunflower, a little out of order; who is right of the others now is so there too, and of two behind one another the first goes further.
            for (int i = 0; i < Count; i++) { float r = Apart * Mathf.Sqrt(i + (Count > 1 ? 0.35f : 0f)), a = i * 137.5f; Vector3 p = (right * Mathf.Sin(a * Mathf.Deg2Rad) + to * Mathf.Cos(a * Mathf.Deg2Rad)) * (Count > 1 ? r : 0f); p += right * (0.35f * Off(i, 1)) + to * (0.35f * Off(i, 2)); place[i] = Count > 1 ? p : Turn.O; key[i] = Vector3.Dot(place[i], right); order[i] = i; }
            Sort(order, key, 0, Count); for (int i = 0; i < Count; i++) key2[i] = Vector3.Dot(men[i].Spot - mid, right); int[] who = ranks; for (int i = 0; i < Count; i++) who[i] = i; Sort(who, key2, 0, Count);
            for (int i = 0; i < Count; i += 3) { int n = Mathf.Min(3, Count - i); for (int k = i; k < i + n; k++) { key[order[k]] = Vector3.Dot(place[order[k]], to); key2[who[k]] = Vector3.Dot(men[who[k]].Spot - mid, to); } Sort(order, key, i, n); Sort(who, key2, i, n); }
            for (int i = 0; i < Count; i++) { Vector3 p = place[order[i]]; float out_ = Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg; men[who[i]].Move(goal + p, near, (order[i] & 1) == 0 && p.magnitude > 1f ? out_ : lead + 25f * Off(order[i], 3)); }
        }
        internal void Halt() { for (int i = 0; i < Count; i++) men[i].Halt(); }
        private readonly int[] ranks = new int[Most];
        private static float Off(int i, int k) => (float)RopeLine.Noise(i * 1.7f + 0.3f, 90 + k);
        private static void Sort(int[] a, float[] by, int from, int n) { for (int i = from + 1; i < from + n; i++) { int x = a[i], k = i; while (k > from && by[a[k - 1]] > by[x]) { a[k] = a[k - 1]; k--; } a[k] = x; } }

        /// <summary>Who is behind the others hurries a little, who is ahead does not.</summary>
        internal float Pace(Roper man)
        {
            float sum = 0f; int n = 0; for (int i = 0; i < Count; i++) if (men[i].Goes == Roper.Going.Moving) { sum += men[i].Left; n++; } return n < 2 ? 1f : 1f + Mathf.Max(-0.08f, Mathf.Min(0.08f, (man.Left - sum / n) * 0.004f));
        }

        /// <summary>One who kneels, or is about to, has this place. beside: where to try next, away from all of them there.</summary>
        internal bool Taken(Roper man, Vector3 place, out Vector3 beside)
        {
            Vector3 off = Turn.O; int n = 0; for (int i = 0; i < Count; i++) { Roper o = men[i]; if (o == man || !o.Settles) continue; Vector3 d = place - o.Rests; d.y = 0f; float r = d.magnitude; if (r < 2.2f) n++; if (r < 4.5f) off += r > 0.1f ? d * (1f / (r * r)) : Turn.X; }
            beside = place; if (n == 0) return false; off += Pose.Unit(man.Spot - place) * 0.3f; off.y = 0f; beside = place + Pose.Unit(off) * 2.6f; return true;
        }

        /// <summary>He is here and wants to go this way (degrees) at this speed: changed so that he passes the others and does not run up behind one.</summary>
        internal void Clear(Roper man, Vector3 at, float v, ref float want, ref float S)
        {
            Vector3 d0 = March.Dir(want), a0 = new Vector3(d0.z, 0f, -d0.x); float aside = 0f; int me = System.Array.IndexOf(men, man, 0, Count);
            for (int i = 0; i < Count; i++)
            {
                Roper o = men[i]; if (o == man || !o.OnFoot) continue; Vector3 d = o.Spot - at; if (Mathf.Abs(d.y) > 2f) continue; d.y = 0f; float r = d.magnitude; if (r > 7f) continue; Vector3 ov = o.Speed; float on = Vector3.Dot(d, d0), side = Vector3.Dot(d, a0), with = Vector3.Dot(ov, d0);
                Vector3 w = ov - d0 * Mathf.Max(v, 0.5f); float ww = Vector3.Dot(w, w), when = ww > 0.01f ? Mathf.Max(0f, Mathf.Min(2.5f, -Vector3.Dot(d, w) / ww)) : 0f, miss = (d + w * when).magnitude, least = 1.3f; Vector3 m = d + w * when; float ms = Vector3.Dot(m, a0), to = Mathf.Abs(ms) > 0.08f ? ms : Mathf.Abs(side) > 0.05f ? side : me < i ? -1f : 1f;
                if (miss < least && on > -0.6f) aside -= (to > 0f ? 1f : -1f) * (least - miss) / least * 50f / (1f + 0.5f * when);
                if (r < 1.5f && r > 0.01f) aside -= (side > 0f ? 1f : -1f) * (1.5f - r) * 45f;
                // Of two abreast in too little room the one with the longer way lets the other go first.
                if (r < 1.5f && Mathf.Abs(side) < 1.3f && o.Goes == Roper.Going.Moving && (man.Left > o.Left + 0.01f || man.Left > o.Left - 0.01f && me > i)) S = Mathf.Min(S, Mathf.Max(0.5f, 0.75f * S));
            }
            want += Mathf.Max(-60f, Mathf.Min(60f, aside)); float most = Room(man, at, want, S);
            // Shut in by those round him, he takes the way out that is nearest to his own: so a bunch comes loose from its edge.
            if (most < 0.7f && S >= 0.7f) for (int i = 1; i <= 8; i++) { float w = want + (i + 1) / 2 * 30f * ((i & 1) == 0 ? 1f : -1f), s = Room(man, at, w, Mathf.Min(S, 1.2f)); if (s >= 0.7f) { most = s; want = w; break; } }
            S = most;
        }
        /// <summary>How fast he may go that way: behind one who is in it he keeps his distance, whether that one goes or stands.</summary>
        internal float Room(Roper man, Vector3 at, float want, float S)
        {
            Vector3 d0 = March.Dir(want), a0 = new Vector3(d0.z, 0f, -d0.x);
            for (int i = 0; i < Count; i++)
            {
                Roper o = men[i]; if (o == man || !o.OnFoot) continue; Vector3 d = o.Spot - at; if (Mathf.Abs(d.y) > 2f) continue; if (o.Files_ && man.Files_ && o.Side == man.Side) { float gap = o.Filed(o.Spot) - man.Filed(at); if (gap > 0f || gap == 0f && i < System.Array.IndexOf(men, man, 0, Count)) S = Mathf.Min(S, Mathf.Max(0f, o.Speed.magnitude + (gap - 1.4f) * 1.3f)); continue; } float on = Vector3.Dot(d, d0); if (on < 0.1f || on > 4f) continue; Vector3 d2 = d + o.Speed * 0.6f; if (Mathf.Abs(Vector3.Dot(d, a0)) > 0.8f && (Mathf.Abs(Vector3.Dot(d2, a0)) > 0.8f || on < 0.5f)) continue; float with = Mathf.Max(0f, Vector3.Dot(o.Speed, d0)); S = Mathf.Min(S, Mathf.Max(0f, with + (on - (with > 0.3f ? 1.9f : 1.1f)) * 1.3f));
            }
            return S;
        }
    }
}
