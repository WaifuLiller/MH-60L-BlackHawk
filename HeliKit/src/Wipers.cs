using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// Windscreen wipers: arm, tie rod and blade of each side follow a table of poses solved on the model's own glass, so the rubber stays on a pane that is not flat.
    /// A rain mod may wipe with them: it looks for transforms called "CanopyRain wiper ..." with the children "inner" and "outer" at the ends of the rubber, and says how wet the glass is in a global shader number.
    /// Neither knows the other; without rain on the glass, or without such a mod, they stay parked.
    /// </summary>
    [DefaultExecutionOrder(-50)]      // the rain reads the marks in the same frame
    internal sealed class Wipers : MonoBehaviour
    {
        internal enum Mode { Auto, Off, Low, High, AutoLow, AutoHigh }

        // Set before Registry.Register. Model space, right side; the left one is its mirror image. No steps: the helicopter has none.
        internal static Vector3 Hinge, Shaft, RodFoot;
        internal static float[][] Steps = Array.Empty<float[]>();
        internal static float Low = 60f, High = 100f;      // there and back, a minute
        internal static Mode Wanted = Mode.Auto;            // may change while flying

        private const float From = 0.05f, Until = 0.02f, HeavyFrom = 0.40f, HeavyUntil = 0.28f, Hold = 4f;      // how wet the glass is; seconds a choice of Auto lasts at least
        private static readonly int wet = Shader.PropertyToID("_CanopyRainOnGlass");

        // Unity's own kinds, so that spawning copies them.
        public Aircraft Craft;
        public Transform[] Arms, Rods, Blades;              // left, right; all on one carrier whose space is the model's
        public Transform[] Marks;                           // for the rain, straight below the aircraft, where it looks: once somebody flies, the game takes the parts, blades and all, out from under it
        public UnitPart Holder;                             // the part they are on
        public Renderer[] Outside, Inside;                  // the blades, near version

        private float at, rate, chosen, chosenAt = -100f; private bool started; private Mesh[] shapes; private Vector3[][] rest; private Vector3[][] now; private int[][] bends;

        /// <summary>One side's pose at a place in the table.</summary>
        private struct Pose { internal Vector3 Lower, Upper, Out, Mount, Tie; }

        private static Pose Read(float step, bool left)
        {
            int k = Mathf.Clamp((int)step, 0, Steps.Length - 2); float f = Mathf.Clamp01(step - k); float[] a = Steps[k], b = Steps[k + 1];
            Vector3 V(int i) => new Vector3((left ? -1f : 1f) * Mathf.LerpUnclamped(a[i], b[i], f), Mathf.LerpUnclamped(a[i + 1], b[i + 1], f), Mathf.LerpUnclamped(a[i + 2], b[i + 2], f));
            return new Pose { Lower = V(0), Upper = V(3), Out = V(6), Mount = V(9), Tie = V(12) };
        }

        /// <summary>How far the glass stands out from the straight line between the rubber's ends, by the way along it.</summary>
        private static float Bow(float step, float t)
        {
            int k = Mathf.Clamp((int)step, 0, Steps.Length - 2); float f = Mathf.Clamp01(step - k), u = Mathf.Clamp01(t) * 6f; int i = Mathf.Min((int)u, 5);
            float At(int n) => n == 0 || n == 6 ? 0f : Mathf.LerpUnclamped(Steps[k][14 + n], Steps[k + 1][14 + n], f);
            return Mathf.Lerp(At(i), At(i + 1), u - i);
        }

        private static Quaternion Frame(Vector3 along, Vector3 up) => Quaternion.LookRotation(along, up);
        private static Vector3 Mirror(Vector3 v, bool left) => left ? new Vector3(-v.x, v.y, v.z) : v;

        /// <summary>Puts one side where it belongs, all against the parked pose the pieces were modelled in.</summary>
        private void Put(int side, float step)
        {
            bool left = side == 0; Pose p = Read(step, left), q = Read(0f, left); Vector3 hinge = Mirror(Hinge, left), shaft = Mirror(Shaft, left), foot = Mirror(RodFoot, left);
            Arms[side].localPosition = hinge; Arms[side].localRotation = Frame(p.Mount - hinge, shaft) * Quaternion.Inverse(Frame(q.Mount - hinge, shaft));
            Rods[side].localPosition = foot; Rods[side].localRotation = Frame(p.Tie - foot, shaft) * Quaternion.Inverse(Frame(q.Tie - foot, shaft));
            Blades[side].localPosition = p.Mount; Blades[side].localRotation = Frame(p.Upper - p.Lower, p.Out) * Quaternion.Inverse(Frame(q.Upper - q.Lower, q.Out));
            if (shapes != null && shapes[side] != null) Bend(side, step);
        }

        /// <summary>The marks go where the blades are, as seen from the aircraft. Those of blades torn off are switched off: they wipe nothing.</summary>
        private void Mark()
        {
            bool on = Holder == null || !Holder.IsDetached();
            for (int s = 0; s < Marks.Length; s++)
            {
                if (Marks[s] == null || Blades[s] == null) continue; if (Marks[s].gameObject.activeSelf != on) Marks[s].gameObject.SetActive(on);
                if (on) { Transform root = Craft.transform; Marks[s].localPosition = root.InverseTransformPoint(Blades[s].position); Marks[s].localRotation = Quaternion.Inverse(root.rotation) * Blades[s].rotation; }
            }
        }

        /// <summary>The rubber gives with the pane.</summary>
        private void Bend(int side, float step)
        {
            Pose q = Read(0f, side == 0); Vector3 along = q.Upper - q.Lower, from = q.Lower - q.Mount; float whole = along.sqrMagnitude; Vector3[] was = rest[side], to = now[side];
            for (int i = 0; i < was.Length; i++) { float t = Vector3.Dot(was[i] - from, along) / whole; to[i] = was[i] + q.Out * (Bow(step, t) - Bow(0f, t)); }
            shapes[side].vertices = to;
        }

        // The blades' meshes are shared by all helicopters: bending needs one's own.
        private void Awake()
        {
            if (Blades == null || Outside == null) return;
            shapes = new Mesh[2]; rest = new Vector3[2][]; now = new Vector3[2][];
            for (int s = 0; s < 2; s++)
            {
                MeshFilter f = Outside[s] != null ? Outside[s].GetComponent<MeshFilter>() : null; Mesh m = f != null ? f.sharedMesh : null; if (m == null || !m.isReadable) continue;
                shapes[s] = Instantiate(m); shapes[s].name = Heli.Key + " wiper blade"; shapes[s].hideFlags = HideFlags.HideAndDontSave; shapes[s].MarkDynamic();
                rest[s] = m.vertices; now[s] = new Vector3[rest[s].Length]; f.sharedMesh = shapes[s]; if (Inside[s] != null) Inside[s].GetComponent<MeshFilter>().sharedMesh = shapes[s];
            }
        }
        private void OnDestroy() { if (shapes != null) foreach (Mesh m in shapes) if (m != null) Destroy(m); }

        private float Choice()
        {
            switch (Wanted) { case Mode.Off: return 0f; case Mode.Low: return Low; case Mode.High: return High; }
            float w = Shader.GetGlobalFloat(wet), now = w <= (chosen > 0f ? Until : From) ? 0f : Wanted == Mode.AutoLow ? Low : Wanted == Mode.AutoHigh ? High : w > (chosen >= High ? HeavyUntil : HeavyFrom) ? High : Low;
            if (now != chosen && Time.time - chosenAt > Hold) { chosen = now; chosenAt = Time.time; }
            return chosen;
        }

        private void LateUpdate()
        {
            if (Steps.Length < 2 || Arms == null || Craft == null) { enabled = false; return; }
            if (Blades[0] == null || Blades[1] == null) { foreach (Transform m in Marks) if (m != null) m.gameObject.SetActive(false); enabled = false; return; }      // the wreck of the frame has been cleared away
            float dt = Time.deltaTime; if (dt <= 0f) return;
            // No power when the helicopter is lost: they stop where they are.
            bool power = !Craft.disabled; float want = power ? Choice() / 60f : 0f;
            if (at <= 0f && want <= 0f && started) { if (Holder != null && Marks[0] != null && Marks[0].gameObject.activeSelf && Holder.IsDetached()) Mark(); return; }      // parked: the marks stand as still as the blades
            // Off is what the crew call PARK: the stroke is finished at the speed it had, and it ends at the inboard frame, where the motion is at rest anyway.
            if (want > 0f) rate = rate <= 0f ? want : Mathf.MoveTowards(rate, want, dt * 1.5f); else if (!power) rate = Mathf.MoveTowards(rate, 0f, dt * 2f);
            at += rate * dt; if (at >= 1f) { if (want > 0f) at %= 1f; else { at = 0f; rate = 0f; } }
            started = true; float step = (Steps.Length - 1) * 0.5f * (1f - Mathf.Cos(at * 2f * Mathf.PI)); Put(0, step); Put(1, step); Mark();
        }

        /// <summary>For the sound: the place in the cycle (0 to 1: up and back), and how fast the blades go against the fastest of a stroke at low speed.</summary>
        internal float At => at;
        internal float Rate => rate;
        internal float Speed => Mathf.Abs(Mathf.Sin(at * 2f * Mathf.PI)) * rate * 60f / Low;
        internal bool Enabled => enabled && (Holder == null || !Holder.IsDetached());

        internal static readonly string[] Pieces = { "wiper_arm_", "wiper_rod_", "wiper_blade_" };
        /// <summary>On the prefab, before the pieces are drawn: what they ride on. Null when the model has none.</summary>
        internal static Wipers Fit(Aircraft craft, Transform part, Vector3 zero, Action<string, Transform> ride)
        {
            if (Steps.Length < 2) return null;
            foreach (string n in Pieces) foreach (string c in new[] { "L", "R" }) if (!Model.Pieces.Any(p => p.Name == n + c)) { Heli.Log.LogWarning($"{Heli.Key}: the model has no {n + c}, the wipers stay away."); return null; }
            var space = new GameObject(Heli.Key + " wipers").transform; space.SetParent(part, false); space.SetPositionAndRotation(zero, Quaternion.identity);
            var w = craft.gameObject.AddComponent<Wipers>(); w.Craft = craft; w.Arms = new Transform[2]; w.Rods = new Transform[2]; w.Blades = new Transform[2]; w.Marks = new Transform[2]; w.Holder = part.GetComponentInParent<UnitPart>(true); w.Outside = new Renderer[2]; w.Inside = new Renderer[2];
            for (int s = 0; s < 2; s++)
            {
                string c = s == 0 ? "L" : "R"; Transform New(string name) { var t = new GameObject(name).transform; t.SetParent(space, false); return t; }
                w.Arms[s] = New(Heli.Key + " wiper arm " + c); w.Rods[s] = New(Heli.Key + " wiper rod " + c); w.Blades[s] = New(Heli.Key + " wiper blade " + c); w.Marks[s] = new GameObject("CanopyRain wiper " + c).transform; w.Marks[s].SetParent(craft.transform, false); w.Put(s, 0f);
                ride(Pieces[0] + c, w.Arms[s]); ride(Pieces[1] + c, w.Rods[s]); ride(Pieces[2] + c, w.Blades[s]);
                Pose p = Read(0f, s == 0); var inner = new GameObject("inner").transform; inner.SetParent(w.Marks[s], false); inner.localPosition = p.Lower - p.Mount; var outer = new GameObject("outer").transform; outer.SetParent(w.Marks[s], false); outer.localPosition = p.Upper - p.Mount;
            }
            w.Mark(); WiperSound.Fit(craft, w, space); return w;
        }

        /// <summary>After the pieces are drawn: which renderers bend.</summary>
        internal void Find()
        {
            for (int s = 0; s < 2; s++) { MeshRenderer[] near = Blades[s].GetComponentsInChildren<MeshRenderer>(true).Where(r => !r.name.Contains("_lod")).ToArray(); Outside[s] = near.FirstOrDefault(r => !r.name.EndsWith(" inside")); Inside[s] = near.FirstOrDefault(r => r.name.EndsWith(" inside")); }
        }
    }
}
