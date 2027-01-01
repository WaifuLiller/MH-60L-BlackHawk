using System;
using System.Collections.Generic;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// Blades that lie folded along the tail when the helicopter comes up on a ship's lift, swing out once it stands on deck, and only then turn: spread they reach into the walls of most lifts.
    /// The game holds a rotor that is "folded" by itself: no push from the engines, no lever and no test for what the blades hit. It is given one hinge that moves nothing and stays shut until ours are done.
    /// Everything here is for the eye; at the end the blades stand exactly as they would without it.
    /// </summary>
    internal sealed class RotorFold : MonoBehaviour
    {
        /// <summary>One for each blade, in the order of the hinge markers. Swing about the pin, seen from above clockwise positive (Unity's y); Roll about the blade's own length; degrees when folded. Each moves in its own part of the whole time, 0 to 1. Side: m from the blade's middle line to the pin it turns about, the other one is pulled.</summary>
        internal struct Blade { internal float Swing, Roll, SwingFrom, SwingTo, RollFrom, RollTo, Side; }

        // The mod's numbers. No blades: nothing folds.
        internal static Blade[] Blades = new Blade[0];
        /// <summary>m from a blade's hinge to its fold pin.</summary>
        internal static float Pin;
        /// <summary>How the hub stands when parked, degrees; also without folding.</summary>
        internal static float Parked;
        /// <summary>s the whole motion takes, and s on deck before it begins.</summary>
        internal static float Time = 7f, Wait = 0.7f;
        /// <summary>A lift that never says it is up must not keep the helicopter on the ground.</summary>
        private const float Patience = 25f, Unasked = 5f;
        internal static bool On => Blades.Length > 0 && Pin > 0f;

        public Aircraft Craft; public RotorShaft Shaft; public Transform[] Pins; public BoxCollider[] Boxes;      // public: they have to survive the game's copying of the prefab
        private enum Step { Unknown, Rising, Moving, Done }
        private Step step; private float age, up, done; private float[] pitch, left;

        /// <summary>0: folded, 1: spread.</summary>
        internal float Spread => step == Step.Done ? 1f : done;
        internal bool Busy => step == Step.Rising || step == Step.Moving;

        /// <summary>The pivot at the pin, below the blade's own object, which goes on flapping and pitching.</summary>
        internal static Transform Pivot(SwashRotor r, Vector3 pin)
        {
            var t = new GameObject("fold").transform; t.gameObject.layer = r.gameObject.layer; t.SetParent(r.transform, false); t.localPosition = pin; return t;
        }

        internal static Vector3 PinOf(int blade) => new Vector3(blade < Blades.Length ? Blades[blade].Side : 0f, 0f, Pin);

        internal static void Fit(Aircraft craft, RotorShaft s, List<Transform> pins)
        {
            if (!On) return; if (Blades.Length != s.rotors.Length || pins.Count != Blades.Length) throw new Exception($"{Blades.Length} blades fold, but there are {s.rotors.Length}");
            RotorFold f = s.gameObject.AddComponent<RotorFold>(); f.Craft = craft; f.Shaft = s; f.Pins = pins.ToArray(); f.Boxes = Array.ConvertAll(s.rotors, r => r.GetComponent<BoxCollider>());
            var idle = new GameObject("fold hold").transform; idle.SetParent(s.transform, false);
            s.foldSpeed = 0f; s.rotorHinges = new[] { new RotorShaft.RotorHinge { hinge = idle, foldAngle = Vector3.zero } };
        }

        private void Awake() { Craft.onInitialize += Begin; }
        private void OnDestroy() { if (Craft != null) Craft.onInitialize -= Begin; }

        private void Begin()
        {
            Hangar from = Craft.NetworkspawningHangar; bool flies = Craft.radarAlt > Craft.definition.spawnOffset.y + 1f;      // the game's own line between the two
            if (flies || from == null || !(from.attachedUnit is Ship)) { step = Step.Done; Pose(1f); return; }
            step = Step.Rising; age = up = done = 0f; foreach (BoxCollider b in Boxes) if (b != null) b.enabled = false; Pose(0f);
        }

        /// <summary>A lift opens downwards and is shut when it is up. Anything else on a ship is a pad: there it stands at once.</summary>
        private static bool Up(Hangar h)
        {
            if (h == null || !h.waitForOpenBeforeSpawn || h.doors == null) return true;
            foreach (HangarDoor d in h.doors) if (d != null && d.openAmountPrev > 0.002f) return false;
            return true;
        }

        private void Update()
        {
            // Nobody told us where it stands, as when another mod's error cut the news short: it must be able to fly.
            if (step == Step.Unknown) { if ((age += UnityEngine.Time.deltaTime) < Unasked) return; step = Step.Done; Pose(1f); }
            if (step == Step.Rising)
            {
                age += UnityEngine.Time.deltaTime; up = age > 1f && Up(Craft.NetworkspawningHangar) ? up + UnityEngine.Time.deltaTime : 0f;
                if (up >= Wait || age > Patience) step = Step.Moving;
            }
            else if (step == Step.Moving) { done = Mathf.Min(done + UnityEngine.Time.deltaTime / Mathf.Max(Time, 0.1f), 1f); if (done >= 1f) End(); }
            // Every frame: at spawn the game sets it anew, before or after us.
            if (step == Step.Done && !Shaft.unfolded) foreach (RotorShaft.RotorHinge h in Shaft.rotorHinges) h.foldAmount = 0f;
        }

        private void End() { step = Step.Done; Pose(1f); foreach (BoxCollider b in Boxes) if (b != null) b.enabled = true; }

        /// <summary>The rotor's brake: wind over the deck would push it round. The game's soft start counts from the engines' first power, not from the rotor's first turn: held too, or it would set off with a jerk.</summary>
        private void FixedUpdate() { if (Busy && !Shaft.detached) Shaft.angularSpeed = Shaft.startupProgress = 0f; }

        /// <summary>
        /// After the game has bent and pitched the blades for this frame. Folded they lie on supports and are locked: no droop, and the stick does not move them; all that comes back as they spread. Bent about their flat side while rolled on edge, they would lean sideways.
        /// </summary>
        private void LateUpdate()
        {
            if (!Busy || UnityEngine.Time.timeScale == 0f) return; Pose(done);      // paused, the game sets nothing anew either
            if (pitch == null) { pitch = new float[Pins.Length]; left = new float[Pins.Length]; for (int i = 0; i < left.Length; i++) left[i] = float.NaN; }
            for (int i = 0; i < Pins.Length; i++)
            {
                SwashRotor r = Shaft.rotors[i]; float free = 1f - Folded(i, done), z = Mathf.DeltaAngle(0f, r.transform.localEulerAngles.z);
                if (!(Mathf.Abs(z - left[i]) < 1e-3f)) pitch[i] = z;      // the game sets it with the physics only: between two of its steps what stands there is ours
                left[i] = pitch[i] * free; r.transform.localEulerAngles = new Vector3(-r.flapAngle * Mathf.Rad2Deg * free, 0f, left[i]);
                float flat = 1f - Rolled(Blades[i], done); for (int k = 0; k <= r.lastAttachedSegmentIndex; k++) { Transform t = r.segments[k].transform; t.localEulerAngles = new Vector3(Mathf.DeltaAngle(0f, t.localEulerAngles.x) * flat, 0f, 0f); }
            }
        }

        private void Pose(float at) { for (int i = 0; i < Pins.Length; i++) if (Pins[i] != null) Pins[i].localRotation = Turn(Blades[i], at); }

        /// <summary>A blade's turn at its pin, at a share of the whole motion.</summary>
        internal static Quaternion Turn(Blade b, float at) => Quaternion.AngleAxis(b.Swing * Swung(b, at), Vector3.up) * Quaternion.AngleAxis(b.Roll * Rolled(b, at), Vector3.forward);
        private static float Swung(Blade b, float at) => 1f - Part(at, b.SwingFrom, b.SwingTo);
        private static float Rolled(Blade b, float at) => 1f - Part(at, b.RollFrom, b.RollTo);
        private static float Folded(int i, float at) => Mathf.Max(Swung(Blades[i], at), Rolled(Blades[i], at));
        private static float Part(float at, float from, float to) => to <= from ? (at >= to ? 1f : 0f) : Mathf.SmoothStep(0f, 1f, (at - from) / (to - from));
    }

    /// <summary>
    /// The Hyperion's side lift has a stop across its rear edge, just where our tail wheel, further back than the Chicane's, and the end of the tail come to stand: the wheel broke at once. There, and only there, it stands further forward.
    /// Pass this class to Harmony.PatchAll.
    /// </summary>
    internal static class LiftSpawn
    {
        /// <summary>m further forward on such a lift: 2.7 to 3.95 clears the stop and the wall ahead, with the blades folded. Ship: on every other place aboard; on the Cursor and the Annex the tail rotor stood in the wall behind it.</summary>
        internal static float Ahead = 2.95f, Ship = 0.39f;
        private const string Stop = "backstop";

        private static bool Tight(Hangar h)
        {
            if (h == null || !(h.attachedUnit is Ship) || h.doors == null) return false;
            foreach (HangarDoor d in h.doors) if (d != null && d.transform != null) foreach (Transform t in d.transform.GetComponentsInChildren<Transform>(true)) if (t.name == Stop) return true;
            return false;
        }

        // The game takes the place from the helicopter's description, where one number stands for all hangars: it is changed for the length of this one call.
        private static float Move(UnitDefinition d, Hangar h) { if (h == null || !(h.attachedUnit is Ship) || !RotorFold.On || !Registry.Mine(d)) return 0f; float by = Tight(h) ? Ahead : Ship; d.spawnOffset.z += by; return by; }

        [HarmonyLib.HarmonyPatch(typeof(Hangar), "SpawnAircraft"), HarmonyLib.HarmonyPrefix]
        private static void Before(Hangar __instance, AircraftDefinition definition, out float __state) => __state = Move(definition, __instance);
        [HarmonyLib.HarmonyPatch(typeof(Hangar), "SpawnAircraft"), HarmonyLib.HarmonyFinalizer]
        private static void After(AircraftDefinition definition, float __state) { if (__state != 0f) definition.spawnOffset.z -= __state; }

        // A guest's game works the place out once more.
        [HarmonyLib.HarmonyPatch(typeof(Aircraft), "OnStartClient"), HarmonyLib.HarmonyPrefix]
        private static void Before(Aircraft __instance, out float __state) => __state = __instance.IsServer ? 0f : Move(__instance.definition, __instance.NetworkspawningHangar);
        [HarmonyLib.HarmonyPatch(typeof(Aircraft), "OnStartClient"), HarmonyLib.HarmonyFinalizer]
        private static void After(Aircraft __instance, float __state) { if (__state != 0f) __instance.definition.spawnOffset.z -= __state; }
    }
}
