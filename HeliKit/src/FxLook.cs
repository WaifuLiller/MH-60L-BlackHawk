using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;

namespace HeliKit
{
    /// <summary>The light for one frame, linear, as the shaders use it. Haze: what is left after d metres is exp(-HazeDensity * d).</summary>
    internal struct FxLight { internal Vector3 ToSun; internal Color Sun, Sky, Ground, Haze; internal float HazeDensity; internal bool Clouds; }

    /// <summary>
    /// What all guns share of the simulated look: shaders, the bursts in 3D (flash.vol), the smoke puffs' flipbooks and their numbers. Knows nothing of the game, so that the test project
    /// (E:\UH60\fx\look) runs the very same code.
    /// </summary>
    internal sealed class FxLook
    {
        /// <summary>Brightness of flame, streak, lamp; thickness of the smoke. For trying out.</summary>
        internal static float FlameGain = 4.5f, StreakGain = 1f, LampGain = 1f, SmokeGain = 1f;

        internal readonly Material Flash, Streak, Smoke, Bits;
        internal readonly int Variants, Phases; internal readonly float From, To, Half, Phase;
        internal readonly float[] Bright, Each; internal readonly Color Glow;      // of the phases, of the variants, colour of the light
        internal readonly float[][] Size = new float[2][], When = new float[2][]; internal readonly int Kinds;
        internal readonly Mesh Box, Lines;
        /// <summary>The smoke simulated round the gun itself (GunSmokes). Null: the guns make do with the puffs. Disposed with this.</summary>
        internal SmokeSet Smokes;
        private readonly Texture3D volume; private readonly Texture2D glow;

        // Light per metre for a heat value, 1 = white paper in full sun (flame\volio.py, TAB): heat, red, green, blue.
        private static readonly float[] table = { 0f, 0f, 0f, 0f, .06f, .65f, .095f, .04f, .15f, 1.8f, .28f, .11f, .3f, 4f, .75f, .24f, .5f, 10f, 3.5f, .8f, .75f, 25f, 13f, 3.4f, 1f, 50f, 34f, 12f };

