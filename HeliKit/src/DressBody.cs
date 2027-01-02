using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

namespace HeliKit
{
    internal static partial class Dress
    {
        internal static bool LogSpawn = true;

        private static void Body(Aircraft craft, AeroPart[] all)
        {
            var b = craft.gameObject.AddComponent<HeliBody>();
            b.Key = Heli.Key; b.Craft = craft; b.Parts = all; b.Arms = arms.Select(a => a.arm).ToArray(); b.ArmWheels = arms.Select(a => a.wheel).ToArray(); b.Hubs = legs.Select(l => l.hub).ToArray(); b.Swings = legs.Select(l => l.swing).ToArray(); b.Legs = legs.Select(l => l.leg).ToArray(); b.Sleeves = legs.Select(l => l.sleeve).ToArray(); b.SleeveRoom = legs.Select(l => l.room).ToArray(); b.LegTops = legs.Select(l => l.hub.InverseTransformPoint(l.top)).ToArray(); b.Fit = Heli.Fit; b.Behind = DoorsBack != null ? Get(DoorsBack) : null; if (Fold != null) { b.Folds = Get(Fold.Value.Part); b.FoldOn = Get(Fold.Value.On); b.FoldAt = b.FoldOn.transform.InverseTransformPoint(World(Fold.Value.At)); b.FoldPull = Fold.Value.Pull; }
            b.Doors = doors.Select(d => d.door).ToArray(); b.DoorSide = doors.Select(d => d.door.name.Contains("_L ") ? CabinDoors.Left : CabinDoors.Right).ToArray(); b.DoorWay = doors.Select(d => d.way).ToArray(); b.DoorOut = doors.Select(d => d.outward).ToArray();
            // Per kilogram: fuel and weapons only come aboard after the game has made the bodies, and leave again in flight (HeliBody.FixedUpdate).
            b.Spread = all.Select(p => { Vector3 s = Parts[p.transform == craft.transform ? RootName : p.name].Size; return new Vector3(s.y * s.y + s.z * s.z, s.x * s.x + s.z * s.z, s.x * s.x + s.y * s.y) / 12f; }).ToArray();
        }

        internal static bool AnyFlying() => Object.FindObjectsByType<HeliBody>(FindObjectsInactive.Include, FindObjectsSortMode.None).Any(b => b.transform.root.name != Heli.Key + " templates");
    }

    /// <summary>On every helicopter of ours: weight and turning inertia as meant, no part pushing another away while they hold together, the gear lever by height, legs that follow their wheels. Its fields are Unity's own kinds, so that spawning copies them.</summary>
    internal sealed class HeliBody : MonoBehaviour
    {
        public string Key;
        public Aircraft Craft;
        public AeroPart[] Parts;
        public Vector3[] Spread;
        public Transform[] Arms, ArmWheels;
        public Transform[] Hubs, Swings, Legs, Sleeves; public float[] SleeveRoom; public Vector3[] LegTops;      // legs that lean: what the game moves, the wheel on its arm, the sliding leg; its upper end from the hub when parked
        public Transform[] Doors; public Vector3[] DoorWay, DoorOut; public int[] DoorSide;      // 1 right, 2 left: as bits
        public Vector3 Fit; public AeroPart Behind, Folds, FoldOn; public Vector3 FoldAt; public float FoldPull;

        private int told, tells;      // which doors were told something, and which of them to open
        /// <summary>The cabin doors that are to stand open, each for itself: as this helicopter was told, else as the setting says; and whatever someone needs open.</summary>
        internal int OpenDoors => (Dress.DoorsOpen ? CabinDoors.Both & ~told : 0) | tells | HeldDoors;
        internal void Tell(int side, bool open, bool atOnce) { told |= side; if (open) tells |= side; else tells &= ~side; if (atOnce) Snap(side); }
        private void Snap(int sides) { int open = OpenDoors; for (int i = 0; i < Doors.Length; i++) if (Doors[i] != null && (DoorSide[i] & sides) != 0) Doors[i].localPosition = (open & DoorSide[i]) != 0 ? DoorWay[i] : Vector3.zero; }

