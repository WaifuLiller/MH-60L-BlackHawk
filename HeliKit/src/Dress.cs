using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// Turns the copied base aircraft into ours: this file has the numbers a mod fills in and moves the parts; DressLooks draws them, DressGear does wheels, DressCrew the cockpit, lights and
    /// exhausts, DressBody what is left to do while it flies. All places are in model space (CONTRACT.md) unless they say otherwise.
    /// Parts are placed here once, before anything is hung on them: a later Fit must not move a part again, because shapes and colliders are worked out for this place.
    /// </summary>
    internal static partial class Dress
    {
        /// <summary>One part of the base aircraft as ours needs it.</summary>
        internal sealed class PartNumbers
        {
            internal string Name;
            internal float Mass;                    // kg, without fuel
            internal Vector3 Centre, Size;          // centre of mass; the box its weight is spread over (turning inertia, and the collider when the model has none)
            internal Vector3? At, Turn;             // origin, when it is not the centre of mass; angles
            internal float Drag, Wing;              // m2 as the game counts them: drag = 1/4 rho v2 Drag, so Drag is twice the flat plate area
            internal Vector3? Lift;                 // angles of the lift surface, when the base's do not suit
            internal float Joint = 1f;              // times the base's joint strength
        }

        // Set by the mod before Registry.Register.
        internal static readonly Dictionary<string, PartNumbers> Parts = new Dictionary<string, PartNumbers>();
        internal static readonly Dictionary<string, float> Fuel = new Dictionary<string, float>();      // kg by part; a tank not named here is taken out
        internal static float? TankAlong;       // where the real tanks lie fore and aft, model space: the fuel weighs there, not where the game's tank sits. None: with the part that holds it
        internal static bool OneEngine;             // the right one's power and gauge are taken out; its three parts stay, as the network counts them
        internal static bool KeepJammer = true;     // the base's own radar jammer
        /// <summary>Places the model has no marker for: a piece of the model may be missing, or a mod may not want to draw one.</summary>
        internal static readonly Dictionary<string, Model.Mark> Marks = new Dictionary<string, Model.Mark>();

        internal static void Part(string name, float mass, Vector3 centre, Vector3 size, float drag = 0f, float wing = 0f, float joint = 1f, Vector3? at = null, Vector3? turn = null, Vector3? lift = null)
            => Parts[name] = new PartNumbers { Name = name, Mass = mass, Centre = centre, Size = size, Drag = drag, Wing = wing, Joint = joint, At = at, Turn = turn, Lift = lift };
        /// <summary>What a part, the pilots ("pilot") or the rotor blades ("blade") withstand. A hit takes off what is above the armour, divided by the give, of 100 points; at breaksAt or below the part comes off.</summary>
        internal static void Hard(string name, float pierce, float pierceGive, float blast, float blastGive, float breaksAt = 0f)
            => Armour[name] = new Hardness { Pierce = pierce, PierceGive = pierceGive, Blast = blast, BlastGive = blastGive, BreaksAt = breaksAt };
        internal struct Hardness { internal float Pierce, PierceGive, Blast, BlastGive, BreaksAt; }
        internal static readonly Dictionary<string, Hardness> Armour = new Dictionary<string, Hardness>();      // a part not named keeps the base's

        /// <summary>A part that hangs elsewhere than on the base: it goes when that one goes. Its first joint is to that part, its second to another one, and gives way as soon as `with` breaks loose.</summary>
        internal static void Hang(string part, string on, string also, string with) => Hangs[part] = (on, also, with);
        internal static readonly Dictionary<string, (string On, string Also, string With)> Hangs = new Dictionary<string, (string, string, string)>();
        /// <summary>Model space: where the fire of the tank in this part comes through the skin, and where its fuel drips from.</summary>
        internal static readonly Dictionary<string, (Vector3 Fire, Vector3 Leak)> Burns = new Dictionary<string, (Vector3, Vector3)>();
        internal static readonly HashSet<string> SingleSheets = new HashSet<string>();      // paints of the outer skin; only these are shown on both sides once something has broken off. Lamps, screens and lenses change theirs while they run and are left alone
        /// <summary>Where a broken part goes on hanging by its torn skin, if it breaks on the ground: the part, what it hangs on, the place (model space), the pull that tears it off (N).</summary>
        internal static (string Part, string On, Vector3 At, float Pull)? Fold;
        internal static string DoorsBack;                     // the part the open cabin doors stand on: they go with it when it breaks off
        internal static (Vector3 At, Vector3 Way)? OpenEngine;      // the open end of the right engine's cowling without its exhaust, and which way a fire leaves it; the left is its mirror
        internal static (float Leak, float PerPoint, float PierceFrom, float PierceTo, float BlastFrom, float BlastTo, float Burn)? Tank;      // points below which a tank leaks, kg/s for each; what lights the leaking fuel; points a second its fire takes

        internal static void Place(string name, string part, Vector3 at, Vector3 angles = default)
            => Marks[name] = new Model.Mark { Name = name, Part = part, At = at, Turn = Quaternion.Euler(angles) };

        /// <summary>The model's marker, or else the mod's own number for it; null when there is neither.</summary>
        internal static Model.Mark Mark(string name) => Model.Marks.TryGetValue(name, out Model.Mark m) || Marks.TryGetValue(name, out m) ? m : null;
        /// <summary>Model space to the world. Only while fitting: the prefab stands at the world's origin.</summary>
        internal static Vector3 World(Vector3 model) => model + Heli.Fit;

        private static readonly Dictionary<string, AeroPart> parts = new Dictionary<string, AeroPart>();
        /// <summary>A part of the prefab being fitted.</summary>
        internal static AeroPart Get(string name) => parts.TryGetValue(Named(name), out AeroPart p) ? p : null;
        private static AeroPart Host(string name) { AeroPart p = Get(name); if (p == null) Heli.WarnOnce($"{Heli.Key}: no part called {name}, using the root instead."); return p ?? parts.Values.First(); }

        private static readonly List<Mesh> baked = new List<Mesh>();

        internal static void Fit(Aircraft craft, AircraftDefinition basis, AircraftDefinition def, Encyclopedia e)
        {
            parts.Clear();
            AeroPart[] all = craft.GetComponentsInChildren<AeroPart>(true);
            foreach (AeroPart p in all) parts[p.transform == craft.transform ? RootName : p.name] = p;
            string[] unknown = Parts.Keys.Where(n => !parts.ContainsKey(n)).ToArray(), missing = parts.Keys.Where(n => !Parts.ContainsKey(n)).ToArray();
            if (unknown.Length + missing.Length > 0) throw new Exception($"the parts don't match the base aircraft. It has no {string.Join(", ", unknown)}; no numbers for {string.Join(", ", missing)}");

            riders.Clear(); figures.Clear(); arms.Clear(); doors.Clear();
            joined.Clear(); drawn.Clear();
            var before = new Before(craft);
            Hide(craft);
            MoveParts(craft, all);
            Tanks(craft);
            Crew(craft, before);
            Gear(craft, all);
            Colliders(craft);
            Draw(craft, before);
            Lights(craft); Exhausts(craft); Others(craft);
            Body(craft, all);
            Heli.Log.LogInfo($"{Heli.Key}: {all.Length} parts, {all.Sum(p => p.mass):0} kg empty, {Fuel.Values.Sum():0} kg fuel, drag area {all.Sum(p => p.dragArea):0.00} m2; {Model.Pieces.Count} pieces, {Model.Marks.Count} markers.");
        }

        internal const string RootName = "root";

        /// <summary>Where things on the base aircraft are before any part moves.</summary>
        private sealed class Before
        {
            internal readonly Vector3 Eye, FromPilot;
            internal readonly int InsideLayer, OutsideLayer; internal readonly uint Mask;
            internal readonly List<(Transform t, Vector3 at, Quaternion turn)> Cockpit = new List<(Transform, Vector3, Quaternion)>();
            internal readonly Material[] Paints;

            internal Before(Aircraft craft)
            {
                Eye = craft.cockpitViewPoint.position; FromPilot = Eye - craft.pilots[0].transform.position;
                Renderer inside = craft.cockpitRenderers.FirstOrDefault(r => r != null), skin = craft.exteriorRenderers.FirstOrDefault(r => r != null);
                OutsideLayer = craft.cockpit.gameObject.layer; InsideLayer = inside != null ? inside.gameObject.layer : OutsideLayer; Mask = skin != null ? skin.renderingLayerMask : 1u;
                Paints = craft.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().ToArray();
                void Keep(Transform t) { if (t != null && Cockpit.All(c => c.t != t)) Cockpit.Add((t, t.position, t.rotation)); }
                Keep(craft.GetComponentInChildren<CockpitWarningLights>(true)?.transform);      // the block with the screen, the warning lights and their sound
                Cockpit c = craft.GetComponentInChildren<Cockpit>(true);
                foreach (Cockpit.Joystick j in c.joysticks) Keep(j.transform);
                foreach (Cockpit.Throttle j in c.throttles) Keep(j.transform);
            }
        }

        private static void MoveParts(Aircraft craft, AeroPart[] all)
        {
            // From the root outwards (that is the order they come in): each place is absolute, so a part that moved with its parent is simply set again.
            foreach (AeroPart p in all)
            {
                PartNumbers n = Parts[p.transform == craft.transform ? RootName : p.name]; Transform t = p.transform;
                if (t != craft.transform)
                {
                    // The rotor head stands along its shaft.
                    Model.Mark hub = p.GetComponent<RotorShaft>() != null ? Mark("rotor_hub") : null;
                    t.SetPositionAndRotation(World(hub != null ? hub.At : n.At ?? n.Centre), hub != null ? hub.Turn : Quaternion.Euler(n.Turn ?? Vector3.zero));
                }
                p.mass = n.Mass; p.dragArea = n.Drag; p.wingArea = n.Wing; p.streamlining = Mathf.Min(p.streamlining, n.Drag);
                // The game takes this in both its ways of flying: every part its own body, or all merged into one.
                var m = new GameObject(Heli.Key + " mass").transform; m.SetParent(t, false); m.position = World(n.Centre); p.centerOfMass = m;
                // With all merged the air pushes at the lift surface's place, with single bodies at the centre of mass: the same place for both.
                p.centerOfLift = Vector3.zero; Transform lift = p.liftNormal;
                if (lift != null && lift != t && lift.GetComponent<AeroPart>() == null)
                {
                    lift.position = m.position;
                    if (n.Lift.HasValue) lift.rotation = Quaternion.Euler(n.Lift.Value);
                }
                foreach (PartJoint j in p.joints) { j.breakForce *= n.Joint; j.breakTorque *= n.Joint; }
            }
            Hung(craft); Harden(craft);
            // The moving tail surfaces turn about their part's origin.
            foreach (ControlSurface s in craft.GetComponentsInChildren<ControlSurface>(true))
                if (s.visibleMesh != null && s.visibleMesh != s.gameObject)
                {
                    Transform lift = s.visibleMesh.transform.childCount > 0 ? s.visibleMesh.transform.GetChild(0) : null; Vector3 at = lift != null ? lift.position : default;
                    s.visibleMesh.transform.localPosition = Vector3.zero; if (lift != null) lift.position = at;
                }
        }

        /// <summary>One joint of a part goes to another part than on the base, and lets go when a third one breaks loose (null: as on the base).</summary>
        internal static void Join(string part, int joint, string to, string with = null) => Joins[(part, joint)] = (to, with);
        private static readonly Dictionary<(string, int), (string To, string With)> Joins = new Dictionary<(string, int), (string, string)>();

        private static void Hung(Aircraft craft)
        {
            foreach (var j in Joins)
            {
                AeroPart p = Get(j.Key.Item1), to = Get(j.Value.To), with = j.Value.With != null ? Get(j.Value.With) : null; if (p == null || to == null || j.Key.Item2 >= p.joints.Length || j.Value.With != null && with == null) throw new Exception($"{j.Key.Item1} can't be joined to {j.Value.To}");
                p.joints[j.Key.Item2].connectedPart = to; if (with != null) p.joints[j.Key.Item2].tensor = with;
            }
            foreach (var h in Hangs)
            {
                AeroPart p = Get(h.Key), on = Get(h.Value.On), also = Get(h.Value.Also), with = Get(h.Value.With); if (p == null || on == null || also == null || with == null) throw new Exception($"{h.Key} can't hang on {h.Value.On} and {h.Value.Also}");
                if (p.joints.Length != 2) throw new Exception($"{h.Key} has {p.joints.Length} joints, not 2");
                // Right behind the part it hung under, so that the order the game counts the parts in stays much the same.
                Transform old = p.transform.parent; while (old != null && old.parent != on.transform) old = old.parent;
                p.transform.SetParent(on.transform, true); if (old != null) p.transform.SetSiblingIndex(old.GetSiblingIndex() + 1);
                p.joints[0].connectedPart = on; p.joints[0].tensor = null; p.joints[1].connectedPart = also; p.joints[1].tensor = with;
            }
        }

        private static void Harden(Aircraft craft)
        {
            foreach (string n in Armour.Keys) if (n != "pilot" && n != "blade" && Get(n) == null) throw new Exception("armour for a part there is not: " + n);
            foreach (var kv in parts) if (Armour.TryGetValue(kv.Key, out Hardness h)) { Set(kv.Value.armorProperties, h); kv.Value.structuralThreshold = h.BreaksAt; }
            if (Armour.TryGetValue("pilot", out Hardness who)) foreach (Pilot p in craft.GetComponentsInChildren<Pilot>(true)) Set(p.armorProperties, who);
            if (Armour.TryGetValue("blade", out Hardness blade)) foreach (SwashRotor r in craft.GetComponentsInChildren<SwashRotor>(true)) Set(r.armorProperties, blade);
        }
        private static void Set(ArmorProperties a, Hardness h) { a.pierceArmor = h.Pierce; a.pierceTolerance = h.PierceGive; a.blastArmor = h.Blast; a.blastTolerance = h.BlastGive; }

        private static void Tanks(Aircraft craft)
        {
            foreach (FuelTank t in craft.GetComponentsInChildren<FuelTank>(true))
            {
                string on = t.transform == craft.transform ? RootName : t.name;
                if (Fuel.TryGetValue(on, out float kg)) 
                {
                    t.fuelCapacity = kg; t.fuelMass = kg;
                    if (Burns.TryGetValue(on, out var b)) { var p = t.gameObject.AddComponent<TankPlaces>(); p.Fire = t.transform.InverseTransformPoint(World(b.Fire)); p.Leak = t.transform.InverseTransformPoint(World(b.Leak)); }
                    if (Tank.HasValue) { var k = Tank.Value; t.leakThreshold = k.Leak; t.leakPerHP = k.PerPoint; t.ignitionPierceMin = k.PierceFrom; t.ignitionPierceMax = k.PierceTo; t.ignitionBlastMin = k.BlastFrom; t.ignitionBlastMax = k.BlastTo; t.fireIntensity = k.Burn; }
                }
                else UnityEngine.Object.DestroyImmediate(t);
            }
        }

        // --- colliders

        private static readonly Dictionary<Collider, string> hits = new Dictionary<Collider, string>();
        /// <summary>The model's name for a hit shape of the prefab; null for a box made from the numbers.</summary>
        internal static string HitName(Collider c) => hits.TryGetValue(c, out string n) ? n : null;

        /// <summary>
        /// The model's convex shapes in place of the base's. They sit on the part's own object, where the game looks for what a bullet hit, so their corners are baked into the part's space.
        /// The first one replaces the base's own collider: the game measures the part by it.
        /// </summary>
        private static void Colliders(Aircraft craft)
        {
            hits.Clear();
            foreach (var kv in parts)
            {
                Transform t = kv.Value.transform; MeshCollider first = t.GetComponent<MeshCollider>();
                if (first == null) { first = t.gameObject.AddComponent<MeshCollider>(); first.convex = true; }
                Model.Piece[] mine = Model.Pieces.Where(p => p.Kind == "collider" && Named(p.Part) == kv.Key).ToArray(); Mesh[] shapes = mine.Select(p => Bake(p, t)).ToArray();
                if (shapes.Length == 0) shapes = new[] { Box(Parts[kv.Key], t) };
                for (int i = 0; i < shapes.Length; i++)
                {
                    MeshCollider c = first;
                    if (i > 0) { c = t.gameObject.AddComponent<MeshCollider>(); c.sharedMaterial = first.sharedMaterial; }
                    c.convex = true; c.sharedMesh = shapes[i]; c.enabled = true; if (mine.Length > 0) hits[c] = mine[i].Name;
                }
                // A fire hurts every shape in its reach once a second: as one part, not as many. (Blasts: BlastOnce.)
                if (shapes.Length > 1) kv.Value.armorProperties.fireTolerance *= shapes.Length;
            }
        }

        /// <summary>The model's list calls the root by the base prefab's name.</summary>
        private static string Named(string piecePart) => parts.ContainsKey(piecePart) ? piecePart : piecePart == Heli.BaseKey || piecePart == Heli.Key ? RootName : piecePart;

        private static Mesh Bake(Model.Piece p, Transform into)
        {
            Vector3[] v = p.Mesh.vertices;
            for (int i = 0; i < v.Length; i++) v[i] = into.InverseTransformPoint(World(p.At + p.Turn * v[i]));
            return Shape(p.Name, v, p.Mesh.triangles);
        }

        private static Mesh Box(PartNumbers n, Transform into)
        {
            var v = new Vector3[8];
            for (int i = 0; i < 8; i++) v[i] = into.InverseTransformPoint(World(n.Centre + 0.5f * Vector3.Scale(n.Size, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f))));
            return Shape(n.Name + " box", v, new[] { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5 });
        }

        private static Mesh Shape(string name, Vector3[] v, int[] tris)
        {
            var m = new Mesh { name = Heli.Key + " " + name, hideFlags = HideFlags.HideAndDontSave, vertices = v, triangles = tris };
            m.RecalculateBounds(); Physics.BakeMesh(m.GetEntityId(), true); baked.Add(m);
            return m;
        }

        /// <summary>Has a mesh made elsewhere cleared away with the rest.</summary>
        internal static Mesh Keep(Mesh m) { baked.Add(m); return m; }

        /// <summary>Everything this build made that an aircraft may still wear; only once none does.</summary>
        internal static void Free()
        {
            Liveries.Unload(); foreach (Mesh m in baked) if (m != null) UnityEngine.Object.Destroy(m);
            foreach (Material m in paints.Values) if (m != null) UnityEngine.Object.Destroy(m);
            foreach (Texture2D t in tints.Values) if (t != null) UnityEngine.Object.Destroy(t);
            baked.Clear(); joined.Clear(); drawn.Clear(); hits.Clear(); wingCarriers.Clear(); paints.Clear(); tints.Clear(); parts.Clear(); FreeOptic(); Lamps.Free();
        }

        /// <summary>After the last Fit: things that could only be seen once the others were done.</summary>
        internal static void Finish(Aircraft craft)
        {
            float kg = craft.GetComponentsInChildren<AeroPart>(true).Sum(p => p.mass), want = Parts.Values.Sum(p => p.Mass);
            if (Mathf.Abs(kg - want) > 1f) Heli.Log.LogInfo($"{Heli.Key}: {kg - want:+0;-0} kg came on top of the {want:0} kg empty.");
        }
    }
}