        /// <summary>puffs: A and B of the first puff, then of the second if there is one. Throws when anything is missing or broken.</summary>
        internal FxLook(IDictionary<string, Shader> shaders, byte[] vol, Texture2D[] puffs, string cone, string puff)
        {
            if (vol.Length < 44 || BitConverter.ToInt32(vol, 0) != 0x31485346) throw new FormatException("flash.vol is not what it should be");
            int nz = BitConverter.ToInt32(vol, 4), ny = BitConverter.ToInt32(vol, 8), nx = BitConverter.ToInt32(vol, 12); Variants = BitConverter.ToInt32(vol, 16); Phases = BitConverter.ToInt32(vol, 20);
            From = BitConverter.ToSingle(vol, 24); To = BitConverter.ToSingle(vol, 28); Half = BitConverter.ToSingle(vol, 32); Phase = BitConverter.ToSingle(vol, 36); float soot = BitConverter.ToSingle(vol, 40);
            if (Phases < 1 || Phases > 8 || Variants < 1 || 44L + 2L * nx * ny * nz * Variants * Phases != vol.Length || !(Phase > 0f)) throw new FormatException("flash.vol has the wrong size");
            // The bursts beside each other, the phases above each other. Their outer voxels are empty, so none leaks into the next.
            int w = nx * Variants, row = nx * 2; var all = new byte[vol.Length - 44];
            for (int v = 0, at = 44; v < Variants; v++) for (int p = 0; p < Phases; p++) for (int z = 0; z < nz; z++) for (int y = 0; y < ny; y++, at += row) Buffer.BlockCopy(vol, at, all, ((z * Phases * ny + p * ny + y) * w + v * nx) * 2, row);
            Bright = Floats(cone, null, "brightness"); Each = Floats(cone, null, "variantBrightness"); float[] c = Floats(cone, null, "colour");
            if (Bright.Length != Phases || Each.Length != Variants || c.Length != 3) throw new FormatException("cone.json does not fit flash.vol");
            Glow = new Color(c[0], c[1], c[2]);
            Kinds = puffs.Length / 2; for (int k = 0; k < Kinds; k++) { string n = k == 0 ? "puff" : "puff2"; Size[k] = Floats(puff, n, "size"); When[k] = Floats(puff, n, "time"); if (Size[k].Length != 64 || When[k].Length != 64) throw new FormatException("puff.json: " + n); }
            if (Kinds == 0) throw new FormatException("no smoke");
            foreach (string s in new[] { "GunFlash", "GunStreak", "GunSmoke", "GunBits" }) if (!shaders.TryGetValue("HeliKit/" + s, out Shader x) || x == null || !x.isSupported) throw new NotSupportedException("the shader " + s + " is missing or not supported on " + SystemInfo.graphicsDeviceType);
            try
            {
                Material M(string s) => new Material(shaders["HeliKit/" + s]) { name = "HeliKit " + s, hideFlags = HideFlags.HideAndDontSave };
                Flash = M("GunFlash"); Streak = M("GunStreak"); Smoke = M("GunSmoke"); Bits = M("GunBits");
                volume = new Texture3D(w, ny * Phases, nz, TextureFormat.RG16, false) { name = "HeliKit bursts", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave }; volume.SetPixelData(all, 0); volume.Apply(false, true);
                glow = new Texture2D(256, 1, TextureFormat.RGBAHalf, false, true) { name = "HeliKit glow", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                for (int i = 0; i < 256; i++) { float h = i / 255f; int k = 0; while (k < 5 && h > table[k * 4 + 4]) k++; float f = Mathf.InverseLerp(table[k * 4], table[k * 4 + 4], h); glow.SetPixel(i, 0, new Color(Mathf.Lerp(table[k * 4 + 1], table[k * 4 + 5], f), Mathf.Lerp(table[k * 4 + 2], table[k * 4 + 6], f), Mathf.Lerp(table[k * 4 + 3], table[k * 4 + 7], f))); }
                glow.Apply(false, true);
                Flash.SetTexture("_Vol", volume); Flash.SetTexture("_Glow", glow); Flash.SetVector("_VolBox", new Vector4(From, To, Half, soot)); Flash.SetVector("_VolGrid", new Vector4(Variants, Phases, nz, nx));
                Streak.SetVector("_LineC", new Vector4(850f, 0.003f, 0.0105f, 0f));
                Smoke.SetTexture("_A0", puffs[0]); Smoke.SetTexture("_B0", puffs[1]); Smoke.SetTexture("_A1", puffs[Kinds > 1 ? 2 : 0]); Smoke.SetTexture("_B1", puffs[Kinds > 1 ? 3 : 1]); Smoke.SetVector("_Tint", new Vector4(0.89f, 0.75f, 0.61f, 0f));      // powder smoke over desert: warm grey
                Box = new Mesh { name = "HeliKit box", hideFlags = HideFlags.HideAndDontSave }; var q = new Vector3[8]; for (int i = 0; i < 8; i++) q[i] = new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1);
                Box.vertices = q; Box.triangles = new[] { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5 }; Box.UploadMeshData(true);
                const int steps = 20; var l = new Vector3[FxGun.Shown * (steps + 1) * 2]; var t = new int[FxGun.Shown * steps * 6]; int n = 0;
                for (int s = 0; s < FxGun.Shown; s++) for (int i = 0; i <= steps; i++) { int a = (s * (steps + 1) + i) * 2; l[a] = new Vector3((float)i / steps, -1f, s); l[a + 1] = new Vector3((float)i / steps, 1f, s); if (i == steps) continue; t[n++] = a; t[n++] = a + 1; t[n++] = a + 2; t[n++] = a + 1; t[n++] = a + 3; t[n++] = a + 2; }
                Lines = new Mesh { name = "HeliKit lines", hideFlags = HideFlags.HideAndDontSave, vertices = l, triangles = t }; Lines.UploadMeshData(true);
            }
            catch { Dispose(); throw; }
        }

        internal bool Alive => Flash != null && Streak != null && Smoke != null && Bits != null && volume != null;

        internal void Light(in FxLight l, Vector3 cameraSpeed)
        {
            Set(Flash, l); Set(Streak, l); Set(Smoke, l); Set(Bits, l); if (Smokes != null) Set(Smokes.Paint, l); Bits.SetVector(camVel, cameraSpeed); Bits.SetFloat(exposure, 0.007f); Flash.SetFloat(exposure, 0f);
        }
        private static readonly int toSun = Shader.PropertyToID("_ToSun"), sun = Shader.PropertyToID("_Sun"), sky = Shader.PropertyToID("_Sky"), ground = Shader.PropertyToID("_Ground"), haze = Shader.PropertyToID("_Haze"), hazeDensity = Shader.PropertyToID("_HazeDensity"), clouds = Shader.PropertyToID("_Clouds"), camVel = Shader.PropertyToID("_CamVel"), exposure = Shader.PropertyToID("_Exposure");
        private static void Set(Material m, in FxLight l)
        {
            m.SetVector(toSun, l.ToSun); m.SetVector(sun, (Vector4)l.Sun); m.SetVector(sky, (Vector4)l.Sky); m.SetVector(ground, (Vector4)l.Ground); m.SetVector(haze, (Vector4)l.Haze); m.SetFloat(hazeDensity, l.HazeDensity); m.SetFloat(clouds, l.Clouds ? 1f : 0f);
        }