        /// <summary>Someone needs these doors open, whatever was chosen.</summary>
        internal int HeldDoors { get { int d = 0; for (int i = 0; i < holders.Count; i++) if (holders[i].who != null) d |= holders[i].sides; return d; } }
        private readonly List<(Object who, int sides)> holders = new List<(Object, int)>();      // what hangs or sits in the doors: ropes, a door team, both
        internal Object Roped;      // the ropes that hang there now
        internal void LetGo(Object holder) => holders.RemoveAll(h => h.who == holder);
        internal void OpenAtOnce(Object holder, int sides) { KeepOpen(holder, sides); Snap(sides); }
        /// <summary>The same, but they slide open as if by hand.</summary>
        internal void KeepOpen(Object holder, int sides) { holders.RemoveAll(h => h.who == null || h.who == holder); holders.Add((holder, sides)); }
        /// <summary>These doors are all the way back.</summary>
        internal bool Wide(int sides) { for (int i = 0; i < Doors.Length; i++) if (Doors[i] != null && (DoorSide[i] & sides) != 0 && (Doors[i].localPosition - DoorWay[i]).sqrMagnitude > 0.0025f) return false; return true; }
        private bool high; private float nextLook; private Vector3[] armRest, hubRest; private float[] weighed;

        private void Awake()
        {
            Craft.onSetPhysicsLod += Weigh;
            // Every part is a body of its own when flown by the player. The game keeps only parts that share a joint from colliding, and side by side ones of ours overlap, an engine and its cowling by 27 cm.
            own = GetComponentsInChildren<Collider>(true).Where(c => c.enabled && c.gameObject.activeInHierarchy && !c.isTrigger).ToArray();
            owner = own.Select(c => System.Array.IndexOf(Parts, c.GetComponentInParent<AeroPart>(true))).ToArray(); group = new int[Parts.Length];      // now: later the parts are no longer below each other
            foreach (AeroPart p in Parts) if (p != null) { p.onJointBroken += Loose; p.OnDetach += Loose; }
            if (Folds != null && FoldOn != null) { foldHere = Folds.transform.InverseTransformPoint(FoldOn.transform.TransformPoint(FoldAt)); foldTurn = Quaternion.Inverse(FoldOn.transform.rotation) * Folds.transform.rotation; }
            root = System.Array.Find(Parts, p => p != null && p.transform == transform); if (root != null) root.onApplyDamage += Crushed; Craft.onDisableUnit += Down;
            for (int i = 0; i < own.Length; i++) for (int k = i + 1; k < own.Length; k++) Physics.IgnoreCollision(own[i], own[k], true);
            if (Dress.DoorsOpen) for (int i = 0; i < Doors.Length; i++) Doors[i].localPosition = DoorWay[i];
            tanks = Parts.Select(p => p != null ? p.GetComponent<FuelTank>() : null).ToArray(); dry = new Vector3[Parts.Length]; full = new Vector3[Parts.Length];
            for (int i = 0; i < Parts.Length; i++)
            {
                if (tanks[i] == null || Parts[i].centerOfMass == null || !Dress.TankAlong.HasValue) { tanks[i] = null; continue; }
                dry[i] = Parts[i].centerOfMass.localPosition; Vector3 at = transform.InverseTransformPoint(Parts[i].centerOfMass.position); at.z = Dress.TankAlong.Value + Fit.z;
                full[i] = Parts[i].centerOfMass.parent.InverseTransformPoint(transform.TransformPoint(at));
            }
            armRest = Arms.Select((a, i) => transform.InverseTransformVector(ArmWheels[i].position - a.position)).ToArray(); hubRest = Hubs.Select(h => h.localPosition).ToArray();
        }

        private void OnDestroy()
        {
            if (torn != null) foreach (Material m in torn.Values) Destroy(m);
            if (Craft != null) { Craft.onSetPhysicsLod -= Weigh; Craft.onDisableUnit -= Down; }
            if (Parts != null) foreach (AeroPart p in Parts) if (p != null) { p.onJointBroken -= Loose; p.OnDetach -= Loose; } if (root != null) root.onApplyDamage -= Crushed;
        }

        // --- what has broken off

