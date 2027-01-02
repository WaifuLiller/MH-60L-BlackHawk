using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// Turrets that turn a heat-seeking missile away (DIRCM), and if wanted a radar guided one too, set before Registry.Register. Game balance, not a real system: only where the heads sit comes from photos.
    /// </summary>
    internal static class DircmSettings
    {
        /// <summary>Where a head's glass is (model space) and which directions the hull leaves free for it: DircmView.Read.</summary>
        internal sealed class Head { internal Vector3 At; internal string View, Look; }      // Look: the turret's name in the model (DircmLook.cs), null for none

        internal static Head[] Heads = Array.Empty<Head>();      // none: the helicopter has no such place in the loadout menu
        internal static string[] Instead = Array.Empty<string>(); // pieces of the model that are only there without it
        internal static string Place, Name, Text;
        internal static float Mass;                             // kg
        internal static float Turn = 150f, Settle = 0.4f;       // degrees a second; seconds to steady itself
        internal static float Strength = 3f;                    // confusion a second, divided by the missile's own resistance to flares
        internal static float Beam = 12f, Cool = 12f;           // seconds of beam until too hot, and to cool down again
        internal static float Heat = 0f;                        // seconds of beam after which a heat-seeking missile gives up in any case; zero: no such limit. By the flares' measure alone it takes 0.5 to 3.5 s, by distance, side and sun
        internal static float Radar = 0f;                       // seconds of beam a radar guided missile takes; zero: no use against them
        internal static float Range = 5000f;                    // metres; further out than the game's own warning (5 km) it finds them by itself
        internal static float Ahead = 4000f;                    // metres beyond that at which the heads already turn to it, so that the beam is on from the first moment; the turning takes up to 1.6 s, in which a fast missile comes 2 km
        internal static float Decoy = 30f;                      // m/s at which the false target leaves sideways
        internal static bool Log = true;
    }

    /// <summary>
    /// An extra for the loadout menu, not a weapon and not one of the game's countermeasures: those are sorted by name and the first is taken for the flares.
    /// The game has nothing to show for a mount without weapon data but its text, and makes no station of it.
    /// </summary>
    internal static class Dircm
    {
        /// <summary>For Stores, which puts all places in order. Null when there is none.</summary>
        internal static HardpointSet Place;
        internal static string Key => Heli.Key + "_DIRCM";
        private static string HolderName => Heli.Key + " dircm";

        internal static void Fit(Aircraft craft, AircraftDefinition basis, AircraftDefinition def, Encyclopedia e)
        {
            Place = null; if (DircmSettings.Heads.Length == 0) return;
            DropHolders();
            var holder = new GameObject(HolderName); holder.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(holder);
            // The game hangs a copy of this on the helicopter. Empty: the turrets are part of the helicopter, which hides what they take the place of (DircmMotor.Look).
            var prefab = new GameObject(Key); prefab.transform.SetParent(holder.transform, false);

            WeaponMount blank = ScriptableObject.CreateInstance<WeaponMount>(), m = Stores.Entry(e, Key, blank); UnityEngine.Object.Destroy(blank);
            m.prefab = prefab; m.info = null; m.mountName = DircmSettings.Name; m.description = DircmSettings.Text; m.sortWeapons = false; m.GearSafety = m.GroundSafety = false;
            m.emptyMass = m.mass = DircmSettings.Mass; m.emptyCost = 0f; m.ammo = 0; m.drag = m.emptyDrag = 0f; m.RCS = m.emptyRCS = 0f;

            AeroPart body = Dress.Get(Dress.RootName) ?? throw new Exception("no root part");
            Transform at = Stores.Place(body, HolderName, DircmSettings.Heads[0].At, Quaternion.identity);
            foreach (DircmMotor old in craft.GetComponents<DircmMotor>()) UnityEngine.Object.DestroyImmediate(old);
            var motor = craft.gameObject.AddComponent<DircmMotor>(); motor.Craft = craft; motor.Key = Key; motor.Heads = new Vector3[DircmSettings.Heads.Length]; motor.Views = new string[DircmSettings.Heads.Length];
            for (int i = 0; i < motor.Heads.Length; i++) { motor.Heads[i] = craft.transform.InverseTransformPoint(Dress.World(DircmSettings.Heads[i].At)); motor.Views[i] = DircmSettings.Heads[i].View; }
            Dress.Turret[] seen = DircmSettings.Heads.Select(h => h.Look != null && Dress.Turrets.TryGetValue(h.Look, out Dress.Turret t) ? t : null).ToArray();
            motor.Wholes = seen.Select(t => t?.Whole).ToArray(); motor.Yaws = seen.Select(t => t?.Yaw).ToArray(); motor.Tips = seen.Select(t => t?.Tip).ToArray(); motor.Instead = Dress.Instead.ToArray();
            Place = Stores.Set(DircmSettings.Place, null, false, new List<WeaponMount> { null, m }, body, at, -1);
        }

        /// <summary>Takes it out of the game's lists again.</summary>
        internal static WeaponMount[] Remove(Encyclopedia e)
        {
            DropHolders();
            if (!Encyclopedia.WeaponLookup.TryGetValue(Key, out WeaponMount m) || m == null) return Array.Empty<WeaponMount>();
            e.weaponMounts.Remove(m); Encyclopedia.WeaponLookup.Remove(Key);
            return new[] { m };
        }

        private static void DropHolders()
        {
            foreach (GameObject g in Resources.FindObjectsOfTypeAll<GameObject>()) if (g != null && g.name == HolderName && g.transform.parent == null) UnityEngine.Object.Destroy(g);
        }
    }

    /// <summary>
    /// Works by itself while the extra is fitted: takes the missiles from the game's own warning, one for each head, and confuses them in the same number the flares count in, so that both help each other.
    /// Only where missiles are steered, which is the host. A missile that has merely lost its lock flies on to where the helicopter last was; like a flare this gives it something else to follow.
    /// </summary>
    internal sealed class DircmMotor : MonoBehaviour
    {
        public Aircraft Craft; public string Key; public Vector3[] Heads; public string[] Views; public Transform[] Wholes, Yaws, Tips, Instead;

        private sealed class Head { internal byte[] View; internal Missile On, Next; internal bool Beaming, TooHot; internal float Wait, Heat, Yaw, Tip, Steady; internal Vector3 Way; internal bool Down; internal UnitPart Part; }
        private sealed class Track { internal Missile M; internal string Name; internal float From, Beam, Need, Closest = float.MaxValue, Last, Broken = -1f, First = -1f; internal int Head = -1, Changes; internal bool Lost; }

        private Head[] heads; private readonly List<Track> tracks = new List<Track>(); private readonly List<Missile> near = new List<Missile>(); private float looked; private bool fitted;

        private void Awake()
        {
            heads = new Head[Heads.Length];
            for (int i = 0; i < heads.Length; i++) heads[i] = new Head { View = DircmView.Read(Views[i]), Way = Heads[i].y > Heads[0].y - 0.5f ? Vector3.up : Vector3.down, Down = Heads[i].y <= Heads[0].y - 0.5f, Part = Wholes[i] != null ? Wholes[i].GetComponentInParent<UnitPart>(true) : null };
            Craft.weaponManager.OnWeaponsLoaded += Look;
        }

        private void OnDestroy() { if (Craft != null && Craft.weaponManager != null) Craft.weaponManager.OnWeaponsLoaded -= Look; }

        private void Look()
        {
            fitted = false;
            foreach (HardpointSet s in Craft.weaponManager.hardpointSets) if (s.mount.WeaponMount != null && s.mount.WeaponMount.jsonKey == Key) fitted = true;
            foreach (Transform t in Wholes) if (t != null) t.gameObject.SetActive(fitted);
            foreach (Transform t in Instead) if (t != null) t.gameObject.SetActive(!fitted);
        }

        /// <summary>
        /// Turns the optics to where the head looks: first about the dome's axis, then tipped ahead from straight out. They are there when the wait for turning is over; after a missile they stay as they are.
        /// </summary>
        private void LateUpdate()
        {
            if (!fitted || Craft == null) return;
            for (int i = 0; i < heads.Length; i++)
            {
                if (Wholes[i] == null) continue; Head h = heads[i];
                Vector3 way = Wholes[i].InverseTransformDirection(Craft.transform.TransformDirection(h.Way)); DircmAim.Angles(way.x, way.y, way.z, h.Down, h.Yaw, out float yaw, out float tip);
                float left = h.On != null && !h.Beaming ? h.Wait - DircmSettings.Settle : 0f, share = left > Time.deltaTime ? Time.deltaTime / left : 1f;
                h.Yaw = Mathf.LerpAngle(h.Yaw, yaw, share); h.Tip = Mathf.Lerp(h.Tip, tip, share);
                Yaws[i].localRotation = Quaternion.AngleAxis(h.Yaw, Vector3.up); Tips[i].localRotation = Quaternion.AngleAxis(h.Down ? -h.Tip : h.Tip, Vector3.right);
            }
        }

        private void FixedUpdate()
        {
            if (Craft != null && !Craft.IsServer) { Watch(Time.fixedDeltaTime); return; }
            if (Craft == null || Craft.cockpit == null || Craft.cockpit.rb == null) return;
            MissileWarning warning = Craft.GetMissileWarningSystem(); float dt = Time.fixedDeltaTime;
            if (warning != null) { Search(warning); foreach (Missile m in near) if (m != null && InRange(m)) Notice(m); }
            if (fitted && !Craft.disabled && warning != null) for (int i = 0; i < heads.Length; i++) Work(i, near, dt);
            Follow(dt);
        }

        /// <summary>At a guest's: only the look of it. The heads turn to the missiles the warning knows; what becomes of those is worked out at the host.</summary>
        private void Watch(float dt)
        {
            MissileWarning warning = fitted && !Craft.disabled ? Craft.GetMissileWarningSystem() : null;
            bool Seen(Missile m) => m != null && !m.disabled && m.targetID == Craft.persistentID && (DircmSettings.Radar > 0f || m.GetSeekerType() == "IR") && InRange(m);
            for (int i = 0; i < heads.Length; i++)
            {
                Head h = heads[i]; if (h.On != null && (warning == null || !Seen(h.On) || !DircmView.Free(h.View, Local(i, h.On)))) Drop(h); if (warning == null || h.Part != null && h.Part.IsDetached()) continue;
                if (h.On == null)
                {
                    float best = float.MaxValue; foreach (Missile m in warning.knownMissiles) { if (!Seen(m) || Taken(m) || !DircmView.Free(h.View, Local(i, m))) continue; float far = (m.transform.position - Craft.transform.position).sqrMagnitude; if (far < best) { best = far; h.On = m; } }
                    if (h.On == null) continue; h.Wait = Vector3.Angle(h.Way, Local(i, h.On)) / Mathf.Max(DircmSettings.Turn, 1f) + DircmSettings.Settle;
                }
                h.Way = Local(i, h.On); if (!h.Beaming && (h.Wait -= dt) <= 0f) h.Beaming = true;
            }
        }

        private bool InRange(Missile m) => FastMath.InRange(m.transform.position, Craft.transform.position, DircmSettings.Range);
        private bool Coming(Missile m) => FastMath.InRange(m.transform.position, Craft.transform.position, DircmSettings.Range + DircmSettings.Ahead);

        /// <summary>What is in range or soon will be: all the game warns of, and those it does not warn of yet if nothing stands in between. As often as the game looks, five times a second.</summary>
        private void Search(MissileWarning warning)
        {
            if (Time.timeSinceLevelLoad - looked < 0.2f && Time.timeSinceLevelLoad >= looked) return; looked = Time.timeSinceLevelLoad; near.Clear();
            foreach (Missile m in warning.knownMissiles) if (m != null && Coming(m)) near.Add(m);
            foreach (Missile m in warning.unknownMissiles) if (m != null && !near.Contains(m) && Coming(m) && m.LineOfSight(Craft.transform.position, 1000f)) near.Add(m);
        }

        /// <summary>A missile the beam works on that is still after us and has something to follow. Radar guided ones only once they steer: before that they would take our place anew, or never open their fins.</summary>
        private bool Ours(Missile m)
        {
            if (m == null || m.disabled || m.targetID != Craft.persistentID) return false;
            switch (m.seeker)
            {
                case IRSeeker s: return s.IRTarget != null && s.IRTarget.transform != null && !s.IRTarget.flare && s.flareRejectionCurrent > 0f;
                case ARHSeeker s: return DircmSettings.Radar > 0f && s.guidance && s.targetUnit != null;
                case SARHSeeker s: return DircmSettings.Radar > 0f && s.guidance && s.targetUnit != null && s.targetTransform != null;
                default: return false;
            }
        }

        private Vector3 Local(int i, Missile m) => Craft.transform.InverseTransformDirection(m.transform.position - Craft.transform.TransformPoint(Heads[i])).normalized;

        private float Seconds(Missile m)
        {
            Vector3 to = Craft.transform.position - m.transform.position; float far = to.magnitude;
            return far / Mathf.Max(Vector3.Dot(m.rb.linearVelocity - Craft.cockpit.rb.linearVelocity, to / Mathf.Max(far, 0.01f)), 50f);
        }

        private void Work(int i, List<Missile> known, float dt)
        {
            Head h = heads[i]; if (h.Part != null && h.Part.IsDetached()) { if (h.On != null) Drop(h); return; }      // it went with the piece it stands on
            if (h.On != null && (!Ours(h.On) || !InRange(h.On) || !DircmView.Free(h.View, Local(i, h.On)))) Drop(h);
            if (h.On == null)
            {
                h.Heat = Mathf.Max(0f, h.Heat - dt * DircmSettings.Beam / Mathf.Max(DircmSettings.Cool, 0.1f)); if (h.Heat <= 0f) h.TooHot = false;
                if (h.TooHot) return;
                // The most urgent one no other head has. One about to hit is a lost cause: it could not turn away any more.
                float soonest = float.MaxValue;
                foreach (Missile m in known)
                {
                    if (!Ours(m) || !InRange(m) || Taken(m) || !DircmView.Free(h.View, Local(i, m))) continue;
                    float t = Seconds(m); Track k = tracks.Find(x => x.M == m); if (t > 0.5f + (k != null ? Mathf.Max(k.Need - k.Beam, 0f) : 0f) && t < soonest) { soonest = t; h.On = m; }
                }
                if (h.On == null) { Aim(i, known, dt); return; }
                h.Wait = Vector3.Angle(h.Way, Local(i, h.On)) / Mathf.Max(DircmSettings.Turn, 1f) + Mathf.Max(DircmSettings.Settle - h.Steady, 0f); h.Steady = 0f;
            }
            h.Way = Local(i, h.On);
            if (!h.Beaming) { h.Wait -= dt; if (h.Wait > 0f) return; h.Beaming = true; }
            h.Heat += dt; if (h.Heat > DircmSettings.Beam) { h.TooHot = true; Say($"head {i + 1} is too hot and has to cool down"); Drop(h); return; }

            Track track = tracks.Find(t => t.M == h.On); if (track == null) return;      // Notice has made one for every missile that is ours
            track.Beam += dt; if (track.First < 0f) track.First = Vector3.Distance(h.On.transform.position, Craft.transform.position); if (track.Head != i) { if (track.Head >= 0) track.Changes++; track.Head = i; }
            if (h.On.seeker is IRSeeker s) { s.dazzleAmount += DircmSettings.Strength * dt / s.flareRejectionCurrent; if (s.dazzleAmount <= Limit(s) && (DircmSettings.Heat <= 0f || track.Beam < DircmSettings.Heat)) return; }
            else if (track.Beam < track.Need) return;
            float left = Vector3.Distance(h.On.transform.position, Craft.transform.position);
            track.Broken = left; Say($"{track.Name} lost its lock {left:0} m away, after {track.Beam:0.0} s of beam, the last from head {i + 1}");
            TurnAway(h.On); Drop(h);
        }

        /// <summary>
        /// A head without work turns to what it may get next: the soonest missile no other head has or waits for, or else the one the other head works on, to take over at once when the hull comes in between.
        /// Without this each change of head cost up to 1.6 s, and a fast radar guided missile (3 s of beam, 5 s for the 6 km) got through on it.
        /// </summary>
        private void Aim(int i, List<Missile> known, float dt)
        {
            Head h = heads[i]; Missile next = null; float best = float.MaxValue;
            foreach (Missile m in known)
            {
                if (!Ours(m) || !Coming(m)) continue;
                bool other = false; for (int j = 0; j < heads.Length; j++) if (j != i && (heads[j].On == m || j < i && heads[j].Next == m)) other = true;
                float t = Seconds(m) + (other ? 1000f : 0f) + (DircmView.Free(h.View, Local(i, m)) ? 0f : 100f); if (t < best) { best = t; next = m; }
            }
            h.Next = next; if (next == null) { h.Steady = 0f; return; }
            Vector3 to = Local(i, next); float off = Vector3.Angle(h.Way, to), step = DircmSettings.Turn * dt;
            h.Way = Vector3.RotateTowards(h.Way, to, step * Mathf.Deg2Rad, 0f); h.Steady = off <= step ? h.Steady + dt : 0f;
        }

        private static void Drop(Head h) { h.On = null; h.Beaming = false; h.Wait = 0f; }
        private bool Taken(Missile m) { foreach (Head h in heads) if (h.On == m) return true; return false; }

        /// <summary>The game's own sum, which it only does when a flare is thrown (IRSeeker.IRSeeker_OnTargetFlare).</summary>
        private static float Limit(IRSeeker s)
        {
            Vector3 from = s.transform.position, to = s.IRTarget.transform.position, way = FastMath.NormalizedDirection(from, to);
            return s.IRTarget.intensity * (1f + s.AspectCoef(way)) / (s.RangeCoef(FastMath.Distance(from, to)) + Mathf.Clamp01(s.BackgroundBrightness(way)) * 2f);
        }

        private void TurnAway(Missile m)
        {
            Vector3 at = m.seeker is IRSeeker heat ? heat.IRTarget.transform.position : Craft.transform.position, own = Craft.cockpit.rb.linearVelocity, side = Vector3.Cross(at - m.transform.position, Vector3.up);
            side = side.sqrMagnitude > 1f ? side.normalized : Craft.transform.right;
            // To the side the helicopter is not moving to; hovering, either will do.
            float drift = Vector3.Dot(own, side); if (drift > 1f || drift >= -1f && UnityEngine.Random.value < 0.5f) side = -side;
            Vector3 speed = own * 0.5f + side * DircmSettings.Decoy + Vector3.up * (DircmSettings.Decoy / 3f);
            // Without a target the radar guided ones fly on to where they last knew it, moving as they last knew: all of that is theirs to be wrong about.
            if (m.seeker is ARHSeeker a) { m.SetTarget(null); a.radarLockEstablished = false; a.knownPos = at.ToGlobalPosition(); a.knownVel = speed; a.knownAccel = Vector3.zero; return; }
            if (m.seeker is SARHSeeker r) { m.SetTarget(null); r.targetTransform = null; r.knownPos = at.ToGlobalPosition(); r.knownVel = speed; r.knownAccel = Vector3.zero; return; }
            if (!(m.seeker is IRSeeker s)) return;
            var g = new GameObject("dircm false target"); g.transform.SetParent(Datum.origin, false); g.transform.position = at;
            FalseTarget f = g.AddComponent<FalseTarget>(); f.Speed = speed;
            s.LoseLock();                                             // first: it also stops listening for flares, and the warning goes out for everyone
            s.IRTarget = new IRSource(g.transform, 1f, true);
        }

        // --- what became of each missile, for the log; also without the extra, to compare

        private void Notice(Missile m)
        {
            if (!Ours(m)) return;
            foreach (Track t in tracks) if (t.M == m) return;
            var n = new Track { M = m, Name = (m.definition != null ? m.definition.unitName : "missile") + " " + m.persistentID, From = Vector3.Distance(m.transform.position, Craft.transform.position), Need = m.seeker is IRSeeker ? 0f : DircmSettings.Radar }; tracks.Add(n);
            Vector3 way = Craft.transform.InverseTransformPoint(m.transform.position).normalized; float beside = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, above = Mathf.Asin(Mathf.Clamp(way.y, -1f, 1f)) * Mathf.Rad2Deg;
            Say($"{n.Name} ({m.seeker.GetSeekerType()}{(n.Need > 0f ? $", takes {n.Need:0.0} s of beam" : "")}) seen {n.From:0} m away, {Mathf.Abs(beside):0} deg {(beside < 0f ? "left" : "right")} of the nose and {Mathf.Abs(above):0} deg {(above < 0f ? "below" : "above")} it, {(fitted ? "DIRCM fitted" : "no DIRCM")}, own speed {Craft.cockpit.rb.linearVelocity.magnitude:0} m/s");
        }

        private void Follow(float dt)
        {
            for (int i = tracks.Count - 1; i >= 0; i--)
            {
                Track t = tracks[i]; bool gone = t.M == null || t.M.disabled;
                if (!gone)
                {
                    if (t.Broken < 0f && t.M.targetID != Craft.persistentID) t.Lost = true;
                    Vector3 off = t.M.transform.position - Craft.transform.position, v = t.M.rb.linearVelocity - Craft.cockpit.rb.linearVelocity;
                    float when = Mathf.Clamp(-Vector3.Dot(off, v) / Mathf.Max(v.sqrMagnitude, 1f), 0f, dt); t.Last = off.magnitude; t.Closest = Mathf.Min(t.Closest, (off + v * when).magnitude); continue;
                }
                Say($"{t.Name} is gone. Closest {t.Closest:0} m, last seen {t.Last:0} m away. {(t.Broken >= 0f ? $"Turned away by the DIRCM at {t.Broken:0} m" : t.Lost ? "Lost its lock to flares, chaff or terrain" : "Never lost its lock")}; {t.Beam:0.0} s of beam{(t.First >= 0f ? $" from {t.First:0} m on, {t.Changes} change(s) of head" : "")}. Helicopter {(Craft.disabled ? "lost" : "still flying")}.");
                tracks.RemoveAt(i);
            }
        }

        private static void Say(string text) { if (DircmSettings.Log) Heli.Log.LogInfo("DIRCM: " + text); }
    }

    /// <summary>What a turned away missile follows: nothing to see, moves off and goes away by itself.</summary>
    internal sealed class FalseTarget : MonoBehaviour
    {
        internal Vector3 Speed; private float left = 25f;
        private void FixedUpdate() { transform.position += Speed * Time.fixedDeltaTime; if ((left -= Time.fixedDeltaTime) <= 0f) Destroy(gameObject); }
    }
}
