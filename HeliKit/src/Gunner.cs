using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace HeliKit
{
    /// <summary>A shape that bends: name.x40m, and name.rig with its bones, their resting places and turns, and four bones with weights for each corner (MH60\blender\gunner.py).</summary>
    internal sealed class Rig
    {
        internal string[] Bones, Materials; internal Vector3[] At; internal Quaternion[] Turn; internal Mesh Mesh;
        internal readonly Dictionary<string, Vector3> Places = new Dictionary<string, Vector3>();
        private static readonly Dictionary<string, Rig> known = new Dictionary<string, Rig>();

        internal static bool Has(string name) => Files.Has(name + ".rig") && Files.Has(name + ".x40m");
        internal static Rig Get(string name)
        {
            if (known.TryGetValue(name, out Rig r) && r.Mesh != null) return r;
            r = new Rig(); Model.Raw raw = Model.Read(Files.Read(name + ".x40m"), name); using var b = new BinaryReader(new MemoryStream(Files.Read(name + ".rig"))); int n = b.ReadInt32(), corners = b.ReadInt32();
            if (corners != raw.Points.Length || n < 1 || n > 255) throw new InvalidDataException(name + ".rig does not belong to its shape");
            r.Bones = new string[n]; r.At = new Vector3[n]; r.Turn = new Quaternion[n];
            for (int i = 0; i < n; i++) { r.Bones[i] = Encoding.UTF8.GetString(b.ReadBytes(b.ReadInt32())); r.At[i] = new Vector3(b.ReadSingle(), b.ReadSingle(), b.ReadSingle()); r.Turn[i] = new Quaternion(b.ReadSingle(), b.ReadSingle(), b.ReadSingle(), b.ReadSingle()); r.Places[r.Bones[i]] = r.At[i]; }
            var w = new BoneWeight[corners];
            for (int i = 0; i < corners; i++) { byte[] k = b.ReadBytes(4); w[i] = new BoneWeight { boneIndex0 = k[0], boneIndex1 = k[1], boneIndex2 = k[2], boneIndex3 = k[3], weight0 = b.ReadSingle(), weight1 = b.ReadSingle(), weight2 = b.ReadSingle(), weight3 = b.ReadSingle() }; }
            r.Mesh = Model.Build(raw, name); r.Mesh.boneWeights = w; r.Mesh.bindposes = r.At.Select((p, i) => Matrix4x4.TRS(p, r.Turn[i], Vector3.one).inverse).ToArray(); r.Materials = raw.Names;
            return known[name] = r;
        }

        internal static void Unload() { foreach (Rig r in known.Values) if (r.Mesh != null) UnityEngine.Object.Destroy(r.Mesh); known.Clear(); }

        /// <summary>One to look at, under this object, with its bones side by side below it.</summary>
        internal SkinnedMeshRenderer Show(Transform on, string name, int layer, uint mask, Bounds within)
        {
            var g = new GameObject(name) { layer = layer }; g.transform.SetParent(on, false); var r = g.AddComponent<SkinnedMeshRenderer>();
            r.bones = Bones.Select((b, i) => { Transform t = new GameObject(b).transform; t.SetParent(g.transform, false); t.localPosition = At[i]; t.localRotation = Turn[i]; return t; }).ToArray();
            r.sharedMesh = Mesh; r.sharedMaterials = Materials.Select(m => Dress.Paint(m)).ToArray(); r.rootBone = g.transform; r.localBounds = within; r.updateWhenOffscreen = false; r.renderingLayerMask = mask | CockpitFit.OwnLight; return r;
        }
    }

    /// <summary>The man at a window gun. He holds its grips wherever it points; without a gun he leans on the sill. Every machine moves its own, from the gun, which every machine has. He can't be hit.</summary>
    internal sealed class Gunner : MonoBehaviour
    {
        public Aircraft Craft; public SkinnedMeshRenderer Skin; public string Place;      // Place: the name of the object the gun hangs on
        private Rig rig; private Transform[] bones; private Transform place, barrel; private Gun gun; private Vector3 grip, lastAt, lastHold; private Quaternion lastTurn; private bool posed, gone; private float next, shaking; private UnitPart part;
        private readonly Dictionary<string, Pose.Joint> now = new Dictionary<string, Pose.Joint>(20);

        /// <summary>One on each gunner seat of the prefab; false when the model has none of its own.</summary>
        internal static bool Seat(Aircraft craft, int layer, uint mask, Func<string, Transform> on, List<Renderer> figures)
        {
            if (!Rig.Has("gunner")) return false;
            foreach (string c in new[] { "L", "R" })
            {
                Model.Mark seat = Dress.Mark("gunner_" + c); if (seat == null) continue;
                Transform g = new GameObject(Heli.Key + " gunner " + c).transform; g.SetParent(on(seat.Part), false); g.SetPositionAndRotation(Dress.World(seat.At), seat.Turn);
                var m = g.gameObject.AddComponent<Gunner>(); m.Craft = craft; m.Place = DoorGuns.PlaceName(c == "R");
                m.Skin = Rig.Get("gunner").Show(g, "figure", layer, mask, new Bounds(new Vector3(0f, 0.2f, 0.3f), new Vector3(1.6f, 1.8f, 1.8f))); figures.Add(m.Skin); m.Move(Vector3.zero);
            }
            return true;
        }

        /// <summary>The man at this gun, or null.</summary>
        internal static Gunner At(Aircraft craft, Turret t) { foreach (Gunner g in FindObjectsByType<Gunner>(FindObjectsSortMode.None)) if (g.Craft == craft) { g.Find(); if (g.barrel != null && g.barrel == t.elevationTransform) return g; } return null; }      // not below the aircraft: its parts leave it once the player flies
        /// <summary>Without it the player can look out of his eyes. Move leaves the size alone.</summary>
        internal void Head(bool there) { if (Skin != null) foreach (Transform b in Skin.bones) if (b != null && b.name == "head") b.localScale = there ? Vector3.one : Vector3.one * 0.001f; }

        private void LateUpdate()
        {
            if (Skin == null) return;
            // The helicopter is lost, or his side of it: he has let go. Drawn once, then he stays as he is.
            if (part == null && !gone) part = GetComponentInParent<UnitPart>();
            if (!gone && (Craft == null || Craft.disabled || part != null && part.IsDetached())) { gone = true; barrel = null; gun = null; posed = false; Move(Vector3.zero); enabled = false; return; }
            if (Time.time >= next) { next = Time.time + 0.5f; Find(); }      // before anything else: an empty seat is never seen, and he has to come back when the gun is changed
            if (Skin.forceRenderingOff || !Skin.isVisible) return;
            bool fires = gun != null && Time.timeSinceLevelLoad - gun.lastFired < 0.1f; shaking = Mathf.MoveTowards(shaking, fires ? 1f : 0f, Time.deltaTime * 8f);
            float t = Time.time * 23f; Move(shaking <= 0f ? Vector3.zero : new Vector3(Mathf.PerlinNoise(t, 0f) - 0.5f, Mathf.PerlinNoise(t, 7f) - 0.5f, Mathf.PerlinNoise(t, 13f) - 0.5f) * (0.014f * shaking));
        }

        private void Find()
        {
            if (barrel != null && gun != null) return;
            barrel = null; gun = null; if (Craft == null) return;
            // On his own part first: once the player flies, the parts are no longer below the aircraft.
            if (place == null) place = new[] { transform.parent, Craft.transform }.Where(t => t != null).SelectMany(t => t.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == Place);
            Turret turret = place != null ? place.GetComponentInChildren<Turret>() : null; LockedGun locked = place != null ? place.GetComponentInChildren<LockedGun>() : null; bool pilots = locked != null; if (Skin != null && Skin.forceRenderingOff != pilots) Skin.forceRenderingOff = pilots;      // a gun pinned forward is the pilot's: nobody behind it
            if (turret == null) return;
            gun = place.GetComponentInChildren<Gun>(); barrel = turret.elevationTransform; DoorGunSettings.Gun n = gun != null ? DoorGuns.Of(gun.info) : null; if (n == null || n.Grip == Vector3.zero) { barrel = null; gun = null; return; }
            grip = n.Grip;
        }

        private void Move(Vector3 shake)
        {
            if (rig == null) { rig = Rig.Get("gunner"); bones = Skin.bones; }
            // No gun: his fists on the sill.
            Vector3 at = new Vector3(0f, 0.17f, 0.36f), hold = new Vector3(gone ? 0.13f : 0.16f, 0f, 0f); if (gone) at = new Vector3(0f, Pose.LapUp, Pose.LapAhead); Quaternion turn = Quaternion.identity;
            if (barrel != null) { at = transform.InverseTransformPoint(barrel.position); turn = Quaternion.Inverse(transform.rotation) * barrel.rotation; hold = grip; }
            // Worked out only when the gun has moved against him (0.1 mm, 0.07 degrees) or shakes him.
            bool quiet = shake == Vector3.zero; if (posed && quiet && hold == lastHold && (at - lastAt).sqrMagnitude < 1e-8f && Mathf.Abs(Quaternion.Dot(turn, lastTurn)) > 0.9999998f) return;
            posed = quiet; lastAt = at; lastTurn = turn; lastHold = hold; Pose.Solve(rig.Places, at, turn, hold, shake, now); if (gone) Pose.Slump(now);
            for (int i = 0; i < bones.Length; i++) { Pose.Joint j = now[rig.Bones[i]]; bones[i].localPosition = j.At; bones[i].localRotation = j.Turn; }
        }
    }

    /// <summary>The bending chute the ammunition runs through, from the end of the stiff part at the sill to the gun's mouth. Ladder says how it hangs; here it is worked out only when the gun has moved, and trembles while it fires.</summary>
    internal sealed class Chute : MonoBehaviour
    {
        public SkinnedMeshRenderer Skin, Coarse; public Transform Barrel; public Gun Gun; public Vector3 From, Feed, Origin; public Quaternion Turn; public float Side;      // From in model space, x outwards; Feed in the gun's frame; Origin, Turn: model space seen from the mount
        private const float Tremble = 0.004f;      // m from one side to the other, in the middle
        // The belt: while the gun fires the rounds run through the frames, close by only. They hang on bones of their own (b0..), the first Before of them down the stiff piece from the box to the sill, which slide on
        // along the chute by one round and are set back: the next one stands there by then, so nothing jumps. Made by rigged() in MH60\blender\m134_mount.py.
        private const float Pitch = 0.74f / 54f, Runs = 0.12f; private const int Before = 9;      // m from round to round; seconds to full speed and to a stop
        private Vector3[] path; private Quaternion[] pathTurn; private int count; private float slid, pace;
        private Transform[] bones; private Vector3[] points, places; private Quaternion[] turns; private float length, level; private bool moved; private Vector3 lastAt; private Quaternion lastTurn;

        /// <summary>near, far: gets what is drawn close by and further off (chute_lod1, bound to the very same bones).</summary>
        internal static void Fit(Transform root, List<Renderer> near, List<Renderer> far, Gun gun, Transform barrel, Vector3 start, Vector3 feed, bool right, int layer, uint mask)
        {
            if (!Rig.Has("chute")) return;
            var c = root.gameObject.AddComponent<Chute>(); c.Gun = gun; c.Barrel = barrel; c.Feed = feed; c.From = start; c.Side = right ? 1f : -1f; c.Origin = root.InverseTransformPoint(Dress.World(Vector3.zero)); c.Turn = Quaternion.Inverse(root.rotation);
            c.Skin = Rig.Get("chute").Show(root, "chute", layer, mask, new Bounds(Vector3.zero, Vector3.one * 2.5f)); near.Add(c.Skin);
            if (Rig.Has("chute_lod1"))
            {
                Rig r = Rig.Get("chute_lod1"); if (!r.Bones.SequenceEqual(Rig.Get("chute").Bones)) throw new InvalidDataException("chute_lod1 has other bones than chute");
                var g = new GameObject("chute_lod1") { layer = layer }; g.transform.SetParent(c.Skin.transform, false); var s = c.Coarse = g.AddComponent<SkinnedMeshRenderer>(); s.bones = c.Skin.bones; s.sharedMesh = r.Mesh; s.sharedMaterials = r.Materials.Select(m => Dress.Paint(m)).ToArray();
                s.rootBone = c.Skin.transform; s.localBounds = c.Skin.localBounds; s.updateWhenOffscreen = false; s.renderingLayerMask = mask | CockpitFit.OwnLight;
            }
            far.Add(c.Coarse != null ? c.Coarse : c.Skin);
        }

        private void LateUpdate()
        {
            if (Skin == null || Barrel == null) return; bool near = Skin.isVisible; if (!near && (Coarse == null || !Coarse.isVisible)) return;
            Transform t = Skin.transform; Vector3 at = t.InverseTransformPoint(Barrel.position); Quaternion turn = Quaternion.Inverse(t.rotation) * Barrel.rotation;
            bool fresh = bones == null; if (fresh) { bones = Skin.bones; int k = count = bones.Count(b => b.name[0] == 'c'); points = new Vector3[k]; places = new Vector3[k]; turns = new Quaternion[k]; Rig r = Rig.Get("chute"); length = r.At[k - 1].z; if (bones.Length == k * 2 + Before) { path = new Vector3[Before + k + 1]; pathTurn = new Quaternion[path.Length]; Ladder.FirstPiece(From, length / (k - 1), Before, Side, path, pathTurn); for (int i = 0; i < Before; i++) { path[i] = Origin + Turn * path[i]; pathTurn[i] = Turn * pathTurn[i]; } } }
            if (fresh || (at - lastAt).sqrMagnitude > 1e-8f || Mathf.Abs(Quaternion.Dot(turn, lastTurn)) < (near ? 0.9999998f : 0.99996f)) { lastAt = at; lastTurn = turn; Hang(at, turn); fresh = true; }      // 0.07 degrees, far off one
            bool fires = near && Gun != null && Time.timeSinceLevelLoad - Gun.lastFired < 0.1f; level = Mathf.MoveTowards(level, fires ? 1f : 0f, Time.deltaTime * 6f); pace = Mathf.MoveTowards(pace, fires ? 1f : 0f, Time.deltaTime / Runs); if (!fresh && level <= 0f && pace <= 0f && !moved) return;
            // 100 rounds a second drawn as they are would creep or stand still at most picture rates: never more than this share of a round between two pictures, as with the barrels (GunMoves).
            if (pace > 0f) slid = Mathf.Repeat(slid + Mathf.Min(pace * Gun.fireRate / 60f * Time.deltaTime, 0.381966f), 1f);
            moved = level > 0f; float time = Time.time * 29f; int n = count;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = places[i];
                if (moved) { float k = Tremble * level * Mathf.Sin(Mathf.PI * i / (n - 1f)), row = i * 0.45f; p += turns[i] * new Vector3((Mathf.PerlinNoise(time, row) - 0.5f) * k, (Mathf.PerlinNoise(time, row + 40f) - 0.5f) * k, 0f); }
                bones[i].localPosition = p; bones[i].localRotation = turns[i]; if (path != null) { path[Before + i] = p; pathTurn[Before + i] = turns[i]; }
            }
            if (path == null) return; int m = Before + n; float step = length / (n - 1), on = slid * Pitch / step;
            path[m] = path[m - 1] + pathTurn[m - 1] * new Vector3(0f, 0f, step); pathTurn[m] = pathTurn[m - 1];      // on into the gun
            for (int i = 0; i < m; i++) { bones[n + i].localPosition = Vector3.Lerp(path[i], path[i + 1], on); bones[n + i].localRotation = Quaternion.Slerp(pathTurn[i], pathTurn[i + 1], on); }
        }

        private void Hang(Vector3 at, Quaternion turn)
        {
            Quaternion back = Quaternion.Inverse(Turn), gun = back * turn; Vector3 pivot = back * (at - Origin), ahead = gun * Vector3.forward, level = Pose.Unit(new Vector3(ahead.x, 0f, ahead.z)), aside = Vector3.Cross(Vector3.up, level); Vector3 Out(Vector3 v) => new Vector3(v.x * Side, v.y, v.z);
            Ladder.Hang(From, Vector3.right, Out(pivot + gun * Feed), Out(gun * Pose.Unit(new Vector3(0f, 1f, 0.25f))), length, Out(pivot), Out(aside), Vector3.up, Out(level), points);
            for (int i = 0; i < points.Length; i++) points[i] = Out(points[i]); Ladder.Frames(points, Vector3.up, -ahead, turns);
            for (int i = 0; i < points.Length; i++) { places[i] = Origin + Turn * points[i]; turns[i] = Turn * turns[i]; }
        }
    }
}