        internal void Dispose() { Smokes?.Dispose(); Smokes = null; foreach (UnityEngine.Object o in new UnityEngine.Object[] { Flash, Streak, Smoke, Bits, volume, glow, Box, Lines }) if (o != null) UnityEngine.Object.DestroyImmediate(o); }

        /// <summary>The numbers of "name": [...] in a JSON text, looked for from "after" on. Small and flat files of ours: no parser needed.</summary>
        internal static float[] Floats(string json, string after, string name)
        {
            int at = after == null ? 0 : json.IndexOf("\"" + after + "\"", StringComparison.Ordinal); if (at < 0) throw new FormatException("no " + after);
            at = json.IndexOf("\"" + name + "\"", at, StringComparison.Ordinal); int a = at < 0 ? -1 : json.IndexOf('[', at), b = a < 0 ? -1 : json.IndexOf(']', a); if (b < 0) throw new FormatException("no " + name);
            string[] s = json.Substring(a + 1, b - a - 1).Split(','); var f = new float[s.Length]; for (int i = 0; i < f.Length; i++) f[i] = float.Parse(s[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture); return f;
        }
    }

    /// <summary>One gun: its shots, its smoke, its light. Everything in it follows from the times of the shots, so it looks alike at every frame rate. Makes no garbage while it runs.</summary>
    internal sealed class FxGun
    {
        internal const int Shown = 6; private const int Kept = 32, MostPuffs = 256;      // shots in one picture; shots remembered; puffs
        private struct Shot { internal float At, Seed, Bright, Cos, Sin, Long, Wide, LeanX, LeanY; internal int Variant; internal bool Tracer; }
        private struct Puff { internal Vector3 At, Rest, Speed, Stretch, Way; internal float Age, Thin, Roll, Grow, Hot, Torn; internal int Kind; }
        private struct Card { internal Vector3 P; internal float R; internal Vector3 S; internal float A, F, Roll, Kind, Hot; internal Vector3 D; internal float More; }

        private readonly FxLook look; private readonly Transform barrel; private readonly float tip, size;
        private readonly Shot[] shots = new Shot[Kept]; private int first, count, number, lastKind = -1;
        private readonly Puff[] puffs = new Puff[MostPuffs]; private readonly int[] order = new int[MostPuffs]; private readonly float[] far = new float[MostPuffs]; private readonly Card[] cards = new Card[MostPuffs]; private int puffCount;
        private readonly ComputeBuffer buffer; private readonly MaterialPropertyBlock flashBlock = new MaterialPropertyBlock(), streakBlock = new MaterialPropertyBlock(), smokeBlock = new MaterialPropertyBlock();
        private readonly Vector4[] a = new Vector4[Shown], b = new Vector4[Shown], w0 = new Vector4[Shown], w1 = new Vector4[Shown], la = new Vector4[Shown], lb = new Vector4[Shown];
        private readonly MeshRenderer flash, streak; private readonly Light lamp; private readonly ParticleSystem cases, links; private readonly MaterialPropertyBlock caseBlock, linkBlock; private readonly ParticleSystemRenderer caseDraw, linkDraw;
        private readonly Vector3 drop, thrown, links_, linksThrown; private readonly System.Random dice; private Vector3 lastTip, lastDrop, lastLinks; private bool known; private float puffDue, wispDue, heat, wisp, level, steady, interval; private int pictures;

        /// <summary>The lamp's strength, for the test's log.</summary>
        internal float Level => level; internal int Puffs => puffCount; internal bool Idle => count == 0 && puffCount == 0 && level < 1e-3f && (smokes != null ? smokes.Idle : heat <= 0f && Ember <= 0f);
        /// <summary>0..1, how far the barrels are above the heat at which their oil and powder go on smoking long after the fire. Set before Step.</summary>
        internal float Ember;
        /// <summary>Kelvin of the barrels, for the simulated smoke. Set before Step; 0: nobody knows.</summary>
        internal float Kelvin;
        private readonly GunSmokes smokes; internal GunSmokes Smokes => smokes;

