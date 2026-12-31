using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HeliKit
{
    /// <summary>
    /// How the empty cases and links leave the gun: recorded ways through the horn from a simulation (E:\UH60\brass\sim), in the gun's frame and without gravity. shells.trk: magic, version, number of cases, of links, samples, seconds
    /// between them; then every way: place and turn for each sample, speed and turning at the end.
    /// </summary>
    internal sealed class ShellTracks
    {
        /// <summary>The horn's mouth and the way it throws, in the gun's frame.</summary>
        internal static readonly Vector3 Mouth = new Vector3(-0.148f, -0.036f, 0.056f), Way = new Vector3(-0.7225f, -0.6724f, -0.1606f).normalized;
        internal readonly int Cases, Links, Samples; internal readonly float Step, End;
        internal readonly float[] Out;      // seconds until all of it is out of the horn (set by ShellLook, which knows the shapes)
        internal readonly Vector3[] Speed, Turning; private readonly Vector3[] at; private readonly Quaternion[] turn;

        internal ShellTracks(byte[] f)
        {
            if (f.Length < 24 || BitConverter.ToInt32(f, 0) != 0x4B525453 || BitConverter.ToInt32(f, 4) != 1) throw new FormatException("shells.trk is not what it should be");
            Cases = BitConverter.ToInt32(f, 8); Links = BitConverter.ToInt32(f, 12); Samples = BitConverter.ToInt32(f, 16); Step = BitConverter.ToSingle(f, 20); int k = 24;
            if (Cases < 1 || Links < 1 || Samples < 2 || !(Step > 0f) || 24L + ((long)Cases + Links) * (Samples * 28L + 24L) != f.Length) throw new FormatException("shells.trk has the wrong size");
            int n = Cases + Links; End = (Samples - 1) * Step; Out = new float[n]; Speed = new Vector3[n]; Turning = new Vector3[n]; at = new Vector3[n * Samples]; turn = new Quaternion[n * Samples];
            float F() { float x = BitConverter.ToSingle(f, k); k += 4; if (float.IsNaN(x) || float.IsInfinity(x)) throw new FormatException("shells.trk holds something that is not a number"); return x; }
            for (int i = 0; i < n; i++)
            {
                for (int s = i * Samples; s < (i + 1) * Samples; s++) { at[s] = new Vector3(F(), F(), F()); turn[s] = new Quaternion(F(), F(), F(), F()); }
                Speed[i] = new Vector3(F(), F(), F()); Turning[i] = new Vector3(F(), F(), F());
            }
        }

        internal void At(int i, float time, out Vector3 p, out Quaternion q, out Vector3 v)
        {
            float x = Mathf.Clamp(time / Step, 0f, Samples - 1.001f); int a = i * Samples + (int)x; x -= (int)x;
            p = Vector3.LerpUnclamped(at[a], at[a + 1], x); q = Quaternion.SlerpUnclamped(turn[a], turn[a + 1], x); v = (at[a + 1] - at[a]) / Step;
        }
    }

    /// <summary>What happens on the ground, for cases [0] and links [1], on soil and on something hard. From the simulation E:\UH60\brass\sim\ground.py (ground.json; friction and bounce of the materials assumed there). Up, Along and Slide are set
    /// so that the cheap bounce below gives its number of touches, way and time until they lie still (E:\UH60\brass\ground\check.py); Spin is as simulated.</summary>
    internal sealed class ShellGround
    {
        internal struct On { internal float Up, Along, Spin, Slide; internal int Most; }      // share of the speed kept away from the ground, along it, of the turning; how fast it stops sliding, 1/s; touches at most
        internal readonly On[] Soil = { new On { Up = 0.14f, Along = 0.64f, Spin = 0.72f, Slide = 5.5f, Most = 2 }, new On { Up = 0.24f, Along = 0.60f, Spin = 0.43f, Slide = 8f, Most = 3 } };
        internal readonly On[] Hard = { new On { Up = 0.26f, Along = 0.85f, Spin = 0.59f, Slide = 1.2f, Most = 3 }, new On { Up = 0.34f, Along = 0.77f, Spin = 0.26f, Slide = 5f, Most = 5 } };
    }

    /// <summary>
    /// How far a spot beside the helicopter is from its drawn skin, wheels, legs and gun mounts, in model space: hull.sdf, made by E:\UH60\brass\code\tools\hull_field.py. The game's own coarse shapes know neither wheels nor mounts and lie up to
    /// 15 cm inside the skin, so pieces would sink in or turn back in the air.
    /// </summary>
    internal sealed class ShellHull
    {
        private struct Field { internal int Wings, Nx, Ny, Nz, First; internal Vector3 Low; internal float Cell; }
        private readonly Field[] fields; private readonly sbyte[] all; internal const float Far = 0.25f;

        internal ShellHull(byte[] f)
        {
            if (f.Length < 12 || BitConverter.ToInt32(f, 0) != 0x46534853 || BitConverter.ToInt32(f, 4) != 1) throw new FormatException("hull.sdf is not what it should be");
            int n = BitConverter.ToInt32(f, 8); long sum = 0; if (n < 1 || n > 16 || f.Length < 12 + n * 32) throw new FormatException("hull.sdf is cut short"); fields = new Field[n];
            for (int i = 0; i < n; i++)
            {
                int k = 12 + i * 32; ref Field a = ref fields[i]; a.Wings = BitConverter.ToInt32(f, k); a.Nx = BitConverter.ToInt32(f, k + 4); a.Ny = BitConverter.ToInt32(f, k + 8); a.Nz = BitConverter.ToInt32(f, k + 12);
                a.Low = new Vector3(BitConverter.ToSingle(f, k + 16), BitConverter.ToSingle(f, k + 20), BitConverter.ToSingle(f, k + 24)); a.Cell = BitConverter.ToSingle(f, k + 28); a.First = (int)sum;
                if (a.Nx < 2 || a.Ny < 2 || a.Nz < 2 || !(a.Cell > 0f)) throw new FormatException("hull.sdf is broken"); sum += (long)a.Nx * a.Ny * a.Nz;
            }
            if (12 + n * 32 + sum != f.Length) throw new FormatException("hull.sdf has the wrong size"); all = new sbyte[sum]; Buffer.BlockCopy(f, 12 + n * 32, all, 0, (int)sum);
        }

        /// <summary>Metres to the skin, at most Far, below 0 inside; n: the way out. wings: the stub wings that are on, as bits, and from 1 << 16 on what can be taken off and is there (SkinTable.Version.Brass); a field of the file has the bits of those it belongs to, 0 what is always there.</summary>
        internal float At(Vector3 p, int wings, out Vector3 n)
        {
            float d = Far; n = new Vector3(0f, 1f, 0f);
            for (int i = 0; i < fields.Length; i++)
            {
                ref Field a = ref fields[i]; if (a.Wings != 0 && (a.Wings & wings) == 0) continue; float x = (p.x - a.Low.x) / a.Cell, y = (p.y - a.Low.y) / a.Cell, z = (p.z - a.Low.z) / a.Cell; if (!(x >= 0f && y >= 0f && z >= 0f && x < a.Nx - 1 && y < a.Ny - 1 && z < a.Nz - 1)) continue;
                int ix = (int)x, iy = (int)y, iz = (int)z, k = a.First + (iz * a.Ny + iy) * a.Nx + ix, up = a.Nx, on = a.Nx * a.Ny; x -= ix; y -= iy; z -= iz;
                float c000 = all[k], c100 = all[k + 1], c010 = all[k + up], c110 = all[k + up + 1], c001 = all[k + on], c101 = all[k + on + 1], c011 = all[k + on + up], c111 = all[k + on + up + 1];
                float a00 = c000 + (c100 - c000) * x, a10 = c010 + (c110 - c010) * x, a01 = c001 + (c101 - c001) * x, a11 = c011 + (c111 - c011) * x, b0 = a00 + (a10 - a00) * y, b1 = a01 + (a11 - a01) * y, e = (b0 + (b1 - b0) * z) * 0.002f; if (e >= d) continue;
                d = e; float gx = ((c100 - c000) * (1f - y) + (c110 - c010) * y) * (1f - z) + ((c101 - c001) * (1f - y) + (c111 - c011) * y) * z, gy = (a10 - a00) * (1f - z) + (a11 - a01) * z, gz = b1 - b0, l = Mathf.Sqrt(gx * gx + gy * gy + gz * gz); n = l > 1e-3f ? new Vector3(gx / l, gy / l, gz / l) : new Vector3(Mathf.Sign(p.x), 0f, 0f);
            }
            return d;
        }
        /// <summary>Nothing of it lies below or behind here any more.</summary>
        internal static bool Past(Vector3 p) => p.y < -0.3f || p.z < -3f || p.z > 4f || Mathf.Abs(p.x) > 4f;
    }

    /// <summary>A shape as read from its file, all its parts as one.</summary>
    internal struct ShellShape { internal Vector3[] Points, Normals; internal Vector4[] Tangents; internal Vector2[] Uvs; internal int[] Triangles; }

    /// <summary>What all guns share: shader, pictures, shapes, the recorded ways. Knows nothing of the game, so that the test project (E:\UH60\brass\code) runs the very same code.</summary>
    internal sealed class ShellLook
    {
        private struct Corner { internal Vector3 P, N; internal Vector4 T; internal Vector2 U; internal float Kind, Pad; }
        internal readonly Material Paint; internal readonly GraphicsBuffer Corners, Near, Far; internal readonly int NearCount, FarCount; internal readonly ShellTracks Tracks; internal readonly ShellGround Ground; internal readonly ShellHull Hull; internal readonly Bounds[] Size = new Bounds[2];
        internal Vector3 ToSun; internal bool Sunny; private readonly Texture[] pictures;

        /// <summary>shapes: case, link, case far, link far. pictures: colour, normals, metal and gloss; they stay the caller's. hull may be null: then they fall through the helicopter. Throws when something else is missing or broken.</summary>
        internal ShellLook(Shader shader, ShellShape[] shapes, Texture[] pictures, ShellTracks tracks, ShellGround ground, ShellHull hull)
        {
            if (shader == null || !shader.isSupported) throw new NotSupportedException("the shader GunShell is missing or not supported on " + SystemInfo.graphicsDeviceType);
            Tracks = tracks; Ground = ground; Hull = hull; this.pictures = pictures; var all = new List<Corner>(); var near = new List<int>(); var far = new List<int>();
            for (int s = 0; s < 4; s++)
            {
                ShellShape m = shapes[s]; int first = all.Count; if (m.Points.Length == 0 || m.Triangles.Length == 0) throw new FormatException("an empty shape");
                if (s < 2) { var b = new Bounds(m.Points[0], Vector3.zero); foreach (Vector3 p in m.Points) b.Encapsulate(p); Size[s] = b; }
                for (int i = 0; i < m.Points.Length; i++) all.Add(new Corner { P = m.Points[i], N = m.Normals[i], T = m.Tangents[i], U = m.Uvs[i], Kind = s & 1 });
                foreach (int t in m.Triangles) (s < 2 ? near : far).Add(first + t);
            }
            for (int i = 0; i < tracks.Out.Length; i++)
            {
                int k = 0; for (; k < tracks.Samples - 1; k++) { tracks.At(i, k * tracks.Step, out Vector3 p, out Quaternion q, out _); if (Vector3.Dot(p - ShellTracks.Mouth, ShellTracks.Way) - Low(i < tracks.Cases ? 0 : 1, q, ShellTracks.Way) > 0.005f) break; }
                tracks.Out[i] = k * tracks.Step;
            }
            try
            {
                Paint = new Material(shader) { name = "HeliKit GunShell", hideFlags = HideFlags.HideAndDontSave }; Paint.SetTexture("_MainTex", pictures[0]); Paint.SetTexture("_BumpMap", pictures[1]); Paint.SetTexture("_MetallicGlossMap", pictures[2]);
                Corners = new GraphicsBuffer(GraphicsBuffer.Target.Structured, all.Count, 56); Corners.SetData(all.ToArray()); Paint.SetBuffer("_Corners", Corners);
                Near = Index(near); Far = Index(far); NearCount = near.Count; FarCount = far.Count;
            }
            catch { Dispose(); throw; }
        }
        private static GraphicsBuffer Index(List<int> l) { var b = new GraphicsBuffer(GraphicsBuffer.Target.Index, l.Count, 4); b.SetData(l.ToArray()); return b; }

        /// <summary>How far a piece turned like this reaches from its middle, against n.</summary>
        internal float Low(int kind, Quaternion q, Vector3 n)
        {
            Bounds b = Size[kind]; Vector3 l = Quaternion.Inverse(q) * n, lo = b.min, hi = b.max; float z = l.z > 0f ? -l.z * lo.z : -l.z * hi.z; if (kind == 0) return z + Mathf.Sqrt(Mathf.Max(0f, 1f - l.z * l.z)) * hi.x;
            return z + (l.x > 0f ? -l.x * lo.x : -l.x * hi.x) + (l.y > 0f ? -l.y * lo.y : -l.y * hi.y);
        }

        internal bool Alive => Paint != null && Corners != null && Corners.IsValid() && pictures[0] != null;
        internal void Dispose() { Corners?.Release(); Near?.Release(); Far?.Release(); if (Paint != null) UnityEngine.Object.DestroyImmediate(Paint); }

        /// <summary>Once a frame for all guns.</summary>
        internal void Light(in FxLight l, Vector3 cameraSpeed)
        {
            ToSun = l.ToSun; Sunny = l.Sun.maxColorComponent > 1e-3f; Paint.SetVector(toSun, l.ToSun); Paint.SetVector(sun, (Vector4)l.Sun); Paint.SetVector(sky, (Vector4)l.Sky); Paint.SetVector(ground, (Vector4)l.Ground); Paint.SetVector(haze, (Vector4)l.Haze);
            Paint.SetFloat(hazeDensity, l.HazeDensity); Paint.SetFloat(clouds, l.Clouds ? 1f : 0f); Paint.SetVector(camVel, cameraSpeed); Paint.SetFloat(exposure, Exposure); Paint.SetFloat(fades, ShellGun.Fades); Paint.SetVector(fireColour, new Vector4(1f, 0.42f, 0.15f, 0f));
        }
        /// <summary>Seconds. Without any blur fast pieces would stand in the air as rows of sharp copies.</summary>
        internal static float Exposure = 0.0025f;
        private static readonly int toSun = Shader.PropertyToID("_ToSun"), sun = Shader.PropertyToID("_Sun"), sky = Shader.PropertyToID("_Sky"), ground = Shader.PropertyToID("_Ground"), haze = Shader.PropertyToID("_Haze"), hazeDensity = Shader.PropertyToID("_HazeDensity"), clouds = Shader.PropertyToID("_Clouds"), camVel = Shader.PropertyToID("_CamVel"), exposure = Shader.PropertyToID("_Exposure"), fades = Shader.PropertyToID("_Fades"), fireColour = Shader.PropertyToID("_FireC");
    }

    /// <summary>
    /// One gun's cases and links. Every shot starts one of each on a recorded way, in the frame the horn is drawn in, trembling and all, until the piece is wholly out. Then it no longer follows the gun and gravity has it; where the
    /// record ends, a hand's breadth further, the wind too. From there a piece is a stretch of flight in closed form, which the graphics card plays; the processor sees it again only when that stretch ends, every tenth of a second
    /// for the changing drag and at the very moment it meets the ground. While it is near the helicopter its way is also followed past the hull, in the hull's own moving frame. So it looks alike at every frame rate. What chance
    /// decides hangs on the piece's number. Makes no garbage while it runs.
    /// </summary>
    internal sealed class ShellGun
    {
        internal enum Surface { Soil, Hard, Water }
        internal struct Met { internal Vector3 At, N, Speed; internal Surface On; }
        /// <summary>What a ray meets first. ground: looks through the gun's own helicopter.</summary>
        internal delegate bool Ray(Vector3 from, Vector3 way, float length, bool ground, out Met met);
        /// <summary>Something hanging on the helicopter, in model space.</summary>
        internal struct Box { internal Vector3 Middle, Half; internal Box(Vector3 middle, Vector3 half) { Middle = middle; Half = half; } }

        internal const int Most = 700, Thin = 640; internal const float Fades = 0.35f, Reach = 250f;      // pieces at most; from here on the oldest begin to go; seconds that takes; metres
        internal static float Lies = 7f, NearTo = 5f;      // seconds it lies there; metres (at a 60 degree view) for the fine shape
        private const float Gravity = 9.81f, Never = 1e9f, Fine = 1f / 240f;
        // 1/m: half the air's density x drag coefficient x mean area as it tumbles / mass: case 0.6 x 0.9 x 5.1 cm2 / 11.8 g, link 0.6 x 1.1 x 3.3 cm2 / 4.1 g. Slim: the case's moment of inertia about its axis by that across.
        private static readonly float[] drag = { 0.023f, 0.053f }; private const float Slim = 0.12f, Longest = 0.037f;
        // The minigun itself (E:\UH60\m134\gun\README.md), in its own frame: body and barrels. The ammunition chute hangs from Feed to Sill (model space, x outwards).
        private static readonly Box gunBody = new Box(new Vector3(-0.042f, 0.010f, -0.132f), new Vector3(0.140f, 0.155f, 0.230f)), gunBarrels = new Box(new Vector3(0f, 0f, 0.38f), new Vector3(0.036f, 0.036f, 0.28f)); private static readonly Vector3 feed = new Vector3(-0.080f, -0.100f, -0.105f), sill = new Vector3(1.55f, 1.140f, 1.78f); private const float Chute = 0.045f;

        private enum Stage : byte { Horn, Air, Down } private enum Then : byte { Fly, Ground, Settle, Rest }
        // As the shader reads it: place P at time T; speed Vd that wears off at the rate K and speed Vt that stays; turn Q, turning W and Spin about its own axis.
        private struct Send { internal Vector3 P; internal float T; internal Vector3 Vd; internal float K; internal Vector3 Vt; internal float Flags; internal Quaternion Q; internal Vector3 W; internal float Spin; internal float Die, Chance, Sun, Pad; }
        private struct Piece
        {
            internal Send S; internal float Born, Next, Swept, Clear; internal uint Dice; internal int Way; internal byte Kind, Touches, Knocks, Rays, Size; internal Stage At; internal Then Then; internal bool Free, Has, Past; internal Surface On;
            internal Vector3 N, Deck; internal float D;                                   // the ground it falls to and that one's own speed
            internal Vector3 FreeAt, FreeV; internal Quaternion FreeTurn;                 // the gun as it was when the piece got out
        }

        private readonly ShellLook look; private readonly Transform barrel; private Transform body, mount; private Vector3 bodyAt, modelAt; private Quaternion bodyTurn, modelTurn; private readonly bool horn; private readonly Vector3 drop;
        private readonly Piece[] ring = new Piece[Most]; private int first, count; private readonly Send[] send = new Send[Most]; private int nearCount, farCount, sorted;
        private readonly float[] due = new float[64]; private int dueCount; private readonly GraphicsBuffer buffer; private readonly MaterialPropertyBlock block = new MaterialPropertyBlock(); private Bounds box; private uint number; private int nextWay;
        private Vector3 anchor, at, lastAt, speed, air, spins, hullAt, lastHullAt; private Quaternion turn, lastTurn, hullTurn, lastHullTurn; private bool known, hulled; private float clock, frame, lastShot = -Never, lookDue;
        private bool hasFloor; private float floor, sunlit = 1f; private Vector4 fire; private int rays;

        /// <summary>For the ground and the helicopter's shadow.</summary>
        internal Ray Look;
        /// <summary>The stub wing that is on, as a bit, 0 none; what hangs on them, the first HungCount of Hung.</summary>
        internal int Wings; internal readonly Box[] Hung = new Box[8]; internal int HungCount;
        /// <summary>Set by the test only: draws for one camera.</summary>
        internal Camera Only;
        internal bool Idle => count == 0 && dueCount == 0; internal int Count => count; internal int Near => nearCount; internal int Far => farCount; internal int Rays => rays; internal bool Alive => look.Alive;
        /// <summary>For the tests: knocks against the helicopter so far, and those of them where the piece was already more than 4 mm inside.</summary>
        internal int Knocked, Deep; internal Action<Vector3, float, Vector3, int> Hit;

        /// <summary>horn: with the recorded ways of the M134; otherwise they fall loosely from drop, in the barrel's frame.</summary>
        internal ShellGun(ShellLook look, Transform barrel, bool horn, Vector3 drop, int seed)
        {
            this.look = look; this.barrel = barrel; this.horn = horn; this.drop = drop; number = (uint)seed * 2654435761u | 1u; nextWay = (int)(number >> 8) & 0xffff; buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Most, 96);
        }
        /// <summary>The drawn shape the horn is part of, and how it sits on the barrel when nothing shakes it.</summary>
        internal void Body(Transform body, Vector3 at, Quaternion turn) { this.body = body; bodyAt = at; bodyTurn = Quaternion.Inverse(turn); }
        /// <summary>What the gun stands on, and where the helicopter's model space lies seen from there.</summary>
        internal void Mount(Transform mount, Vector3 at, Quaternion turn) { this.mount = mount; modelAt = at; modelTurn = turn; }
        internal void Dispose() { Clear(); buffer.Release(); }
        internal void Clear() { first = count = dueCount = nearCount = farCount = 0; known = hasFloor = false; }

        /// <summary>A shot at this time, on the clock given to Step. It may lie a little ahead.</summary>
        internal void Fire(float time) { if (dueCount < due.Length) due[dueCount++] = time; }

        // --- small sums

        private static float Dice(ref Piece p, float from, float to) { uint x = p.Dice; x ^= x << 13; x ^= x >> 17; x ^= x << 5; p.Dice = x; return from + (to - from) * ((x >> 8) * (1f / 16777216f)); }
        private static Vector3 Anywhere(ref Piece p) { for (int i = 0; i < 20; i++) { var v = new Vector3(Dice(ref p, -1f, 1f), Dice(ref p, -1f, 1f), Dice(ref p, -1f, 1f)); if (v.sqrMagnitude <= 1f) return v; } return Vector3.zero; }
        private static Quaternion About(Vector3 w, float t) { float l = w.magnitude; if (l < 1e-5f) return Quaternion.identity; float h = 0.5f * l * t, s = Mathf.Sin(h) / l; return new Quaternion(w.x * s, w.y * s, w.z * s, Mathf.Cos(h)); }
        // As the shader does it.
        private static Vector3 Place(in Send s, float t) { float a = t - s.T; return s.P + s.Vt * a + s.Vd * ((1f - Mathf.Exp(-s.K * a)) / s.K); }
        private static Vector3 Speed(in Send s, float t) => s.Vt + s.Vd * Mathf.Exp(-s.K * (t - s.T));
        private static Quaternion Turned(in Send s, float t) { float a = t - s.T; if (((int)s.Flags & 2) != 0) return About(s.W, (1f - Mathf.Exp(-s.K * a)) / s.K) * s.Q; float h = 0.5f * s.Spin * a; return About(s.W, a) * s.Q * new Quaternion(0f, 0f, Mathf.Sin(h), Mathf.Cos(h)); }
        private float Back(float t) => frame > 0f ? Mathf.Clamp01((clock - t) / frame) : 0f;      // 0: this picture, 1: the last one

        // --- a frame

        /// <summary>
        /// Once a frame, last thing before the picture, when the gun's shapes are where they will be drawn. now, dt: the clock and how long the frame is. speed: of the helicopter. air: of the air round the gun. shift: how far the world's origin
        /// moved since the last call. eye: the main camera; wide: how many times wider its view is than 60 degrees. fire: the muzzle flash's place and strength. gone: the gun is no more, only its pieces are left.
        /// </summary>
        internal void Step(float now, float dt, Vector3 speed, Vector3 air, Vector3 shift, Vector3 eye, float wide, Vector4 fire, bool gone = false)
        {
            anchor += shift; lastAt += shift; lastHullAt += shift; if (!gone && barrel == null) gone = true; if (dt <= 0f) { if (!gone) Pose(); Draw(); return; }      // paused: the same picture again
            this.speed = speed; this.air = air; this.fire = fire; frame = dt; rays = 0; if (gone) { dueCount = 0; known = hulled = false; } else Pose();
            if (!gone && (!known || (at - lastAt - speed * dt).sqrMagnitude > 100f)) { lastAt = at - speed * dt; lastTurn = turn; lastHullAt = hullAt - speed * dt; lastHullTurn = hullTurn; spins = Vector3.zero; known = true; }
            if (!gone)
            {
                if (count == 0) { anchor = at; clock = 0f; lastShot = -Never; lookDue = 0f; hasFloor = false; } else if ((at - anchor).sqrMagnitude > 90000f || clock > 60f) Again();
                if (hulled) { Quaternion d = hullTurn * Quaternion.Inverse(lastHullTurn); if (d.w < 0f) d = new Quaternion(-d.x, -d.y, -d.z, -d.w); spins += (Vector3.ClampMagnitude(new Vector3(d.x, d.y, d.z) * (2f / dt), 5f) - spins) * (1f - Mathf.Exp(-12f * dt)); }
            }
            clock += dt; if (!gone) { if (clock - lastShot < 0.3f || dueCount > 0) Feel(); Births(now, dt, (at - eye).sqrMagnitude < Reach * Reach); }
            for (int i = 0; i < count; i++) { ref Piece p = ref ring[(first + i) % Most]; if (p.S.Die > clock && (p.At == Stage.Horn || p.Next <= clock || p.At == Stage.Air && hulled && !p.Past && p.Clear <= clock)) Run(ref p); }      // the others go on by themselves
            while (count > 0 && ring[first].S.Die <= clock) { first = (first + 1) % Most; count--; }
            Upload(eye, NearTo / Mathf.Max(wide, 0.02f)); Draw(); lastAt = at; lastTurn = turn; lastHullAt = hullAt; lastHullTurn = hullTurn;
        }

        // The gun's frame as its body is drawn: a millimetre beside it, and a case cuts the horn's wall.
        private void Pose()
        {
            if (body != null) { turn = body.rotation * bodyTurn; at = body.position - turn * bodyAt; } else { turn = barrel.rotation; at = barrel.position; }
            hulled = mount != null && look.Hull != null; if (hulled) { hullTurn = mount.rotation * modelTurn; hullAt = mount.position + mount.rotation * modelAt; }
        }
        /// <summary>From the world to the helicopter's model space.</summary>
        internal Vector3 InModel(Vector3 p) { if (mount != null) { hullTurn = mount.rotation * modelTurn; hullAt = mount.position + mount.rotation * modelAt; } return Quaternion.Inverse(hullTurn) * (p - hullAt); }
        private Vector3 SpeedAt(Vector3 from) => hulled ? speed + Vector3.Cross(spins, from + anchor - hullAt) : speed;

        // Places are kept from a point near by, times from a moment not long ago: far from either, single precision would let the pieces shiver.
        private void Again()
        {
            Vector3 d = at - anchor; anchor = at; float t = clock; clock = 0f; sorted = 0; lastShot -= t; lookDue -= t; floor -= d.y;
            for (int i = 0; i < count; i++) { ref Piece p = ref ring[(first + i) % Most]; p.S.P -= d; p.S.T -= t; if (p.S.Die < Never) p.S.Die -= t; if (p.Next < Never) p.Next -= t; p.Born -= t; p.Swept -= t; p.Clear -= t; p.FreeAt -= d; p.D -= Vector3.Dot(p.N, d); }
        }

        private void Births(float now, float dt, bool near)
        {
            int kept = 0;
            for (int i = 0; i < dueCount; i++)
            {
                float age = now - due[i]; if (age < 0f) { due[kept++] = due[i]; continue; } if (!near || age > 0.5f) continue; lastShot = clock - age;
                nextWay++; Add(0, clock - age); Add(1, clock - age);      // one after the other as in the record, so never the same twice running
            }
            dueCount = kept;
        }

        private void Add(int kind, float born)
        {
            if (count == Most) { first = (first + 1) % Most; count--; }
            ref Piece p = ref ring[(first + count++) % Most]; p = default; p.Kind = (byte)kind; p.Born = p.Swept = born; number = number * 1664525u + 1013904223u; p.Dice = number | 1u; Dice(ref p, 0f, 1f); Dice(ref p, 0f, 1f);
            p.S.Die = Never; p.S.Q = Quaternion.identity; p.S.Chance = Dice(ref p, 0f, 1f); p.S.Sun = sunlit; p.S.K = 1f; p.Next = Never;
            if (count > Thin) { ref Piece o = ref ring[(first + count - 1 - Thin) % Most]; o.S.Die = Mathf.Min(o.S.Die, born + Fades); }      // counted in shots, not in frames
            if (horn) { ShellTracks t = look.Tracks; p.Way = kind == 0 ? nextWay % t.Cases : t.Cases + nextWay % t.Links; return; }
            float back = Back(born); Quaternion q = Quaternion.Slerp(turn, lastTurn, back); Vector3 from = Vector3.Lerp(at, lastAt, back) - anchor;
            p.S.P = from + q * (drop + new Vector3(Dice(ref p, -0.01f, 0.01f), 0f, Dice(ref p, -0.015f, 0.015f))); p.S.Q = q * About(Anywhere(ref p), 3f); p.S.W = Anywhere(ref p) * 30f; p.At = Stage.Air;
            Fly(ref p, SpeedAt(p.S.P) + q * (kind == 0 ? new Vector3(Dice(ref p, -1.9f, 0.4f), Dice(ref p, -3.2f, -1.4f), Dice(ref p, -0.8f, 0.8f)) : new Vector3(Dice(ref p, -1.2f, 0.7f), Dice(ref p, -2.6f, -1.1f), Dice(ref p, -0.6f, 0.8f))), born);
        }

        // What lies round the gun, ten times a second while it fires: how far down the ground is, and whether something keeps the sun off.
        private void Feel()
        {
            if (Look == null || clock < lookDue) return; lookDue = clock + 0.1f; Vector3 from = at + turn * (horn ? ShellTracks.Mouth + ShellTracks.Way * 0.02f : drop); Met m;
            rays++; hasFloor = Look(from, Vector3.down, 90f, true, out m); if (hasFloor) floor = m.At.y - anchor.y;
            sunlit = 1f; if (look.Sunny && look.ToSun.y > 0f) { rays++; if (Look(from, look.ToSun, 12f, false, out m)) sunlit = 0.12f; }
        }

        // Where the record has it, this long after its shot, with the gun it has left behind.
        private void Recorded(ref Piece p, float age)
        {
            ShellTracks t = look.Tracks; ref Send s = ref p.S; t.At(p.Way, age, out Vector3 place, out Quaternion q, out Vector3 v); if (age >= t.End) v = t.Speed[p.Way]; s.Flags = p.Kind | 4; s.T = p.Born + age; s.Vd = Vector3.zero; s.K = 1f; s.W = Vector3.zero; s.Spin = 0f;
            if (!p.Free) { s.P = at - anchor + turn * place; s.Q = turn * q; s.Vt = speed + turn * v; return; }
            // Close to the gun the air goes along with it: the wind of the flight has the piece only from the end of the record on, or it would blow it back into the horn.
            float g = age - t.Out[p.Way]; s.P = p.FreeAt + p.FreeV * g + p.FreeTurn * place + Vector3.down * (0.5f * Gravity * g * g); s.Q = p.FreeTurn * q; s.Vt = p.FreeV + p.FreeTurn * v + Vector3.down * (Gravity * g);
        }

        private bool Touching(ref Piece p, float age, out Vector3 n, out float gap) { Recorded(ref p, age); float d = Hull(p.S.P, p.S.T, false, out n); gap = d - Longest; return gap < 0f && d < look.Low(p.Kind, p.S.Q, n); }

        private void Run(ref Piece p)
        {
            if (p.At == Stage.Horn)
            {
                ShellTracks t = look.Tracks; float age = clock - p.Born, out_ = t.Out[p.Way]; if (!p.Free && !known) { p.S.Die = clock; return; }      // the gun is gone and this one was still in it
                if (!p.Free && age >= out_)
                {
                    float back = Back(p.Born + out_); p.Free = true; p.FreeAt = Vector3.Lerp(at, lastAt, back) - anchor; p.FreeTurn = Quaternion.Slerp(turn, lastTurn, back); p.FreeV = SpeedAt(p.FreeAt + p.FreeTurn * ShellTracks.Mouth); p.Swept = p.Born + out_;
                }
                // Pointing far forward or back the horn throws at the hull: it may meet that before the record ends. Looked at in even steps, whatever the frame rate.
                if (p.Free && hulled) for (int k = Mathf.CeilToInt((p.Swept - p.Born) / Fine + 0.01f); k * Fine <= Mathf.Min(age, t.End); k++)
                {
                    float free = Mathf.Max((k - 1) * Fine, out_), hit = k * Fine; if (p.Born + hit < p.Clear) continue; if (!Touching(ref p, hit, out Vector3 n, out float gap)) { p.Swept = p.S.T; if (gap > 0.05f) p.Clear = p.S.T + Mathf.Min(gap / 14f, 0.03f); continue; }
                    for (int j = 0; j < 5; j++) { float m = 0.5f * (free + hit); if (Touching(ref p, m, out Vector3 o, out _)) { hit = m; n = o; } else free = m; }      // the moment it touches
                    Recorded(ref p, hit); p.Swept = p.S.T;
                    Tumble(ref p); p.At = Stage.Air; Strike(ref p, p.S.T, n); break;
                }
                if (p.At == Stage.Horn) { Recorded(ref p, Mathf.Min(age, t.End)); if (age < t.End) return; Tumble(ref p); p.At = Stage.Air; p.Swept = p.S.T; Fly(ref p, p.S.Vt, p.S.T); }
            }
            for (int guard = 0; guard < 40; guard++)
            {
                float until = Mathf.Min(p.Next, clock); if (p.At == Stage.Air && hulled && !p.Past && until > p.Swept) { if (Sweep(ref p, until, out float when, out Vector3 n)) { Strike(ref p, when, n); continue; } p.Swept = until; }
                if (p.Next > clock) return; Next(ref p);
            }
        }

        // A long thing turning about a slanting axis swings round that axis and spins about its own, both at an even rate: that needs no small steps.
        private void Tumble(ref Piece p) { ref Send s = ref p.S; Vector3 w = p.FreeTurn * look.Tracks.Turning[p.Way], z = s.Q * Vector3.forward; if (p.Kind == 0) { float own = Vector3.Dot(w, z); s.W = w - z * (own * (1f - Slim)); s.Spin = own * (1f - Slim); } else s.W = w; }

        /// <summary>The next stretch from where it is, with this speed.</summary>
        private void Fly(ref Piece p, Vector3 v, float t)
        {
            ref Send s = ref p.S; bool young = t - p.Born < 0.7f; float h = young || p.Touches > 0 ? 0.1f : t - p.Born < 1.5f ? 0.2f : 0.4f; s.T = t; s.Flags = p.Kind; p.Next = t + h; p.Then = Then.Fly;
            s.K = Mathf.Max(drag[p.Kind] * (v - air + Vector3.down * (0.5f * Gravity * h)).magnitude, 0.02f); s.Vt = air + Vector3.down * (Gravity / s.K); s.Vd = v - s.Vt; if (!young) s.Sun = Mathf.Lerp(s.Sun, 1f, 0.3f);
            if (!p.Has && hasFloor && p.Rays < 3 && Look != null)
            {
                // Its own look at the ground, once that is less than half a second away: the ground under the gun is not quite the ground under the piece.
                float high = Mathf.Max(s.P.y - floor, 0f), falls = (v.y + Mathf.Sqrt(v.y * v.y + 2f * Gravity * high)) / Gravity;
                if (falls < 0.45f)
                {
                    p.Rays++; rays++; Vector3 way = v * falls + Vector3.down * (0.5f * Gravity * falls * falls + 0.05f); float far = way.magnitude;
                    if (Look(s.P + anchor, way / far, far * 1.4f + 1.5f, true, out Met m)) { p.Has = true; p.N = m.N; p.D = Vector3.Dot(m.At - anchor, m.N); p.Deck = m.Speed; p.On = m.On; }
                }
            }
            else if (!p.Has && hasFloor && s.P.y < floor - 15f) s.Die = Mathf.Min(s.Die, t + Fades);
            if (t - p.Born > 20f) s.Die = Mathf.Min(s.Die, t + Fades);
            if (!p.Has) return;
            // When does it touch the ground? Looked for from its highest point on, so that one that has just bounced does not touch it again at once.
            float b = h, a = 0f, up = Vector3.Dot(v, p.N), pull = Gravity * p.N.y; if (up > 0f) { if (pull <= 0.1f || up / pull >= b) return; a = up / pull; }
            if (High(p, b) >= 0f) return; if (High(p, a) > 0f) for (int i = 0; i < 9; i++) { float m = 0.5f * (a + b); if (High(p, m) > 0f) a = m; else b = m; }
            p.Next = t + a; p.Then = Then.Ground;
        }
        private float High(in Piece p, float after) { float t = p.S.T + after; return Vector3.Dot(Place(p.S, t), p.N) - p.D - look.Low(p.Kind, Turned(p.S, t), p.N); }

        /// <summary>A stretch is over.</summary>
        private void Next(ref Piece p)
        {
            float t = p.Next; ref Send s = ref p.S; Vector3 v = Speed(s, t), place = Place(s, t); s.Q = Quaternion.Normalize(Turned(s, t)); s.P = place;
            switch (p.Then)
            {
                case Then.Fly: Fly(ref p, v, t); return;
                case Then.Ground: Bounce(ref p, v, t); return;
                case Then.Settle:
                {
                    // Down for good: it slides or rolls on a little.
                    ShellGround.On g = On(p); Vector3 along = v - p.Deck; along -= p.N * Vector3.Dot(along, p.N); along *= g.Along; s.T = t; s.K = g.Slide; s.Vt = p.Deck; s.Spin = 0f; s.W = Vector3.zero; s.Flags = p.Kind;
                    if (p.Kind == 0) { Vector3 z = s.Q * Vector3.forward, across = along - z * Vector3.Dot(along, z); along = across + (along - across) * 0.4f; s.W = Vector3.Cross(p.N, across) / look.Size[0].max.x; s.Flags = 2f; }
                    s.Vd = along; p.Next = t + 5f / g.Slide; p.Then = Then.Rest; return;
                }
                default: s.T = t; s.Vd = Vector3.zero; s.Vt = p.Deck; s.K = 1f; s.W = Vector3.zero; s.Spin = 0f; s.Flags = p.Kind; p.Next = Never; s.Die = Mathf.Min(s.Die, t + Lies + Fades); return;
            }
        }

        // --- on the ground

        private ShellGround.On On(in Piece p) => (p.On == Surface.Hard ? look.Ground.Hard : look.Ground.Soil)[p.Kind];

        private void Bounce(ref Piece p, Vector3 v, float t)
        {
            ref Send s = ref p.S; Vector3 n = p.N; if (p.On == Surface.Water) { s.Die = t; p.Next = Never; return; } ShellGround.On g = On(p); p.Touches++; s.Sun = 1f;
            Vector3 u = v - p.Deck; float into = Mathf.Max(-Vector3.Dot(u, n), 0f); Vector3 along = u + n * into; float up = into * g.Up * Dice(ref p, 0.6f, 1.35f), high = Vector3.Dot(s.P, n) - p.D, low = look.Low(p.Kind, s.Q, n); if (high < low) s.P += n * (low - high);
            Vector3 aside = Anywhere(ref p); aside -= n * Vector3.Dot(aside, n); along = along * (g.Along * Dice(ref p, 0.8f, 1.15f)) + aside * (0.22f * into);
            if (up > 0.45f && p.Touches < g.Most)
            {
                // It lands on an end or an edge: part of the fall becomes turning, and what slides over the ground is made to roll.
                s.W = Vector3.ClampMagnitude(s.W * g.Spin + Vector3.Cross(n, along) * 14f + Anywhere(ref p) * Mathf.Min(into * 14f, 45f), 70f); s.Spin *= g.Spin; Fly(ref p, p.Deck + along + n * up, t); return;
            }
            // The last hop: it turns over into the way it will lie.
            Quaternion lies = Lying(ref p, n); float pull = Gravity * Mathf.Max(n.y, 0.3f), hop = Mathf.Clamp(2f * up / pull, 0.09f, 0.22f), from = Vector3.Dot(s.P, n) - p.D; up = (look.Low(p.Kind, lies, n) - from) / hop + 0.5f * pull * hop;
            Quaternion d = lies * Quaternion.Inverse(s.Q); if (d.w < 0f) d = new Quaternion(-d.x, -d.y, -d.z, -d.w); var axis = new Vector3(d.x, d.y, d.z); float l = axis.magnitude; s.W = l < 1e-5f ? Vector3.zero : axis * (2f * Mathf.Atan2(l, d.w) / (l * hop)); s.Spin = 0f;
            // Next to no drag, and pulled along n only, or it would not end on the ground.
            const float slack = 0.05f; s.T = t; s.K = slack; s.Vt = p.Deck + along - n * (pull / slack); s.Vd = n * (up + pull / slack); s.Flags = p.Kind; p.Next = t + hop; p.Then = Then.Settle; p.At = Stage.Down;
        }

        // A case on its side, turned as it is; a link on one of its flat sides.
        private Quaternion Lying(ref Piece p, Vector3 n)
        {
            Quaternion q = p.S.Q; Vector3 a = Vector3.forward;
            if (p.Kind == 0) { Vector3 z = q * a, flat = z - n * Vector3.Dot(z, n); if (flat.sqrMagnitude < 1e-3f) flat = Vector3.Cross(n, Anywhere(ref p) + new Vector3(0.1f, 0f, 0f)); return Quaternion.FromToRotation(z, flat.normalized) * q; }
            Vector3 size = look.Size[1].size; a = size.x < size.y && size.x < size.z ? Vector3.right : size.y < size.z ? Vector3.up : Vector3.forward; Vector3 up = q * a; return Quaternion.FromToRotation(up, Vector3.Dot(up, n) < 0f ? -n : n) * q;
        }

        // --- against the helicopter

        /// <summary>Metres from this place to the helicopter as it stood at that moment, and the way out. gun: also to the gun itself.</summary>
        private float Hull(Vector3 from, float t, bool gun, out Vector3 n)
        {
            float back = Back(t); Quaternion q = Between(hullTurn, lastHullTurn, back); Vector3 origin = Between(hullAt, lastHullAt, back), p = Turn(q, from.x - origin.x, from.y - origin.y, from.z - origin.z, -1f); float d = look.Hull.At(p, Wings, out n);
            if (Wings != 0) for (int i = 0; i < HungCount; i++) Nearer(p, Hung[i], ref d, ref n);
            n = Turn(q, n.x, n.y, n.z, 1f); if (!horn) return d;
            Vector3 pivot = Between(at, lastAt, back); float rx = from.x - pivot.x, ry = from.y - pivot.y, rz = from.z - pivot.z; if (rx * rx + ry * ry + rz * rz > 1.7f) return d;      // no part of gun or chute reaches there
            Quaternion g = Between(turn, lastTurn, back); Vector3 r = Turn(g, rx, ry, rz, -1f), m = default; float e = d;
            if (gun && r.sqrMagnitude < 1f) { Nearer(r, gunBody, ref e, ref m); Nearer(r, gunBarrels, ref e, ref m); if (e < d) { d = e; n = g * m; } }
            // The hanging ammunition chute, as a straight rope: within some centimetres where it is.
            Vector3 a = pivot + g * feed, b = origin + q * new Vector3(p.x < 0f ? -sill.x : sill.x, sill.y, sill.z), w = b - a, c = from - a - w * Mathf.Clamp01(Vector3.Dot(from - a, w) / Mathf.Max(w.sqrMagnitude, 1e-4f)); e = c.magnitude - Chute; if (e < d) { d = e; n = c / Mathf.Max(e + Chute, 1e-4f); }
            return d;
        }
        // The same as Unity's own, only quicker where it is called hundreds of times a frame. The two turns are never more than a few degrees apart.
        private static Quaternion Between(Quaternion a, Quaternion b, float k)
        {
            if (k <= 0f) return a; float j = 1f - k; if (a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w < 0f) k = -k; float x = a.x * j + b.x * k, y = a.y * j + b.y * k, z = a.z * j + b.z * k, w = a.w * j + b.w * k, l = 1f / Mathf.Sqrt(x * x + y * y + z * z + w * w); return new Quaternion(x * l, y * l, z * l, w * l);
        }
        private Vector3 Between(in Vector3 a, in Vector3 b, float k) => new Vector3(a.x + (b.x - a.x) * k - anchor.x, a.y + (b.y - a.y) * k - anchor.y, a.z + (b.z - a.z) * k - anchor.z);
        private static Vector3 Turn(in Quaternion q, float x, float y, float z, float way)      // way -1: back
        {
            float u = q.x * way, v = q.y * way, w = q.z * way, a = 2f * (v * z - w * y), b = 2f * (w * x - u * z), c = 2f * (u * y - v * x); return new Vector3(x + q.w * a + v * c - w * b, y + q.w * b + w * a - u * c, z + q.w * c + u * b - v * a);
        }
        private static void Nearer(Vector3 p, in Box b, ref float d, ref Vector3 n)
        {
            Vector3 c = p - b.Middle, q = new Vector3(Mathf.Abs(c.x) - b.Half.x, Mathf.Abs(c.y) - b.Half.y, Mathf.Abs(c.z) - b.Half.z); if (q.x > d || q.y > d || q.z > d) return; Vector3 o = Vector3.Max(q, Vector3.zero); float e = o.magnitude;
            if (e > 1e-5f) { if (e >= d) return; d = e; n = new Vector3(Mathf.Sign(c.x) * o.x, Mathf.Sign(c.y) * o.y, Mathf.Sign(c.z) * o.z) / e; return; }
            e = Mathf.Max(q.x, Mathf.Max(q.y, q.z)); if (e >= d) return; d = e; n = e == q.x ? new Vector3(Mathf.Sign(c.x), 0f, 0f) : e == q.y ? new Vector3(0f, Mathf.Sign(c.y), 0f) : new Vector3(0f, 0f, Mathf.Sign(c.z));
        }

        // Follows its way up to that time, in strides as long as nothing is near, seen from the moving hull. Far from it, it need not be looked at again for a while.
        private bool Sweep(ref Piece p, float until, out float when, out Vector3 n)
        {
            when = until; n = default; if (until < p.Clear) return false; float t = Mathf.Max(p.Swept, Mathf.Min(p.Clear, until)), good = t;
            for (int k = 0; k < 24; k++)
            {
                Vector3 place = Place(p.S, t); float d = Hull(place, t, true, out n), gap = d - Longest; Vector3 u = Speed(p.S, t) - SpeedAt(place);
                if (gap < 0f && Vector3.Dot(u, n) < 0f)
                {
                    gap = d - look.Low(p.Kind, Turned(p.S, t), n);
                    if (gap < 0f)
                    {
                        float a = good, b = t; if (b > a) for (int i = 0; i < 6; i++) { float m = 0.5f * (a + b); Vector3 c = Place(p.S, m); if (Hull(c, m, true, out Vector3 o) < look.Low(p.Kind, Turned(p.S, m), o)) { b = m; n = o; } else a = m; }
                        when = b; return true;
                    }
                }
                good = t; if (t >= until) { if (t - p.Born > 2.5f || ShellHull.Past(Quaternion.Inverse(hullTurn) * (place + anchor - hullAt))) p.Past = true; else if (gap > 0.05f) p.Clear = t + Mathf.Min(gap / (u.magnitude + 3f), 0.06f); return false; }
                t = Mathf.Min(until, t + Mathf.Max(gap * 0.9f, 0.008f) / Mathf.Max(u.magnitude, 1f));
            }
            return false;
        }

        // Knocked off the hull, with the hull's own speed there. Never left lying on it: it always gets a little push away, and after some knocks one outwards too, so that it slides off.
        private void Strike(ref Piece p, float t, Vector3 n)
        {
            ref Send s = ref p.S; Vector3 v = Speed(s, t), place = Place(s, t); s.Q = Quaternion.Normalize(Turned(s, t)); s.P = place; p.Swept = t; p.Clear = t; Knocked++; Vector3 hull = SpeedAt(place), u = v - hull; float into = Mathf.Max(-Vector3.Dot(u, n), 0f);
            float deep = look.Low(p.Kind, s.Q, n) - Hull(place, t, p.At == Stage.Air && s.Flags < 4f, out _); if (deep > 0.004f) Deep++; Hit?.Invoke(Quaternion.Inverse(hullTurn) * (place + anchor - hullAt), deep, Quaternion.Inverse(hullTurn) * n, p.Knocks + (p.At == Stage.Horn ? 100 : 0) + (t - p.Born < look.Tracks.End ? 1000 : 0)); if (deep > 0f) s.P += n * Mathf.Min(deep, 0.02f); p.Knocks++;
            Vector3 aside = Anywhere(ref p); aside -= n * Vector3.Dot(aside, n); u = (u + n * into) * Dice(ref p, 0.65f, 0.85f) + aside * (0.15f * into) + n * Mathf.Max(into * Dice(ref p, 0.25f, 0.5f), 0.3f);
            if (p.Knocks > 2) { Vector3 out_ = hullTurn * Vector3.right; if (Vector3.Dot(out_, place + anchor - hullAt) < 0f) out_ = -out_; u += out_ * (0.25f * (p.Knocks - 2)); } if (p.Knocks > 9) p.Past = true;      // caught in a corner: let through
            s.W = Vector3.ClampMagnitude(s.W * 0.55f + Vector3.Cross(n, u) * 8f + Anywhere(ref p) * Mathf.Min(into * 12f, 40f), 90f); s.Spin *= 0.6f; Fly(ref p, hull + u, t);
        }

        // --- pictures

        private void Upload(Vector3 eye, float near)
        {
            nearCount = farCount = 0; if (count == 0) { sorted = 0; return; }
            if (--sorted < 0 || count < 40)
            {
                // Which are close enough for the full shape, and the room they fill: every fourth picture is enough.
                sorted = 3; Vector3 e = eye - anchor; near *= near; float lx = 1e9f, ly = 1e9f, lz = 1e9f, hx = -1e9f, hy = -1e9f, hz = -1e9f;
                for (int i = 0; i < count; i++)
                {
                    ref Piece p = ref ring[(first + i) % Most]; ref Send s = ref p.S; float a = clock - s.T, w = s.K * a; w = w < 0.5f ? a * (1f - 0.5f * w) : a / (1f + w * 0.6f);      // good to a decimetre or two: enough for this
                    float x = s.P.x + s.Vt.x * a + s.Vd.x * w, y = s.P.y + s.Vt.y * a + s.Vd.y * w, z = s.P.z + s.Vt.z * a + s.Vd.z * w, ex = x - e.x, ey = y - e.y, ez = z - e.z, far = ex * ex + ey * ey + ez * ez; p.Size = far > Reach * Reach ? (byte)2 : far < near ? (byte)0 : (byte)1; if (p.Size == 2) continue;
                    if (x < lx) lx = x; if (y < ly) ly = y; if (z < lz) lz = z; if (x > hx) hx = x; if (y > hy) hy = y; if (z > hz) hz = z;
                }
                float room = 1.5f + 6f * frame * (speed.magnitude + 15f); if (lx <= hx) box.SetMinMax(new Vector3(lx - room, ly - room, lz - room), new Vector3(hx + room, hy + room, hz + room));
            }
            for (int i = 0; i < count; i++) { ref Piece p = ref ring[(first + i) % Most]; if (p.S.Die <= clock || p.Size == 2) continue; if (p.Size == 0) send[nearCount++] = p.S; else send[Most - ++farCount] = p.S; }
            if (nearCount + farCount == 0) return; if (nearCount > 0) buffer.SetData(send, 0, 0, nearCount); if (farCount > 0) buffer.SetData(send, Most - farCount, Most - farCount, farCount);
        }

        private void Draw()
        {
            if (nearCount + farCount == 0 || !look.Alive) return; block.SetBuffer(itemsId, buffer); block.SetVector(anchorId, anchor); block.SetFloat(nowId, clock); block.SetVector(fireId, fire);
            block.SetVector(mouthId, at + turn * ShellTracks.Mouth); block.SetVector(wayId, turn * ShellTracks.Way); var b = new Bounds(box.center + anchor, box.size);
            if (nearCount > 0) { block.SetInt(firstId, 0); Graphics.DrawProcedural(look.Paint, b, MeshTopology.Triangles, look.Near, look.NearCount, nearCount, Only, block, ShadowCastingMode.Off, false, 0); }
            if (farCount > 0) { block.SetInt(firstId, Most - farCount); Graphics.DrawProcedural(look.Paint, b, MeshTopology.Triangles, look.Far, look.FarCount, farCount, Only, block, ShadowCastingMode.Off, false, 0); }
        }
        private static readonly int itemsId = Shader.PropertyToID("_Items"), anchorId = Shader.PropertyToID("_Anchor"), nowId = Shader.PropertyToID("_Now"), fireId = Shader.PropertyToID("_Fire"), mouthId = Shader.PropertyToID("_Mouth"), wayId = Shader.PropertyToID("_MouthWay"), firstId = Shader.PropertyToID("_First");

        /// <summary>For the tests: place of each piece now, w what it is doing (0 in the horn, 1 flying, 2 on the ground, -1 gone), and its turn.</summary>
        internal void Tell(List<Vector4> to, List<Quaternion> turns = null) { to.Clear(); turns?.Clear(); for (int i = 0; i < count; i++) { ref Piece p = ref ring[(first + i) % Most]; Vector3 v = Place(p.S, clock) + anchor; to.Add(new Vector4(v.x, v.y, v.z, p.S.Die > clock ? (int)p.At : -1)); turns?.Add(Turned(p.S, clock)); } }
    }
}
