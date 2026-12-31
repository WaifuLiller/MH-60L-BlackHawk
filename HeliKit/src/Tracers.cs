using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// The tracers of our window guns, drawn by TracerFx in place of the game's. It only reads the game's rounds, after every physics step: hits, damage, flight and network stay the game's. The game's own streak object must
    /// exist (without it a round never glances off), so it is only switched off; the game does the same when the round is over and switches it on again for the next one, whoever fires that.
    /// This part sits on the gun and says which one it is.
    /// </summary>
    internal sealed class Tracers : MonoBehaviour
    {
        public Gun Gun;
        private static TracerFx fx; private static TracerHost host; internal static readonly List<Tracers> Guns = new List<Tracers>();
        internal BulletSim Known;

        internal struct New { internal BulletSim.Bullet Round; internal float Life; internal Vector3 Carried; }
        /// <summary>Rounds fired in this physics step, not yet put back onto the gun's line (see RoundStart).</summary>
        internal static readonly List<New> Fresh = new List<New>();

        /// <summary>Right after the game has added a round to its list. carried: the speed it got from the helicopter.</summary>
        internal static void Fired(Gun gun, List<BulletSim.Bullet> rounds, float life)
        {
            if (host == null || !host.Works || rounds.Count == 0 || gun == null || gun.velocityInherit == null) return;
            foreach (Tracers t in Guns) if (ReferenceEquals(t.Gun, gun)) { Fresh.Add(new New { Round = rounds[rounds.Count - 1], Life = life, Carried = gun.velocityInherit.linearVelocity }); return; }
        }

        internal static void Fit(Gun gun) { if (fx != null) gun.gameObject.AddComponent<Tracers>().Gun = gun; }

        /// <summary>
        /// After a hot reload, whichever mod it was for: the guns of a helicopter already flying still wear the marks of the build before. That build no longer hears of new rounds, so nobody put them back onto the gun's line, and
        /// they left up to two metres ahead of the muzzle, beside the pilot. Its drawing ends here and this build's begins. How many guns it took.
        /// </summary>
        internal static int Adopt(IEnumerable<Gun> guns)
        {
            int n = 0; if (fx == null) return 0;
            foreach (Gun gun in guns)
            {
                if (gun == null || gun.TryGetComponent(out Tracers _)) continue; MonoBehaviour was = Rotor.Foreign(gun.gameObject, typeof(Tracers)); if (was == null) continue;
                HarmonyLib.AccessTools.Method(was.GetType(), nameof(Unload))?.Invoke(null, null);      // once is enough for all its guns, more does no harm; rounds in the air get the game's streaks, and this build finds them by those
                foreach (MonoBehaviour old in gun.GetComponents<MonoBehaviour>()) if (old != null && old.GetType() != typeof(Tracers) && old.GetType().FullName == typeof(Tracers).FullName) Destroy(old);
                var t = gun.gameObject.AddComponent<Tracers>(); t.Gun = gun; t.OnEnable(); n++;      // it was switched on before it knew its gun
            }
            return n;
        }

        /// <summary>With the shaders of gunfx.bundle. Without ours the game's tracers stay: said once in the log.</summary>
        internal static void Load(Dictionary<string, Shader> shaders)
        {
            Unload(); shaders.TryGetValue("HeliKit/GunTracer", out Shader s);
            try { fx = new TracerFx(s, Environment.TickCount); } catch (Exception e) { Heli.Log.LogWarning($"{Heli.Key}: the guns keep the game's tracers: {e.Message}"); fx = null; }
        }

        /// <summary>Rounds in the air get the game's streaks back.</summary>
        internal static void Unload()
        {
            if (host != null) { host.Release(); Destroy(host.gameObject); } host = null; fx?.Dispose(); fx = null; Guns.Clear(); Fresh.Clear();
        }

        private void OnEnable()
        {
            if (fx == null || Gun == null) return; Guns.Add(this);
            if (host == null) { var g = new GameObject("HeliKit tracers") { hideFlags = HideFlags.HideAndDontSave }; DontDestroyOnLoad(g); host = g.AddComponent<TracerHost>(); host.Begin(fx); }
        }
        private void OnDisable() => Guns.Remove(this);
    }

    /// <summary>One for all guns. Rounds in flight outlive the gun that fired them, so the game's lists of rounds are followed and not the guns.</summary>
    internal sealed class TracerHost : MonoBehaviour
    {
        private bool? told;
        private struct Sim { internal BulletSim Of; internal Transform Muzzle; internal float Life, Burn; }
        private TracerFx fx; private readonly List<Sim> sims = new List<Sim>(); private static readonly TracerFx.Ray ray = Cast;

        /// <summary>False once it has failed: then nobody empties Tracers.Fresh any more.</summary>
        internal bool Works => fx != null;

        internal void Begin(TracerFx fx) { this.fx = fx; fx.Look = ray; StartCoroutine(Steps()); }

        /// <summary>Gives the game's streaks back and stops.</summary>
        internal void Release()
        {
            StopAllCoroutines(); fx?.Clear(); fx = null; Tracers.Fresh.Clear();
            foreach (Sim s in sims) if (s.Of != null) foreach (BulletSim.Bullet b in s.Of.bullets) if (b.active && b.tracer != null) b.tracer.gameObject.SetActive(true);
            sims.Clear();
        }

        // Right after each physics step: then every round has moved, in whatever order the game's parts were called.
        private IEnumerator Steps()
        {
            var wait = new WaitForFixedUpdate();
            for (; ; )
            {
                yield return wait;
                try { Step(); } catch (Exception e) { Heli.Log.LogWarning($"{Heli.Key}: the tracers failed, the game's are back: {e}"); Release(); yield break; }
            }
        }

        private void Step()
        {
            if (Datum.origin == null) { fx.Clear(); sims.Clear(); Tracers.Fresh.Clear(); return; }
            SetBack();
            foreach (Tracers g in Tracers.Guns)
            {
                if (g.Gun == null || g.Gun.bulletSim == null || ReferenceEquals(g.Gun.bulletSim, g.Known)) continue; g.Known = g.Gun.bulletSim; WeaponInfo w = g.Gun.info;
                sims.Add(new Sim { Of = g.Known, Muzzle = g.Gun.muzzles[0], Life = g.Gun.bulletSelfDestruct, Burn = TracerFx.BurnTime(w.muzzleVelocity, w.dragCoef / Mathf.Max(w.muzzleVelocity, 1f)) });
            }
            double now = Time.fixedTimeAsDouble; fx.Begin(now, Time.fixedDeltaTime);
            for (int i = 0; i < fx.RoundCount; i++) if (fx.Flies(i)) Follow(i, (BulletSim.Bullet)fx.Who(i));
            for (int i = sims.Count - 1; i >= 0; i--)
            {
                Sim s = sims[i]; if (s.Of == null) { sims.RemoveAt(i); continue; } List<BulletSim.Bullet> all = s.Of.bullets;
                for (int k = 0; k < all.Count; k++)
                {
                    BulletSim.Bullet b = all[k]; if (b.tracer is null || b.tracer == null) continue; GameObject streak = b.tracer.gameObject; if (!streak.activeSelf) continue;      // one lit round in five; switched off: known already
                    streak.SetActive(false); float age = Mathf.Max(s.Life - b.destructTimer, 0f); Vector3 carried = s.Of.gun != null && s.Of.gun.velocityInherit != null ? s.Of.gun.velocityInherit.linearVelocity : Vector3.zero, at = b.position.AsVector3(), speed = b.velocity, from = at - speed * age;
                    if (b.impacted)      // before it was ever seen: its speed is already that of the bounce
                    {
                        if (s.Muzzle == null) continue; from = s.Muzzle.position.ToGlobalPosition().AsVector3(); from -= carried * age; speed = (at - from).normalized * Mathf.Max(s.Of.weaponInfo.muzzleVelocity, 1f);
                    }
                    if (fx.Add(b, from, now - age, speed, s.Burn, TracerFx.LateBy(age, Time.fixedDeltaTime), carried)) Follow(fx.RoundCount - 1, b);
                }
            }
            LevelInfo level = NetworkSceneSingleton<LevelInfo>.i; if (level != null && fx.SparkCount > 0) fx.Wind = level.GetWind();
            fx.End();
        }

        /// <summary>A round that is right was fired one step ago from where the muzzle was at the step's beginning. One that has flown longer left earlier, when the helicopter was still that much further back.</summary>
        private static void SetBack()
        {
            foreach (Tracers.New n in Tracers.Fresh)
            {
                BulletSim.Bullet b = n.Round; if (!b.active || b.impacted) continue; float early = n.Life - b.destructTimer - Time.fixedDeltaTime;
                if (early > 1e-5f && early < 0.2f) b.position -= n.Carried * early;
            }
            Tracers.Fresh.Clear();
        }

        private void Follow(int i, BulletSim.Bullet b)
        {
            Vector3 at = b.position.AsVector3(); if (!b.impacted) { if (b.active) fx.Move(i, at, b.velocity); else { fx.Move(i, at, b.velocity); fx.Stop(i); } return; }
            // The game says where, but not on what: one ray, a metre long.
            Vector3 way = fx.Speed(i).normalized; Vector3 normal = Vector3.up; TracerFx.Ground on = TracerFx.Ground.Soil;
            if (Physics.Raycast(at + Datum.originPosition - way * 0.5f, way, out RaycastHit hit, 1.5f, ~(int)PhysicsLayers.ExclusionZonesMask, QueryTriggerInteraction.UseGlobal))
            {
                normal = hit.normal; PhysicsMaterial m = hit.collider.sharedMaterial; on = hit.point.y < Datum.LocalSeaY || m == GameAssets.i.WaterMaterial ? TracerFx.Ground.Water : m == GameAssets.i.terrainMaterial ? TracerFx.Ground.Soil : TracerFx.Ground.Hard;
            }
            if (at.y < 0.15f) { on = TracerFx.Ground.Water; normal = Vector3.up; }
            fx.Hit(i, at, normal, on);
        }

        private static bool Cast(Vector3 from, Vector3 way, float length, out Vector3 at, out Vector3 normal)
        {
            bool met = Physics.Raycast(from + Datum.originPosition, way, out RaycastHit hit, length, ~(int)PhysicsLayers.ExclusionZonesMask); at = met ? hit.point - Datum.originPosition : default; normal = hit.normal; return met;
        }

        /// <summary>
        /// The camera's speed through the world, in the world's own seconds. The game's chase and orbit cameras keep theirs multiplied by the speed of the game, the cockpit's does not: in slow motion the streaks lay across the
        /// line of fire, and in a pause they turned. A camera of another mod does as those two do, when it rides along at all.
        /// </summary>
        internal static Vector3 Eye(CameraStateManager cam)
        {
            if (Time.timeScale == 1f || cam.followingRB == null) return cam.cameraVelocity; if (cam.currentState == cam.chaseState || cam.currentState == cam.orbitState) return cam.followingRB.linearVelocity;
            bool rides = cam.currentState != null && cam.currentState.GetType().Assembly != typeof(CameraStateManager).Assembly && cam.cameraVelocity != Vector3.zero; return rides ? cam.followingRB.linearVelocity : cam.cameraVelocity;
        }

        private void LateUpdate()
        {
            if (fx == null || fx.Idle || Datum.origin == null) return; CameraStateManager cam = SceneSingleton<CameraStateManager>.i; LevelInfo level = NetworkSceneSingleton<LevelInfo>.i; if (cam == null || level == null) return;
            float haze = !RenderSettings.fog ? 0f : RenderSettings.fogDensity; if (RenderSettings.fogMode == FogMode.ExponentialSquared) haze *= haze * 3000f;      // as in GunFire
            float sun = -level.sun.transform.forward.y, day = Mathf.InverseLerp(TracerFx.NightTo, TracerFx.DayFrom, sun);
            if (told != day > 0.5f) { told = day > 0.5f; Heli.Log.LogInfo($"{Heli.Key}: tracers drawn for the {(day > 0.5f ? "day" : "night")}, share of the day look {day:0.00}, sun {sun:0.000}, ambient light {level.GetAmbientLight():0.000}."); }
            fx.Draw(Time.timeAsDouble, Eye(cam), Datum.originPosition, day, haze, level.useVolumetricClouds);
        }
    }
}