        /// <summary>size: scale of the flame, 1 for the minigun. drop: where cases fall out, in the barrel's frame. rate: shots a second. thrown: how the cases leave there, m/s; linksAt, linksThrown: the same for the links. Zeros: cases and links fall loosely from drop.</summary>
        internal FxGun(FxLook look, Transform barrel, float tip, float size, float rate, Vector3 drop, int layer, Mesh brass, Mesh link, Transform space, int seed, Vector3 thrown = default, Vector3 linksAt = default, Vector3 linksThrown = default)
        {
            this.look = look; this.barrel = barrel; this.tip = tip; this.size = size; this.drop = drop; this.thrown = thrown; links_ = linksAt == Vector3.zero ? drop : linksAt; this.linksThrown = linksThrown; interval = 1f / Mathf.Max(rate, 0.1f); dice = new System.Random(seed); buffer = new ComputeBuffer(MostPuffs, 64); if (look.Smokes != null && look.Smokes.Alive) smokes = new GunSmokes(look.Smokes, look.Box, barrel, tip, size, interval, seed);
            flash = Child("flash", look.Box, look.Flash, layer); streak = Child("streak", look.Lines, look.Streak, layer); float half = look.Half * 1.25f, end = look.To * 1.12f;
            Vector4 lo = new Vector4(-half, -half, look.From * 1.12f, 0f), hi = new Vector4(half, half, end, 0f); flashBlock.SetVector(boxLow, lo); flashBlock.SetVector(boxHigh, hi);
            var g = new GameObject("flash light") { layer = layer, hideFlags = HideFlags.DontSave }; g.transform.SetParent(barrel, false); g.transform.localPosition = new Vector3(0f, 0f, tip + 0.35f * size);
            lamp = g.AddComponent<Light>(); lamp.type = LightType.Point; lamp.range = 7f * size; lamp.shadows = LightShadows.None; lamp.color = new Color(1f, 0.56f, 0.27f); lamp.enabled = false;
            cases = Stream("cases", brass, layer, space, 0.021f, out caseDraw); links = Stream("links", link, layer, space, 0.045f, out linkDraw); caseBlock = Paint(new Color(0.60f, 0.40f, 0.15f), 1.3f); linkBlock = Paint(new Color(0.09f, 0.09f, 0.095f), 0.5f);
        }

        private MeshRenderer Child(string name, Mesh m, Material paint, int layer)
        {
            var g = new GameObject("gun " + name) { layer = layer, hideFlags = HideFlags.DontSave }; g.transform.SetParent(barrel, false); g.transform.localPosition = new Vector3(0f, 0f, tip); g.transform.localScale = Vector3.one * size;
            g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = paint; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.enabled = false;
            float half = look.Half * 1.3f; r.localBounds = new Bounds(new Vector3(0f, 0f, 0.8f), new Vector3(half * 2f, half * 2f, 2.2f)); return r;
        }

        // --- shots

        private float Dice(float from, float to) => from + (to - from) * (float)dice.NextDouble();
        private Vector3 Anywhere() { for (; ; ) { var v = new Vector3(Dice(-1f, 1f), Dice(-1f, 1f), Dice(-1f, 1f)); if (v.sqrMagnitude <= 1f) return v; } }

        /// <summary>A shot at this time, on the clock given to Step. It may lie a little ahead.</summary>
        internal void Fire(float at, bool tracer)
        {
            if (count == Kept) { first = (first + 1) % Kept; count--; } number++;
            // The last burst in the file is the big one: about one shot in eight, never two running. Of the others never the same twice running.
            bool big = look.Variants > 1 && lastKind != look.Variants - 1 && dice.NextDouble() < 0.145; int v = look.Variants - 1;
            if (!big && look.Variants > 2) { v = dice.Next(look.Variants - 1); if (v == lastKind) v = (v + 1 + dice.Next(look.Variants - 2)) % (look.Variants - 1); } lastKind = v;
            smokes?.Fire(at); float roll = Dice(0f, 6.2831853f); ref Shot s = ref shots[(first + count) % Kept]; count++;
            s.At = at + Dice(-0.0015f, 0.0015f); s.Variant = v; s.Seed = Dice(0f, 1f); s.Bright = Dice(0.75f, 1.2f); s.Cos = Mathf.Cos(roll); s.Sin = Mathf.Sin(roll); s.Long = 1f / Dice(0.88f, 1.10f); s.Wide = 1f / Dice(0.88f, 1.15f); if (dice.Next(2) == 0) s.Wide = -s.Wide;
            s.LeanX = Dice(-0.05f, 0.05f); s.LeanY = Dice(-0.05f, 0.05f); s.Tracer = tracer;
        }

        // How much of a phase's rise and fall lies before x; x in phases from its top.
        private static float Sum(float x) => x <= -1f ? 0f : x < 0f ? 0.5f * (x + 1f) * (x + 1f) : x < 1f ? 1f - 0.5f * (1f - x) * (1f - x) : 1f;

