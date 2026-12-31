using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace HeliKit
{
    /// <summary>One simulated smoke: small moving 3D pictures with the speed of the smoke in them (smoke_*.vol). Every picture is a texture of its own; two of each are bound at a time.</summary>
    internal sealed class SmokeClip
    {
        internal const int Magic = 0x5653474D, Head = 104;
        internal readonly string Name; internal readonly int Frames, Intro; internal readonly float Rate, Thick, Speed, Voxel; internal readonly Vector4 BoxY, BoxX, BoxZ; internal readonly Vector3 Low, High; internal readonly Texture3D[] D, M;
        internal float Seconds => (Frames - Intro) / Rate;

        internal SmokeClip(byte[] b, string name)
        {
            Name = name; if (b.Length < Head || BitConverter.ToInt32(b, 0) != Magic || BitConverter.ToInt32(b, 4) < 1 || BitConverter.ToInt32(b, 4) > 2) throw new FormatException(name + " is not what it should be");
            int I(int k) => BitConverter.ToInt32(b, k * 4); float F(int k) => BitConverter.ToSingle(b, 44 + k * 4);
            int nx = I(2), ny = I(3), nz = I(4), mx = I(5), my = I(6), mz = I(7); Frames = I(8); Intro = I(9); Rate = F(0); Thick = F(1); Speed = F(2);
            if (nx < 2 || ny < 2 || nz < 2 || mx < 1 || my < 1 || mz < 1 || nx > 512 || ny > 512 || nz > 512 || Frames < 2 || Frames > 512 || Intro < 0 || Intro > Frames - 2 || !(Rate > 0f)) throw new FormatException(name + " has impossible sizes");
            bool packed = I(1) == 2; if (packed && !SystemInfo.SupportsTextureFormat(TextureFormat.BC4)) throw new NotSupportedException("this graphics card cannot read BC4"); if (packed && (nx % 4 != 0 || ny % 4 != 0)) throw new FormatException(name + " has impossible sizes");      // 2: the density as BC4
            int d = packed ? nx * ny * nz / 2 : nx * ny * nz, m = mx * my * mz * 4; if (Head + (long)Frames * (d + m) != b.Length) throw new FormatException(name + " has the wrong size");
            BoxY = new Vector4(F(3), F(4), F(5), F(14)); BoxX = new Vector4(F(6), F(7), F(8), F(9)); BoxZ = new Vector4(F(10), F(11), F(12), F(13));
            Low = new Vector3(Mathf.Min(BoxX.x - BoxX.z, BoxX.y - BoxX.w), Mathf.Min(BoxY.x, BoxY.y), Mathf.Min(BoxZ.x - BoxZ.z, BoxZ.y - BoxZ.w + Mathf.Min(BoxY.w, 0f)));
            High = new Vector3(Mathf.Max(BoxX.x + BoxX.z, BoxX.y + BoxX.w), Mathf.Max(BoxY.x, BoxY.y), Mathf.Max(BoxZ.x + BoxZ.z, BoxZ.y + BoxZ.w + Mathf.Max(BoxY.w, 0f)));
            Voxel = Mathf.Clamp(((BoxX.z + BoxX.w) / nx + Mathf.Abs(BoxY.y - BoxY.x) / ny + (BoxZ.z + BoxZ.w) / nz) / 3f, 0.004f, 0.04f);
            D = new Texture3D[Frames]; M = new Texture3D[Frames];
            try
            {
                for (int i = 0; i < Frames; i++) { D[i] = Make(nx, ny, nz, packed ? TextureFormat.BC4 : TextureFormat.R8, b, Head + i * d); M[i] = Make(mx, my, mz, TextureFormat.RGBA32, b, Head + Frames * d + i * m); }
            }
            catch { Dispose(); throw; }
        }
        private Texture3D Make(int x, int y, int z, TextureFormat f, byte[] b, int at)
        {
            var t = new Texture3D(x, y, z, f, false) { name = "HeliKit " + Name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave }; t.SetPixelData(b, 0, at); t.Apply(false, true); return t;
        }
        internal bool Alive => D[0] != null;
        internal void Dispose() { foreach (Texture3D[] a in new[] { D, M }) foreach (Texture3D t in a) if (t != null) UnityEngine.Object.DestroyImmediate(t); }
    }

    /// <summary>All of them, for all guns.</summary>
    internal sealed class SmokeSet
    {
        internal static readonly string[] Names = { "smoke_calm", "smoke_wind", "smoke_leak", "smoke_plume5", "smoke_plume30", "smoke_plume65" };
        internal static readonly float[] Winds = { 5f, 30f, 65f };      // m/s across the barrel in the three plumes
        internal readonly SmokeClip Calm, Wind, Leak; internal readonly SmokeClip[] Plume = new SmokeClip[3]; internal readonly Material Paint; internal readonly float[] Bends = new float[3];

        /// <summary>read: the bytes of a file by its name. Throws when one is missing or broken.</summary>
        internal SmokeSet(Shader shader, Func<string, byte[]> read)
        {
            if (shader == null || !shader.isSupported) throw new NotSupportedException("the shader GunWisp is missing or not supported on " + SystemInfo.graphicsDeviceType);
            if (!SystemInfo.supports3DTextures) throw new NotSupportedException("no 3D textures on this graphics card");
            try
            {
                SmokeClip C(int i) => new SmokeClip(read(Names[i] + ".vol"), Names[i]);
                Calm = C(0); Wind = C(1); Leak = C(2); for (int i = 0; i < 3; i++) { Plume[i] = C(3 + i); float l = Plume[i].BoxY.y - Plume[i].BoxY.x; Bends[i] = Plume[i].BoxY.w / (l * l); }
                Paint = new Material(shader) { name = "HeliKit GunWisp", hideFlags = HideFlags.HideAndDontSave };
            }
            catch { Dispose(); throw; }
        }
        internal bool Alive => Paint != null && Calm.Alive;
        internal void Dispose() { Calm?.Dispose(); Wind?.Dispose(); Leak?.Dispose(); foreach (SmokeClip c in Plume) c?.Dispose(); if (Paint != null) UnityEngine.Object.DestroyImmediate(Paint); }
    }

    /// <summary>
    /// The smoke of one gun: the plume that beats with the shots and is bent by the air passing the muzzle; what curls off the barrels after long fire; a little at the breech while it fires.
    /// Nothing of it flies about by itself, so it goes along with the gun and with the world's origin. Makes no garbage.
    /// </summary>
    internal sealed class GunSmokes
    {
        // What it looks like. Thickness: 1 = as simulated.
        internal static float PlumeGain = 1.5f, BarrelGain = 0.7f, LeakGain = 1f;
        /// <summary>The plume is drawn this much wider than simulated, up to the real width, and this much longer, more so in slow air.</summary>
        private const float Wide = 1.25f, Long = 1.25f, LongSlow = 1.55f;
        private const float Out = 70f;                             // m/s along the barrel, measured in videos (ref\TARGETS.md)
        private const float From = 650f, Full = 900f;              // kelvin of the barrels at which they begin to smoke, and smoke most, on the early side: the author wants to see it. In videos 2 s of fire leave nothing, 12 s at 50 a second a faint blue haze (web\TARGETS.md)
        private const float Oil = 3f, Dry = 1.4f;                  // seconds of fire that leave all the soot and oil there is to burn off; seconds in which most of that is gone
        private const float Rise = 0.8f;                           // m/s, how fast warm smoke climbs in still air
        private const float PlumeTo = 800f, BarrelTo = 200f, LeakTo = 40f;      // metres from the camera

        /// <summary>One box to draw.</summary>
        private sealed class Slot
        {
            internal SmokeClip Clip; internal float Time, Share, Gain; internal bool Shown; internal readonly MaterialPropertyBlock Block = new MaterialPropertyBlock(); internal Matrix4x4 Place;
            internal void Play(float dt) { Time += dt; float end = Clip.Frames / Clip.Rate; if (Time >= end) Time -= Clip.Seconds * Mathf.Floor((Time - Clip.Intro / Clip.Rate) / Clip.Seconds); if (Time < 0f) Time = 0f; }
        }
        private readonly SmokeSet set; private readonly Mesh box; private readonly Transform barrel; private readonly float tip, size, every; private readonly bool single;
        private readonly Slot[] plume = { new Slot(), new Slot() }, off = { new Slot(), new Slot() }; private readonly Slot leak = new Slot(); private int plumeNow, offNow;      // the one in use, and the one it takes over from
        private const int LeakPuffs = 2; private float nextPuff, firstShot = -1e9f, lastShot = -1e9f, soot, heat = GunHeat.Air, seed, stepped; private bool fires, known, puffs; private Vector3 lastMid, wind, slow, across; private int number, pictures;

        internal GunSmokes(SmokeSet set, Mesh box, Transform barrel, float tip, float size, float every, int seed)
        {
            this.set = set; this.box = box; this.barrel = barrel; this.tip = tip; this.size = size; this.every = every; single = every > 0.03f; this.seed = (seed & 1023) * 0.37f; leak.Clip = set.Leak;
            plume[0].Clip = plume[1].Clip = set.Plume[0]; off[0].Clip = off[1].Clip = set.Calm;
        }

        internal bool Idle => !fires && soot < 0.01f && !plume[0].Shown && !plume[1].Shown && !leak.Shown && !off[0].Shown && !off[1].Shown;
        internal void Stop() { foreach (Slot s in plume) s.Shown = false; foreach (Slot s in off) { s.Shown = false; s.Share = 0f; } leak.Shown = puffs = false; leak.Gain = 0f; nextPuff = 0f; soot = 0f; fires = known = false; firstShot = lastShot = -1e9f; heat = GunHeat.Air; }

        internal void Fire(float at)
        {
            if (at - lastShot > every * 3f) { firstShot = at; if (!single) plume[plumeNow].Time = Seat(at * 7.31f); } lastShot = at; number++; soot = Mathf.Min(1f, soot + every / Oil);
            if (single) plume[plumeNow].Time = Seat(number * 0.7549f);      // every shot another of the simulated ones
        }
        // The beginning of one of the shots in the loop.
        private float Seat(float x) { SmokeClip c = set.Plume[0]; int shots = Mathf.Max(1, Mathf.RoundToInt(c.Seconds * 100f)); return c.Intro / c.Rate + (int)(Mathf.Repeat(x, 1f) * shots) * 0.01f; }

        private static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
        private float Gust(float t, float row) => Mathf.PerlinNoise(t, row + seed) * 2f - 1f;

        /// <summary>Once a frame. kelvin: of the barrels; below 1 when nobody knows, then it is worked out here. speed: of the gun; air: of the air; shift: of the world's origin.</summary>
        internal void Step(float now, float dt, Vector3 speed, Vector3 air, Vector3 shift, Vector3 eye, float kelvin, int fresh)
        {
            // Nobody calls this while there is nothing to see: the barrels have cooled all that time, and the wind of the last burst is long gone.
            float rest = now - dt - stepped; stepped = now; if (known && rest > 0.5f) { known = false; heat = GunHeat.Step(heat, Mathf.Min(rest, 1800f), 0f, (air - speed).magnitude); }
            Vector3 fwd = barrel.forward, mid = barrel.TransformPoint(0f, 0f, tip - 0.33f * size), muzzle = barrel.TransformPoint(0f, 0f, tip); pictures = (pictures + 1) & 63; if (known) lastMid += shift; else lastMid = mid - speed * dt;
            Vector3 moves = Vector3.ClampMagnitude((mid - lastMid) / dt - speed, 6f); lastMid = mid;      // the gunner swings it
            Vector3 w = air - speed - moves; if (!known) { wind = slow = w; across = Vector3.zero; known = true; }
            float u = w.magnitude, g = 0.35f + 0.05f * u; w += new Vector3(Gust(now * 1.7f, 0.3f), 0.6f * Gust(now * 1.9f, 9.1f), Gust(now * 1.5f, 17.7f)) * g;
            wind += (w - wind) * (1f - Mathf.Exp(-dt / 0.06f)); slow += (w - slow) * (1f - Mathf.Exp(-dt / 0.45f));
            if (kelvin > 1f) heat = kelvin; else heat = GunHeat.Step(heat, dt, fresh * 5f, u);      // one barrel takes what six share
            fires = now - lastShot < every * 2.2f; float far = (eye - muzzle).magnitude;
            Plume(now, dt, fwd, muzzle, far); Barrels(now, dt, fwd, far); Leak(now, dt, fwd, far);
        }

        // --- at the muzzle

        private void Plume(float now, float dt, Vector3 fwd, Vector3 muzzle, float far)
        {
            float since = now - lastShot; bool on = since < 0.16f && far < PlumeTo && lastShot > firstShot - 1f; Slot a = plume[plumeNow], b = plume[1 - plumeNow]; if (!on) { a.Shown = b.Shown = false; b.Share = 0f; a.Share = 1f; return; }
            Vector3 side = wind - fwd * Vector3.Dot(wind, fwd); float u = side.magnitude; across = u > 0.3f ? Vector3.Slerp(across.sqrMagnitude < 0.1f ? side / u : across, side / u, 1f - Mathf.Exp(-dt / 0.05f)) : across.sqrMagnitude < 0.1f ? barrel.up : across;
            // The nearest of the three, bent on by what is missing; not to and fro at the limit.
            int now_ = Array.IndexOf(set.Plume, a.Clip), want = now_; if (u > (now_ == 0 ? 16f : now_ == 1 ? 49f : 1e9f)) want++; else if (u < (now_ == 2 ? 43f : now_ == 1 ? 12f : -1f)) want--;
            if (want != now_ && b.Share <= 0f) { b.Clip = set.Plume[want]; b.Time = a.Time; b.Share = 0f; a.Share = 1f; plumeNow = 1 - plumeNow; Slot x = a; a = b; b = x; }
            if (b.Share > 0f || a.Share < 1f) { a.Share = Mathf.Min(1f, a.Share + dt / 0.25f); b.Share = 1f - a.Share; }

            // In step with the shots: the loop has one every hundredth of a second.
            float phase = Mathf.Repeat(since - a.Time + 0.005f, 0.01f) - 0.005f; float step = dt; if (!single && fires) step += phase * Mathf.Min(1f, dt * 25f); a.Play(step); b.Time = a.Time;
            // The front runs out with the first shot, the end after the last; a slow gun's shots go one by one. What is left at the end slows down.
            float head = (single ? since : now - firstShot) * Out, tail = single ? (since - 0.011f) * Out : fires ? -9f : 2.6f * (1f - Mathf.Exp(-(since - 0.008f) / 0.045f)); if (single && since > 0.02f) tail = Mathf.Max(0.63f, 0.63f + 2.2f * (1f - Mathf.Exp(-(since - 0.02f) / 0.05f)));
            float bends = u < 30f ? Mathf.Lerp(set.Bends[0] * u / 5f, set.Bends[1], Mathf.InverseLerp(5f, 30f, u)) : Mathf.LerpUnclamped(set.Bends[1], set.Bends[2], Mathf.Clamp((u - 30f) / 35f, 0f, 1.6f)), along = Mathf.Clamp(1f + Vector3.Dot(wind, fwd) / 90f, 0.5f, 1.4f);
            float gone = fires || single ? 1f : Mathf.Exp(-Mathf.Max(since - 0.02f, 0f) / 0.05f); Vector3 z = across - fwd * Vector3.Dot(across, fwd); z = z.sqrMagnitude > 1e-4f ? z.normalized : barrel.up; Vector3 x_ = Vector3.Cross(fwd, z);
            Vector4 ends = single ? new Vector4(0.18f, 0.18f, 0f, 0f) : new Vector4(0.35f, 0.35f, 0f, 0f);
            for (int i = 0; i < 2; i++)
            {
                Slot s = plume[i]; s.Shown = s.Share > 0.004f; if (!s.Shown) continue; int k = Array.IndexOf(set.Plume, s.Clip);
                Put(s, muzzle, x_ * Wide, fwd * (along * Mathf.Lerp(LongSlow, Long, (u - 5f) / 25f)), z * Wide, s.Share * gone * PlumeGain, new Vector4(0.05f * Gust(now * 6f, 3.3f), bends - set.Bends[k] + 0.05f * Gust(now * 5f, 5.5f), head, tail), ends, tan, 0.27f);
            }
        }
        private static readonly Vector4 tan = new Vector4(0.46f, 0.425f, 0.37f, 0f), pale = new Vector4(0.74f, 0.79f, 0.86f, 0f), blue = new Vector4(0.58f, 0.62f, 0.68f, 0f);

        // --- off the barrels

        private void Barrels(float now, float dt, Vector3 fwd, float far)
        {
            Slot a = off[offNow], b = off[1 - offNow]; float hot = Smooth((heat - From) / (Full - From));
            if (fires) { a.Share = Mathf.Max(0f, a.Share - dt / 0.12f); b.Share = Mathf.Max(0f, b.Share - dt / 0.12f); if (a.Share <= 0f) a.Time = 0f; } else soot *= Mathf.Exp(-dt / Dry);
            float strong = hot * soot * (1f - Smooth((slow.magnitude - 8f) / 17f));      // hover and slow flight only
            if (fires && a.Share <= 0f && b.Share <= 0f || strong < 0.01f || far > BarrelTo) { a.Shown = b.Shown = false; if (!fires && strong < 0.01f) { soot = 0f; a.Share = b.Share = 0f; } return; }

            Vector3 s = slow + Vector3.up * Rise; float v = s.magnitude; bool still = a.Clip == set.Calm; SmokeClip want = v > (still ? 3.4f : 2.6f) || s.y < (still ? -0.5f : 0.1f) ? set.Wind : set.Calm;      // pressed down by the rotor it does not curl but streams
            if (want != a.Clip && b.Share <= 0f) { if (a.Share <= 0f) a.Clip = want; else { b.Clip = want; b.Time = want.Intro / want.Rate; offNow = 1 - offNow; Slot x = a; a = b; b = x; } }
            if (!fires) { a.Share = Mathf.Min(1f, a.Share + dt / 0.25f); b.Share = Mathf.Max(0f, b.Share - dt / 0.5f); }

            // The box stands on the barrel and leans the way the smoke goes; along the barrel it can only lean so far.
            Vector3 p = s - fwd * Vector3.Dot(s, fwd); float across_ = p.magnitude; Vector3 y = across_ > 0.05f ? p / across_ : barrel.up; float lean = Mathf.Clamp(Vector3.Dot(s, fwd) / Mathf.Max(across_, 0.3f * v + 0.05f), -1.6f, 1.6f);
            Vector3 x_ = Vector3.Cross(y, fwd), up = (y + fwd * lean) / Mathf.Sqrt(1f + 0.5f * lean * lean), late = (wind - slow) / Mathf.Max(v, 1f); Vector3 at = barrel.TransformPoint(0f, 0f, tip - 0.66f * size);
            for (int i = 0; i < 2; i++)
            {
                Slot q = off[i]; q.Shown = q.Share > 0.004f; if (!q.Shown) continue; bool calm = q.Clip == set.Calm; q.Play(dt * (calm ? Mathf.Clamp(v / Rise, 0.8f, 2f) : Mathf.Clamp(v / 10f, 0.3f, 3f)));
                float thin = calm ? 1f : Mathf.Min(1.5f, 7f / v) * Mathf.Clamp01(1.25f - v / 90f);
                Put(q, at, x_, up, fwd, q.Share * strong * thin * BarrelGain, new Vector4(0.35f * Mathf.Clamp(Vector3.Dot(late, x_), -1f, 1f) + 0.10f * Gust(now * 0.7f, 23f), 0.35f * Mathf.Clamp(Vector3.Dot(late, fwd), -1f, 1f) + 0.10f * Gust(now * 0.6f, 29f), 9f, 0.085f), new Vector4(0.1f, 0.075f, 0f, 0f), pale, 0.62f);
            }
        }

        // --- at the breech

        private void Leak(float now, float dt, Vector3 fwd, float far)
        {
            // The file holds single puffs, all equally long, each shown once now and then: at the barrel root and on the housing. None at the chute, no video shows one there.
            SmokeClip c = leak.Clip; float one = c.Frames / (float)LeakPuffs, last = one * (Mathf.Floor((leak.Time * c.Rate + 0.01f) / one) + 1f) - 1f;
            if (puffs) { leak.Time += dt; if (leak.Time * c.Rate >= last) puffs = false; } else if (fires && !single && now > nextPuff) { puffs = true; leak.Time = one * (int)(Mathf.PerlinNoise(now * 3.7f, seed) * 997f % LeakPuffs) / c.Rate; nextPuff = now + 0.8f + 1.6f * Mathf.PerlinNoise(now * 2.3f, seed + 5f); }
            leak.Share = 1f; leak.Shown = puffs && far < LeakTo; if (!leak.Shown) return;
            // Simulated in a breeze of 2.3 m/s down over the gun; whatever the air does more carries it off, the more the further it has gone.
            Vector3 right = barrel.right, up = barrel.up, more = slow - (right * -0.3f + up * -2.2f + fwd * 0.4f); float m = more.magnitude;
            Put(leak, barrel.TransformPoint(0f, 0f, tip - 0.66f * size), right, up - more / (2.5f + 0.7f * m), fwd, LeakGain / (1f + m / 8f), new Vector4(0f, 0f, 9f, -9f), new Vector4(0.1f, 0.1f, 0f, 0f), blue, 0.55f);
        }

        // --- drawing

        /// <summary>x, y, z: the file's axes in the world. sway: aside by x and z times y squared; shown up to and from.</summary>
        private void Put(Slot s, Vector3 at, Vector3 x, Vector3 y, Vector3 z, float gain, Vector4 sway, Vector4 ends, Vector4 tint, float back)
        {
            SmokeClip c = s.Clip; float f = s.Time * c.Rate; int a = Mathf.Clamp((int)f, 0, c.Frames - 1), b = a + 1 < c.Frames ? a + 1 : c.Intro; f = Mathf.Clamp01(f - a); s.Gain = gain;
            var m = new Matrix4x4(x * size, y * size, z * size, new Vector4(0f, 0f, 0f, 1f)); Vector3 lo = c.Low, hi = c.High; if (sway.w > lo.y) lo.y = Mathf.Min(sway.w - ends.y, hi.y - 0.02f); if (sway.z < hi.y) hi.y = Mathf.Max(lo.y + 0.02f, Mathf.Min(hi.y, sway.z + ends.x));
            float top = Mathf.Max(lo.y * lo.y, hi.y * hi.y) , sx = sway.x * top, sz = sway.y * top; if (lo.y < 0f && hi.y > 0f) { lo.x -= Mathf.Abs(sx); hi.x += Mathf.Abs(sx); lo.z -= Mathf.Abs(sz); hi.z += Mathf.Abs(sz); } else { float d = hi.y > 0f ? 1f : -1f; lo.x += Mathf.Min(0f, sx * d); hi.x += Mathf.Max(0f, sx * d); lo.z += Mathf.Min(0f, sz * d); hi.z += Mathf.Max(0f, sz * d); }
            Vector3 mid = (lo + hi) * 0.5f, half = (hi - lo) * 0.5f; Matrix4x4 place = m; place.SetColumn(0, m.GetColumn(0) * half.x); place.SetColumn(1, m.GetColumn(1) * half.y); place.SetColumn(2, m.GetColumn(2) * half.z); Vector3 centre = at + m.MultiplyVector(mid); place.SetColumn(3, new Vector4(centre.x, centre.y, centre.z, 1f)); s.Place = place;
            MaterialPropertyBlock p = s.Block; p.SetTexture(d0, c.D[a]); p.SetTexture(d1, c.D[b]); p.SetTexture(m0, c.M[a]); p.SetTexture(m1, c.M[b]);
            p.SetVector(low, new Vector4(lo.x, lo.y, lo.z, c.Voxel)); p.SetVector(high, new Vector4(hi.x, hi.y, hi.z, c.Thick * gain * FxLook.SmokeGain)); p.SetVector(boxY, c.BoxY); p.SetVector(boxX, c.BoxX); p.SetVector(boxZ, c.BoxZ);
            p.SetVector(nowId, new Vector4(f, c.Speed / c.Rate, pictures, back)); p.SetVector(swayId, sway); p.SetVector(edge, ends); p.SetVector(tintId, tint); p.SetMatrix(toFile, m.inverse); p.SetVector(origin, at);
        }

        internal void Draw(Vector4 fire, Vector4 colour, Camera only)
        {
            Draw(off[0], fire, colour, only); Draw(off[1], fire, colour, only); Draw(plume[0], fire, colour, only); Draw(plume[1], fire, colour, only); Draw(leak, fire, colour, only);
        }
        private void Draw(Slot s, Vector4 fire, Vector4 colour, Camera only)
        {
            if (!s.Shown || s.Gain < 0.003f) return; s.Block.SetVector(fireId, fire); s.Block.SetVector(fireColour, colour); Graphics.DrawMesh(box, s.Place, set.Paint, 0, only, 0, s.Block, ShadowCastingMode.Off, false, null, LightProbeUsage.Off);
        }
        /// <summary>For the tests: how many draw calls the last picture took.</summary>
        internal int Calls { get { int n = 0; foreach (Slot s in new[] { off[0], off[1], plume[0], plume[1], leak }) if (s.Shown && s.Gain >= 0.003f) n++; return n; } }

        private static readonly int d0 = Shader.PropertyToID("_D0"), d1 = Shader.PropertyToID("_D1"), m0 = Shader.PropertyToID("_M0"), m1 = Shader.PropertyToID("_M1"), low = Shader.PropertyToID("_Low"), high = Shader.PropertyToID("_High"), boxY = Shader.PropertyToID("_BoxY"), boxX = Shader.PropertyToID("_BoxX"), boxZ = Shader.PropertyToID("_BoxZ"),
            nowId = Shader.PropertyToID("_Now"), swayId = Shader.PropertyToID("_Sway"), edge = Shader.PropertyToID("_Edge"), tintId = Shader.PropertyToID("_Tint"), toFile = Shader.PropertyToID("_ToFile"), origin = Shader.PropertyToID("_Origin"), fireId = Shader.PropertyToID("_Fire"), fireColour = Shader.PropertyToID("_FireC");
    }
}
