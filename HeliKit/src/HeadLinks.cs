using System;
using System.Linq;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// What moves under the main rotor's head, as far as it can be seen: the swashplate's turning ring and the still one below it, the pitch rods and the scissors. Only looks.
    /// Nothing is driven by the stick here: the blades' own angles say where each rod's upper end is, and as they come from one tilted plate one flat ring fits all rods (within 1.5 mm).
    /// Places are in the head's space, y along the mast from the hub's centre; the pieces come from MH60\tools\swash\split.py.
    /// </summary>
    internal static class HeadLinks
    {
        internal static bool On;
        internal static Vector3 Horn;                       // the rod's upper end in the blade's space, on the flapping axis
        internal static float RodFoot;                      // height of the rods' lower ends, lever down and stick in the middle
        internal static float RingAt;                       // height about which both rings tilt
        internal static float[] Scissors = new float[0];    // degrees round the mast, clockwise from above, 0 ahead
        internal static Vector2 Mast, Elbow, Lug;           // of the scissors: distance from the mast's axis, height
        internal const string Ring = "swash_ring", Still = "swash_still", Rod = "pitch_rod_", Up = "scissor_up_", Low = "scissor_low_";

        private static Transform ring, still; private static Transform[] rods, ups, lows;

        /// <summary>While the outside is dressed: what moves gets something of its own to hang on.</summary>
        internal static void Riders(Action<string, Transform> rides)
        {
            ring = still = null; if (!On) return;
            string[] all = new[] { Ring, Still }.Concat(Enumerable.Range(1, Rotor.Blades).Select(i => Rod + i)).Concat(Enumerable.Range(1, Scissors.Length).SelectMany(i => new[] { Up + i, Low + i })).ToArray(), missing = all.Where(n => Model.Find(n) == null).ToArray();
            if (missing.Length > 0) { Heli.Log.LogWarning($"{Heli.Key}: the model has no {string.Join(", ", missing)}; the pitch rods do not move."); return; }
            Model.Piece head = Model.Find(Ring); RotorShaft s = Dress.HostOf(head.Part).GetComponent<RotorShaft>(); if (s == null) { Heli.Log.LogWarning($"{Heli.Key}: {head.Part} is not the rotor's part; the pitch rods do not move."); return; }
            Transform Carrier(string name, Transform on, Vector3 at)
            {
                var t = new GameObject(Heli.Key + " " + name + " moves").transform; t.SetPositionAndRotation(Dress.World(head.At) + head.Turn * at, head.Turn); t.SetParent(on, true);
                Dress.Near.Add(name); rides(name, t); return t;      // far off the whole head is one piece again
            }
            Transform spin = s.hubRotator; ring = Carrier(Ring, spin, new Vector3(0f, RingAt, 0f)); still = Carrier(Still, s.transform, new Vector3(0f, RingAt, 0f));
            rods = Enumerable.Range(0, Rotor.Blades).Select(i => Carrier(Rod + (i + 1), spin, Foot(Hinge(i)))).ToArray();
            ups = Scissors.Select((a, i) => Carrier(Up + (i + 1), spin, Round(a, Mast))).ToArray(); lows = Scissors.Select((a, i) => Carrier(Low + (i + 1), spin, Round(a, Elbow))).ToArray();
        }

        /// <summary>Place and turn of a blade's hinge in the head's space. Blade 1 stands aft, the others follow in the turning order.</summary>
        internal static (Vector3 at, Quaternion turn) Hinge(int i) { Quaternion q = Quaternion.Euler(0f, 180f + Rotor.Direction * i * 360f / Rotor.Blades, 0f); return (q * new Vector3(0f, 0f, Rotor.HingeOffset), q); }
        private static Vector3 Foot((Vector3 at, Quaternion turn) h) { Vector3 p = h.at + h.turn * Horn; p.y = RodFoot; return p; }
        internal static Vector3 Round(float az, Vector2 p) => Quaternion.Euler(0f, az, 0f) * new Vector3(0f, p.y, p.x);

        internal static void Fit(Aircraft craft, RotorShaft s)
        {
            if (ring == null) return;
            HeadMotion m = s.gameObject.AddComponent<HeadMotion>(); m.Craft = craft; m.Shaft = s; m.Ring = ring; m.Still = still; m.Rods = rods; m.Ups = ups; m.Lows = lows; ring = still = null;
            for (int i = 0; i < s.rotors.Length; i++)
            {
                Vector3 off = s.hubRotator.InverseTransformPoint(s.rotors[i].hinge.position) - Hinge(i).at; if (off.magnitude > 0.005f) Heli.Log.LogWarning($"{Heli.Key}: blade {i + 1} is not where its pitch rod expects it, off by {off.ToString("0.000")} m.");
            }
        }

        /// <summary>The flat ring through the rods' ends: how high, and its turn. eyes: the rods' upper ends in the head's space, evenly round the mast.</summary>
        internal static void Plate(Vector3[] eyes, out float up, out Quaternion tilt)
        {
            up = 0f; float x = 0f, z = 0f, rr = 0f; foreach (Vector3 e in eyes) { up += e.y; x += e.y * e.x; z += e.y * e.z; rr += e.x * e.x + e.z * e.z; }
            up /= eyes.Length; rr *= 0.5f; tilt = Quaternion.FromToRotation(Vector3.up, new Vector3(-x / rr, 1f, -z / rr));
        }

        /// <summary>Where the scissors' elbow is, in their own plane: outwards and up from the line between the two ends.</summary>
        internal static Vector2 Bend(Vector2 from, Vector2 to, float a, float b)
        {
            Vector2 d = to - from; float n = Mathf.Clamp(d.magnitude, Mathf.Abs(a - b) + 1e-4f, a + b - 1e-4f); Vector2 u = d.normalized; float x = (a * a - b * b + n * n) / (2f * n);
            return from + u * x + new Vector2(-u.y, u.x) * Mathf.Sqrt(Mathf.Max(a * a - x * x, 0f));
        }
    }

    /// <summary>After the game and RotorFold have set the blades for this picture.</summary>
    [DefaultExecutionOrder(60)]
    internal sealed class HeadMotion : MonoBehaviour
    {
        public Aircraft Craft; public RotorShaft Shaft; public Transform Ring, Still; public Transform[] Rods, Ups, Lows;
        private Vector3[] eyes, feet;

        private void LateUpdate()
        {
            if (Craft == null || Shaft == null || Shaft.detached) { enabled = false; return; }
            if (Craft.displayDetail < 0.5f) return;      // too far off to see, as with the game's own blades
            Transform spin = Shaft.hubRotator; int n = Rods.Length;
            if (eyes == null) { eyes = new Vector3[n]; feet = new Vector3[n]; for (int i = 0; i < n; i++) { var h = HeadLinks.Hinge(i); feet[i] = h.at + h.turn * HeadLinks.Horn; feet[i].y = HeadLinks.RodFoot - HeadLinks.RingAt; } }
            for (int i = 0; i < n; i++) { if (Shaft.rotors[i] == null) { enabled = false; return; } eyes[i] = spin.InverseTransformPoint(Shaft.rotors[i].transform.TransformPoint(HeadLinks.Horn)); }
            HeadLinks.Plate(eyes, out float up, out Quaternion tilt); var mid = new Vector3(0f, HeadLinks.RingAt + up, 0f);
            Ring.localPosition = Still.localPosition = mid; Ring.localRotation = tilt; Still.localRotation = spin.localRotation * tilt * Quaternion.Inverse(spin.localRotation);      // the lower one tilts along but does not turn
            for (int i = 0; i < n; i++) { Vector3 foot = mid + tilt * feet[i]; Rods[i].localPosition = foot; Rods[i].localRotation = Quaternion.FromToRotation(Vector3.up, eyes[i] - foot); }
            float a = (HeadLinks.Elbow - HeadLinks.Mast).magnitude, b = (HeadLinks.Lug - HeadLinks.Elbow).magnitude;
            for (int i = 0; i < Ups.Length; i++)
            {
                float az = HeadLinks.Scissors[i]; Vector3 o = HeadLinks.Round(az, HeadLinks.Mast), e0 = HeadLinks.Round(az, HeadLinks.Elbow), l0 = HeadLinks.Round(az, HeadLinks.Lug), l = mid + tilt * (l0 - new Vector3(0f, HeadLinks.RingAt, 0f));
                Vector3 e = HeadLinks.Round(az, HeadLinks.Bend(HeadLinks.Mast, new Vector2(Mathf.Sqrt(l.x * l.x + l.z * l.z), l.y), a, b));
                Ups[i].localRotation = Quaternion.FromToRotation(e0 - o, e - o); Lows[i].localPosition = e; Lows[i].localRotation = Quaternion.FromToRotation(l0 - e0, l - e);
            }
        }
    }
}
