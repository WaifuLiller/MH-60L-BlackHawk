using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// The game's side of the empty cases and links (ShellFx does the work): files, rays, what hangs on the wings, and the pieces of guns that are gone. Without the shader or one of the files the guns keep the particles in FxLook: said once in the log.
    /// </summary>
    internal static class Shells
    {
        private static ShellLook look; private static ShellHost host;
        private static readonly string[] needed = { "shells.trk", "case.x40m", "link.x40m", "case_far.x40m", "link_far.x40m", "brass_C.x40t", "brass_N.x40t", "brass_MR.x40t" };

        internal static bool Alive => look != null && look.Alive;

        /// <summary>With the shaders of gunfx.bundle.</summary>
        internal static void Load(Dictionary<string, Shader> shaders)
        {
            Unload();
            try
            {
                foreach (string s in needed) if (!Files.Has(s)) throw new InvalidOperationException("no " + s);
                shaders.TryGetValue("HeliKit/GunShell", out Shader shader);
                ShellHull hull = null; try { if (Files.Has("hull.sdf")) hull = new ShellHull(Files.Read("hull.sdf")); else Heli.Log.LogWarning($"{Heli.Key}: no hull.sdf, cases and links do not bounce off the helicopter."); } catch (Exception e) { Heli.Log.LogWarning($"{Heli.Key}: hull.sdf cannot be used, cases and links do not bounce off the helicopter: {e.Message}"); }
                look = new ShellLook(shader, new[] { Shape("case"), Shape("link"), Shape("case_far"), Shape("link_far") }, new Texture[] { Model.Later("brass_C"), Model.Later("brass_N"), Model.Later("brass_MR") }, new ShellTracks(Files.Read("shells.trk")), new ShellGround(), hull);
            }
            catch (Exception e) { Heli.Log.LogWarning($"{Heli.Key}: the simulated cases and links did not start, the guns keep the plain ones: {e.Message}"); look = null; }
        }
        private static ShellShape Shape(string name) { Model.Raw r = Model.Read(Files.Read(name + ".x40m"), name); return new ShellShape { Points = r.Points, Normals = r.Normals, Tangents = r.Tangents, Uvs = r.Uvs, Triangles = r.Triangles.SelectMany(t => t).ToArray() }; }

        /// <summary>Before the model's pictures go. The guns' own ones are disposed by GunFire.End first.</summary>
        internal static void Unload()
        {
            if (host != null) { host.Release(); UnityEngine.Object.Destroy(host.gameObject); } host = null; look?.Dispose(); look = null;
        }

        internal static void Light(in FxLight l, Vector3 cameraSpeed) { if (Alive) look.Light(in l, cameraSpeed); }

        /// <summary>Null when they cannot be.</summary>
        internal static ShellGun New(GunFire f)
        {
            if (!Alive) return null; Unit own = f.Gun.attachedUnit; var g = new ShellGun(look, f.Barrel, f.Throw != Vector3.zero, f.Drop, f.GetInstanceID());
            if (f.Motion != null && f.Motion.Body != null) g.Body(f.Motion.Body, f.BodyAt, f.BodyTurn); if (f.Mount != null) g.Mount(f.Mount, f.ModelAt, f.ModelTurn);
            g.Look = (Vector3 from, Vector3 way, float length, bool ground, out ShellGun.Met met) => Cast(own, from, way, length, ground, out met); return g;
        }

        /// <summary>The gun is switched off or gone: what is in the air falls on without it.</summary>
        internal static void Leave(ShellGun g)
        {
            if (g == null) return; if (g.Idle || !Alive) { g.Dispose(); return; }
            if (host == null) { var o = new GameObject("HeliKit shells") { hideFlags = HideFlags.HideAndDontSave }; UnityEngine.Object.DontDestroyOnLoad(o); host = o.AddComponent<ShellHost>(); }
            host.Add(g);
        }

        internal static bool Own(Unit own, Collider c) { UnitPart p = c.GetComponentInParent<UnitPart>(); return own != null && (p != null ? p.parentUnit == own : c.transform.IsChildOf(own.transform)); }

        private static bool Cast(Unit own, Vector3 from, Vector3 way, float length, bool ground, out ShellGun.Met met)
        {
            met = default; bool any = false; RaycastHit hit = default; float gone = 0f;
            for (int k = 0; k < 6; k++)
            {
                any = Physics.Raycast(from + way * gone, way, out hit, length - gone, ~(int)PhysicsLayers.ExclusionZonesMask, QueryTriggerInteraction.Ignore); if (!any || !ground || !Own(own, hit.collider)) break;
                gone += hit.distance + 0.02f; any = false; if (gone >= length) break;      // through the own helicopter
            }
            float sea = ground && way.y < -1e-3f ? (from.y - Datum.LocalSeaY) / -way.y : -1f;
            if (sea >= 0f && sea <= length && (!any || sea < gone + hit.distance)) { met.At = from + way * sea; met.N = Vector3.up; met.On = ShellGun.Surface.Water; return true; }
            if (!any) return false; PhysicsMaterial m = hit.collider.sharedMaterial; met.At = hit.point; met.N = hit.normal; met.On = m == GameAssets.i.WaterMaterial ? ShellGun.Surface.Water : m == GameAssets.i.terrainMaterial ? ShellGun.Surface.Soil : ShellGun.Surface.Hard;
            if (hit.rigidbody != null) met.Speed = hit.rigidbody.GetPointVelocity(hit.point); return true;
        }

        // --- what hangs on the stub wings

        private static readonly List<Renderer> found = new List<Renderer>();
        /// <summary>As one box for each place, in model space, and what else is there of hull.sdf. Now and then while it fires: missiles leave.</summary>
        internal static void Hang(ShellGun g, StubWings wings)
        {
            g.HungCount = 0; int on = wings != null ? wings.Bit : 0; g.Wings = on | (wings != null && wings.TryGetComponent(out SkinLook skin) ? skin.Brass : SkinLook.AllBrass); if (on == 0) return; HardpointSet[] sets = wings.Craft.weaponManager.hardpointSets;
            for (int i = 0; i < wings.Pylons && i < sets.Length; i++) foreach (Hardpoint h in sets[i].hardpoints)
            {
                if (h == null || h.transform == null || g.HungCount == g.Hung.Length) continue; Vector3 low = Vector3.one * 1e9f, high = -low; h.transform.GetComponentsInChildren(false, found);
                foreach (Renderer r in found)
                {
                    if (!r.enabled || !(r is MeshRenderer)) continue; Bounds b = r.localBounds; Transform t = r.transform;
                    for (int c = 0; c < 8; c++) { Vector3 p = g.InModel(t.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((c & 1) * 2 - 1, (c >> 1 & 1) * 2 - 1, (c >> 2) * 2 - 1)))); low = Vector3.Min(low, p); high = Vector3.Max(high, p); }
                }
                if (low.x < high.x) g.Hung[g.HungCount++] = new ShellGun.Box((low + high) * 0.5f, (high - low) * 0.5f);
            }
            found.Clear();
        }
    }

    /// <summary>Pieces whose gun is switched off or shot away.</summary>
    internal sealed class ShellHost : MonoBehaviour
    {
        private readonly List<ShellGun> left = new List<ShellGun>(); private Vector3 origin;
        internal void Add(ShellGun g) { if (left.Count == 0) origin = Datum.originPosition; left.Add(g); }
        internal void Release() { foreach (ShellGun g in left) g.Dispose(); left.Clear(); }

        private void LateUpdate()
        {
            if (left.Count == 0) return; if (Datum.origin == null || !Shells.Alive) { Release(); return; } Vector3 shift = Datum.originPosition - origin; origin = Datum.originPosition;
            if (!GunFire.Lit(out LevelInfo level, out CameraStateManager cam)) return;
            for (int i = left.Count - 1; i >= 0; i--) { ShellGun g = left[i]; g.Step(0f, Time.deltaTime, Vector3.zero, level.GetWind(), shift, cam.transform.position, GunFire.Wide(cam), default, true); if (g.Idle) { g.Dispose(); left.RemoveAt(i); } }
        }
    }
}
