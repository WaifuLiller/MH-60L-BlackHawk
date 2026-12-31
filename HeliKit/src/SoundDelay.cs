using System;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// What a listener hears now of a gun that fired a while ago: a ring of where the gun was and whether it fired, read back at the moment whose sound arrives now. Knows nothing of the game, so that the test (E:\UH60\far\sound\test) runs
    /// the very same code. Places are the game's global ones, which its moving origin leaves alone; times are game time, so slow motion slows the sound's journey too.
    /// </summary>
    internal sealed class SoundDelay
    {
        internal const float Speed = 340f;          // m/s, the game's own figure for explosions
        /// <summary>Metres that cost no time. Up to here the game's own, undelayed sound of the gun is heard; as ours is not late here either, the one can take over from the other in the middle of fire.</summary>
        internal const float Free = 60f, Blend = 36f;
        private const float Every = 0.04f; private const int Size = 1024;      // 40 s: more than sound needs for 12 km

        private readonly float[] time = new float[Size]; private readonly Vector3[] place = new Vector3[Size]; private readonly bool[] fires = new bool[Size];
        private int count, seen; private bool heardBefore; private float steady;      // count: entries ever made; the newest is count - 1

        /// <summary>Fire arrives now; it began or ended to be heard in this step (both: a burst shorter than a step); the listener was put somewhere else, so nothing began or ended, it only is so.</summary>
        internal bool On, Started, Ended, Cut;
        /// <summary>Metres the sound that arrives now has come, and where from.</summary>
        internal float Range; internal Vector3 From;
        /// <summary>The Doppler shift that belongs to it.</summary>
        internal float Pitch = 1f;
        /// <summary>Game time of the last fire put in.</summary>
        internal float LastFire = float.NegativeInfinity;

        internal void Clear() { count = seen = 0; heardBefore = On = Started = Ended = Cut = false; Pitch = steady = 1f; LastFire = float.NegativeInfinity; }

        /// <summary>Once a frame: the gun as it is now.</summary>
        internal void Add(float t, Vector3 at, bool on)
        {
            if (on) LastFire = t;
            // The newest entry moves along with the gun until it is far enough from the one before; a change always gets its own.
            int n = count - 1; bool move = count > 1 && fires[n % Size] == on && fires[(n - 1) % Size] == on && t - time[(n - 1) % Size] < Every;
            if (!move) { n = count++; if (count > 1 << 30) { count -= 1 << 29; seen -= 1 << 29; n = count - 1; } }
            n %= Size; time[n] = t; place[n] = at; fires[n] = on;
        }

        /// <summary>Once a frame after Add: what arrives at the ear.</summary>
        internal void Hear(float t, float dt, Vector3 ear)
        {
            Started = Ended = Cut = false; if (count == 0) return;
            // Sound sent later arrives later as long as the gun is slower than sound: halve the ring until the last entry whose sound is here is found.
            int lo = Math.Max(0, count - Size), hi = count - 1, oldest = lo;
            while (lo < hi) { int m = (lo + hi + 1) / 2, k = m % Size; if (time[k] + Late(place[k], ear) <= t) lo = m; else hi = m - 1; }
            int a = lo % Size, b = (lo + 1) % Size; Vector3 p = place[a]; bool early = lo == oldest && time[a] + Late(p, ear) > t;      // from before the first entry: silence
            if (!early && lo < count - 1)
            {
                float x = time[a] + Late(place[a], ear), y = time[b] + Late(place[b], ear); p = Vector3.Lerp(place[a], place[b], y > x ? (t - x) / (y - x) : 0f);
            }
            float r = Distance(p, ear); if (!heardBefore) { heardBefore = true; Range = r; seen = oldest - 1; }      // fire in the first entry begins now
            float step = r - Range; Cut = Mathf.Abs(step) > 0.9f * Speed * dt + 5f; Range = r; From = p;
            if (Cut) { On = !early && fires[a]; steady = 1f; }
            else
            {
                if (!early) for (int i = Math.Max(seen + 1, oldest); i <= lo; i++) if (fires[i % Size] != On) { On = !On; if (On) Started = true; else Ended = true; }
                steady = Mathf.Lerp(steady, Mathf.Clamp(1f - step / (Speed * dt), 0.5f, 2f), Mathf.Min(1f, dt / 0.08f));
            }
            // -1: not even the first entry has arrived, so that its fire still counts as a beginning.
            seen = early ? oldest - 1 : Cut ? lo : Math.Max(seen, lo); Pitch = steady;
        }

        internal static float Late(Vector3 at, Vector3 ear) => Mathf.Max(0f, Distance(at, ear) - Free) / Speed;
        private static float Distance(Vector3 a, Vector3 b) { float x = a.x - b.x, y = a.y - b.y, z = a.z - b.z; return Mathf.Sqrt(x * x + y * y + z * z); }
    }

    /// <summary>How loud and how dull a gun's sounds are over the distance. The far one stands for 1.5 km (UH60\sound\far.py). With a middle one (UH60\sound\mid.py) the near sound goes over into that, and that into the far one; how loud it is all together stays the same.</summary>
    internal static class FarMix
    {
        internal const float From = 250f, Full = 900f, Stands = 1500f;      // near sound alone up to From, far one alone past Full
        internal const float MidFrom = 100f, MidFull = 250f, MidOut = 900f, MidGone = 1800f, MidStands = 400f;      // with a middle sound: it comes in, is alone, goes out, is gone
        // Louder than life, as the author wants it: 0.8 and 0.75 (4.5 dB for every doubling) were measured by ear and formula; this is 6 dB more at 1.5 km, 9 dB at 4 km, and the loudest that never grows with distance.
        private const float Level = 0.8f, Slope = 0.36f;

        /// <summary>0 up to From, 1 past Full, even steps for even ratios of distance.</summary>
        private static float Farness(float r) => Part(r, From, Full);
        private static float Part(float r, float a, float b) => Mathf.Clamp01(Mathf.Log(Mathf.Max(r, 1f) / a) / Mathf.Log(b / a));
        /// <summary>The share of the game's own sources, which are not late.</summary>
        internal static float Own(float d) => Mathf.Cos(0.5f * Mathf.PI * Mathf.InverseLerp(SoundDelay.Blend, SoundDelay.Free, d));
        /// <summary>The share of the late near sound; the source's own curve does the rest.</summary>
        internal static float Near(float r, bool mid = false) { float f = mid ? Part(r, MidFrom, MidFull) : Farness(r); return f >= 1f ? 0f : Mathf.Sin(0.5f * Mathf.PI * Mathf.InverseLerp(SoundDelay.Blend, SoundDelay.Free, r)) * Mathf.Cos(0.5f * Mathf.PI * f); }
        /// <summary>All of the middle sound's loudness. Below From it grows as the near sound does at the gun.</summary>
        internal static float Mid(float r, float reach)
        {
            float f = Part(r, MidFrom, MidFull), g = Part(r, MidOut, MidGone); if (f <= 0f || g >= 1f) return 0f;
            return Level * Mathf.Pow(From / r, r < From ? 1f : Slope) * Mathf.Sin(0.5f * Mathf.PI * f) * Mathf.Cos(0.5f * Mathf.PI * g) * Reach(r, reach);
        }
        private static float Reach(float r, float reach) => 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(reach * 2f / 3f, reach, r));
        /// <summary>All of the far sound's loudness; gone at reach, going from two thirds of it.</summary>
        internal static float Far(float r, float reach, bool mid = false)
        {
            float f = mid ? Part(r, MidOut, MidGone) : Farness(r); if (f <= 0f || r >= reach) return 0f;
            return Level * Mathf.Pow(From / r, Slope) * Mathf.Sin(0.5f * Mathf.PI * f) * Reach(r, reach);
        }
        /// <summary>Hz where the air has taken 5 dB over this many metres (ISO 9613: about 5 dB a kilometre at 1 kHz, growing nearly with the pitch).</summary>
        internal static float Air(float metres) => metres <= 45f ? 22000f : Mathf.Max(1e6f / metres, 300f);
        internal static float NearAir(float r) => Air(r - From);
        internal static float MidAir(float r) => Air(r - MidStands);
        internal static float FarAir(float r) => Air(r - Stands);
    }
}