        private Collider[] own; private int[] owner, group; private bool loose, wrecked; private AeroPart root;
        private void Loose(UnitPart p) => loose = true;
        /// <summary>
        /// Pieces that no longer hang together meet each other again, or a torn-off engine sinks through the roof into the cabin. Asked when a joint breaks: the game calls a part lost only half a metre later.
        /// Where their shapes still overlap they are pushed apart slowly instead of being shot away.
        /// </summary>
        private void Part()
        {
            loose = false; if (own == null) return; TwoSided(); for (int i = 0; i < group.Length; i++) group[i] = i;
            for (int i = 0; i < Parts.Length; i++)
            {
                AeroPart p = Parts[i]; if (p == null) continue;
                if (p.HasSimplePhysics()) { if (p.attachInfo.Valid && !p.attachInfo.Broken) Join(i, p.attachInfo.ParentPart); }
                else foreach (PartJoint j in p.joints) if (j.joint != null) Join(i, j.connectedPart);
            }
            Hang(); int main = root != null ? Of(System.Array.IndexOf(Parts, root)) : -1;
            for (int i = 0; i < Parts.Length; i++) if (Parts[i] != null && Of(i) != main && Parts[i].rb != null && Parts[i].rb != Craft.rb) Parts[i].rb.maxDepenetrationVelocity = Apart;
            // An open door's rail is on the hull behind the cabin.
            int back = Behind != null ? System.Array.IndexOf(Parts, Behind) : -1;
            if (back >= 0 && Of(back) != main) for (int i = 0; i < Doors.Length; i++) if (Doors[i] != null && (Doors[i].localPosition - DoorWay[i]).sqrMagnitude < 0.25f * DoorWay[i].sqrMagnitude) { Doors[i].SetParent(Behind.transform, true); Doors[i] = null; }
            for (int i = 0; i < own.Length; i++) for (int k = i + 1; k < own.Length; k++)
                if (owner[i] >= 0 && owner[k] >= 0 && Of(owner[i]) != Of(owner[k]) && own[i] != null && own[k] != null && Physics.GetIgnoreCollision(own[i], own[k])) Physics.IgnoreCollision(own[i], own[k], false);
        }
        /// <summary>
        /// A boom that snaps in a crash does not fly off: it buckles, hangs by its skin and sinks to the ground. The game knows only whole or gone, so a stiff hinge of ours takes over where its joints have let go.
        /// In the air, or when it is already on its way, it breaks clean.
        /// </summary>
        private void Hang()
        {
            int i = System.Array.IndexOf(Parts, Folds), k = System.Array.IndexOf(Parts, FoldOn); if (Folds == null || FoldOn == null || i < 0 || k < 0) return;
            if (!folded && Of(i) != Of(k) && Folds.rb != null && FoldOn.rb != null && Folds.rb != FoldOn.rb)
            {
                folded = true; Vector3 at = FoldOn.transform.TransformPoint(FoldAt);
                if (Craft.radarAlt > 4f || Quaternion.Angle(Quaternion.Inverse(FoldOn.transform.rotation) * Folds.transform.rotation, foldTurn) > 12f || (Folds.transform.InverseTransformPoint(at) - foldHere).sqrMagnitude > 0.09f) return;
                fold = Folds.gameObject.AddComponent<ConfigurableJoint>(); fold.connectedBody = FoldOn.rb; fold.anchor = foldHere; fold.axis = Folds.transform.InverseTransformDirection(transform.right); fold.secondaryAxis = Folds.transform.InverseTransformDirection(transform.up);
                fold.xMotion = fold.yMotion = fold.zMotion = ConfigurableJointMotion.Locked; fold.angularXMotion = fold.angularYMotion = fold.angularZMotion = ConfigurableJointMotion.Limited;
                fold.lowAngularXLimit = new SoftJointLimit { limit = -40f }; fold.highAngularXLimit = new SoftJointLimit { limit = 40f }; fold.angularYLimit = fold.angularZLimit = new SoftJointLimit { limit = 25f };
                fold.angularXDrive = fold.angularYZDrive = new JointDrive { positionDamper = 12000f, maximumForce = 60000f }; fold.breakForce = FoldPull * Random.Range(0.4f, 1f); fold.breakTorque = float.PositiveInfinity;      // never twice the same: torn off in one crash, hanging on crooked in the next
            }
            if (fold != null) Join(i, FoldOn);
        }
        private ConfigurableJoint fold; private bool folded; private Vector3 foldHere; private Quaternion foldTurn;
        private const float Apart = 2f;      // m/s; tried in Unity's own physics, unity
        /// <summary>Our skins are single sheets, painted on the outside only. Nobody sees that while all is whole, and it costs nothing; from the first break on this helicopter's are painted on both sides.</summary>
        private void TwoSided()
        {
            if (torn != null) return; torn = new Dictionary<Material, Material>(); var drawn = new List<Renderer>();
            foreach (AeroPart p in Parts)
            {
                if (p == null) continue; p.GetComponentsInChildren(true, drawn);
                foreach (Renderer r in drawn)
                {
                    if (!(r is MeshRenderer)) continue; Material[] ms = r.sharedMaterials; bool any = false;
                    for (int i = 0; i < ms.Length; i++)
                    {
                        Material m = ms[i]; if (m == null || !m.name.StartsWith(Heli.Key + " ", System.StringComparison.Ordinal) || !Dress.SingleSheets.Contains(m.name.Substring(Heli.Key.Length + 1)) || !m.HasProperty("_Cull") || m.GetFloat("_Cull") != (float)UnityEngine.Rendering.CullMode.Back) continue;
                        if (!torn.TryGetValue(m, out Material both)) { torn[m] = both = new Material(m) { hideFlags = HideFlags.HideAndDontSave }; both.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off); }
                        ms[i] = both; any = true;
                    }
                    if (any) r.sharedMaterials = ms;
                }
            }
        }
        private Dictionary<Material, Material> torn;
        private int Of(int i) { while (group[i] != i) i = group[i]; return i; }
        private void Join(int i, UnitPart to) { int k = System.Array.IndexOf(Parts, to as AeroPart); if (k >= 0) group[Of(i)] = Of(k); }