        /// <summary>
        /// Once a frame, last thing before the picture. now, dt: the clock and how long the frame is. speed: of the helicopter. air: of the air round the gun. shift: how far the world's origin moved since the last call.
        /// eye: the main camera, for sorting and for what is too far off to matter.
        /// </summary>
        internal void Step(float now, float dt, Vector3 speed, Vector3 air, Vector3 shift, Vector3 eye)
        {
            if (dt <= 0f) { known = false; Draw(); return; }      // paused: the same picture again
            Vector3 at = barrel.TransformPoint(0f, 0f, tip), out_ = barrel.TransformPoint(drop), link_ = barrel.TransformPoint(links_), fwd = barrel.forward; if (!known) { lastTip = at - speed * dt; lastDrop = out_ - speed * dt; lastLinks = link_ - speed * dt; known = true; } else { lastTip += shift; lastDrop += shift; lastLinks += shift; }
            float distance = (eye - at).magnitude; pictures = (pictures + 1) & 63;
            if (shift.sqrMagnitude > 0f) for (int i = 0; i < puffCount; i++) puffs[i].At += shift;
            Age(dt, air);

            float inst = 0f; int shown = 0, lines = 0, fresh = 0; float life = look.Phases * look.Phase, back = 1f / dt, ph = 1f / look.Phase;
            while (count > 0 && now - dt - shots[first].At > Mathf.Max(life + look.Phase, 0.022f)) { first = (first + 1) % Kept; count--; }
            for (int i = 0; i < count; i++)
            {
                ref Shot s = ref shots[(first + i) % Kept]; float t1 = now - s.At, t0 = t1 - dt; if (t1 <= 0f) continue;      // still to come
                if (t0 <= 0f) { Born(s, t1, dt, at, out_, link_, fwd, speed, air, distance); fresh++; }
                if (shown < Shown && t0 < life + look.Phase)
                {
                    Vector4 x = default, y = default; float sum = 0f;
                    for (int p = 0; p < look.Phases; p++) { float w = look.Phase * back * (Sum(t1 * ph - p - 0.5f) - Sum(t0 * ph - p - 0.5f)); sum += w * look.Bright[p]; if (p < 4) x[p] = w; else y[p - 4] = w; }
                    if (sum > 1e-5f) { inst += sum * look.Each[s.Variant] * s.Bright; a[shown] = new Vector4(s.Cos, s.Sin, s.Long, s.Wide); b[shown] = new Vector4(s.Variant, s.Bright, s.LeanX, s.LeanY); w0[shown] = x; w1[shown++] = y; }
                }
                if (s.Tracer && lines < Shown) { la[lines] = new Vector4(0.10f, 0.95f + 0.55f * s.Seed, s.Seed, 60f * FxLook.StreakGain * (0.8f + 0.4f * s.Bright)); lb[lines++] = new Vector4(Mathf.Max(t0, 0f), t1, back, 0f); }
            }

            bool near = distance < 4000f; flash.enabled = near && shown > 0; streak.enabled = near && lines > 0;
            if (flash.enabled)
            {
                // Far off it stays some pixels wide, as much dimmer as it is bigger.
                float grow = Mathf.Max(1f, distance * 0.0035f / size); flash.transform.localScale = Vector3.one * (size * grow);
                flashBlock.SetVectorArray(shotA, a); flashBlock.SetVectorArray(shotB, b); flashBlock.SetVectorArray(now0, w0); flashBlock.SetVectorArray(now1, w1); flashBlock.SetVector(more, new Vector4(shown, FxLook.FlameGain / Mathf.Pow(grow, 1.7f), pictures, 0f)); flash.SetPropertyBlock(flashBlock);
            }
            if (streak.enabled) { for (int i = lines; i < Shown; i++) la[i] = lb[i] = Vector4.zero; streakBlock.SetVectorArray(lineA, la); streakBlock.SetVectorArray(lineB, lb); streak.SetPropertyBlock(streakBlock); }

            // The light: mostly the mean over the last shots, so that it breathes with them and does not strobe.
            steady += (inst - steady) * (1f - Mathf.Exp(-dt / 0.045f)); level = 0.30f * inst + 0.70f * steady; if (count == 0 && level < 2e-3f) level = steady = 0f;
            lamp.enabled = level > 2e-3f && distance < 600f; if (lamp.enabled) lamp.intensity = 2.2f * size * level * FxLook.LampGain;

            // Hot barrels go on smoking for a while.
            heat = Mathf.Clamp01(fresh > 0 ? heat + fresh * interval * 0.5f : count > 0 ? heat : heat - dt * 0.28f);
            wisp = Mathf.Max(heat, 0.45f * Ember); if (smokes == null && count == 0 && wisp > 0.02f && distance < 250f) for (wispDue += dt * 9f; wispDue >= 1f; wispDue -= 1f) Wisp(at, fwd, speed, air);

            smokes?.Step(now, dt, speed, air, shift, eye, Kelvin, fresh);
            Bounds box = Upload(eye); this.box = box; fireAt = new Vector4(0f, 0f, 0f, level * 0.10f * size * size) + (Vector4)(at + fwd * (0.32f * size)); Draw(); lastTip = at; lastDrop = out_; lastLinks = link_;
            if (caseDraw != null && distance < 250f) { caseBlock.SetVector(fire, fireAt); caseDraw.SetPropertyBlock(caseBlock); if (linkDraw != null) { linkBlock.SetVector(fire, fireAt); linkDraw.SetPropertyBlock(linkBlock); } }
        }
        private Bounds box; private Vector4 fireAt;
        /// <summary>Where the flash light is and how strong, for the cases and links.</summary>
        internal Vector4 FireAt => fireAt;

