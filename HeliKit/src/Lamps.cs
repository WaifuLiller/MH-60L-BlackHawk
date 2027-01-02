using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HeliKit
{
    /// <summary>
    /// The lamps outside, in place of the base's star pictures and its five lights. What is there, where and how strong is the mod's (All); how it looks is worked out by three shaders of our own (lampfx.bundle):
    /// the lamp itself behind its glass, the glare in the eye, the light in misty air. What it throws on the ground and on others is an ordinary light of the game's, the landing light's with a picture of its beam.
    /// The game goes on switching them: each lamp is an object in its list, so gear, key, broken parts and other players' helicopters need nothing here. Without the bundle the base's own are used, moved to our places.
    /// </summary>
    internal static class Lamps
    {
        internal enum Glass { Reflector, Bulb, Sheet }
        /// <summary>One lamp. Places and ways in model space.</summary>
        internal sealed class Kind
        {
            internal string Name, Part;
            /// <summary>Which of the base's lamps it goes with, by our marker's name; empty: a switch of its own, with that of the position lights.</summary>
            internal string With = "";
            internal Vector3 At, Way = Vector3.forward, Size;       // Size: reflector: radius, depth; others: half its size
            internal Glass Glass = Glass.Bulb; internal string Piece, Paint;      // the model's own glass, drawn again while it is lit
            internal Color Colour = Color.white, ByDay;             // linear; ByDay, if not clear: a beacon that burns in another colour by day
            internal Vector3 PieceByDay; internal string PaintByDay; // where the other lamp of such a beacon sits, against At, and its material
            internal Vector4 Shape;                                 // see LampCommon.cginc
            internal float Eye;                                     // strength towards the eye
            internal float Beam;                                    // what lights misty air; 0: only the glare does
            internal float Reach = 60f;                             // m of air it may light
            internal float Shine, ShineByDay, Range, Angle, Inner;  // the game's light; Shine 0: none
            internal Vector3? ShineWay, ShineAt; internal bool Cookie;
            internal float Every, Long, After;                      // flashes: seconds between them, how long one lasts, when in the round
        }
        internal static readonly List<Kind> All = new List<Kind>();

        /// <summary>Times everything the lamps do in the eye; times their light on ground and hull.</summary>
        internal static float Glare = 1f, Shine = 1f;

        private const string Bundle = "lampfx.bundle"; private static bool tried;
        internal static Shader GlassShader, GlareShader, BeamShader; private static Mesh quad, box; private static Texture2D cookie;
        private static readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>();
        private static T Made<T>(T o) where T : UnityEngine.Object { o.hideFlags = HideFlags.HideAndDontSave; made.Add(o); return o; }

        private static bool Load()
        {
            if (tried) return GlareShader != null; tried = true;
            try
            {
                if (!Files.Has(Bundle)) throw new InvalidOperationException("no " + Bundle);
                AssetBundle b = AssetBundle.LoadFromMemory(Files.Read(Bundle)); if (b == null) throw new InvalidOperationException(Bundle + " cannot be read"); Shader[] all = b.LoadAllAssets<Shader>(); b.Unload(false);
                foreach (Shader s in all) made.Add(s);
                Use(all); return true;
            }
            catch (Exception e) { Heli.Log.LogWarning($"{Heli.Key}: the helicopter's own lamps did not start, it keeps the game's: {e.Message}"); Free(); tried = true; return false; }
        }

        /// <summary>Also for the test, which has the shaders already.</summary>
        internal static void Use(Shader[] all)
        {
            Shader Get(string n) { Shader s = all.FirstOrDefault(x => x.name == "HeliKit/" + n); return s == null ? throw new InvalidOperationException("no shader " + n) : !s.isSupported ? throw new InvalidOperationException(n + " does not run on this graphics card") : s; }
            GlassShader = Get("LampGlass"); BeamShader = Get("LampBeam");
            quad = Made(new Mesh { name = "HeliKit lamp glare", vertices = new Vector3[6] }); quad.SetIndices(new[] { 0, 1, 2, 3, 4, 5 }, MeshTopology.Triangles, 0);
            var q = new Vector3[8]; for (int i = 0; i < 8; i++) q[i] = new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1);
            box = Made(new Mesh { name = "HeliKit lamp beam", vertices = q, triangles = new[] { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5 } });
            cookie = Pattern(); GlareShader = Get("LampGlare");
        }

        internal static void Free() { foreach (UnityEngine.Object o in made) if (o != null) UnityEngine.Object.DestroyImmediate(o, true); made.Clear(); GlassShader = GlareShader = BeamShader = null; quad = box = null; cookie = null; tried = false; }

        // --- on the prefab

        /// <summary>False: nothing was done, the base's lamps are still there.</summary>
        internal static bool Fit(Aircraft craft, Func<string, AeroPart> host)
        {
            NavLights game = craft.GetComponentInChildren<NavLights>(true); if (game == null || All.Count == 0 || !Load()) return false;
            var old = new Dictionary<string, NavLights.NavLight>(); var free = new List<string> { "landing_light", "search_light" };
            foreach (NavLights.NavLight l in game.navLights)
            {
                GameObject first = l.objects.FirstOrDefault(o => o != null); if (first == null) continue; float x = l.part != null ? l.part.transform.position.x : first.transform.position.x;
                if (first.GetComponent<Light>() != null) { if (free.Count > 0) { old[free[0]] = l; free.RemoveAt(0); } }
                else old[Mathf.Abs(x) < 0.3f ? "nav_tail" : x < 0f ? "nav_L" : "nav_R"] = l;
            }
            if (!old.TryGetValue("nav_tail", out NavLights.NavLight like)) like = game.navLights[0];
            int layer = like.objects[0].layer; var list = new List<NavLights.NavLight>(); int n = 0;
            foreach (Kind k in All)
            {
                AeroPart on = host(k.Part); var g = new GameObject($"{Heli.Key} lamp {k.Name}") { layer = layer }; g.transform.SetParent(on.TryGetComponent(out ControlSurface moves) && moves.visibleMesh != null ? moves.visibleMesh.transform : on.transform, false); g.transform.SetPositionAndRotation(Dress.World(k.At), Quaternion.LookRotation(k.Way, Mathf.Abs(k.Way.normalized.y) > 0.9f ? Vector3.forward : Vector3.up));
                g.SetActive(false); Lamp lamp = Build(g, k, n++, on.transform); lamp.Craft = craft;
                NavLights.NavLight from = old.TryGetValue(k.With, out NavLights.NavLight o_) ? o_ : like;
                list.Add(new NavLights.NavLight { renderer = null, objects = new[] { g }, litMaterial = null, part = on, gear = null, controlState = from.controlState });
            }
            foreach (NavLights.NavLight l in game.navLights) { foreach (GameObject o in l.objects) if (o != null) UnityEngine.Object.DestroyImmediate(o); }
            game.navLights = list.ToArray(); Heli.Log.LogInfo($"{Heli.Key}: {n} lamps of its own."); return true;
        }

        /// <summary>What one lamp is made of, under its switch.</summary>
        internal static Lamp Build(GameObject g, Kind k, int number, Transform part)
        {
            Lamp l = g.AddComponent<Lamp>(); l.Key = Heli.Key; l.Name = k.Name; float seed = (number * 0.61803f) % 1f;
            MeshRenderer Child(string what, Mesh m, Material paint, int queue)
            {
                var c = new GameObject(what) { layer = g.layer }; c.transform.SetParent(g.transform, false); c.AddComponent<MeshFilter>().sharedMesh = m; MeshRenderer r = c.AddComponent<MeshRenderer>(); paint.renderQueue = queue; r.sharedMaterial = paint;
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion; return r;
            }
            Material New(Shader s, string what) { var m = Made(new Material(s) { name = $"{Heli.Key} {k.Name} {what}" }); m.SetVector(shape, k.Shape); m.SetVector(colour, k.Colour.Raw()); m.SetVector(size, k.Size); return m; }
            Mesh glass = Face(k, g.transform, Vector3.zero, k.Paint);
            if (glass != null) { Material m = New(GlassShader, "glass"); m.SetFloat("_Kind", (float)k.Glass); l.Glass = Child("glass", glass, m, 3010); }
            if (k.ByDay.a > 0f && k.PieceByDay != Vector3.zero) { Mesh other = Face(k, g.transform, k.PieceByDay, k.PaintByDay); if (other != null) { Material m = New(GlassShader, "day glass"); m.SetFloat("_Kind", (float)k.Glass); m.SetVector(colour, k.ByDay.Raw()); l.GlassByDay = Child("day glass", other, m, 3010); } }
            if (k.Eye > 0f) { Material m = New(GlareShader, "glare"); m.SetFloat("_Eye", k.Eye); m.SetFloat("_Seed", seed); l.Glare = Child("glare", quad, m, 3060); l.Glare.localBounds = new Bounds(Vector3.zero, Vector3.one * 2f); }
            if (k.Beam > 0f)
            {
                Material m = New(BeamShader, "beam"); m.SetFloat("_Power", k.Beam); m.SetFloat("_Reach", k.Reach); l.Beam = Child("beam", box, m, 3050); Transform t = l.Beam.transform;
                // The box only says which pixels are looked at. It has no turn of its own, so that its z is the lamp's.
                if (k.Shape.w >= 0f) { float wide = k.Shape.y * 2.6f * (k.Reach + k.Shape.w); l.Box = new Vector3(wide, wide, k.Reach * 0.5f); l.BoxAt = new Vector3(0f, 0f, k.Reach * 0.5f); } else { l.Box = Vector3.one * k.Reach; l.BoxAt = Vector3.zero; }
                Mesh own = Made(UnityEngine.Object.Instantiate(box)); Vector3[] v = own.vertices; for (int i = 0; i < v.Length; i++) v[i] = Vector3.Scale(v[i], l.Box) + l.BoxAt; own.vertices = v; own.RecalculateBounds(); t.GetComponent<MeshFilter>().sharedMesh = own;
            }
            if (k.Shine > 0f)
            {
                var c = new GameObject(OwnHaze) { layer = g.layer }; c.transform.SetParent(g.transform, false); Vector3 way = k.ShineWay ?? k.Way; c.transform.rotation = Quaternion.LookRotation(way, Mathf.Abs(way.normalized.y) > 0.9f ? Vector3.forward : Vector3.up);
                if (k.ShineAt.HasValue) c.transform.position += k.ShineAt.Value - k.At;
                Light s = c.AddComponent<Light>(); s.type = LightType.Spot; s.color = k.Colour.gamma; s.useColorTemperature = false; s.range = k.Range; s.spotAngle = k.Angle; s.innerSpotAngle = k.Inner; s.shadows = LightShadows.None; s.renderMode = LightRenderMode.ForcePixel;
                s.cullingMask = ~(int)PhysicsLayers.CockpitMask; s.intensity = 0f; if (k.Cookie) s.cookie = cookie; l.Light = s; l.Shine = k.Shine; l.ShineByDay = k.ShineByDay > 0f ? k.ShineByDay : k.Shine;
            }
            l.Every = k.Every; l.Long = k.Long; l.After = k.After; l.Day = k.ByDay; l.Colour = k.Colour; l.Way = k.Glass == Glass.Sheet ? 0.35f : 1f; l.Reach = k.Reach; l.Strong = Mathf.Max(k.Beam, 0f); l.Sheet = k.Glass == Glass.Sheet; return l;
        }

        /// <summary>The model's own glass at this place, as a mesh in the lamp's frame, a hair larger. A reflector gets a flat front.</summary>
        private static Mesh Face(Kind k, Transform frame, Vector3 off, string paint)
        {
            if (k.Glass == Glass.Reflector)
            {
                const int n = 48; var v = new Vector3[n + 1]; var no = new Vector3[n + 1]; var t = new int[n * 3]; no[n] = Vector3.forward; v[n] = Vector3.zero;
                for (int i = 0; i < n; i++) { float a = i * 2f * Mathf.PI / n; v[i] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * k.Size.x; no[i] = Vector3.forward; t[i * 3] = n; t[i * 3 + 1] = i; t[i * 3 + 2] = (i + 1) % n; }
                return Made(new Mesh { name = "HeliKit lamp glass", vertices = v, normals = no, triangles = t });
            }
            Model.Piece p = Model.Pieces.FirstOrDefault(x => x.Name == k.Piece); int s = p == null ? -1 : Array.IndexOf(p.Materials, paint);
            if (s < 0) { Heli.Log.LogWarning($"{Heli.Key}: no glass for the lamp {k.Name}."); return null; }
            Vector3 at = k.At + off, half = k.Size * 1.35f; Quaternion back = Quaternion.Inverse(frame.rotation); Vector3[] V = p.Mesh.vertices, N = p.Mesh.normals; int[] T = p.Mesh.GetTriangles(s); var map = new Dictionary<int, int>(); var pts = new List<Vector3>(); var nos = new List<Vector3>(); var tri = new List<int>();
            for (int i = 0; i < T.Length; i += 3)
            {
                Vector3 mid = p.At + p.Turn * ((V[T[i]] + V[T[i + 1]] + V[T[i + 2]]) / 3f) - at; if (Mathf.Abs(mid.x) > half.x || Mathf.Abs(mid.y) > half.y || Mathf.Abs(mid.z) > half.z) continue;
                for (int c = 0; c < 3; c++) { int o = T[i + c]; if (!map.TryGetValue(o, out int m)) { map[o] = m = pts.Count; Vector3 nn = p.Turn * N[o]; pts.Add(back * (p.At + p.Turn * V[o] + nn * 0.0006f - k.At)); nos.Add(back * nn); } tri.Add(m); }
            }
            if (tri.Count == 0) { Heli.Log.LogWarning($"{Heli.Key}: the model has no glass where the lamp {k.Name} is."); return null; }
            var mesh = new Mesh { name = "HeliKit lamp glass" }; mesh.SetVertices(pts); mesh.SetNormals(nos); mesh.SetTriangles(tri, 0); return Made(mesh);
        }
        /// <summary>What a sealed beam throws on a wall: a hot middle drawn out sideways by the ribs of its glass, faint upright streaks, a wide weak spill that ends in nothing, weaker downwards, where the ground is only a hand's breadth away and would glare. Its edge is black, so that there is none on the ground.</summary>
        private static Texture2D Pattern()
        {
            const int n = 256; float half = Mathf.Tan(CookieAngle * 0.5f * Mathf.Deg2Rad); var p = new Color32[n * n]; var t = Made(new Texture2D(n, n, TextureFormat.RGBA32, true, true) { name = "HeliKit beam", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear });
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float u = ((x + 0.5f) / n * 2f - 1f) * half, v = ((y + 0.5f) / n * 2f - 1f) * half, r = Mathf.Sqrt(u * u + v * v) / half;
                float streak = 1f + 0.16f * (Mathf.PerlinNoise(u * 34f + 40f, v * 5f + 9f) - 0.5f) + 0.10f * (Mathf.PerlinNoise(u * 11f + 80f, v * 11f + 30f) - 0.5f);
                float hot = Mathf.Exp(-(u * u / (HotWide * HotWide) + v * v / (HotHigh * HotHigh))), spill = Mathf.Exp(-(u * u + v * v) / (Spill * Spill)), end = Mathf.Clamp01((1f - r) / 0.35f); end = end * end * (3f - 2f * end);
                float all = (hot * 0.86f + spill * 0.14f) * streak * end / (1f + Mathf.Max(0f, -v) * Mathf.Max(0f, -v) / 0.018f), warm = Mathf.Clamp01(1f - hot * 1.5f);      // the spill is thrown by the hood, a little browner
                p[y * n + x] = new Color32((byte)(255f * Mathf.Clamp01(all)), (byte)(255f * Mathf.Clamp01(all * (1f - 0.06f * warm))), (byte)(255f * Mathf.Clamp01(all * (1f - 0.16f * warm))), 255);
            }
            t.SetPixels32(p); t.Apply(true, false); return t;
        }
        /// <summary>The name of our lights: by it another mod can tell that their glow in the air is drawn already.</summary>
        internal const string OwnHaze = "light, own haze";
        internal static float CookieAngle = 62f, HotWide = 0.19f, HotHigh = 0.13f, Spill = 0.36f;

        internal static readonly int shape = Shader.PropertyToID("_Shape"), colour = Shader.PropertyToID("_Colour"), size = Shader.PropertyToID("_Size"), nowId = Shader.PropertyToID("_Now"), rainHaze = Shader.PropertyToID("_RainLampHaze"), clouds = Shader.PropertyToID("_Clouds"), veil = Shader.PropertyToID("_Veil");

        // --- the world, once a frame for all lamps

        internal static float Used = 1f, Dark, Haze, Lost; internal static Vector3 Eye; internal static float Clouds; internal static bool World; private static int looked = -1;
        /// <summary>For the test, which has no game round it.</summary>
        internal static bool Fixed;

        internal static void Look()
        {
            if (Fixed || looked == Time.frameCount) return; looked = Time.frameCount;
            LevelInfo level = NetworkSceneSingleton<LevelInfo>.i; CameraStateManager cam = SceneSingleton<CameraStateManager>.i; World = cam != null; if (World) Eye = cam.transform.position;
            float light = level != null ? level.GetAmbientLight() : 1f; Dark = Mathf.InverseLerp(Mathf.Log(0.6f), Mathf.Log(0.03f), Mathf.Log(Mathf.Max(light, 1e-4f)));
            // By night the game's picture is made brighter, as the eye opens: a lamp then dazzles more, but not by all of that.
            ColorAdjustments seen = ExposureController.colorAdjustments; float ev = seen != null ? seen.postExposure.value : 0f; Used = Mathf.Clamp(Mathf.Pow(2f, -0.5f * ev), 0.2f, 1.5f);
            // Night vision goggles turn themselves down for a lamp: a stop and a half brighter than to the bare eye, not hundreds of times.
            NightVision nv = NightVision.i; if (nv != null && nv.postProcessing != null && nv.postProcessing.enabled && nv.colorAdjustments != null && cam != null) { float most = cam.maxExposure; Used = Mathf.Pow(2f, -0.5f * most) * Mathf.Pow(2f, Mathf.Min(0f, most + 1.5f - nv.colorAdjustments.postExposure.value)); Goggles = Used / Mathf.Pow(2f, -0.5f * most); } else Goggles = 1f;
            float haze = !RenderSettings.fog ? 0f : RenderSettings.fogDensity; if (RenderSettings.fogMode == FogMode.ExponentialSquared) haze *= haze * 3000f; Lost = haze; Haze = haze + Shader.GetGlobalFloat(rainHaze);      // the rain mod says how hazy its rain is, if it leaves the glow of these lamps to them; nothing otherwise
            Clouds = level != null && level.useVolumetricClouds ? 1f : 0f;
        }
        internal static float Goggles = 1f;

        /// <summary>A linear colour as it is, for a shader's vector.</summary>
        private static Vector4 Raw(this Color c) => new Vector4(c.r, c.g, c.b, 1f);
    }

    /// <summary>One lamp, on every helicopter; asleep while the game has it switched off. Its fields are Unity's own kinds, so that spawning copies them.</summary>
    internal sealed class Lamp : MonoBehaviour
    {
        public string Key, Name; public Aircraft Craft; public MeshRenderer Glass, GlassByDay, Glare, Beam; public Light Light; public Color Colour, Day; public Vector3 Box, BoxAt;
        public float Shine, ShineByDay, Every, Long, After, Way, Reach, Strong; public bool Sheet;
        private float on, offset; private MaterialPropertyBlock block; private bool shown = true, byDay; private static readonly Vector4 none = Vector4.zero;

        private void Awake() { block = new MaterialPropertyBlock(); }
        // A filament takes a moment to get hot.
        private void OnEnable() { on = 0f; offset = Craft != null ? Mathf.Repeat(Craft.GetInstanceID() * 0.137f, Mathf.Max(Every, 0.01f)) : 0f; Show(false); }

        private void LateUpdate() => Step(Time.timeSinceLevelLoad, Time.deltaTime);

        internal void Step(float time, float dt)
        {
            Lamps.Look(); if (block == null) block = new MaterialPropertyBlock(); if (!Lamps.Fixed && !Lamps.World) { Show(false); return; }
            on = Mathf.MoveTowards(on, Craft != null && Craft.disabled ? 0f : 1f, dt * 9f); float far = (transform.position - Lamps.Eye).magnitude, level = on;
            if (Every > 0f)
            {
                // The part of the flash that fell into this picture: as bright on every screen, however many pictures a second.
                float t = Mathf.Repeat(time + offset + After, Every), from = t - Mathf.Max(dt, 1e-4f); level = on * Mathf.Clamp01((Sum(t) - Sum(from) + (from < 0f ? Sum(Every) - Sum(from + Every) : 0f)) / Mathf.Max(Mathf.Max(dt, 1e-4f), Long * 0.5f) * 0.8f);
                byDay = Day.a > 0f && Lamps.Dark < 0.5f;
            }
            if (Sheet) level *= 0.05f + 0.95f * Lamps.Dark * Lamps.Dark;
            if (level < 0.004f) { Show(false); return; } Show(true);
            Color c = byDay ? Day : Colour; float used = Lamps.Used * Lamps.Glare;
            // A glowing sheet is as bright as the game's own slime lights, which glow at one strength whatever the picture's exposure.
            var now = new Vector4(level, Sheet ? 1f : used * Way, Lamps.Haze, Lamps.Lost); block.SetVector(Lamps.nowId, now); block.SetVector(Lamps.colour, new Vector4(c.r, c.g, c.b, 1f)); block.SetFloat(Lamps.clouds, Lamps.Clouds);
            bool close = far < 250f; if (Glass != null) { Glass.enabled = close && !(byDay && GlassByDay != null); if (Glass.enabled) Glass.SetPropertyBlock(block); }
            if (GlassByDay != null) { GlassByDay.enabled = close && byDay; if (GlassByDay.enabled) GlassByDay.SetPropertyBlock(block); }
            if (Glare != null) { Glare.enabled = far < 12000f; if (Glare.enabled) { Glare.localBounds = new Bounds(Vector3.zero, Vector3.one * (1f + far * 0.25f)); Glare.SetPropertyBlock(block); } }
            // Only where the air shows it: in the clearest there is nothing to work out.
            if (Beam != null) { Beam.enabled = far < 3000f && (Strong * Lamps.Haze * used > 0.008f || Lamps.Clouds > 0.5f && Strong * used > 60f && Lamps.Haze > 1e-4f); if (Beam.enabled) Beam.SetPropertyBlock(block); }
            if (Light != null) { float reach = Light.range * 6f + 150f, near = Mathf.Clamp01((reach - far) / (reach * 0.25f)) / (1f + far * far / 40000f);      // from far away the pool is thinner than a pixel, and one pixel in its full light would twinkle
                Light.enabled = near > 0f; Light.intensity = Mathf.Lerp(ShineByDay, Shine, Lamps.Dark) * level * near * Lamps.Shine * Lamps.Goggles; }
        }

        // How much of a flash is over at this time: up at once, down more slowly.
        private float Sum(float t) { float x = Mathf.Clamp01(t / Long); return Long * (1f - (1f - x) * (1f - x) * (1f - x)) * 0.5f; }

        private void Show(bool yes)
        {
            if (yes == shown) return; shown = yes; if (yes) return;
            foreach (MeshRenderer r in Each()) if (r != null) r.enabled = false; if (Light != null) Light.enabled = false;
        }
        private MeshRenderer[] each; private MeshRenderer[] Each() => each ?? (each = new[] { Glass, GlassByDay, Glare, Beam });
    }
}