        /// <summary>The hull has nothing left after hitting the ground: then neither have the engines and the gearbox. The game asks only the parts they sit on, which a hard fall leaves untouched, and one could fly away.</summary>
        private void Crushed(UnitPart.OnApplyDamage e) { if (e.impactDamage > 0f && e.hitPoints <= 0f) Wreck(); }
        /// <summary>Nobody left to shut it down: on the ground it stops, in the air it falls as it is.</summary>
        private void Down(Unit u) { if (Craft.radarAlt < 1.5f) Wreck(); }
        private void Wreck()
        {
            if (wrecked) return; wrecked = true;
            foreach (AeroPart p in Parts)
            {
                if (p == null) continue; foreach (TurbineEngine t in p.GetComponentsInChildren<TurbineEngine>(true)) if (t.operable) t.KillEngine();
                RotorShaft s = p.GetComponentInChildren<RotorShaft>(true); if (s != null) { s.condition = 0f; Rotor.Seize(s); }
            }
        }

        private FuelTank[] tanks; private Vector3[] dry, full;
        /// <summary>The fuel weighs where the real tanks are, and less as it burns: a part's centre of mass lies between its own and its tank's.</summary>
        private void Fuel(int i)
        {
            AeroPart p = Parts[i]; if (tanks == null || tanks[i] == null || p == null || p.centerOfMass == null || p.mass <= 0f) return;
            p.centerOfMass.localPosition = Vector3.Lerp(dry[i], full[i], tanks[i].fuelMass / p.mass);
        }

        /// <summary>With single bodies the game works inertia out from the colliders, and forgets the root's centre of mass.</summary>
        private void Weigh()
        {
            for (int i = 0; i < Parts.Length; i++) Fuel(i);      // with one body the game works it out from these right after this
            if (Craft.simplePhysics) return;
            weighed = new float[Parts.Length];
            for (int i = 0; i < Parts.Length; i++)
            {
                AeroPart p = Parts[i]; if (p == null || p.rb == null || p.IsDetached() || p.rb.gameObject != p.gameObject) continue;
                p.rb.centerOfMass = p.transform.InverseTransformPoint(p.CenterOfMass.position);
                p.rb.inertiaTensorRotation = Quaternion.identity; p.rb.inertiaTensor = Spread[i] * p.rb.mass; weighed[i] = p.rb.mass;
            }
        }