        private void Draw()
        {
            smokes?.Draw(fireAt, warm, Only); if (puffCount == 0) return; smokeBlock.SetBuffer(cardsId, buffer); smokeBlock.SetVector(fire, fireAt); smokeBlock.SetVector(fireColour, warm); smokeBlock.SetFloat(grain, pictures);
            Graphics.DrawProcedural(look.Smoke, box, MeshTopology.Triangles, 6, puffCount, Only, smokeBlock, ShadowCastingMode.Off, false, 0);
        }
        /// <summary>Set by the test only: draws the smoke for one camera.</summary>
        internal Camera Only; private static readonly Vector4 warm = new Vector4(1f, 0.42f, 0.15f, 0f);

        private void Born(in Shot s, float age, float dt, Vector3 at, Vector3 outOf, Vector3 linksOutOf, Vector3 fwd, Vector3 speed, Vector3 air, float distance)
        {
            float back = Mathf.Clamp01(age / dt); Vector3 from = Vector3.Lerp(at, lastTip, back);
            if (distance < 1500f)
            {
                // 25 puffs a second, each what two shots give off; in flight one for every 0.35 m of air passing, and thinner, or they would hang there in a row of dots. Spread over the time between two shots, so that a slow gun's do not come in lumps.
                float rate = Mathf.Max(25f, (speed - air).magnitude / 0.35f), over = Mathf.Min(interval, 0.1f), many = Mathf.Min(rate * over, 12f), thick = Mathf.Min(1f, 55f / rate) * Mathf.Lerp(0.7f, 1f, Mathf.InverseLerp(8f, 30f, 1f / interval)) * (smokes != null ? Drifts : 1f);
                for (puffDue += many; puffDue >= 1f; puffDue -= 1f) { float before = over * (puffDue - 1f) / many; Blow(from - speed * before, age + before, fwd, speed, air, thick); }
            }
            if (distance < 250f)
            {
                Vector3 place = Vector3.Lerp(outOf, lastDrop, back), place2 = Vector3.Lerp(linksOutOf, lastLinks, back); Quaternion turn = barrel.rotation;
                // Loose, not in step: thrown down and out with very different speeds.
                if (cases != null) Drop(cases, place + (thrown != Vector3.zero ? Anywhere() * 0.012f : turn * new Vector3(Dice(-0.02f, 0.02f), 0f, Dice(-0.03f, 0.03f))), speed + turn * (thrown != Vector3.zero ? thrown * Dice(0.7f, 1.25f) + Anywhere() * 0.7f : new Vector3(Dice(-1.9f, 0.4f), Dice(-3.6f, -1.2f), Dice(-1.1f, 1.0f))), age, 0f);
                if (links != null) Drop(links, place2 + (linksThrown != Vector3.zero ? Anywhere() * 0.014f : turn * new Vector3(Dice(-0.02f, 0.02f), 0f, 0.05f + Dice(-0.02f, 0.02f))), speed + turn * (linksThrown != Vector3.zero ? linksThrown * Dice(0.6f, 1.3f) + Anywhere() * 0.6f : new Vector3(Dice(-1.2f, 0.7f), Dice(-3.0f, -1.0f), Dice(-0.6f, 1.0f))), age, 0f);
            }
        }

        // --- smoke

        /// <summary>How thick the puffs are that drift off beyond the simulated plume, against what they were without it.</summary>
        internal static float Drifts = 0.7f;
        /// <summary>How far behind the gun the last of the smoke is gone, in metres of air passing. Beside a real Little Bird's minigun no trail shows at all, and photos of door guns have the shreds gone within a couple of metres; in a hover it hangs for its whole life.</summary>
        internal static float Reach = 4.5f;
        private const float Slow = 9f;      // how fast the air stops a puff, per second (the simulation's went the same way)

