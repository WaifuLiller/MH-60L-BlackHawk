using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace HeliKit
{
    /// <summary>
    /// Burning rounds: the streaks in flight, the light where they hit, and what bounces off, all as one draw call. Knows nothing of the game (that is Tracers), so that the test project (E:\UH60\far\tracer) runs the very
    /// same code. Places are the game's global ones, which its moving origin leaves alone. Whoever uses it tells it once per physics step where the rounds are; pictures are drawn one step late, between two places that are
    /// both known, so that nothing is guessed at any frame rate and a round is never seen beyond its hit. Makes no garbage while it runs.
    /// </summary>
    internal sealed class TracerFx
    {
        internal enum Ground { Soil, Hard, Water }
        /// <summary>What a ray meets first, in global places.</summary>
        internal delegate bool Ray(Vector3 from, Vector3 way, float length, out Vector3 at, out Vector3 normal);

        // --- the camera. The video's streaks have gaps of 2 to 3 times their length. At 50 shots a second, every fifth lit, they are a tenth of a second apart, so its shutter was open for 0.1 / 3.5 s.
        internal const float Exposure = 1f / 35f;
        /// <summary>By day a shutter is quicker: short dashes, no bars of light.</summary>
        internal static float DayExposure = 1f / 140f;
        // --- the flame
        internal const float Wide = 0.035f;                 // half width of the burning tail, m
        internal const float Lights = 0.006f, Full = 0.040f;      // seconds after the shot: begins to burn, burns fully (5 and 34 m)
        internal const float BurnsTo = 900f;                // m, M62
        internal const float Early = 0.06f;                 // share of duds that go out on the way
        internal const float Dies = 0.16f;                  // seconds from full light to nothing
        // --- after the hit
        internal const float Drag = 0.0083f;                // 1/m: 0.5 x 1.2 kg/m3 x 1.1 x 1.2 cm2 / 9.5 g, a bullet tumbling
        private const float Gravity = 9.81f;
        private const int Rounds = 1024, Sparks = 2048, Glows = 256, Kept = 8;

        private struct Round { internal object Who; internal int Count, Still; internal double Born, Out, End; internal float Bright, Seed, Late; internal Vector3 Speed, Carried; internal bool Over; }
        private struct Spark { internal Vector3 P0, P1, V, N; internal double Born; internal float T0, Burn, Light, Seed, Plane, Due, Size; internal bool Main, Has, Rests; }
        private struct Glow { internal Vector3 At, N; internal double Born; internal float Light, Dust, Size, Seed; }
        private struct Item { internal Vector3 A; internal float Wide; internal Vector3 B; internal float Kind; internal Vector4 L, N; }

        private readonly Round[] rounds = new Round[Rounds]; private readonly Vector3[] path = new Vector3[Rounds * Kept]; private readonly double[] when = new double[Rounds * Kept];
        private readonly Spark[] sparks = new Spark[Sparks]; private readonly Glow[] glows = new Glow[Glows]; private readonly Item[] items = new Item[Rounds + 2 * Sparks + Glows];
        private int roundCount, sparkCount, glowCount, shown; private double now; private float step = 0.02f;
        private readonly ComputeBuffer buffer; private readonly Material paint; private readonly MaterialPropertyBlock block = new MaterialPropertyBlock(); private readonly System.Random dice; private Vector3 low, high;
        private static readonly int itemsId = Shader.PropertyToID("_Items"), lookId = Shader.PropertyToID("_Look"), holdId = Shader.PropertyToID("_Hold"), dayId = Shader.PropertyToID("_Day"), sunId = Shader.PropertyToID("_ByDay"), hazeId = Shader.PropertyToID("_HazeDensity"), cloudsId = Shader.PropertyToID("_Clouds");

        /// <summary>Set by the user of it: for the ground under what bounces.</summary>
        internal Ray Look; internal Vector3 Wind;
        /// <summary>Set by the test only: draws for one camera.</summary>
        internal Camera Only;
        internal int RoundCount => roundCount; internal int SparkCount => sparkCount; internal int Shown => shown; internal bool Idle => roundCount == 0 && sparkCount == 0 && glowCount == 0;

        /// <summary>Throws when the graphics card refuses the shader.</summary>
        internal TracerFx(Shader shader, int seed)
        {
            if (shader == null || !shader.isSupported) throw new NotSupportedException("the shader GunTracer is missing or not supported on " + SystemInfo.graphicsDeviceType);
            dice = new System.Random(seed); paint = new Material(shader) { name = "HeliKit GunTracer", hideFlags = HideFlags.HideAndDontSave }; buffer = new ComputeBuffer(items.Length, 64);
        }
        internal void Dispose() { Clear(); buffer.Release(); if (paint != null) UnityEngine.Object.DestroyImmediate(paint); }
        internal void Clear() { for (int i = 0; i < roundCount; i++) rounds[i].Who = null; roundCount = sparkCount = glowCount = shown = 0; }

        private float Dice(float from, float to) => from + (to - from) * (float)dice.NextDouble();
        private Vector3 Anywhere() { for (; ; ) { var v = new Vector3(Dice(-1f, 1f), Dice(-1f, 1f), Dice(-1f, 1f)); if (v.sqrMagnitude <= 1f) return v; } }

        // --- once per physics step: Begin, then Add, Move, Stop, Hit for the rounds, then End

        /// <summary>time: of the step just done.</summary>
        internal void Begin(double time, float dt) { now = time; step = Mathf.Max(dt, 1e-4f); }

        /// <summary>How long it burns: as long as it needs for 900 m with the game's own drag (speed lost per second = fall x speed x speed).</summary>
        internal static float BurnTime(float speed, float fall) => fall * BurnsTo < 1e-3f ? BurnsTo / Mathf.Max(speed, 1f) : Mathf.Min(6f, (Mathf.Exp(Mathf.Min(fall * BurnsTo, 5f)) - 1f) / (fall * Mathf.Max(speed, 1f)));

        // A round becomes known only when the game has flown it for one or two whole steps: 17 to 25 m out, and ahead of its own muzzle flash. At full speed nobody sees that, in slow motion the streak springs up in mid-air. So it
        // is shown that much later, from the barrel as the barrel moves on, and catches up with the real one in the next quarter of a second.
        internal const float CatchUp = 0.25f;
        /// <summary>Whole steps in the age a round has when it becomes known. The rest of it is when, within its step, the shot fell; the flash knows that too.</summary>
        internal static float LateBy(float age, float dt) => Mathf.Floor(age / Mathf.Max(dt, 1e-4f) + 1e-3f) * dt;
        /// <summary>By how much the picture of the round is behind it at that moment.</summary>
        private static float Behind(in Round r, double t) { if (r.Late <= 0f) return 0f; float u = Mathf.Clamp01((float)(t - r.Born - r.Late) / CatchUp); return r.Late * (1f - u * u * (3f - 2f * u)); }
        /// <summary>When the picture is where the round was then.</summary>
        private static double Seen(in Round r, double t) { double s = t + Behind(r, t); for (int k = 0; k < 6; k++) s = t + Behind(r, s); return s; }

        /// <summary>A new round, fired there and then. late: see LateBy; carried: the speed of the gun itself. False when there is no room.</summary>
        internal bool Add(object who, Vector3 muzzle, double fired, Vector3 speed, float burn, float late = 0f, Vector3 carried = default)
        {
            if (roundCount == Rounds) return false; int i = roundCount++; ref Round r = ref rounds[i]; r = default; r.Who = who; r.Born = fired; r.Speed = speed; r.Late = Mathf.Min(late, 0.08f); r.Carried = carried; r.Bright = Dice(0.75f, 1.25f); r.Seed = Dice(0f, 1f);
            r.Out = fired + burn * (dice.NextDouble() < Early ? Dice(0.25f, 0.85f) : Dice(0.92f, 1.10f)); Put(i, muzzle, fired); return true;
        }
        internal object Who(int i) => rounds[i].Who;
        internal Vector3 Speed(int i) => rounds[i].Speed;
        /// <summary>Still being followed: neither hit nor gone.</summary>
        internal bool Flies(int i) => !rounds[i].Over;
        private void Put(int i, Vector3 at, double time) { int n = rounds[i].Count++; path[i * Kept + n % Kept] = at; when[i * Kept + n % Kept] = time; }
        private Vector3 Last(int i, out double time) { int k = i * Kept + (rounds[i].Count - 1) % Kept; time = when[k]; return path[k]; }

        /// <summary>Where it is now. One that has not moved for some steps has been forgotten by the game and ends.</summary>
        internal void Move(int i, Vector3 at, Vector3 speed)
        {
            ref Round r = ref rounds[i]; if (Last(i, out double t) == at) { if (++r.Still > 3) Stop(i); return; } r.Still = 0; if (now > t) { Put(i, at, now); r.Speed = speed; }
        }
        /// <summary>Gone in the air.</summary>
        internal void Stop(int i) { ref Round r = ref rounds[i]; r.Over = true; r.Who = null; Last(i, out r.End); }

        /// <summary>It met something there. The moment follows from the way it still had to go.</summary>
        internal void Hit(int i, Vector3 at, Vector3 normal, Ground on)
        {
            ref Round r = ref rounds[i]; Vector3 from = Last(i, out double t), way = at - from; float v = Mathf.Max(r.Speed.magnitude, 1f); t += Math.Min(way.magnitude / v, 2.0 * step); Put(i, at, t); r.End = t; r.Over = true; r.Who = null;
            float light = Light(r, t); if (light < 0.02f) return; t = Seen(r, t); Vector3 dir = r.Speed / v; normal = normal.sqrMagnitude > 0.5f ? normal : Vector3.up; if (Vector3.Dot(dir, normal) > 0f) normal = -normal;
            float dust = on == Ground.Soil ? 1f : on == Ground.Water ? 0.35f : 0.25f;
            if (glowCount < Glows) glows[glowCount++] = new Glow { At = at, N = normal, Born = t, Light = light * Dice(0.6f, 1.3f), Dust = dust, Size = Dice(0.75f, 1.3f), Seed = Dice(0f, 60f) };
            if (on != Ground.Water) for (int n = dice.Next(2, 6); n > 0; n--) Throw(at, normal, (normal * Dice(0.3f, 1.2f) + Anywhere()) * Dice(4f, 16f), t, Dice(0.08f, 0.38f), light * Dice(0.05f, 0.25f), false);

            // Bouncing. Pushed back out of the ground with a share of the speed it came in with, and braked along it by as much as it is pushed: friction. So a flat hit goes on low and fast, and a steep one stays or is thrown up slowly.
            float into = -Vector3.Dot(dir, normal), angle = Mathf.Asin(Mathf.Clamp01(into)) * Mathf.Rad2Deg, steep = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(9f, 36f, angle)); bool hard = on == Ground.Hard;
            float chance = on == Ground.Water ? 0.6f * (1f - Mathf.InverseLerp(5f, 9f, angle)) : Mathf.Lerp(0.96f, hard ? 0.55f : 0.42f, steep); if (dice.NextDouble() >= chance) return;
            bool wild = dice.NextDouble() < 0.12;      // it met a stone
            float back = Mathf.Lerp(Dice(0.6f, 1.7f), Dice(0.05f, hard ? 0.30f : 0.19f), steep), rub = hard ? Dice(0.5f, 1.4f) : Dice(1.1f, 2.4f); if (wild) back = Mathf.Max(back, Dice(0.08f, 0.2f) / Mathf.Max(into, 0.05f));
            Vector3 along = dir + normal * into; float flat = along.magnitude, left = Mathf.Max(flat - rub * into * (1f + back), 0.03f * flat); if (flat > 1e-4f) along /= flat;
            Vector3 push = Anywhere(); push -= normal * Vector3.Dot(push, normal); float up = back * into, all = left + up;
            Vector3 speed = (along * left + normal * up + push * (all * Mathf.Lerp(0.22f, 0.75f, wild ? 1f : steep))) * v; float climb = Vector3.Dot(speed, normal); if (climb < 0.02f * v * all) speed += normal * (0.02f * v * all - climb);
            Throw(at, normal, speed, t, Mathf.Lerp(Dice(0.8f, 2.5f), Dice(0.5f, 2.4f), steep), Mathf.Max(light, 0.5f) * Dice(0.7f, 1.5f), true);
        }

        private void Throw(Vector3 at, Vector3 normal, Vector3 speed, double time, float burn, float light, bool main)
        {
            if (sparkCount == Sparks) return; ref Spark s = ref sparks[sparkCount++]; at += normal * 0.12f;
            s = new Spark { P0 = at, P1 = at, V = speed, N = normal, Plane = Vector3.Dot(at, normal) - 0.10f, Has = true, Born = time, Burn = burn, Light = light, Seed = Dice(0f, 100f), Main = main, Size = main ? 1f : 0.5f };
        }

        /// <summary>Flies all that bounced one step on and forgets what is over.</summary>
        internal void End()
        {
            for (int i = 0; i < sparkCount; i++) { Fly(ref sparks[i]); if (now - step - Exposure - sparks[i].Born > sparks[i].Burn) sparks[i--] = sparks[--sparkCount]; }
            for (int i = 0; i < glowCount; i++) if (now - step - Exposure - glows[i].Born > 0.6) glows[i--] = glows[--glowCount];
            for (int i = 0; i < roundCount; i++)
            {
                double end = rounds[i].Over ? Math.Min(rounds[i].End, rounds[i].Out) : rounds[i].Out; if (now - step - Exposure <= end + rounds[i].Late) continue;
                int last = --roundCount; if (i != last) { rounds[i] = rounds[last]; Array.Copy(path, last * Kept, path, i * Kept, Kept); Array.Copy(when, last * Kept, when, i * Kept, Kept); } rounds[last].Who = null; i--;
            }
        }

        private void Fly(ref Spark s)
        {
            float dt = Mathf.Min((float)(now - s.Born), step); s.T0 = dt; s.P0 = s.P1; if (dt <= 0f || s.Rests) return;
            // What lies ahead is asked for a quarter of a second at a time. The small ones know only the surface they come from.
            if (s.Main && Look != null && (s.Due -= dt) <= 0f)
            {
                const float ahead = 0.25f; s.Due = ahead; float slow = 1f / (1f + Drag * s.V.magnitude * ahead * 0.5f); Vector3 way = s.V * (ahead * slow) + Vector3.down * (0.5f * Gravity * ahead * ahead); float far = way.magnitude + 0.5f;
                if (Look(s.P1 + s.N * 0.05f, way / (far - 0.5f), far, out Vector3 at, out Vector3 n)) { s.N = n; s.Plane = Vector3.Dot(at, n) + 0.02f; s.Has = true; } else s.Has = Vector3.Dot(s.V, s.N) < 0f && s.Has;
            }
            for (int k = s.V.sqrMagnitude > 10000f ? 4 : 1, j = k; j > 0; j--)
            {
                float h = dt / k; Vector3 rel = s.V - Wind; s.V = Wind + rel / (1f + Drag * rel.magnitude * h); s.V.y -= Gravity * h; s.P1 += s.V * h; if (!s.Has) continue;
                float under = Vector3.Dot(s.P1, s.N) - s.Plane, into = -Vector3.Dot(s.V, s.N); if (under >= 0f || into <= 0f) continue;
                s.P1 -= s.N * under; Vector3 along = s.V + s.N * into; if (into < 2.5f) { s.V = Vector3.zero; s.Rests = true; break; }
                s.V = along * Dice(0.35f, 0.7f) + s.N * (into * Dice(0.15f, 0.38f)) + Anywhere() * (0.08f * into);
            }
        }

        // --- pictures

        // 0..1.2: catches fire, burns, goes out.
        private static float Light(in Round r, double t)
        {
            float a = (float)(t - r.Born), b = (float)(r.Out - t); if (a <= Lights || b <= 0f) return 0f; float on = Mathf.Clamp01((a - Lights) / (Full - Lights)), off = Mathf.Clamp01(b / Dies); return r.Bright * on * on * off * off * (3f - 2f * off);
        }
        private Vector3 At(int i, double t)
        {
            int n = rounds[i].Count, first = Math.Max(0, n - Kept), k = n - 1; while (k > first && when[i * Kept + k % Kept] > t) k--; int a = i * Kept + k % Kept; if (k == n - 1 || t <= when[a]) return path[a];
            int b = i * Kept + (k + 1) % Kept; return Vector3.LerpUnclamped(path[a], path[b], (float)((t - when[a]) / Math.Max(when[b] - when[a], 1e-6)));
        }
        private void Show(Vector3 a, Vector3 b, float wide, float kind, Vector4 l, Vector4 n, float room)
        {
            if (shown == items.Length) return; ref Item o = ref items[shown++]; o.A = a; o.B = b; o.Wide = wide; o.Kind = kind; o.L = l; o.N = n; Vector3 r = new Vector3(room, room, room); low = Vector3.Min(low, Vector3.Min(a, b) - r); high = Vector3.Max(high, Vector3.Max(a, b) + r);
        }

        /// <summary>
        /// Once a frame. time: the frame's, not yet the step late. eye: the camera's speed, for what flies about after a hit. origin: where the global zero lies now. gain: brightness of the flames, 1 by day; most: where a pixel is full; both lower at night, when the game's picture glows more.
        /// </summary>
        internal void Draw(double time, Vector3 eye, Vector3 origin, float day, float haze, bool clouds)
        {
            shown = 0; if (Idle) return; float open_ = Mathf.Lerp(Exposure, DayExposure, day); double t1 = time - step, t0 = t1 - open_; low = Vector3.one * 1e9f; high = -low;
            for (int i = 0; i < roundCount; i++)
            {
                ref Round r = ref rounds[i]; double end = r.Over ? Math.Min(r.End, r.Out) : r.Out, a = Math.Max(t0, r.Born + r.Late + Lights), b = Math.Min(t1, Seen(r, end)); if (b - a < 1e-5) continue; float ha = Behind(r, a), hb = Behind(r, b);
                // As it lies on the film of a camera that goes along with the helicopter, whatever camera it is: so the streak always points back to the gun. The speed the game's cameras tell is a different thing in each of them,
                // and in slow motion or from a camera of another mod the streaks lay across the line of fire.
                Vector3 p = At(i, a - ha) + r.Carried * (ha + (float)(t1 - a)) + origin, q = At(i, b - hb) + r.Carried * (hb + (float)(t1 - b)) + origin; float la = Light(r, a - ha), lb = Light(r, b - hb); if (la + lb > 1e-3f) Show(p, q, Wide, 0f, new Vector4(la, lb, (float)(b - a) / open_, 0f), default, 1f);
            }
            for (int i = 0; i < sparkCount; i++)
            {
                ref Spark s = ref sparks[i]; float age = (float)(t1 - s.Born); if (age <= 0f || s.Main && s.Seed > 100f * Mathf.Lerp(1f, DayBounce, day)) continue; float open = Mathf.Min(age, open_), burn = s.Burn * (s.Main ? Mathf.Lerp(1f, DayBurn, day) : 1f), from = Mathf.Max(age - burn, 0f); if (from >= open) continue;
                float back = (float)(now - t1), x = s.T0 > 1e-5f ? Mathf.Clamp01(1f - back / s.T0) : 1f; Vector3 p = Vector3.LerpUnclamped(s.P0, s.P1, x) + origin, v = s.V - eye; float u = Mathf.Clamp01(age / burn), flame = s.Light * (1f - 0.35f * u) * Mathf.Clamp01((1f - u) * 5f) * (0.88f + 0.12f * Mathf.Sin(age * 71f + s.Seed) * Mathf.Sin(age * 43f + s.Seed * 3f)); flame *= Mathf.Clamp01((1f - u) * 5f);
                Show(p - v * open, p - v * from, Wide * s.Size, 0f, new Vector4(flame, flame, (open - from) / open_, 1f), default, 1f);
                if (s.Main && s.Has) { float high_ = Vector3.Dot(p - origin, s.N) - s.Plane; if (high_ < 2.5f) Show(p - s.N * high_, p, 0.5f, 1f, new Vector4(0f, 0.3f, 0.35f * flame / (1f + 3f * high_ * high_), 4f), s.N, 4f); }
            }
            for (int i = 0; i < glowCount; i++)
            {
                ref Glow g = ref glows[i]; float b = (float)(t1 - g.Born), a = Mathf.Max(b - open_, 0f); if (b <= 0f) continue; const float fades = 0.08f; float mean = g.Light * fades * (Mathf.Exp(-a / fades) - Mathf.Exp(-b / fades)) / open_ * Mathf.Clamp01((0.5f - a) * 5f);
                float wide = (3f + 6f * Mathf.Sqrt(Mathf.Min(b, 0.4f))) * g.Size; Show(g.At + origin, g.At + origin, wide, 1f, new Vector4(mean * g.Dust, 0.34f * wide, mean * 1.6f, 14f), new Vector4(g.N.x, g.N.y, g.N.z, g.Seed), 18f);
            }
            if (shown == 0) return; buffer.SetData(items, 0, 0, shown); paint.SetVector(lookId, new Vector4(NightMost, NightLight, Thin, Glowing * Mathf.Lerp(1f, DayGlow, day))); paint.SetFloat(dayId, day); paint.SetVector(sunId, new Vector4(DayLight, DayHold, DayMost, DayThin)); paint.SetFloat(holdId, NightHold); paint.SetFloat(hazeId, haze); paint.SetFloat(cloudsId, clouds ? 1f : 0f); block.SetBuffer(itemsId, buffer);
            var box = new Bounds(); box.SetMinMax(low, high); Graphics.DrawProcedural(paint, box, MeshTopology.Triangles, 24, shown, Only, block, ShadowCastingMode.Off, false, 0);
        }
        /// <summary>For trying out: light of the flame and of what it lights up (1 = white paper in full sun), and the thinnest line, half, in thousandths of the picture's height.</summary>
        // Light of the flame; Hold: the most of it that reaches one place in the picture. Without that the faint skirts of a bright point saturate too and it swells up to a fat glowing bolt. Most: what one pixel can show, by day too low for bloom.
        /// <summary>Sine of the sun's height where the look of the night ends and that of the day begins. Not the game's ambient light: the moon and the clouds change that, and a moonlit night then counts as day.</summary>
        internal const float NightTo = 0.06f, DayFrom = 0.17f;
        internal static float NightLight = 700f, DayLight = 800f, NightHold = 2f, DayHold = 30f, NightMost = 1.6f, DayMost = 6f, Glowing = 0.17f, DayGlow = 0.2f, Thin = 0.6f, DayThin = 0.75f;
        // By day most of what bounces is not seen: a share of it burns brightly enough, and that not for as long as at night, when the last glow still shows.
        internal static float DayBounce = 0.3f, DayBurn = 0.5f;
    }
}
