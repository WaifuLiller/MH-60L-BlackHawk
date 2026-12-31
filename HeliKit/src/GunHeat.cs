using System;
using System.Collections.Generic;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// How hot a rotary gun's barrels get and what that looks like. Knows nothing of the game, so that the tests (E:\UH60\m134\code) run the very same code.
    /// </summary>
    internal static class GunHeat
    {
        // --- the temperature of the hottest spot, in kelvin. With these, at 100 shots a second: a first dull red (800 K) after 5 s, cherry red (1030 K) after 10 s, never above 1280 K. At 50: 11 s, 22 s, 1170 K.
        internal const float Air = 290f;            // cold barrels
        internal const float PerShot = 1.3f;        // K a shot adds to cold barrels
        internal const float Gas = 1500f;           // the hotter they are, the less they take up; nothing at this temperature
        internal const float Radiation = 6f;        // K a second lost at 1000 K, with the fourth power
        internal const float Cooling = 0.008f;      // share of the difference to the air lost each second in the hover ...
        internal const float Fast = 40f;            // ... twice that at this speed, m/s

        // --- the glow
        internal const float From = 620f;           // below this there is nothing to see even at night, and the barrels keep the shared material
        internal const float Dull = 800f;           // the temperature Bright is given for
        internal static float Bright = 0.07f;       // light at Dull: 1 = white paper in full sun
        internal const float Steep = 9300f;         // the real curve is 23200: from dull to cherry red the light grows 600 times, more than a screen can show. This has the same shape in 0.4 of the stops
        internal static float Most = 3f;            // where it levels off
        internal static float Night = 2.2f, NightLevel = 2f;        // in the dark the eye opens up: dull red shows some five times as strong as by day-light rules, but the hottest hardly more, or bloom would turn it from red to orange
        internal const float DarkAt = 0.02f, LightAt = 0.4f;      // the game's ambient light for night and for day

        /// <summary>One step on, at most a quarter of a second at a time. shots: fired since the last step. speed: of the air past the gun, m/s.</summary>
        internal static float Step(float t, float dt, float shots, float speed)
        {
            for (int n = Mathf.Max(1, Mathf.CeilToInt(dt * 4f)), i = 0; i < n; i++)
            {
                float k = t / 1000f, a = Air / 1000f;
                t += shots / n * PerShot * Mathf.Max(0f, 1f - (t - Air) / (Gas - Air)) - dt / n * (Radiation * (k * k * k * k - a * a * a * a) + Cooling * (1f + speed / Fast) * (t - Air));
            }
            return Mathf.Max(t, Air);
        }

        /// <summary>Light of steel at this temperature, linear. The hue is the black body's: pure red up to 850 K, then a touch of green, 2 % of the red at 1200 K: the real 7 % comes out orange on the screen; blue never.</summary>
        internal static Color Glow(float t)
        {
            float l = Bright * Mathf.Exp(Steep * (1f / Dull - 1f / Mathf.Max(t, 1f))); l /= 1f + l / Most;
            return new Color(l, l * Mathf.Max(0f, (t - 847f) * 0.00006f), 0f);
        }

        /// <summary>For the game's ambient light: 1 by day. t: the hottest spot.</summary>
        internal static float Gain(float ambient, float t) => Mathf.Lerp(Night / (1f + NightLevel * Glow(t).r), 1f, Mathf.InverseLerp(DarkAt, LightAt, ambient));
    }

    /// <summary>The sums behind a rotary gun's turning and shaking; like GunHeat they know nothing of the game.</summary>
    internal static class GunMoves
    {
        // --- turning
        internal const float UpTime = 0.25f, DownTime = 1.5f;      // seconds to full speed and to a stop
        /// <summary>
        /// At 6,000 shots a minute one of the six barrels takes the next one's place 100 times a second. Drawn as it is, the bundle would seem to go backwards or stand still at most picture rates.
        /// So it never gets on by more than this between two pictures: 60 degrees x 0.382, the golden section. That is always seen as forwards, and no two pictures running show the barrels in the same places: the eye makes a blur of them.
        /// Slower than this (coasting down, or above 260 pictures a second) it is the true speed.
        /// </summary>
        internal const float MostStep = 60f * 0.381966f;

        /// <summary>speed: 0..1. Up in a straight line; down fast at first, then slower, as it runs against the electric motor and its bearings.</summary>
        internal static float Speed(float speed, bool fires, float dt) => fires ? Mathf.Min(1f, speed + dt / UpTime) : Mathf.Max(0f, (speed + 0.25f) * Mathf.Exp(-dt * 1.6094f / DownTime) - 0.25f);      // ln(1.25 / 0.25)
        /// <summary>Degrees to turn on. perSecond: degrees a second at full speed.</summary>
        internal static float Turn(float speed, float perSecond, float dt) => Mathf.Min(speed * perSecond * dt, MostStep);

        // --- shaking: pushed back by the fire against a spring, and trembling. Millimetres: his hands do not follow it.
        internal const float Push = 0.0008f, Tremble = 0.0012f, Tilt = 0.12f;      // m, m, degrees; the last two from one side to the other
        private const float Spring = 56.5f, Damping = 0.3f;                          // 9 swings a second, gone after some 0.3 s

        internal struct Shake
        {
            internal float At, Rate, Level;
            internal bool Still => Level <= 0f && Mathf.Abs(At) < 1e-5f && Mathf.Abs(Rate) < 1e-3f;
            internal void Step(bool fires, float dt)
            {
                Level = Mathf.MoveTowards(Level, fires ? 1f : 0f, dt * (fires ? 20f : 6f)); dt = Mathf.Min(dt, 0.1f);
                for (int n = Mathf.CeilToInt(dt * 240f), i = 0; i < n; i++) { float h = dt / n; Rate += (Spring * Spring * ((fires ? Push : 0f) - At) - 2f * Damping * Spring * Rate) * h; At += Rate * h; }
            }
        }
    }

    /// <summary>
    /// The glowing material. A spot that gets only 0.8 as hot is not 0.8 times as bright but much darker and redder, so one picture times one colour would never do: from the picture of how hot each spot gets (name_hot_E)
    /// it works out one picture of the light for every 20 K, when first needed, for all guns together.
    /// </summary>
    internal static class GunGlow
    {
        private const int Side = 256, Step = 20; private static readonly Color32[] work = new Color32[Side * Side]; private static readonly Dictionary<int, Texture2D> maps = new Dictionary<int, Texture2D>(); private static byte[] mask; private static Texture2D clear;
        private static readonly int emission = Shader.PropertyToID("_EmissionColor"), map = Shader.PropertyToID("_EmissionMap");

        /// <summary>source: grey, linear, any format; null: all barrels evenly hot.</summary>
        internal static void Load(Texture2D source)
        {
            Drop(); mask = new byte[Side * Side]; if (source == null) { for (int i = 0; i < mask.Length; i++) mask[i] = 230; return; }
            // It lies on the graphics card only, perhaps compressed: drawn small and read back once.
            RenderTexture small = RenderTexture.GetTemporary(Side, Side, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear), before = RenderTexture.active; var t = new Texture2D(Side, Side, TextureFormat.RGBA32, false, true);
            try { Graphics.Blit(source, small); RenderTexture.active = small; t.ReadPixels(new Rect(0, 0, Side, Side), 0, 0, false); Color32[] c = t.GetPixels32(); for (int i = 0; i < c.Length; i++) mask[i] = c[i].r; }
            finally { RenderTexture.active = before; RenderTexture.ReleaseTemporary(small); UnityEngine.Object.DestroyImmediate(t); }
            // The black round the tubes must not eat into their edges: three texels are filled from beside, with the most any neighbour has.
            for (int n = 0; n < 4; n++)
            {
                var was = (byte[])mask.Clone();
                for (int y = 0; y < Side; y++) for (int x = 0; x < Side; x++)
                {
                    int i = y * Side + x; byte most = 0; for (int v = Mathf.Max(y - 1, 0); v <= Mathf.Min(y + 1, Side - 1); v++) for (int u = Mathf.Max(x - 1, 0); u <= Mathf.Min(x + 1, Side - 1); u++) most = Math.Max(most, was[v * Side + u]);
                    // First pass: a texel half in the black has only part of its value. Later ones: empty texels only.
                    if (n == 0 ? was[i] < most * 0.7f : was[i] == 0) mask[i] = most;
                }
            }
        }

        internal static void Unload()
        {
            Drop(); Destroy(clear); clear = null;
        }
        /// <summary>A new picture: the empty one stays, materials made before still use it.</summary>
        private static void Drop() { foreach (Texture2D t in maps.Values) Destroy(t); maps.Clear(); mask = null; }
        private static void Destroy(UnityEngine.Object o) { if (o == null) return; if (Application.isPlaying) UnityEngine.Object.Destroy(o); else UnityEngine.Object.DestroyImmediate(o); }

        /// <summary>
        /// A copy of the barrels' material that can glow. The game holds only those versions of its Lit shader that its own materials use: glow together with a normal map and a metal map is there only with
        /// detail, occlusion and parallax as well (read from resources.assets). Without them the engine would take the nearest version and the glow would be gone. So they are switched on, and do nothing.
        /// </summary>
        internal static Material Make(Material plain)
        {
            var m = new Material(plain) { name = plain.name + " hot", hideFlags = HideFlags.HideAndDontSave }; m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; m.SetColor(emission, Color.black);
            if (!m.IsKeywordEnabled("_NORMALMAP") && !m.IsKeywordEnabled("_METALLICSPECGLOSSMAP")) return m;      // plain colour: that version is there
            foreach (string k in new[] { "_DETAIL_SCALED", "_ENVIRONMENTREFLECTIONS_OFF", "_SPECULARHIGHLIGHTS_OFF", "_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A", "_RECEIVE_SHADOWS_OFF", "_SPECULAR_SETUP", "_ALPHATEST_ON" }) m.DisableKeyword(k);
            foreach (string k in new[] { "_NORMALMAP", "_METALLICSPECGLOSSMAP", "_DETAIL_MULX2", "_OCCLUSIONMAP", "_PARALLAXMAP" }) m.EnableKeyword(k);
            if (clear == null) { clear = new Texture2D(1, 1, TextureFormat.RGBA32, false, true) { name = "HeliKit clear", hideFlags = HideFlags.HideAndDontSave }; clear.SetPixel(0, 0, Color.clear); clear.Apply(false, true); }
            m.SetTexture("_DetailMask", clear); m.SetTexture("_DetailAlbedoMap", null); m.SetTexture("_DetailNormalMap", null); m.SetTexture("_ParallaxMap", null); m.SetFloat("_Parallax", 0f); m.SetTexture("_OcclusionMap", null); m.SetFloat("_OcclusionStrength", 0f);
            return m;
        }

        /// <summary>Shows this temperature. last: what it returned before for this material, 0 at first.</summary>
        internal static int Set(Material m, float t, float gain, int last)
        {
            int level = Mathf.RoundToInt(t / Step); if (level != last) m.SetTexture(map, Map(level));
            Color c = GunHeat.Glow(t) * gain; c.a = 1f; m.SetColor(emission, c.r > 0f ? new Color(c.r, c.r, c.r, 1f) : Color.black); return level;      // the hue is in the picture
        }

        private static Texture2D Map(int level)
        {
            if (maps.TryGetValue(level, out Texture2D t) && t != null) return t; if (mask == null) Load(null);
            float top = level * Step, most = GunHeat.Glow(top).r; var to = new Color32[256];
            for (int i = 0; i < 256; i++) { Color c = GunHeat.Glow(GunHeat.Air + (top - GunHeat.Air) * (i / 255f)) / most; c.a = 1f; to[i] = c.gamma; }
            for (int i = 0; i < work.Length; i++) work[i] = to[mask[i]];
            t = new Texture2D(Side, Side, TextureFormat.RGBA32, false, false) { name = "HeliKit glow " + top, wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.HideAndDontSave }; t.SetPixels32(work); t.Apply(false, true); return maps[level] = t;
        }
    }
}