        private void Blow(Vector3 from, float age, Vector3 fwd, Vector3 speed, Vector3 air, float thick)
        {
            if (puffCount == MostPuffs) Drop(Oldest());
            ref Puff p = ref puffs[puffCount]; order[puffCount] = puffCount; puffCount++;
            p.At = from + fwd * (0.12f * size); p.Speed = speed + fwd * Dice(6f, 25f) + Anywhere() * 0.9f - air; p.Rest = Anywhere() * 0.35f + Vector3.up * 0.25f; p.Way = fwd; p.Roll = Dice(-0.4f, 0.4f); p.Age = 0f; p.Grow = Dice(0.80f, 1.12f) * (0.35f + 0.65f * size); p.Hot = 1f;
            p.Stretch = Vector3.zero;
            p.Thin = Dice(0.75f, 1.15f) * thick; p.Kind = dice.Next(2) + 2 * dice.Next(look.Kinds); p.Torn = (speed - air).magnitude / Reach; Move(ref p, age, air);
        }

        private void Wisp(Vector3 at, Vector3 fwd, Vector3 speed, Vector3 air)
        {
            if (puffCount == MostPuffs) return; ref Puff p = ref puffs[puffCount]; order[puffCount] = puffCount; puffCount++; Vector3 wind = air - speed;
            p.At = at + fwd * Dice(-0.10f, 0.02f) + Anywhere() * 0.04f; p.Speed = speed + fwd * Dice(0.2f, 1.0f) - air; p.Rest = Vector3.up * Dice(0.5f, 0.8f) + Anywhere() * 0.15f; p.Way = Vector3.up; p.Roll = Dice(-0.8f, 0.8f); p.Age = 0.12f; p.Grow = 0.42f; p.Hot = 0f;
            p.Stretch = Vector3.up * 0.05f + wind * 0.03f; p.Thin = 1.9f * wisp; p.Kind = dice.Next(2) + 2 * dice.Next(look.Kinds); p.Torn = wind.magnitude / Reach;
        }

        private static void Move(ref Puff p, float dt, Vector3 air)
        {
            float left = Mathf.Exp(-Slow * dt); p.At += p.Speed * ((1f - left) / Slow) + (air + p.Rest) * dt; p.Speed *= left; p.Age += dt;
        }

        private void Age(float dt, Vector3 air)
        {
            for (int i = 0; i < puffCount; i++) { Move(ref puffs[i], dt, air); float[] when = look.When[puffs[i].Kind >> 1]; if (puffs[i].Age >= when[63] || puffs[i].Age * puffs[i].Torn >= 1f) Drop(i--); }
        }
        private void Drop(int i)
        {
            int last = --puffCount, at = 0; puffs[i] = puffs[last];
            for (int k = 0; k <= last; k++) { int o = order[k]; if (o == i) continue; order[at++] = o == last ? i : o; }
        }
        private int Oldest() { int o = 0; for (int i = 1; i < puffCount; i++) if (puffs[i].Age > puffs[o].Age) o = i; return o; }

        private Bounds Upload(Vector3 eye)
        {
            if (puffCount == 0) return default; Vector3 low = puffs[0].At, high = low; float wide = 0f;
            for (int i = 0; i < puffCount; i++) far[i] = (puffs[i].At - eye).sqrMagnitude;
            for (int i = 1; i < puffCount; i++) { int o = order[i], k = i - 1; float f = far[o]; while (k >= 0 && far[order[k]] < f) { order[k + 1] = order[k]; k--; } order[k + 1] = o; }      // nearly sorted from the last frame
            for (int i = 0; i < puffCount; i++)
            {
                ref Puff p = ref puffs[order[i]]; int kind = p.Kind >> 1; float[] when = look.When[kind], big = look.Size[kind]; float t = p.Age, len = when[63];
                int k = Mathf.Clamp((int)(63f * Mathf.Pow(t / len, 0.6667f)), 0, 62); while (k > 0 && when[k] > t) k--; while (k < 62 && when[k + 1] < t) k++; float f = Mathf.Clamp01((t - when[k]) / Mathf.Max(when[k + 1] - when[k], 1e-5f));
                float r = 0.5f * Mathf.Lerp(big[k], big[k + 1], f) * p.Grow, begin = Mathf.Clamp01(p.Age / 0.012f), whole = Mathf.Clamp01(1f - p.Age * p.Torn);
                ref Card c = ref cards[i]; c.P = p.At; c.R = r; c.S = p.Stretch * (0.5f * Mathf.Clamp01(p.Age / 0.05f)); c.A = 0.48f * p.Thin * begin * whole * Mathf.Sqrt(whole) * FxLook.SmokeGain; c.F = k + f; c.Roll = p.Roll; c.Kind = p.Kind; c.Hot = p.Hot; c.D = p.Way; c.More = 0f;
                low = Vector3.Min(low, p.At); high = Vector3.Max(high, p.At); wide = Mathf.Max(wide, r * 1.5f + p.Stretch.magnitude);
            }
            buffer.SetData(cards, 0, 0, puffCount); var box = new Bounds(); box.SetMinMax(low - Vector3.one * wide, high + Vector3.one * wide); return box;
        }

