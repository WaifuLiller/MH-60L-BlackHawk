using System;
using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.PhysicalHUD;
using NuclearOption.UIStyleSystem;
using TMPro;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// Our own sight for guns locked forward and for laser guided rockets, in the player's helicopter only. The game's sight for the weapon goes on working underneath, only its marks are hidden: it also gives the light help with steering at a picked target.
    /// It hangs on the game's sight object, which is made anew with every change of weapon, and goes with it.
    /// </summary>
    internal sealed class HudSight : MonoBehaviour
    {
        internal static bool On = true;
        private const float Near = 25f, Farthest = 2500f;      // m: rounds hit nothing of ours; as far as the ground is looked for
        private static readonly List<HudSight> live = new List<HudSight>();
        private static readonly int map = Shader.PropertyToID("_BaseMap"), mapAt = Shader.PropertyToID("_BaseMap_ST"), kind = Shader.PropertyToID("_UseSDF"), fill = Shader.PropertyToID("_RadialFillAmount"), colour = Shader.PropertyToID("_BaseColor");

        private static readonly Action<List<Vector3>, bool> gun = SightShapes.Gun, rockets = SightShapes.Rockets, open = (l, w) => SightShapes.Target(l);
        private Mark sight, target; private TextMeshPro number, words, like; private MaterialPropertyBlock block; private float ground = -1f, far = -1f, speedOfFar, nextLook; private bool failed; private string said;

        private sealed class Mark
        {
            internal GameObject Object; internal MeshRenderer Lines; internal Mesh Mesh; private int drawn = -1; private static readonly List<Vector3> corners = new List<Vector3>(); private static readonly List<Vector2> uv = new List<Vector2>(); private static readonly List<int> order = new List<int>();
            internal void Draw(bool whole, Action<List<Vector3>, bool> how)
            {
                int figure = whole ? 1 : 0; if (drawn == figure) return; drawn = figure; corners.Clear(); uv.Clear(); order.Clear(); how(corners, whole); for (int i = 0; i < corners.Count; i++) { corners[i] *= 0.1f; uv.Add(new Vector2(0.5f, 0.5f)); }      // the display stands 100 m away: a milliradian is 0.1
                for (int i = 0; i < corners.Count; i += 4) { order.Add(i); order.Add(i + 1); order.Add(i + 2); order.Add(i); order.Add(i + 2); order.Add(i + 3); }
                Mesh.Clear(); Mesh.SetVertices(corners); Mesh.SetUVs(0, uv); Mesh.SetTriangles(order, 0); Mesh.RecalculateBounds();
            }
        }

        internal static bool Mine(Aircraft craft) => On && Heli.Is(craft) && GameManager.IsLocalAircraft(craft);

        internal static HudSight Of(PhysicalHUDWeaponState state, TextMeshPro like)
        {
            if (state.TryGetComponent(out HudSight s)) return s.failed ? null : s; s = state.gameObject.AddComponent<HudSight>(); s.like = like; live.Add(s); return s;
        }

        /// <summary>The mod goes: the game's marks come back by themselves with the next frame or the next change of weapon.</summary>
        internal static void Abandon() { foreach (HudSight s in live.ToArray()) if (s != null) DestroyImmediate(s); live.Clear(); }
        private void OnDestroy() { live.Remove(this); foreach (Mark m in new[] { sight, target }) if (m != null) { if (m.Object != null) Destroy(m.Object); Destroy(m.Mesh); } if (number != null) Destroy(number.gameObject); if (words != null) Destroy(words.gameObject); }

        internal void Fail(Exception e) { if (failed) return; failed = true; Heli.Log.LogError($"{Heli.Key}: our sight on the head-up display stopped, the game's is back: {e}"); Hide(); }
        internal void Hide() { if (sight != null) sight.Lines.enabled = false; if (target != null) target.Lines.enabled = false; if (number != null) number.enabled = words.enabled = false; }

        private Mark Make(string name, MeshRenderer after)
        {
            var g = new GameObject(name) { layer = after.gameObject.layer }; g.transform.SetParent(transform, false); var m = new Mark { Object = g, Mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave } };
            g.AddComponent<MeshFilter>().sharedMesh = m.Mesh; m.Lines = g.AddComponent<MeshRenderer>(); m.Lines.sharedMaterial = after.sharedMaterial; m.Lines.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; m.Lines.receiveShadows = false; m.Lines.sortingLayerID = after.sortingLayerID; m.Lines.sortingOrder = after.sortingOrder;
            if (block == null) { block = new MaterialPropertyBlock(); block.SetTexture(map, Texture2D.whiteTexture); block.SetVector(mapAt, new Vector4(1f, 1f, 0f, 0f)); block.SetFloat(kind, 0f); block.SetFloat(fill, 1f); }
            return m;
        }
        private TextMeshPro Copy(string name) { TextMeshPro t = Instantiate(like, transform); t.name = name; t.transform.localRotation = Quaternion.identity; t.alignment = TextAlignmentOptions.Center; t.text = ""; return t; }
        private void Ready(MeshRenderer after) { if (sight != null) return; sight = Make(Heli.Key + " sight", after); target = Make(Heli.Key + " target", after); number = Copy(Heli.Key + " range"); words = Copy(Heli.Key + " message"); }

        private void Put(Mark m, Vector3 at) { block.SetColor(colour, ThemeManager.Active.ColorTheme.AllClear); m.Lines.SetPropertyBlock(block); m.Object.transform.localPosition = at; m.Lines.enabled = true; }
        /// <summary>The range below the sight, and what is missing below that.</summary>
        private void Say(Vector3 at, float low, float metres, string missing)
        {
            Color c = ThemeManager.Active.ColorTheme.AllClear; number.enabled = metres > 0f; words.enabled = missing != null; number.fontSize = words.fontSize = like.fontSize; number.color = words.color = c;
            number.transform.localPosition = at + Vector3.down * (low * 0.1f + 0.7f); words.transform.localPosition = at + Vector3.down * (low * 0.1f + 2.3f);
            if (metres > 0f && PhysicalHUDRoot.CanUpdateText) number.text = UnitConverter.DistanceReading(metres < 1000f ? Mathf.Round(metres / 10f) * 10f : metres); if (missing != null && missing != said) words.text = said = missing;
        }

        /// <summary>The middle between the weapons that are still on the helicopter: one that was shot off lives on in the game and tumbles. False: none left.</summary>
        private static bool Middle(WeaponStation station, out Vector3 from, out Vector3 along)
        {
            from = along = Vector3.zero; int n = 0; foreach (Weapon w in station.Weapons) if (w != null && w.IsAttached()) { from += w.transform.position; along += w.transform.forward; n++; }
            if (n == 0) return false; from /= n; along.Normalize(); return true;
        }

        // --- guns

        internal void Gun(PhysicalHUDBoresightState s, Aircraft craft, List<Unit> targets)
        {
            Ready(s.leadLine); s.boresightCrosshair.enabled = s.projectedPip.enabled = s.leadLine.enabled = s.targetMarker.enabled = s.fireHintText.enabled = false; WeaponStation station = s.weaponStation;
            if (craft.gearDeployed || !Middle(station, out Vector3 from, out Vector3 along)) { Hide(); return; }
            WeaponInfo i = station.WeaponInfo; Vector3 start = craft.rb.linearVelocity + along * i.muzzleVelocity, moves = Vector3.zero; float reach = i.targetRequirements.maxRange, want = 0f;
            if (Time.unscaledTime >= nextLook) { nextLook = Time.unscaledTime + 0.1f; ground = Ground(from, start, i); }
            Unit t = targets.Count > 0 ? targets[0] : null; bool aimed = false;
            if (t != null && !t.disabled && craft.NetworkHQ != null && craft.NetworkHQ.IsTargetPositionAccurate(t, 10f))
            {
                Vector3 to = t.transform.position - from; if (Vector3.Angle(to, along) < 6f && to.magnitude < Farthest) { aimed = true; want = to.magnitude; if (t.rb != null && t.speed > 1f) moves = t.rb.linearVelocity; }
            }
            if (!aimed) want = ground > 0f ? ground : 0f; bool known = want > 0f; if (!known) want = reach;
            // Gliding from one range to the next: over a crest the sight must not leap about.
            far = far < 0f ? want : Mathf.SmoothDamp(far, want, ref speedOfFar, 0.12f, Mathf.Infinity, Mathf.Max(Time.deltaTime, 0.0001f));
            Vector3 hit = from + SightShapes.After(far, start, moves, i.dragCoef, i.muzzleVelocity, i.gravMult, out _); Camera eye = SceneSingleton<CameraStateManager>.i.mainCamera;
            Vector3 at = eye.WorldToCollimatedLocal(transform, hit, out bool front, SceneSingleton<PhysicalHUDRoot>.i.CollimationDistance); if (!front) { Hide(); return; }
            bool whole = known && far <= reach && station.Ammo > 0; sight.Draw(whole, gun); target.Lines.enabled = false; Put(sight, at); Say(at, 27f, known ? far : 0f, null);
        }

        /// <summary>How far away a round fired now would strike the ground or a building; 0: nothing within sight's reach.</summary>
        private static float Ground(Vector3 from, Vector3 speed, WeaponInfo i)
        {
            Vector3 at = from, was; float gone = 0f; int mask = ~(int)PhysicsLayers.ExclusionZonesMask;
            for (int k = 0; k < 60 && gone < Farthest; k++)
            {
                was = at; for (int j = 0; j < 4; j++) SightShapes.Step(ref at, ref speed, 0.02f, i.dragCoef, i.muzzleVelocity, i.gravMult); float l = (at - was).magnitude; Vector3 a = gone < Near ? Vector3.Lerp(was, at, Mathf.Clamp01((Near - gone) / l)) : was; gone += l;
                if (at.y < Datum.LocalSeaY) { float q = Mathf.InverseLerp(was.y, at.y, Datum.LocalSeaY); Vector3 sea = Vector3.Lerp(was, at, q); return Physics.Linecast(a, sea, out RaycastHit first, mask) ? (first.point - from).magnitude : (sea - from).magnitude; }
                if (Physics.Linecast(a, at, out RaycastHit hit, mask)) return (hit.point - from).magnitude;
            }
            return 0f;
        }

        // --- rockets

        private const float Lag = 0.2f, Look = 0.07f, RocketsSee = 3000f;      // s: the sight comes after the helicopter's drift gently; how often the way is worked out; m: farthest without a target
        private RocketPath path; private Vector3 hits, hitsNow, hitsSpeed; private float onRail, railSpeed; private bool looked;

        /// <summary>The I stands where a rocket fired now would arrive: at the target's range, or without a target on the ground ahead.</summary>
        internal void Rockets(PhysicalHUDLaserGuidedState s, Aircraft craft, List<Unit> targets)
        {
            Ready(s.innerCircle); s.outerCircle.enabled = s.innerCircle.enabled = s.noShoot.enabled = s.hint.enabled = s.maxRangeText.enabled = false; if (craft.gearDeployed || !Middle(s.weaponStation, out Vector3 from, out Vector3 along)) { Hide(); return; }
            Camera eye = SceneSingleton<CameraStateManager>.i.mainCamera; float dist = SceneSingleton<PhysicalHUDRoot>.i.CollimationDistance;
            Unit t = targets.Count > 0 ? targets[0] : null; bool any = t != null && !s.hidden && s.weaponStation.Ammo > 0, lased = any && craft.NetworkHQ.IsTargetLased(t);
            if (path == null) Rounds(s);
            Transform body = craft.transform; if (!looked || Time.unscaledTime >= nextLook) { nextLook = Time.unscaledTime + Look; hits = body.InverseTransformDirection(Arrives(craft, from, along, any ? Mathf.Min(s.targetDist, 5000f) : 0f)); }
            // Seen from the helicopter, so that the sight turns with the nose at once and only its way off the nose lags.
            if (!looked) { looked = true; hitsNow = hits; hitsSpeed = Vector3.zero; } else hitsNow = Vector3.SmoothDamp(hitsNow, hits, ref hitsSpeed, Lag, Mathf.Infinity, Mathf.Max(Time.deltaTime, 0.0001f));
            Vector3 place = from + body.TransformDirection(hitsNow), at = eye.WorldToCollimatedLocal(transform, place, out bool front, dist);
            if (lased) { Vector3 spot = eye.WorldToCollimatedLocal(transform, t.transform.position, out bool seen, dist); target.Draw(true, open); if (seen) Put(target, spot); else target.Lines.enabled = false; } else target.Lines.enabled = false;
            if (!front) { sight.Lines.enabled = number.enabled = words.enabled = false; return; }
            // Whole when the I itself lies near enough to the target; the game asks that of the nose.
            bool whole = lased && s.targetDist <= s.maxRangeSmoothed && s.targetDist >= s.minRange && Vector3.Angle(t.transform.position - from, body.forward) <= s.minAlignment && Vector3.Angle(t.transform.position - eye.transform.position, place - eye.transform.position) <= s.currentMaxArc;
            sight.Draw(whole, rockets); Put(sight, at); Say(at, SightShapes.Tall * 0.5f + 2f, any ? s.targetDist : 0f, !any ? null : s.targetDist > s.maxRangeSmoothed ? "TOO FAR" : s.targetDist < s.minRange ? "TOO CLOSE" : !lased ? "NO LASER" : null);
        }

        /// <summary>What the rocket is like, once: the sight is made anew with every change of weapon.</summary>
        private void Rounds(PhysicalHUDLaserGuidedState s)
        {
            Missile m = s.prefabMissile; var motors = new RocketPath.Motor[m.motors.Length]; for (int i = 0; i < motors.Length; i++) motors[i] = new RocketPath.Motor { Wait = m.motors[i].delayTimer, Thrust = m.motors[i].thrust, Burn = m.motors[i].burnTime, Fuel = m.motors[i].fuelMass };
            foreach (Weapon w in s.weaponStation.Weapons) if (w is MountedMissile r && r != null && r.railDirection == MountedMissile.RailDirection.Forward && r.railSpeed > 0f && r.railLength > 0f) { railSpeed = r.railSpeed; onRail = r.railDelay + r.railLength / r.railSpeed; break; }
            path = new RocketPath { Mass = m.mass, Fins = m.finArea, Torque = m.torque, P = m.PIDFactors.P, D = m.PIDFactors.D, Supersonic = m.supersonicDrag, Motors = motors, Lift = m.liftCurve.Evaluate, Drag = m.dragCurve.Evaluate };
        }

        private Vector3 Arrives(Aircraft craft, Vector3 from, Vector3 nose, float metres)
        {
            // While a rocket slides along its rail the helicopter goes on moving and turning, and takes it along.
            Rigidbody rb = craft.rb; Vector3 turn = rb.angularVelocity; Quaternion later = Quaternion.AngleAxis(turn.magnitude * onRail * Mathf.Rad2Deg, turn); nose = later * nose; Vector3 speed = rb.GetPointVelocity(from), start = speed * onRail; speed += nose * railSpeed;
            float height = from.GlobalY(); bool open = metres <= 0f; Vector3 way = path.Fly(speed, nose, craft.transform.up, NetworkSceneSingleton<LevelInfo>.i.GetWind(), GameAssets.i.airDensityAltitude.Evaluate(height * 0.001f), LevelInfo.GetSpeedOfSound(height), open ? RocketsSee : metres, 0.02f, open ? (a, b) => Struck(from + start, a, b) : (Func<Vector3, Vector3, float>)null, out _);
            return start + way;
        }

        /// <summary>How much of a piece of the way was free before the ground, the sea or a building; below 0: all of it.</summary>
        private static float Struck(Vector3 from, Vector3 a, Vector3 b)
        {
            if (b.magnitude < Near) return -1f; int mask = ~(int)PhysicsLayers.ExclusionZonesMask; if (a.magnitude < Near) a = Vector3.Lerp(a, b, Mathf.InverseLerp(a.magnitude, b.magnitude, Near)); Vector3 p = from + a, q = from + b;
            if (Physics.Linecast(p, q, out RaycastHit hit, mask) && (hit.rigidbody == null || !hit.rigidbody.TryGetComponent(out Missile _))) return Mathf.Clamp01(hit.distance / Mathf.Max((q - p).magnitude, 0.01f)); return q.y < Datum.LocalSeaY ? Mathf.InverseLerp(p.y, q.y, Datum.LocalSeaY) : -1f;
        }
    }

    internal static class SightPatch
    {
        [HarmonyPatch(typeof(PhysicalHUDBoresightState), nameof(PhysicalHUDBoresightState.UpdateWeaponDisplay)), HarmonyPostfix]
        private static void Guns(PhysicalHUDBoresightState __instance, Aircraft aircraft, List<Unit> targetList)
        {
            if (!HudSight.Mine(aircraft) || !(DoorGuns.Of(__instance.weaponStation?.WeaponInfo)?.Locked ?? false)) return; HudSight s = HudSight.Of(__instance, __instance.fireHintText); if (s == null) return;
            try { s.Gun(__instance, aircraft, targetList); } catch (Exception e) { s.Fail(e); Back(__instance); }
        }
        private static void Back(PhysicalHUDBoresightState s) { s.fireHintText.enabled = true; s.UpdateDisplayState(); }

        [HarmonyPatch(typeof(PhysicalHUDLaserGuidedState), nameof(PhysicalHUDLaserGuidedState.UpdateWeaponDisplay)), HarmonyPostfix]
        private static void Rockets(PhysicalHUDLaserGuidedState __instance, Aircraft aircraft, List<Unit> targetList)
        {
            if (!HudSight.Mine(aircraft)) return; HudSight s = HudSight.Of(__instance, __instance.hint); if (s == null) return;
            try { s.Rockets(__instance, aircraft, targetList); } catch (Exception e) { s.Fail(e); __instance.SetVisible(!__instance.hidden); }
        }
    }
}