        /// <summary>Fuel, weapons and lost wheels change a part's mass, but the engine leaves an inertia once set as it is. A heavy load on a light wing would then swing on its joint.</summary>
        private void FixedUpdate()
        {
            if (loose) Part();
            if (weighed == null || Craft.simplePhysics) return;
            for (int i = 0; i < Parts.Length; i++)
            {
                AeroPart p = Parts[i]; if (weighed[i] <= 0f || p == null || p.rb == null || p.IsDetached() || p.rb.gameObject != p.gameObject) continue;
                float m = p.rb.mass; if (Mathf.Abs(m - weighed[i]) <= 0.01f * weighed[i]) continue;
                p.rb.inertiaTensor = Spread[i] * m; weighed[i] = m;
                if (tanks[i] != null) { Fuel(i); p.rb.centerOfMass = p.transform.InverseTransformPoint(p.centerOfMass.position); }
            }
        }

        private IEnumerator Start()
        {
            high = !Craft.gearDeployed;
            if (!Dress.LogSpawn) yield break;
            yield return new WaitForSeconds(0.1f); if (!GameManager.IsLocalAircraft(Craft)) yield break;
            Dump("at spawn", true);
            yield return new WaitForSeconds(3f); Dump("3 s later", false);
        }

        /// <summary>Centre of mass of what still hangs together, in the world, and how it moves.</summary>
        internal void Middle(out Vector3 at, out Vector3 v, out float kg)
        {
            at = v = Vector3.zero; kg = 0f; for (int i = 0; i < Parts.Length; i++) { AeroPart p = Parts[i]; if (p == null || p.rb == null || p.IsDetached()) continue; float w = p.mass; Vector3 c = p.CenterOfMass.position; at += c * w; v += p.rb.GetPointVelocity(c) * w; kg += w; }
            if (kg > 0f) { at /= kg; v /= kg; } else at = transform.position;
        }

        private void Update()
        {
            if (CabinDoors.Key != null && CabinDoors.Key() && GameManager.IsLocalAircraft(Craft)) CabinDoors.Press(this);
            if (Time.time < nextLook || Dress.LeverUp <= 0f) return;
            nextLook = Time.time + 0.25f;
            if (!GameManager.IsLocalAircraft(Craft) || Craft.disabled || !Craft.LocalSim) return;
            bool now = high ? !(Craft.radarAlt < Dress.LeverDown && Craft.speed < Dress.LeverSlow) : Craft.radarAlt > Dress.LeverUp;
            if (now == high) return;
            // Only on the way past, so the player's own hand on the lever counts in between; and not while it moves, when the game doesn't listen.
            if (Craft.gearState != LandingGear.GearState.LockedExtended && Craft.gearState != LandingGear.GearState.LockedRetracted) return;
            high = now; if (Craft.gearDeployed == now) Craft.SetGear(!now);
        }

        /// <summary>A sliding door leaves its frame sideways before it runs back, and only goes in again once it is at the front: straight across it would cut through the hull's side.</summary>
        private void Slide(int i, bool open)
        {
            Vector3 at = Doors[i].localPosition, outward = DoorOut[i], along = DoorWay[i] - outward; bool off = Vector3.Dot(at - outward, outward) > -1e-5f, front = Vector3.Dot(at, along) < 1e-4f;
            Vector3 to = open ? off ? DoorWay[i] : at + outward - Vector3.Project(at, outward) : front ? Vector3.zero : outward;
            Doors[i].localPosition = Vector3.MoveTowards(at, to, Time.deltaTime * (off && !front ? 1f : 0.25f));
        }

