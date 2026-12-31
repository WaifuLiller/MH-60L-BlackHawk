using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace HeliKit
{
    /// <summary>
    /// What a window gun gives off, from simulations (FxLook): a burst of fire for every shot, the smoke, the first metre of the tracers, cases and links, the light. It follows the shots the game counts, so it is the same
    /// for every player who sees the gun. While it works the game's own small flash is switched off; whenever it cannot (a file missing, a shader the graphics card refuses, this build unloaded) that one comes back.
    /// </summary>
    internal sealed class GunFire : MonoBehaviour
    {
        // Set on the template and copied with it, so only things that Unity copies.
        public Gun Gun; public Transform Barrel; public ParticleSystem[] Stock; public Vector3 Drop, Throw, Links, LinksThrow; public float Size, Tip; public int Layer; public GunMotion Motion;
        public Transform Mount; public Vector3 BodyAt, ModelAt; public Quaternion BodyTurn, ModelTurn;      // for the cases: how the gun's body sits on the barrel at rest; what the gun stands on, and the model's origin seen from there

        private FxGun fx; private ShellGun shells; private StubWings wings; private float hung; private FxLook mine; private int lastAmmo = -1; private Vector3 origin; private bool quiet;

        internal static void Fit(Gun gun, DoorGunSettings.Gun n, Transform barrel, float tip, int layer, uint mask, GunMotion motion, Transform mount, Vector3 modelAt, Quaternion modelTurn)
        {
            if (n.Fire <= 0f || Shared() == null) return;
            var f = barrel.gameObject.AddComponent<GunFire>(); f.Gun = gun; f.Barrel = barrel; f.Stock = gun.muzzleParticles; f.Size = n.Fire; f.Tip = tip; f.Drop = n.Drop; f.Throw = n.Throw; f.Links = n.Links; f.LinksThrow = n.LinksThrow; f.Layer = layer; f.Motion = motion; f.Mount = mount; f.ModelAt = modelAt; f.ModelTurn = modelTurn;
            f.BodyTurn = Quaternion.identity; if (motion != null && motion.Body != null) { f.BodyAt = motion.Body.localPosition; f.BodyTurn = motion.Body.localRotation; }
        }

        // --- what all guns share

        private static FxLook look; private static Dictionary<string, Shader> own; private static bool tried; private static readonly List<GunFire> live = new List<GunFire>();
        private static readonly string[] needed = { "gunfx.bundle", "flash.vol", "cone.json", "puff.json", "fx_puff_A.x40t", "fx_puff_B.x40t" };

        /// <summary>Null when it cannot be: said once in the log, and the guns keep the game's small flash.</summary>
        private static FxLook Shared()
        {
            if (look != null && look.Alive || tried) return look; tried = true;
            try
            {
                foreach (string s in needed) if (!Files.Has(s)) { Heli.Log.LogWarning($"{Heli.Key}: no {s}, the guns keep the game's small flash."); return null; }
                Dictionary<string, Shader> shaders = Bundle();
                bool two = Files.Has("fx_puff2_A.x40t") && Files.Has("fx_puff2_B.x40t"); Texture2D T(string s) { Texture2D t = Model.Later(s); t.anisoLevel = 1; return t; }
                string Text(string s) => Encoding.UTF8.GetString(Files.Read(s));
                look = new FxLook(shaders, Files.Read("flash.vol"), two ? new[] { T("fx_puff_A"), T("fx_puff_B"), T("fx_puff2_A"), T("fx_puff2_B") } : new[] { T("fx_puff_A"), T("fx_puff_B") }, Text("cone.json"), Text("puff.json"));
                Tracers.Load(shaders); Shells.Load(shaders); Smoke(shaders);
            }
            catch (Exception e) { Heli.Log.LogWarning($"{Heli.Key}: the simulated gun effects did not start, the guns keep the game's small flash: {e.Message}"); look = null; Close(); }
            return look;
        }
        /// <summary>The smoke simulated round the gun. Without it the guns keep the puffs: said once in the log.</summary>
        private static void Smoke(Dictionary<string, Shader> shaders)
        {
            try
            {
                foreach (string s in SmokeSet.Names) if (!Files.Has(s + ".vol")) throw new InvalidOperationException("no " + s + ".vol");
                shaders.TryGetValue("HeliKit/GunWisp", out Shader shader); look.Smokes = new SmokeSet(shader, Files.Read);
            }
            catch (Exception e) { Heli.Log.LogWarning($"{Heli.Key}: the simulated gun smoke did not start, the guns keep the puffs: {e.Message}"); }
        }
        private static Dictionary<string, Shader> Bundle()
        {
            if (own != null) return own;
            AssetBundle bundle = AssetBundle.LoadFromMemory(Files.Read("gunfx.bundle")); if (bundle == null) throw new InvalidOperationException("gunfx.bundle cannot be read");
            own = new Dictionary<string, Shader>(); foreach (Shader s in bundle.LoadAllAssets<Shader>()) own[s.name] = s;
            bundle.Unload(false);      // at once: Unity opens the same bundle only once, and after a hot reload the old build is still there while the new one opens its own
            return own;
        }
        /// <summary>A shader out of the bundle for something other than the guns. From now on it is the taker's to destroy: an aircraft may wear it for longer than the guns' effects live. Null when it is not there.</summary>
        internal static Shader Take(string name)
        {
            try { if (own == null && !Files.Has("gunfx.bundle") || !Bundle().TryGetValue(name, out Shader s)) return null; own.Remove(name); return s; }
            catch (Exception e) { Heli.Log.LogWarning($"{Heli.Key}: {e.Message}"); return null; }
        }
        private static void Close() { if (own != null) foreach (Shader s in own.Values) if (s != null) UnityEngine.Object.DestroyImmediate(s, true); own = null; }

        /// <summary>Before the model's pictures go. Guns still flying get the game's flash back.</summary>
        internal static void Unload()
        {
            foreach (GunFire f in live) if (f != null) f.End(); live.Clear();
            Tracers.Unload(); Shells.Unload(); look?.Dispose(); look = null; Close(); tried = false;
        }

        // --- one gun

        private void End()
        {
            fx?.Dispose(); fx = null; shells?.Dispose(); shells = null; mine = null; if (Gun != null && Stock != null) Gun.muzzleParticles = Stock; quiet = true;
        }

        private bool Ready()
        {
            if (fx != null && mine != null && mine.Alive) return true; if (quiet) return false;
            FxLook l = look; if (l == null || !l.Alive) return false;
            try { fx = new FxGun(l, Barrel, Tip, Size, Gun.fireRate / 60f, Drop, Layer, Shells.Alive ? null : Rigid.Get("fx_case")?.Mesh, Shells.Alive ? null : Rigid.Get("fx_link")?.Mesh, Datum.origin, GetInstanceID(), Throw, Links, LinksThrow); }
            catch (Exception e) { Heli.WarnOnce($"{Heli.Key}: a gun's effects failed, it keeps the game's small flash: {e.Message}"); End(); return false; }
            mine = l; live.Add(this); Gun.muzzleParticles = Array.Empty<ParticleSystem>(); lastAmmo = Gun.ammo; origin = Datum.originPosition; return true;
        }

        private void OnDisable() { fx?.Stop(); Shells.Leave(shells); shells = null; lastAmmo = -1; }
        private void OnDestroy() { fx?.Dispose(); fx = null; Shells.Leave(shells); shells = null; live.Remove(this); }

        private void LateUpdate()
        {
            if (Gun == null || Datum.origin == null || SceneSingleton<CameraStateManager>.i == null || !Ready()) return; if (Motion != null) Motion.Now(); if (shells == null && Shells.Alive) { shells = Shells.New(this); hung = 0f; if (wings == null && Gun.attachedUnit != null) wings = Gun.attachedUnit.GetComponent<StubWings>(); }
            int spent = lastAmmo < 0 ? 0 : Mathf.Min(lastAmmo - Gun.ammo, 24); lastAmmo = Gun.ammo; float now = Time.timeSinceLevelLoad;
            Vector3 here = Datum.originPosition, shift = here - origin; origin = here;
            fx.Ember = Motion != null ? Mathf.InverseLerp(700f, 1100f, Motion.Heat) : 0f;      // red barrels go on smoking a little
            fx.Kelvin = Motion != null ? Motion.Heat : 0f;
            if (spent <= 0 && fx.Idle && (shells == null || shells.Idle)) { fx.Step(now, 0f, default, default, default, default); return; }
            // The game fires in its physics steps and says how long before the step each shot was. All are shown one step later, so that none is over before it is known.
            float every = 60f / Mathf.Max(Gun.fireRate, 1f), last = Gun.lastFired + Time.fixedDeltaTime + 0.002f - Mathf.Clamp01(Gun.queuedBullets) * every; int ratio = Mathf.Max(Gun.tracerRatio, 1);
            for (int i = spent - 1; i >= 0; i--) { fx.Fire(last - i * every, ((Gun.tracerSeed - i - 1) % ratio + ratio) % ratio == 0); shells?.Fire(last - i * every); }
            if (!Lit(out LevelInfo level, out CameraStateManager cam)) return;
            Vector3 speed = Gun.velocityInherit != null ? Gun.velocityInherit.linearVelocity : Vector3.zero, air = level.GetWind();
            // Under a slow helicopter the rotor blows the smoke down. At the window, near the hub, about a third of what it does further out.
            Unit u = Gun.attachedUnit; if (u != null && u.radarAlt > 1f) { float v = (speed - air).sqrMagnitude; air += Vector3.down * (2.2f * Mathf.Exp(-v / 200f)); }
            fx.Step(now, Time.deltaTime, speed, air, shift, cam.transform.position);
            if (shells == null) return; if (spent > 0 && now > hung) { hung = now + 1f; Shells.Hang(shells, wings); } shells.Step(now, Time.deltaTime, speed, air, shift, cam.transform.position, Wide(cam), fx.FireAt);
        }

        /// <summary>Once a frame, whoever comes first. False: there is no world yet.</summary>
        internal static bool Lit(out LevelInfo level, out CameraStateManager cam)
        {
            cam = SceneSingleton<CameraStateManager>.i; level = NetworkSceneSingleton<LevelInfo>.i; if (level == null || cam == null) return false;
            if (lit != Time.frameCount) { lit = Time.frameCount; Sun(level); Vector3 eye = TracerHost.Eye(cam); if (look != null && look.Alive) look.Light(in sun, eye); Shells.Light(in sun, eye); } return true;
        }
        /// <summary>How many times wider than 60 degrees the view is.</summary>
        internal static float Wide(CameraStateManager cam) => cam.mainCamera != null ? Mathf.Tan(cam.mainCamera.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.7320508f : 1f;

        private static int lit = -1; private static FxLight sun; private static readonly Vector3[] ways = { Vector3.up, Vector3.down }; private static readonly Color[] around = new Color[2];

        /// <summary>The light the game's own lit smoke gets, as in the Missile Smoke mod: its main light, dimmed under storm cloud, and the sky's.</summary>
        private static void Sun(LevelInfo level)
        {
            Light lamp = level.GetActiveDirectLight(); Vector3 to = Vector3.up; Color c = Color.black;
            if (lamp != null && lamp.isActiveAndEnabled) { to = -lamp.transform.forward; c = lamp.color.linear * lamp.intensity; if (lamp.useColorTemperature && GraphicsSettings.lightsUseColorTemperature) c *= Mathf.CorrelatedColorTemperatureToRGB(lamp.colorTemperature); }
            float gets = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.02f, 0.08f, to.y)); if (level.useVolumetricClouds) gets *= 1f - Mathf.InverseLerp(0.7f, 1f, level.GetVolumetricCloudWeather().baseCoverage);
            RenderSettings.ambientProbe.Evaluate(ways, around); Color sky = around[0], ground = around[1]; if (sky.maxColorComponent < 1e-4f) { sky = RenderSettings.ambientSkyColor.linear; ground = RenderSettings.ambientGroundColor.linear; }
            float haze = !RenderSettings.fog ? 0f : RenderSettings.fogDensity; if (RenderSettings.fogMode == FogMode.ExponentialSquared) haze *= haze * 3000f;      // the squared kind is matched at 3 km
            sun = new FxLight { ToSun = to, Sun = c * gets, Sky = sky, Ground = ground, Haze = RenderSettings.fogColor.linear, HazeDensity = haze, Clouds = level.useVolumetricClouds };
        }
    }

    /// <summary>A small loose shape from the pack with one paint: a case, a link.</summary>
    internal sealed class Rigid
    {
        internal Mesh Mesh; internal string Material; private static readonly Dictionary<string, Rigid> known = new Dictionary<string, Rigid>();
        internal static Rigid Get(string name)
        {
            if (known.TryGetValue(name, out Rigid r) && r.Mesh != null) return r; if (!Files.Has(name + ".x40m")) return null;
            Model.Raw raw = Model.Read(Files.Read(name + ".x40m"), name); return known[name] = new Rigid { Mesh = Model.Build(raw, name), Material = raw.Names[0] };
        }
        internal static void Unload() { foreach (Rigid r in known.Values) if (r.Mesh != null) UnityEngine.Object.Destroy(r.Mesh); known.Clear(); }
    }
}
