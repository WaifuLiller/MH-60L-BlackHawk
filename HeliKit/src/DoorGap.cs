using UnityEngine;

namespace HeliKit
{
    /// <summary>How much of a cabin door is left for the men on foot between what hangs outside: ropes hung up at its rear edge, a stub wing and its weapons, the door gun. Model space; no engine calls.</summary>
    internal static class DoorGap
    {
        private const float Sill = 1.14f, Far = 3.4f, Near = 2.2f, Whole = 0.44f, Slot = 0.26f;       // m from the middle: the door's edge; what stands out there is still in the way of a straight run; what is nearer they cannot go round; how wide a gap has to be, and at the least, sideways
        internal static Roper.Gap Free(int side, Bounds[] all, bool ropes, bool full, bool gun = false)
        {
            var whole = new Roper.Gap { Low = ropes ? -0.42f : -0.80f, High = 0.72f, Full = full };
            foreach (float far in new[] { Far, Near })
            {
                Roper.Gap g = whole; foreach (Bounds b in all) if (Beside(b, side, far) && b.max.z > g.Low && b.min.z < g.High) { if (b.min.z - g.Low >= g.High - b.max.z) g.High = b.min.z; else g.Low = b.max.z; }
                float w = g.High - g.Low; if (w < (far == Far ? Whole : Slot)) continue;
                // On the way past they may brush it with a sleeve: their run is laid with more room than that (RopeTeam.Blocked), and must not begin with "no way".
                float over = 0.28f - Mathf.Min(0.22f, w * 0.5f);
                for (int i = 0; i < all.Length; i++) { Bounds b = all[i]; if (!Beside(b, side, far)) continue; Vector3 lo = b.min, hi = b.max; if (lo.z >= g.High - 1e-3f) lo.z = Mathf.Max(lo.z, g.High + over); else if (hi.z <= g.Low + 1e-3f) hi.z = Mathf.Min(hi.z, g.Low - over); if (lo.z < hi.z) b.SetMinMax(lo, hi); all[i] = b; }
                return far == Near && !Round(ref g, side, all, gun) ? default : g;
            }
            return default;
        }
        /// <summary>The way for those who have no straight one: down close to the hull, between it and the weapons, aft along it and out behind them. Whoever sits before the middle rows' seats needs it when only the rear edge of the door is free, and all when none of it is. before: the boxes as they are, not as Free leaves them; all: those their run is laid with, which get as much room there as it asks for: the lane may be narrower than that.</summary>
        internal static void Slip(ref Roper.Gap g, int side, Bounds[] before, Bounds[] all)
        {
            bool shut = g.High <= g.Low; if (!shut && !(g.Full && g.High < Ahead)) return; const float side_ = 1.14f, slid = 1.28f, least = 0.46f, turns = 0.50f;      // m from the middle: the hull below the door; the door itself, slid back; how wide the lane has to be; from the last weapon's end to the middle of the way out
            float face = 9f, back = 9f, tip = 0f, tail = 9f, aft = 9f; foreach (Bounds b in before) if (Beside(b, side, Far)) { back = Mathf.Min(back, b.min.z); tip = Mathf.Max(tip, side > 0 ? b.max.x : -b.min.x); if (b.min.z < 0.60f) { float x = side > 0 ? b.min.x : -b.max.x; face = Mathf.Min(face, x); if (b.min.z < 0.40f) aft = Mathf.Min(aft, x); if (x < 2.2f) tail = Mathf.Min(tail, b.min.z); } }
            float z = back - turns, hull = z < -0.88f ? slid : side_; if (back > 8f || face > 8f || face - hull < (hull == slid ? 0.34f : least) || z < Aftmost) return;
            if (shut) { g.Low = -0.80f; g.High = 0.72f; g.Along = 0f; } g.SlipAll = shut; g.SlipX = Mathf.Max(Mathf.Min(face - 0.31f, 1.50f), 1.32f);      // nearer to the hull than to the weapons: beside him is the open door, and his elbow is on the other side
            g.SlipBy = Mathf.Max(g.SlipX, Mathf.Min(aft - 0.31f, 1.50f)); g.SlipZ = z; g.SlipTo = Mathf.Max(Mathf.Min(tail, 0.2f), z + 0.1f); g.SlipOut = tip + 0.62f; float near = g.SlipX + 0.60f;
            for (int i = 0; i < all.Length; i++) { Bounds b = all[i]; if (!Beside(b, side, Far) || b.min.z >= 0.75f) continue; Vector3 lo = b.min, hi = b.max; if (side > 0) lo.x = Mathf.Max(lo.x, near); else hi.x = Mathf.Min(hi.x, -near); if (lo.x < hi.x) { b.SetMinMax(lo, hi); all[i] = b; } }
        }
        private const float Ahead = 0.24f;      // so far the free part has to reach for those before the middle rows (Roper.Fits)
        /// <summary>Something further out is across the straight way. Then the way is laid once for all: from the sill along the hull behind what hangs there (or before it, if that end is nearer), clear of it, and only there outward. False where there is no room along the hull at either end: feeling their way there they only pile up, so nobody gets out on that side. gun: a door gun is mounted on this side. Its box is only where it points now; it swings from the nose to straight out, over all of the way before the weapons, so then only the rear end will do.</summary>
        private static bool Round(ref Roper.Gap g, int side, Bounds[] all, bool gun)
        {
            const float half = 0.27f, turns = 0.50f, most = 1.75f, least = 1.65f; float mid = (g.Low + g.High) * 0.5f, back = g.High, front = g.Low, tip = 0f; foreach (Bounds b in all) if (Beside(b, side, Far)) { back = Mathf.Min(back, b.min.z); front = Mathf.Max(front, b.max.z); tip = Mathf.Max(tip, side > 0 ? b.max.x : -b.min.x); }
            for (int i = 0; i < 2; i++)
            {
                bool aft = i == 0 == mid - back <= front - mid; float z = aft ? back - half - turns : front + half + turns, x = most, a = aft ? z - half : g.Low, c = aft ? g.High : z + half; foreach (Bounds b in all) if (Beside(b, side, Far) && b.min.z < c && b.max.z > a) x = Mathf.Min(x, (side > 0 ? b.min.x : -b.max.x) - half - 0.03f);
                if (x < least || z < Aftmost || gun && !aft) continue; g.Along = x; g.Round = z; g.Out = tip + half + 0.35f; return true;
            }
            return false;
        }
        /// <summary>Whether a man's way from a to b, at the height of his chest, comes too near to one of them; in the helicopter's frame.</summary>
        internal static bool Meets(Bounds[] all, Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            foreach (Bounds x in all)
            {
                // Whoever has already come closer than half his width gets away from it again, only not closer still.
                float room = Mathf.Max(Mathf.Max(x.min.x - a.x, a.x - x.max.x), Mathf.Max(x.min.z - a.z, a.z - x.max.z)) - 0.005f; room = Mathf.Max(0f, Mathf.Min(0.27f, room));
                float from = 0f, to = 1f; for (int k = 0; k < 3; k++) { float lo = x.min[k] - (k == 1 ? 0.55f : room), hi = x.max[k] + (k == 1 ? 0.55f : room); if (Mathf.Abs(d[k]) < 1e-5f) { if (a[k] < lo || a[k] > hi) from = 2f; continue; } float u = (lo - a[k]) / d[k], v = (hi - a[k]) / d[k]; from = Mathf.Max(from, Mathf.Min(u, v)); to = Mathf.Min(to, Mathf.Max(u, v)); }
                if (from <= to) return true;
            }
            return false;
        }
        private const float Aftmost = -3f;      // the tail rotor
        private static bool Beside(Bounds b, int side, float far) { float near = side > 0 ? b.min.x : -b.max.x, end = side > 0 ? b.max.x : -b.min.x; return near <= far && end >= Sill && b.min.y <= 1.75f && b.max.y >= 0.25f; }
    }
}
