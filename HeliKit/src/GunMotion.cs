using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// A rotary gun with its own pieces at work: barrels that turn and coast down, that get red after long fire, a body that shudders. It follows the shots the game counts, so every machine works it out for itself.
    /// The muzzle the game aims with, the chute's end and the gunner's hands hang on the tipping object, which this never moves; only the shapes under it move.
    /// </summary>
    internal sealed class GunMotion : MonoBehaviour
    {
        // Set on the template and copied with it, so only things that Unity copies.
        public Gun Gun; public Transform Body, Spin; public Renderer[] Seen, Tubes; public int[] Slots; public Material Plain; public float Turns;

        private const float SpinTo = 250f, ShakeTo = 25f;      // metres from the camera

        private float speed, angle; private int lastAmmo = -1, level; private GunMoves.Shake shake; private bool ready, moved; private Material hot; private Vector3 bodyAt, spinAt; private Quaternion bodyTurn, spinTurn;
        /// <summary>The hottest spot, kelvin.</summary>
        internal float Heat { get; private set; } = GunHeat.Air;

        private static readonly List<GunMotion> live = new List<GunMotion>(); private static bool loaded;

        /// <summary>body, spin: the nearest detail level's; the coarser ones hang on them and go along. perSecond: degrees a second at the gun's full rate.</summary>
        internal static GunMotion Fit(Gun gun, Transform on, Transform body, Transform spin, float perSecond)
        {
            if (spin == null) return null;
            var m = on.gameObject.AddComponent<GunMotion>(); m.Gun = gun; m.Body = body; m.Spin = spin; m.Turns = perSecond;
            m.Seen = new[] { body, spin }.Where(t => t != null).SelectMany(t => t.GetComponentsInChildren<Renderer>(true)).ToArray();
            string name = Heli.Key + " " + Hot; var tubes = new List<Renderer>(); var slots = new List<int>();
            foreach (Renderer r in m.Seen) { Material[] ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) if (ms[i] != null && ms[i].name == name) { tubes.Add(r); slots.Add(i); m.Plain = ms[i]; } }
            m.Tubes = tubes.ToArray(); m.Slots = slots.ToArray(); if (tubes.Count > 0) Pictures();
            // The game's own way of turning them would do the same work twice, at the true speed.
            gun.spinTransform = null; gun.spinRate = 0f; return m;
        }
        /// <summary>The name of the barrel tubes' material in the model.</summary>
        internal const string Hot = "m134_hot";

        private static void Pictures()
        {
            if (loaded) return; loaded = true; Texture2D t = null;
            try { if (Files.Has(Hot + "_E.x40t")) t = Model.Tex(Hot + "_E"); else Heli.Log.LogWarning($"{Heli.Key}: no picture {Hot}_E, the barrels glow evenly."); GunGlow.Load(t); Model.Drop(Hot + "_E"); }
            catch (Exception e) { Heli.Log.LogWarning($"{Heli.Key}: {Hot}_E cannot be used, the barrels glow evenly: {e.Message}"); GunGlow.Load(null); }
        }

        /// <summary>Before the model's pictures go: guns still there get their shared material back.</summary>
        internal static void Unload()
        {
            foreach (GunMotion m in live) if (m != null) { m.Cold(); m.enabled = false; } live.Clear(); GunGlow.Unload(); loaded = false;
        }

        private void OnEnable() { if (!live.Contains(this)) live.Add(this); }
        private void OnDisable() { lastAmmo = -1; }
        private void OnDestroy() { live.Remove(this); if (hot != null) Destroy(hot); hot = null; }

        private int done = -1;
        private void LateUpdate() => Now();
        /// <summary>This frame's place of body and barrels, whoever asks first: the cases must come out of the horn where it will be drawn.</summary>
        internal void Now()
        {
            if (done == Time.frameCount) return; done = Time.frameCount; if (Gun == null || Spin == null) return; float dt = Time.deltaTime; if (dt <= 0f) return;
            // Loading and rearming change the number too, but upwards, or by more than can be fired.
            int ammo = Gun.ammo, shots = lastAmmo < 0 ? 0 : lastAmmo - ammo; lastAmmo = ammo; if (shots < 0 || shots > Gun.fireRate / 60f * (dt + 0.1f) + 2f) shots = 0;
            bool fires = shots > 0 || Time.timeSinceLevelLoad - Gun.lastFired < 60f / Mathf.Max(Gun.fireRate, 1f) + Time.fixedDeltaTime;
            if (!fires && speed <= 0f && Heat < GunHeat.Air + 1f && shake.Still && !moved && hot == null) return;      // most of the time

            Unit u = Gun.attachedUnit; Heat = GunHeat.Step(Heat, dt, shots, u != null ? u.speed : 0f);
            speed = GunMoves.Speed(speed, fires, dt); shake.Step(fires, dt); if (hot != null && Heat < GunHeat.From - 15f) Cold();      // also when nobody looks, or it would still glow at the next look

            bool seen = false; foreach (Renderer r in Seen) if (r != null && r.isVisible) { seen = true; break; }
            CameraStateManager cam = SceneSingleton<CameraStateManager>.i; if (!seen || cam == null) return;
            float far = (cam.transform.position - transform.position).sqrMagnitude; Glow(); if (far < SpinTo * SpinTo) Move(far < ShakeTo * ShakeTo, dt);
        }

        private void Move(bool near, float dt)
        {
            if (!ready) { ready = true; if (Body != null) { bodyAt = Body.localPosition; bodyTurn = Body.localRotation; } spinAt = Spin.localPosition; spinTurn = Spin.localRotation; }
            angle = Mathf.Repeat(angle + GunMoves.Turn(speed, Turns, dt), 360f);
            bool shakes = near && !shake.Still; Vector3 off = Vector3.zero; Quaternion tilt = Quaternion.identity;
            if (shakes)
            {
                float t = Time.time * 37f, k = shake.Level; float N(float row) => (Mathf.PerlinNoise(t, row) - 0.5f) * k;
                off = new Vector3(N(0.3f) * GunMoves.Tremble, N(7.3f) * GunMoves.Tremble, -shake.At); tilt = Quaternion.Euler(N(13.3f) * GunMoves.Tilt, N(19.3f) * GunMoves.Tilt, 0f);
            }
            if ((shakes || moved) && Body != null) Body.SetLocalPositionAndRotation(off + tilt * bodyAt, tilt * bodyTurn);
            moved = shakes; Spin.SetLocalPositionAndRotation(off + tilt * spinAt, tilt * spinTurn * Quaternion.Euler(0f, 0f, angle));
        }

        // --- red-hot barrels

        private void Glow()
        {
            if (Tubes.Length == 0 || hot == null && (Heat < GunHeat.From || Plain == null)) return;
            if (hot == null) { hot = GunGlow.Make(Plain); level = 0; Wear(hot); }
            LevelInfo l = NetworkSceneSingleton<LevelInfo>.i; level = GunGlow.Set(hot, Heat, l != null ? GunHeat.Gain(l.GetAmbientLight(), Heat) : 1f, level);
        }
        private void Cold() { if (hot == null) return; Wear(Plain); Destroy(hot); hot = null; }
        private void Wear(Material m) { for (int i = 0; i < Tubes.Length; i++) if (Tubes[i] != null) { Material[] a = Tubes[i].sharedMaterials; a[Slots[i]] = m; Tubes[i].sharedMaterials = a; } }
    }
}
