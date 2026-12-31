using System; using System.Collections.Generic;
using HarmonyLib; using NuclearOption.Networking;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// What the men do once they are down (RopeTeam.cs has them, Roper.cs moves them). Each decides for himself, once a second and only when all who came with him are off the ropes: to a downed pilot of his side nearby (unless another mod sees to them: OtherRescue.cs), else to the base he landed at, else he guards the place, and after a while without anything to do he is taken away.
    /// The game does the counting: for a base they add to the troops it finds there (Capture), and a pilot they have reached is rescued by the helicopter they came with (PilotDismounted.Capture), as if it had landed beside him. No game unit stands for them, so nobody shoots at them.
    /// </summary>
    internal static class GroundMen
    {
        internal const float Sees = 2000f;      // m to a pilot: about a quarter of an hour on foot
        private const float Touch = 2.5f;       // m from the pilot
        private const int Most = 4;             // men for one pilot
        private const float Past = 500f;        // m outside a base's own circle from where they still go there
        private const float Apart = 2.3f;       // of their places at a base: neighbours are about 1.8 times this apart
        private const float Rest = 2f;          // s after the last man is down
        internal const float Idle = 120f, Late = 240f;      // s without anything to do until he is taken away: when nobody sees him, and in any case

        /// <summary>To whom of these pilots each man goes, -1: to none. The nearest pairs first, no more than most men to one; who is on his way to one (had) stays with him, and counts first.</summary>
        internal static int[] Share(Vector3[] men, int[] had, Vector3[] pilots, float sees, int most, Func<int, int, bool> can = null)
        {
            var to = new int[men.Length]; var with = new int[pilots.Length]; for (int i = 0; i < men.Length; i++) { int h = had[i]; to[i] = -1; if (h >= 0 && with[h] < most && (can == null || can(i, h))) { to[i] = h; with[h]++; } }
            while (true)
            {
                int m = -1, p = -1; float least = sees * sees; for (int i = 0; i < men.Length; i++) if (to[i] < 0) for (int k = 0; k < pilots.Length; k++) if (with[k] < most && (can == null || can(i, k))) { float d = (men[i] - pilots[k]).sqrMagnitude; if (d < least) { least = d; m = i; p = k; } }
                if (m < 0) return to; to[m] = p; with[p]++;
            }
        }

        /// <summary>All who are down keep clear of one another, whoever they came with.</summary>
        internal static Squad Band { get; private set; } = new Squad();
        /// <summary>His own place round the middle, like one seed of a sunflower; he keeps it as long as he lives.</summary>
        private static Vector3 Place(Roper man) { if (!places.TryGetValue(man, out int n)) { while (places.ContainsValue(n)) n++; places[man] = n; } float r = Apart * Mathf.Sqrt(n + 0.35f), a = n * 137.5f * Mathf.Deg2Rad; return new Vector3(r * Mathf.Sin(a), 0f, r * Mathf.Cos(a)); }
        private static readonly Dictionary<Roper, int> places = new Dictionary<Roper, int>(); private static readonly Dictionary<Airbase, Vector3> middles = new Dictionary<Airbase, Vector3>();

        /// <summary>Where they gather at a base: the open ground nearest its centre, which may lie in a building. Looked for once for each base.</summary>
        private static Vector3 Middle(Airbase b)
        {
            Vector3 mid = b.center.position; if (middles.TryGetValue(b, out Vector3 off)) return mid + off; Vector3 best = mid; if (High(mid, out float at)) best.y = at;
            for (int ring = 0; ring < 7; ring++) for (int k = 0; k < (ring == 0 ? 1 : 8); k++) { float a = (k + 0.5f * (ring & 1)) * Mathf.PI / 4f, r = ring * (9f + 2f * ring); Vector3 p = mid + new Vector3(r * Mathf.Sin(a), 0f, r * Mathf.Cos(a)); if (Free(ref p)) { best = p; ring = 7; break; } }
            middles[b] = best - mid; return best;
        }
        /// <summary>Level ground, not under water and no roof: nothing round it lies much lower than a slope would.</summary>
        private static bool Free(ref Vector3 p)
        {
            if (!High(p, out float y) || y < Datum.LocalSeaY + 0.3f) return false; p.y = y;
            foreach (float r in new[] { 4f, 12f, 30f, 60f }) for (int k = 0; k < 6; k++) { float a = k * Mathf.PI / 3f; if (High(p + new Vector3(r * Mathf.Sin(a), 0f, r * Mathf.Cos(a)), out float h) && (y - h > 1f + 0.2f * r || r < 5f && h - y > 1.5f)) return false; }
            return true;
        }
        private static bool High(Vector3 p, out float y) { y = 0f; if (!Physics.Raycast(new Vector3(p.x, p.y + 200f, p.z), Vector3.down, out RaycastHit hit, 600f, RopeFlight.Hard, QueryTriggerInteraction.Ignore)) return false; y = hit.point.y; return true; }
        /// <summary>The first men of a mission: nothing is left from the last one.</summary>
        internal static void Gone(Roper man) { man.Band?.Remove(man); places.Remove(man); }
        internal static void Forget() { places.Clear(); middles.Clear(); Band = new Squad();  }

        private static float asked;
        private static readonly List<RopeMan> men = new List<RopeMan>(); private static readonly List<PilotDismounted> pilots = new List<PilotDismounted>();

        /// <summary>By RopeMen in every picture; acts once a second.</summary>
        internal static void Step(List<RopeMan> all)
        {
            if (Time.time - asked < 1f && Time.time >= asked) return; asked = Time.time; NetworkManagerNuclearOption net = NetworkManagerNuclearOption.i; if (net == null || !net.Server.Active) return;
            men.Clear(); foreach (RopeMan m in all) if (m.Ready(Rest)) men.Add(m); if (men.Count == 0) return;
            pilots.Clear(); if (!OtherRescue.On) foreach (Unit u in UnitRegistry.allUnits) if (u is PilotDismounted p && Waits(p)) pilots.Add(p);
            var at = new Vector3[men.Count]; var had = new int[men.Count]; for (int i = 0; i < at.Length; i++) { at[i] = men[i].At; had[i] = men[i].Pilot == null ? -1 : pilots.IndexOf(men[i].Pilot); }
            var there = new Vector3[pilots.Count]; for (int i = 0; i < there.Length; i++) there[i] = pilots[i].transform.position;
            // Both sides cannot be among the men: they all came with the player.
            int[] to = Share(at, had, there, Sees, Most, (i, k) => men[i].Can(pilots[k]));
            for (int i = 0; i < at.Length; i++)
            {
                RopeMan m = men[i]; PilotDismounted p = to[i] >= 0 ? pilots[to[i]] : null; m.Pilot = p; m.Takes = false;
                if (p != null) { m.Works(); if (p.captured) continue; if ((there[to[i]] - at[i]).sqrMagnitude < Touch * Touch || m.With(there[to[i]])) Rescue(m, p); else m.Send(there[to[i]], 1.2f); continue; }
                Airbase b = Base(m.Side, at[i]); m.Takes = b != null; if (b != null) m.Send(Middle(b) + Place(m.Roper), 1.5f); else m.Stay();
                // On his way there or in its circle, where he counts. Whoever finds no way to it has nothing to do either.
                if (b != null && (m.Roper.Goes == Roper.Going.Moving || (b.center.position - at[i]).sqrMagnitude < b.SavedAirbase.CaptureRange * b.SavedAirbase.CaptureRange)) { m.Works(); continue; }
                float idle = Time.time - m.Worked; if (idle > Late || idle > Idle && !m.Seen) { m.Remove(); all.Remove(m); }
            }
        }

        /// <summary>Down, alive, of the side of our men, not in the water, where they cannot follow him, not on somebody's hoist, and waiting to be fetched: the game itself looks for somebody then.</summary>
        private static bool Waits(PilotDismounted p) => p != null && !p.disabled && !p.captured && p.checkingForCapture && !p.inWater && !p.IsSlung() && p.NetworkHQ != null && p.NetworkHQ == men[0].Side;

        private static void Rescue(RopeMan m, PilotDismounted p)
        {
            // On a long way the helicopter they came with may be lost: then it counts for the player's next one. While there is none they wait beside him.
            Unit by = m.Craft; if (by == null || by.disabled || by.NetworkHQ != p.NetworkHQ) by = GameManager.GetLocalAircraft(out Aircraft own) && own != null && !own.disabled && own.NetworkHQ == p.NetworkHQ ? own : null; if (by == null) return;
            string name = p.unitName; p.Capture(by); if (!p.captured) return; m.Pilot = null; Heli.Log.LogInfo($"{Heli.Key} men: {name} rescued.");
        }

        /// <summary>The nearest base in whose circle he is, or nearly, which can be taken and is not his side's.</summary>
        private static Airbase Base(FactionHQ side, Vector3 at)
        {
            Airbase best = null; float least = float.MaxValue; foreach (Airbase b in FactionRegistry.airbaseLookup.Values)
            {
                if (b == null || b.disabled || b.center == null || b.SavedAirbase == null || b.capture == null || !b.capture.capturable || b.CurrentHQ == side) continue;
                float d = (b.center.position - at).magnitude; if (d < b.SavedAirbase.CaptureRange + Past && d < least) { least = d; best = b; }
            }
            return best;
        }
    }

    /// <summary>Pass this class to Harmony.PatchAll. The game counts, once a second, the troops of its own units round a base; ours stand there as well.</summary>
    internal static class GroundPatch
    {
        [HarmonyPatch(typeof(Capture), "GetInRangeUnits"), HarmonyPostfix]
        private static void Men(Capture __instance)
        {
            ICapturable at = __instance.target; if (at == null || at.center == null) return; Vector3 mid = at.center.position; float far = at.CaptureRange; bool first = true;
            foreach (RopeMan m in RopeMen.All)
            {
                if (!m.Counts || m.Side == null || (m.At - mid).sqrMagnitude > far * far) continue;
                // Where nobody had troops, the game has forgotten whoever only defends: he counts again as soon as somebody attacks.
                if (first && __instance.capturingFactions.Count == 0) Defences(__instance, at, mid, far); first = false;
                __instance.capturingFactions.TryGetValue(m.Side, out Capture.CapturingUnits v); v.Strength += m.Strength; __instance.capturingFactions[m.Side] = v;
                if (at.CurrentHQ != m.Side) __instance.RecordCapture(m.CraftId, m.Strength);
            }
        }

        private static void Defences(Capture c, ICapturable at, Vector3 mid, float far)
        {
            foreach (GridSquare g in at.gridSquares) foreach (Unit u in g.units)
            {
                if (u == null || u.disabled || u.NetworkHQ == null || FastMath.OutOfRange(u.transform.position, mid, far)) continue; float d = u.CaptureDefense; if (d <= 0f) continue;
                c.capturingFactions.TryGetValue(u.NetworkHQ, out Capture.CapturingUnits v); v.Defense += d; c.capturingFactions[u.NetworkHQ] = v;
            }
        }
    }
}