        private void LateUpdate()
        {
            int open = OpenDoors; for (int i = 0; i < Doors.Length; i++) if (Doors[i] != null) Slide(i, (open & DoorSide[i]) != 0);
            for (int i = 0; i < Hubs.Length; i++)
            {
                if (Hubs[i] == null || Swings[i] == null || Legs[i] == null) continue; int a = System.Array.IndexOf(ArmWheels, Swings[i]); if (a < 0 || Arms[a] == null || !Swings[i].IsChildOf(Arms[a].parent)) continue;      // broken off: it stays as it was
                // Round the arm's pivot at its own length, and the leg from its upper end to the axle.
                float up = Hubs[i].localPosition.y - hubRest[i].y, y = armRest[a].y + up, r = armRest[a].y * armRest[a].y + armRest[a].z * armRest[a].z, ahead = -Mathf.Sqrt(Mathf.Max(r - y * y, 0f)) - armRest[a].z;
                Vector3 axle = new Vector3(0f, 0f, ahead), top = LegTops[i] - new Vector3(0f, up, 0f), now = axle - top; Quaternion lean = Quaternion.Euler((Mathf.Atan2(-LegTops[i].z, LegTops[i].y) - Mathf.Atan2(now.z, -now.y)) * Mathf.Rad2Deg, 0f, 0f);      // fore and aft only
                Swings[i].localPosition = axle; Legs[i].localPosition = axle; Legs[i].localRotation = lean;
                if (Sleeves[i] != null) { Sleeves[i].localPosition = top + lean * (Vector3.up * Mathf.Max(0f, LegTops[i].magnitude - now.magnitude - SleeveRoom[i]) - LegTops[i]); Sleeves[i].localRotation = lean; }
            }
            for (int i = 0; i < Arms.Length; i++)
            {
                if (Arms[i] == null || ArmWheels[i] == null || !ArmWheels[i].IsChildOf(Arms[i].parent)) continue;      // the last: a wheel broken off rolls away on its own
                // The arm trails back from its pivot.
                Transform part = Arms[i].parent; Vector3 to = part.InverseTransformVector(ArmWheels[i].position - Arms[i].position), rest = armRest[i];
                Arms[i].localRotation = Quaternion.Euler((Mathf.Atan2(to.y, -to.z) - Mathf.Atan2(rest.y, -rest.z)) * Mathf.Rad2Deg, 0f, 0f);
            }
        }

        /// <summary>What a test flight has to show, in one piece for the log. Places in model space.</summary>
        private void Dump(string when, bool parts)
        {
            CultureInfo c = CultureInfo.InvariantCulture; var s = new StringBuilder(); float kg = 0f; Vector3 middle = Vector3.zero;
            string V(Vector3 v) => string.Format(c, "({0:0.00} {1:0.00} {2:0.00})", v.x, v.y, v.z);
            foreach (AeroPart p in Parts)
            {
                if (p == null) { s.Append("\n  a part is gone"); continue; }
                Vector3 at = transform.InverseTransformPoint(p.CenterOfMass.position) - Fit; float m = p.mass; kg += m; middle += at * m;
                if (parts) s.Append(string.Format(c, "\n  {0} at {1}, mass {2:0} at {3}, inertia {4}, drag {5:0.00}, wing {6:0.00}{7}", p.name, V(transform.InverseTransformPoint(p.transform.position) - Fit), m, V(at),
                    p.rb != null ? V(p.rb.inertiaTensor) : "-", p.dragArea, p.wingArea, p.IsDetached() ? " DETACHED" : ""));
            }
            middle /= Mathf.Max(kg, 1f);
            s.Insert(0, string.Format(c, "{0} {1}: {2:0} kg, centre of mass {3}, {4}, root {5:0.00} m over the ground (spawn {6:0.00}), radar height {7:0.00}, pitch {8:0.0}, roll {9:0.0}, lever {10}, fuel {11:0} kg, {12} colliders",
                Key, when, kg, V(middle), Craft.simplePhysics ? "one body" : "single bodies", Craft.radarAlt + Craft.definition.spawnOffset.y, Craft.definition.spawnOffset.y, Craft.radarAlt, Angle(transform.eulerAngles.x), Angle(transform.eulerAngles.z), Craft.gearState,
                Craft.GetFuelTanks().Where(t => t != null).Sum(t => t.fuelMass), Parts.Where(p => p != null).SelectMany(p => p.GetComponentsInChildren<Collider>(true)).Distinct().Count()));
            foreach (LandingGear g in Resources.FindObjectsOfTypeAll<LandingGear>())
                if (g.aircraft == Craft) s.Append(string.Format(c, "\n  {0}: pressed in {1:0.000} of {2:0.00} m, {3:0} N, {4}", g.gearHinge != null ? g.gearHinge.name : g.name, g.compressionDistance, g.suspensionTravel, g.compressionForce + g.dampingForce, g.enabled ? "working" : "OFF"));
            Heli.Log.LogInfo(s.ToString());
        }
        private static float Angle(float a) => a > 180f ? a - 360f : a;
    }
}