        // --- cases and links

        private ParticleSystem Stream(string name, Mesh shape, int layer, Transform space, float drag, out ParticleSystemRenderer r)
        {
            r = null; if (shape == null) return null;
            var g = new GameObject("gun " + name) { layer = layer, hideFlags = HideFlags.DontSave }; g.SetActive(false); g.transform.SetParent(barrel, false); var s = g.AddComponent<ParticleSystem>(); r = g.GetComponent<ParticleSystemRenderer>();
            var m = s.main; m.playOnAwake = false; m.loop = true; m.maxParticles = 220; m.scalingMode = ParticleSystemScalingMode.Local; m.startSpeed = 0f; m.startRotation3D = true; m.gravityModifier = 1f; if (space != null) { m.simulationSpace = ParticleSystemSimulationSpace.Custom; m.customSimulationSpace = space; } else m.simulationSpace = ParticleSystemSimulationSpace.World;
            var e = s.emission; e.enabled = false; var h = s.shape; h.enabled = false; var t = s.rotationOverLifetime; t.enabled = true; t.separateAxes = true; t.x = t.y = t.z = new ParticleSystem.MinMaxCurve(-22f, 22f);
            // Real drag grows with the square of the speed: half its speed is gone after 1/drag * 0.7 metres.
            var d = s.limitVelocityOverLifetime; d.enabled = true; d.limit = 1000f; d.dampen = 0f; d.drag = drag; d.multiplyDragByParticleSize = false; d.multiplyDragByParticleVelocity = true;
            r.renderMode = ParticleSystemRenderMode.Mesh; r.enableGPUInstancing = false; r.mesh = shape; r.sharedMaterial = look.Bits; r.alignment = ParticleSystemRenderSpace.World; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.minParticleSize = 0f; r.maxParticleSize = 10f; r.SetActiveVertexStreams(streams); g.SetActive(true); s.Play(); return s;
        }
        private static readonly List<ParticleSystemVertexStream> streams = new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Center, ParticleSystemVertexStream.Velocity };
        private static MaterialPropertyBlock Paint(Color c, float shine) { var b = new MaterialPropertyBlock(); b.SetVector(colour, (Vector4)c); b.SetFloat(shineId, shine); b.SetVector(fireColour, warm); return b; }

        private void Drop(ParticleSystem s, Vector3 at, Vector3 speed, float age, float unused)
        {
            Transform o = s.main.customSimulationSpace; at += speed * age;
            s.Emit(new ParticleSystem.EmitParams { position = o != null ? o.InverseTransformPoint(at) : at, velocity = o != null ? o.InverseTransformDirection(speed) : speed, startSize = 1f, startLifetime = 2.2f, startColor = Color.white, rotation3D = new Vector3(Dice(0f, 360f), Dice(0f, 360f), Dice(0f, 360f)), applyShapeToPosition = false }, 1);
        }
        /// <summary>For the test, where nothing moves by itself.</summary>
        internal void Tick(float dt) { if (cases != null) cases.Simulate(dt, false, false, false); if (links != null) links.Simulate(dt, false, false, false); }

        /// <summary>Nothing shows any more: the gun was switched off or the shared look is gone. The smoke is forgotten.</summary>
        internal void Stop() { count = puffCount = 0; heat = level = steady = Ember = 0f; known = false; smokes?.Stop(); if (flash != null) flash.enabled = false; if (streak != null) streak.enabled = false; if (lamp != null) lamp.enabled = false; }
        internal void Dispose()
        {
            count = puffCount = 0; buffer.Release();
            foreach (Component c in new Component[] { flash, streak, lamp, cases, links }) if (c != null) { if (Application.isPlaying) UnityEngine.Object.Destroy(c.gameObject); else UnityEngine.Object.DestroyImmediate(c.gameObject); }
        }

        private static readonly int grain = Shader.PropertyToID("_Grain"), boxLow = Shader.PropertyToID("_BoxLow"), boxHigh = Shader.PropertyToID("_BoxHigh"), shotA = Shader.PropertyToID("_ShotA"), shotB = Shader.PropertyToID("_ShotB"), now0 = Shader.PropertyToID("_Now0"), now1 = Shader.PropertyToID("_Now1"), more = Shader.PropertyToID("_More"), lineA = Shader.PropertyToID("_LineA"), lineB = Shader.PropertyToID("_LineB"),
            cardsId = Shader.PropertyToID("_Puffs"), fire = Shader.PropertyToID("_Fire"), fireColour = Shader.PropertyToID("_FireC"), colour = Shader.PropertyToID("_Colour"), shineId = Shader.PropertyToID("_Shine");
    }
}
