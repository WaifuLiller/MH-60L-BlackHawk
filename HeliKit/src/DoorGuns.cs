using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HeliKit
{
    /// <summary>Numbers of a mod's window guns, set before Registry.Register.</summary>
    internal static class DoorGunSettings
    {
        /// <summary>Heading from the nose on the right side (the left mirrors it), elevation, half angle; degrees.</summary>
        internal readonly struct Cone
        {
            internal readonly float Heading, Elevation, Half;
            internal Cone(float heading, float elevation, float half) { Heading = heading; Elevation = elevation; Half = half; }
        }

        internal sealed class Gun
        {
            internal string Id, Name, Short, Text, Sound;      // Sound: its own recordings (Sounds.Gun), played as they are, without Pitch; Cabin: loudness of the second set for the cockpit (CabinSound); Far, FarReach: loudness of the third, for far away, and metres where it is gone (FarSound)
            internal float Rate, Reload, Empty, Speed, Range, Spread, Recoil, Surface, Air, Cost, Pitch = 1f, Volume = 0.6f, Cabin = 1f, Far = 1f, FarReach = 6000f, Muzzle = 0.7f, Spin, TracerSize = 0.6f;
            internal float Fire;            // scale of its simulated flame, 1 = M134; 0: only the game's small flash
            internal Vector3 Grip;          // the bar the right hand holds, in the gun's own frame (the left mirrors it): a rigged gunner takes hold of it
            internal Vector3 Feed;          // where the bending ammunition chute goes in, same frame; zero: none
            internal Vector3 Drop;          // where the cases fall out, and the links too unless they have their own place
            internal Vector3 Throw;         // how fast and which way the cases leave there, m/s in the same frame; zero: loosely down and out
            internal Vector3 Links, LinksThrow;      // the same for the links; zero: with the cases
            internal int Belt, Spare, Tracer = 5;
            internal bool Rotary;           // sounds and barrels from the game's rotary gun
            internal bool Locked;           // pinned pointing straight ahead: no turret, both sides one weapon under the pilot's trigger
            internal string Pieces;         // the gun whose pieces of the model it wears; null: its own Id
            /// <summary>The same gun pinned forward, as a choice of its own.</summary>
            internal Gun Pinned(string id, string name, string brief, string text) { var g = (Gun)MemberwiseClone(); g.Id = id; g.Name = name; g.Short = brief; g.Text = text; g.Locked = true; g.Pieces = Pieces ?? Id; return g; }
        }

        internal static float Forward = 80f, Aft = 80f, Up = 0f, Down = 60f, TraverseRate = 45f, ElevationRate = 30f;      // swing from straight out of the side
        internal static Vector3 FeedFrom;                                                                                  // model space, right side: where that chute starts at the sill
        internal static Vector3 FeedBox; internal static float FeedRise, FeedBack;                                           // the stiff piece before it: where it leaves the ammunition box, how far it aims straight up there and straight out at the sill
        internal static Cone[] Blind = Array.Empty<Cone>();                                                                // never fired into
        internal static Gun[] Guns = Array.Empty<Gun>();
        internal static float FarFrom = 16f, GoneFrom = 800f;      // metres (at a 60 degree view) where a gun that has them changes to its _lod1 pieces, and where it is no longer drawn
        internal static float RoundMass = 0.03f, Pierce = 100f, Armor = 2f;
    }

    /// <summary>
    /// A gun in each window, made from the game's own door gun (the Ibis's): its turret, its sounds, its flash, and its shape when the model has no piece of kind "gun". Every gun is there twice, left and right, each with
    /// its own WeaponInfo: the game makes one station for each, so each side aims and fires alone and only the side picked by the player is his; the other one's gunner goes on by himself.
    /// What it can never hit is worked out here in Cones, and proved offline by the mod's check_guns.py, which copies that method: change both.
    /// </summary>
    internal static class DoorGuns
    {
        /// <summary>For Stores, which puts all places in order. Null when this Fit failed.</summary>
        internal static HardpointSet Left, Right;

        private const string Stock = "Turret_12.7mm_door", StockRotary = "12.7mmRotaryTurret";
        private static string HolderName => Heli.Key + " guns";
        internal static string PlaceName(bool right) => Heli.Key + " door gun " + (right ? "R" : "L");
        /// <summary>The numbers a gun in use was made from; null when it is none of ours.</summary>
        internal static DoorGunSettings.Gun Of(WeaponInfo info)
        {
            if (info == null) return null; if (!ReferenceEquals(asked, DoorGunSettings.Guns) || known.Count >= 512) { known.Clear(); asked = DoorGunSettings.Guns; }      // another list of guns; or so many that most must be gone
            if (!known.TryGetValue(info, out DoorGunSettings.Gun g)) known.Add(info, g = Named(info)); return g;
        }
        // Asked for the first step of every round of every gun in the game, and the names are new strings each time: so each is looked at once, those that are not ours too.
        private static readonly Dictionary<WeaponInfo, DoorGunSettings.Gun> known = new Dictionary<WeaponInfo, DoorGunSettings.Gun>(); private static DoorGunSettings.Gun[] asked;
        private static DoorGunSettings.Gun Named(WeaponInfo info) => DoorGunSettings.Guns.FirstOrDefault(g => info.name.StartsWith(Heli.Key + "_" + g.Id + "_", StringComparison.Ordinal));
        internal const string RightPlace = "Right Door Gun", LeftPlace = "Left Door Gun";
        /// <summary>What to hang up on the right when the left one's gun was chosen there; null when nothing has to change.</summary>
        internal static WeaponMount Mirror(HardpointSet set, WeaponMount chosen)
        {
            if (chosen == null || set.name != RightPlace) return null; DoorGunSettings.Gun g = DoorGunSettings.Guns.FirstOrDefault(x => chosen.jsonKey == Name(x.Id, false));
            return g != null && Encyclopedia.WeaponLookup.TryGetValue(Name(g.Id, true), out WeaponMount m) ? m : null;
        }
        /// <summary>The game's name of a gun of ours. Missions store the left one's for both sides.</summary>
        internal static string Name(string id, bool right) => Heli.Key + "_" + id + (right ? "_R" : "_L");

        internal static void Fit(Aircraft craft, AircraftDefinition basis, AircraftDefinition def, Encyclopedia e)
        {
            Left = Right = null; known.Clear(); pinned.Clear();
            WeaponMount stock = Stores.Find(Stock, "turret_12.7mm_door") ?? throw new Exception("the game has no " + Stock), rotary = Stores.Find(StockRotary, "turret_12.7mm_rotary");
            // A former build's templates; guns already flying are copies and stay.
            foreach (GameObject g in Resources.FindObjectsOfTypeAll<GameObject>()) if (g != null && g.name == HolderName && g.transform.parent == null) UnityEngine.Object.Destroy(g);
            var holder = new GameObject(HolderName); holder.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(holder);
            Left = Side(craft, e, stock, rotary, holder.transform, false); Right = Side(craft, e, stock, rotary, holder.transform, true);
        }

        /// <summary>Takes the guns out of the game's lists again. Those flying keep their own copies of everything but the shapes.</summary>
        internal static WeaponMount[] Remove(Encyclopedia e)
        {
            var mine = new List<WeaponMount>(); known.Clear();
            foreach (DoorGunSettings.Gun g in DoorGunSettings.Guns) foreach (bool right in new[] { false, true })
                if (Encyclopedia.WeaponLookup.TryGetValue(Name(g.Id, right), out WeaponMount m) && m != null) { mine.Add(m); e.weaponMounts.Remove(m); Encyclopedia.WeaponLookup.Remove(m.jsonKey); }
            foreach (GameObject h in Resources.FindObjectsOfTypeAll<GameObject>()) if (h != null && h.name == HolderName && h.transform.parent == null) UnityEngine.Object.Destroy(h);
            return mine.ToArray();
        }

        private static HardpointSet Side(Aircraft craft, Encyclopedia e, WeaponMount stock, WeaponMount rotary, Transform holder, bool right)
        {
            string c = right ? "R" : "L"; Model.Mark mark = Dress.Mark("gun_door_" + c) ?? throw new Exception("no marker gun_door_" + c);
            AeroPart part = Dress.Get(mark.Part) ?? throw new Exception("no part " + mark.Part);
            Transform at = Stores.Place(part, PlaceName(right), mark.At, Quaternion.Euler(0f, Rest(right, null), 0f));
            var made = new List<WeaponMount> { null };
            foreach (DoorGunSettings.Gun g in DoorGunSettings.Guns) made.Add(Make(craft, e, g, stock, g.Rotary ? rotary : null, holder, at, mark, right));
            // The menu joins two places into one, with a button to split them, while both have the very same thing: so the right one offers the left ones, and Mirror hangs up its own.
            return Stores.Set(right ? RightPlace : LeftPlace, "Door Guns", right, right ? Left.weaponOptions.ToList() : made, part, at, right ? 2 : 4);
        }

        // --- where it may point

        /// <summary>reach: with a stub wing on, what hangs on this side; null without.</summary>
        private static void Sweep(GunReach? reach, out float from, out float to) { from = 90f - DoorGunSettings.Forward; to = reach?.Stop ?? 90f + DoorGunSettings.Aft; }
        /// <summary>The middle of the swing, as the helicopter's own heading.</summary>
        private static float Rest(bool right, GunReach? reach) { Sweep(reach, out float a, out float b); return (right ? 0.5f : -0.5f) * (a + b); }

        /// <summary>
        /// For the game's gunners: a target outside is not theirs. The stops in the mount alone would not do, as they would go on staring at targets on the other side. The first is only a direction: the computer's pilots
        /// turn that way when the swing is narrow. Then one half of the world for either end of the swing, a cap above and one below, and the places to keep clear of. Half a degree inside or outside the stops.
        /// </summary>
        internal static IEnumerable<(DoorGunSettings.Cone cone, bool stayOut)> Cones(GunReach? reach)
        {
            Sweep(reach, out float a, out float b); const float half = 89.5f;
            yield return (new DoorGunSettings.Cone(0.5f * (a + b), 0f, half), false);
            yield return (new DoorGunSettings.Cone(a + 90f, 0f, half), false);
            yield return (new DoorGunSettings.Cone(b - 90f, 0f, half), false);
            yield return (new DoorGunSettings.Cone(0f, 90f, half - DoorGunSettings.Up), true);
            yield return (new DoorGunSettings.Cone(0f, -90f, half - DoorGunSettings.Down), true);
            foreach (DoorGunSettings.Cone c in DoorGunSettings.Blind) yield return (c, true);
            if (reach is GunReach r && r.Under > 0f) yield return (new DoorGunSettings.Cone(StoresSettings.Under.Heading, StoresSettings.Under.Elevation, r.Under), true);
        }

        /// <summary>Sets swing and cones for with or without stub wings, on a template or on a gun in use.</summary>
        internal static void Aim(Turret t, bool right, GunReach? reach)
        {
            Transform swing = t.transform.parent, root = swing.parent; Sweep(reach, out float a, out float b);
            swing.localRotation = Quaternion.Euler(0f, Rest(right, reach) - Rest(right, null), 0f);
            t.traverseRange = 0.5f * (b - a); t.minElevation = -DoorGunSettings.Down; t.maxElevation = DoorGunSettings.Up;
            // Whatever way it pointed, it starts from the middle: the stops have moved.
            t.traverseAngle = 0f; t.transform.localRotation = Quaternion.identity;
            // The stock gun's first cone hangs on the turret's own object, which holds the gun too: only helpers off to the side may go.
            foreach (FiringCone old in t.firingCones)
            {
                Transform o = old.transform;
                if (o != null && !t.transform.IsChildOf(o) && !o.IsChildOf(t.transform)) UnityEngine.Object.DestroyImmediate(o.gameObject);
            }
            Quaternion back = Quaternion.Inverse(Quaternion.Euler(0f, Rest(right, null), 0f)); var cones = new List<FiringCone>();
            foreach (var (c, stayOut) in Cones(reach))
            {
                var g = new GameObject("cone " + cones.Count).transform; g.SetParent(root, false);
                g.localRotation = back * Quaternion.Euler(-c.Elevation, right ? c.Heading : -c.Heading, 0f);
                cones.Add(new FiringCone { transform = g, coneAngle = c.Half, exclusion = stayOut });
            }
            t.firingCones = cones.ToArray();
        }

        // --- the gun

        /// <summary>One WeaponInfo for both sides of a locked gun: the game makes one station of all that share one, so one trigger fires the pair and it gets the fixed gun's sight.</summary>
        private static readonly Dictionary<string, WeaponInfo> pinned = new Dictionary<string, WeaponInfo>();

        private static WeaponMount Make(Aircraft craft, Encyclopedia e, DoorGunSettings.Gun n, WeaponMount stock, WeaponMount rotary, Transform holder, Transform at, Model.Mark mark, bool right)
        {
            string key = Name(n.Id, right); GameObject prefab = UnityEngine.Object.Instantiate(stock.prefab, holder); prefab.name = key; Transform root = prefab.transform;
            Turret turret = prefab.GetComponentInChildren<Turret>(true); Gun gun = prefab.GetComponentInChildren<Gun>(true); Transform traverse = turret.transform, barrel = turret.elevationTransform;
            var swing = new GameObject("swing").transform; swing.SetParent(root, false); traverse.SetParent(swing, false);
            traverse.localPosition = -barrel.localPosition;      // the barrel tips about the marker

            // The game's mount carries a shared info; this side of this gun gets a copy, so nothing of the game's changes.
            // A locked gun shares it with the other side.
            string side = right ? "Right" : "Left"; if (!n.Locked || !pinned.TryGetValue(n.Id, out WeaponInfo info)) info = UnityEngine.Object.Instantiate(gun.info); if (n.Locked) pinned[n.Id] = info;
            info.name = (n.Locked ? Heli.Key + "_" + n.Id + "_both" : key) + "_info"; info.weaponName = n.Locked ? n.Name : side + " " + n.Name; info.shortName = n.Locked ? n.Short : n.Short + (right ? " R" : " L"); info.description = n.Text; if (n.Locked) info.gun = info.boresight = true;
            info.muzzleVelocity = info.maxSpeed = n.Speed; info.pierceDamage = DoorGunSettings.Pierce; info.armorTierEffectiveness = DoorGunSettings.Armor; info.massPerRound = DoorGunSettings.RoundMass; info.costPerRound = 1e-6f;
            info.effectiveness.antiSurface = n.Surface; info.effectiveness.antiAir = n.Air; info.targetRequirements.maxRange = n.Range; info.visibilityWhenFired = 500f; info.useWeaponDoors = false;

            gun.info = info; gun.fireRate = n.Rate; gun.reloadTime = n.Reload; gun.magazineCapacity = n.Belt; gun.magazines = n.Spare; gun.bulletSpread = n.Spread; gun.recoilImpulse = n.Recoil;
            gun.tracerRatio = n.Tracer; gun.tracerSize = n.TracerSize; gun.pitch = n.Pitch; gun.volume = n.Volume; gun.spinTransform = null; gun.spinRate = 0f;
            Gun other = rotary != null && rotary.prefab != null ? rotary.prefab.GetComponentInChildren<Gun>(true) : null;
            if (other != null) { gun.fireStart = other.fireStart; gun.fireSustained = other.fireSustained; gun.fireEnd = other.fireEnd; }
            if (Sounds.Gun(n.Sound, out AudioClip start, out AudioClip loop, out AudioClip end)) { gun.fireStart = start; gun.fireSustained = loop; gun.fireEnd = end; gun.pitch = 1f; CabinSound.Fit(gun, n.Sound, n.Cabin); FarSound.Fit(gun, n.Sound, n.Far, n.FarReach); }

            turret.aimSafetyWeapon = gun;      // it fires only while it points where it was told to
            turret.traverseRate = DoorGunSettings.TraverseRate; turret.elevationRate = DoorGunSettings.ElevationRate;
            Look(craft, n, gun, other, root, traverse, barrel, at, mark, right); Tracers.Fit(gun);
            if (!n.Locked) Aim(turret, right, StoresSettings.Worst);          // a wing's narrow swing until StubWings has seen what hangs on the helicopter
            else
            {
                // Pinned level and parallel to the nose. Without its turret the game takes it for a fixed gun, and no gunner of the computer's asks for it.
                swing.localRotation = Quaternion.Euler(0f, -Rest(right, null), 0f); traverse.localRotation = barrel.localRotation = Quaternion.identity; gun.Safety = false;
                prefab.AddComponent<LockedGun>().Barrel = barrel; UnityEngine.Object.DestroyImmediate(turret);
            }

            // The game takes the gun from the prefab at every spawn, and without one stops loading all other weapons too: better no guns than broken ones.
            if (gun == null || gun.muzzles.Length == 0 || gun.muzzles[0] == null || prefab.GetComponentInChildren<Turret>(true) == null != n.Locked || prefab.GetComponentInChildren<Gun>(true) == null) throw new InvalidOperationException(key + " lost its gun while being built");

            WeaponMount m = Stores.Entry(e, key, stock);
            m.prefab = prefab; m.info = info; m.ammo = n.Belt * (1 + n.Spare); m.mountName = $"{n.Name} ({m.ammo} rounds)"; m.description = n.Text; m.turret = !n.Locked; m.GearSafety = m.GroundSafety = false;
            m.emptyMass = n.Empty; m.mass = n.Empty + m.ammo * info.massPerRound; m.emptyCost = n.Cost; m.drag = m.emptyDrag = 0.05f; m.RCS = m.emptyRCS = 0.02f;
            GunLog.Made(m); return m;
        }

        /// <summary>The game's own gun leaves nothing to draw behind. Only switched off, it was seen again beside the F-4E Phantom II mod (1.5.1).</summary>
        private static void Bare(Transform t)
        {
            if (t.TryGetComponent(out MeshRenderer r)) UnityEngine.Object.DestroyImmediate(r); if (t.TryGetComponent(out MeshFilter f)) UnityEngine.Object.DestroyImmediate(f);
        }

        /// <summary>
        /// The model's pieces of kind "gun" of this side: those with the gun's id in the name if there are any, or else those without any id. "mount" or "arm" stays on the helicopter, "yoke" turns but does not tip, "sight" and "magnifier" sit on the body and shudder with it, "glass" in the name are their panes, the rest moves with the barrel, whose
        /// origin is the point it tips about. Pieces ending in _lod1 take their places further off. A rotary gun without its own pieces gets the game's barrels in place of "barrel".
        /// </summary>
        private static void Look(Aircraft craft, DoorGunSettings.Gun n, Gun gun, Gun other, Transform root, Transform traverse, Transform barrel, Transform at, Model.Mark mark, bool right)
        {
            bool Has(Model.Piece p, string s) => p.Name.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0;
            Model.Piece[] mine = Model.Pieces.Where(p => p.Kind == "gun" && p.Lod == 0 && Dress.Plain(p.Name).EndsWith(right ? "_R" : "_L", StringComparison.Ordinal)).ToArray(), own = mine.Where(p => Has(p, n.Pieces ?? n.Id)).ToArray();
            Model.Piece[] use = own.Length > 0 ? own : mine.Where(p => !DoorGunSettings.Guns.Any(g => Has(p, g.Id))).ToArray();
            Renderer skin = craft.exteriorRenderers.FirstOrDefault(r => r != null); uint mask = skin != null ? skin.renderingLayerMask : 1u; int layer = craft.cockpit.gameObject.layer;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            Transform muzzle = gun.muzzles.Length > 0 ? gun.muzzles[0] : null; float tip = 0f; Transform body = null, spins = null; Transform sight = null; var riding = new List<Transform>(); var near = new List<Renderer>(); var far = new List<Renderer>(); bool two = false; bool cluster = n.Rotary && own.Length == 0 && other != null && other.spinTransform != null;
            if (use.Length > 0)
            {
                Bare(traverse); Bare(barrel);
                // The pieces are placed by their place on the helicopter: stand the gun there for a moment, pointing as it was modelled.
                root.SetPositionAndRotation(at.position, at.rotation); traverse.rotation = mark.Turn;
                foreach (Model.Piece p in use)
                {
                    bool still = Has(p, "mount") || Has(p, "arm"); if (cluster && Has(p, "barrel")) continue;
                    Renderer r = Dress.Show(p, still ? root : Has(p, "yoke") ? traverse : barrel, p.Name, layer, mask, false); Dress.BySkin(p.Name, r.gameObject);
                    if (!still && Has(p, "barrel")) foreach (Vector3 v in p.Mesh.vertices) tip = Mathf.Max(tip, barrel.InverseTransformPoint(r.transform.TransformPoint(v)).z);
                    if (Has(p, "spin")) { gun.spinTransform = spins = r.transform; gun.spinRate = n.Spin; } else if (Has(p, "body")) body = r.transform;
                    bool glass = Has(p, "glass"), fits = Has(p, "sight") || Has(p, "magnifier"); if (glass) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; if (glass || fits) riding.Add(r.transform); if (!glass && Has(p, "sight")) sight = r.transform;
                    // The coarse one hangs on the fine one, so that it turns and shakes with it.
                    string plain = Dress.Plain(p.Name); Model.Piece q = own.Length > 0 ? Model.Pieces.FirstOrDefault(x => x.Kind == "gun" && x.Lod == 1 && Dress.Plain(x.Name) == plain) : null;
                    near.Add(r); if (q != null || !glass) far.Add(q != null ? Dress.Show(q, r.transform, q.Name, layer, mask, false) : r); two |= q != null;
                }
                if (body != null) foreach (Transform t in riding) t.SetParent(body, true);      // they shudder with the gun
                if (own.Length > 0 && n.Feed != Vector3.zero) Chute.Fit(root, near, far, gun, barrel, DoorGunSettings.FeedFrom, n.Feed, right, layer, mask);
                if (two)
                {
                    // Much smaller than the helicopter, so a detail group of its own. Those without coarse pieces are always drawn as they are.
                    const float size = 1.3f; float Share(float metres) => size / (metres * 1.1547f); LODGroup lod = root.gameObject.AddComponent<LODGroup>();
                    lod.SetLODs(new[] { new LOD(Share(DoorGunSettings.FarFrom), near.ToArray()), new LOD(Share(DoorGunSettings.GoneFrom), far.ToArray()) }); lod.localReferencePoint = root.InverseTransformPoint(barrel.position); lod.size = size;
                }
                traverse.localRotation = Quaternion.identity; root.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            }
            else if (cluster) Bare(barrel);
            if (cluster)
            {
                Transform spin = UnityEngine.Object.Instantiate(other.spinTransform.gameObject, barrel).transform; spin.name = "barrels"; spin.localPosition = Vector3.zero; spin.localRotation = Quaternion.identity; spin.localScale = Vector3.one * 0.65f;
                foreach (Transform t in spin.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
                foreach (Renderer x in spin.GetComponentsInChildren<Renderer>(true)) x.renderingLayerMask = mask;
                gun.spinTransform = spin; gun.spinRate = n.Spin;
            }
            if (muzzle == null || use.Length == 0 && !cluster) return;
            muzzle.localPosition = new Vector3(0f, 0f, tip > 0f ? tip : n.Muzzle); muzzle.localRotation = Quaternion.identity; muzzle.localScale = Vector3.one * (n.Fire >= 1f ? 0.9f : 0.6f);      // a smaller flash than the 12.7 mm's
            GunMotion motion = n.Rotary && spins != null ? GunMotion.Fit(gun, barrel, body, spins, n.Spin) : null;
            SightDot.Fit(sight, motion);      // on the sight itself: with that clicked off it does not run at all
            Quaternion model = Quaternion.Inverse(Quaternion.Euler(0f, Rest(right, null), 0f)); GunFire.Fit(gun, n, barrel, muzzle.localPosition.z, layer, mask, motion, root, model * -mark.At, model);
        }
    }

    /// <summary>On a gun pinned forward, in place of the turret: what of it would tip.</summary>
    internal sealed class LockedGun : MonoBehaviour { public Transform Barrel; }
}
