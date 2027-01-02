using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// A tail plane that sets itself: trailing edge far down at low speed, near level when fast, with a little help from the lever and the pitch rate. Takes the base's two elevators off the stick;
    /// the stick then works through the rotor alone, as on the real thing. The game's air forces follow the lift surface, which hangs on what we turn.
    /// </summary>
    internal static class Stabilator
    {
        internal static bool On;                            // off: the base's elevators stay on the stick
        internal static float Down, Up, Cruise;             // degrees trailing edge down at rest, the most it goes up, and in fast flight
        internal static float From, To;                     // m/s of airspeed between which it comes up
        internal static float Lever, PitchRate;             // more down per full lever, and per degree/s the nose rises; both only as far as it has come up
        internal static float Speed;                        // degrees a second
        /// <summary>The rod that moves it, in two pieces that always point at each other: the one from its pin on the tail plane, the one from its end in the fin; each modelled along z from its own origin.</summary>
        internal static (string Foot, string Head)? Rod;
        private static Transform foot, head;

        /// <summary>While the outside is dressed: both pieces get something of their own to turn.</summary>
        internal static void RodRiders(Action<string, Transform> rides)
        {
            foot = head = null; if (!On || Rod == null) return; Model.Piece a = Model.Find(Rod.Value.Foot), b = Model.Find(Rod.Value.Head);
            if (a == null || b == null) { Heli.Log.LogWarning($"{Heli.Key}: the model has no {Rod.Value.Foot} or {Rod.Value.Head}, the stabilator has no rod."); return; }
            Transform Carrier(Model.Piece p) { var t = new GameObject(Heli.Key + " " + p.Name + " moves").transform; t.SetParent(Dress.HostOf(p.Part), false); t.SetPositionAndRotation(Dress.World(p.At), Quaternion.identity); rides(p.Name, t); return t; }
            foot = Carrier(a); head = Carrier(b);
        }

        internal static void Fit(Aircraft craft, AircraftDefinition basis, AircraftDefinition def, Encyclopedia e)
        {
            if (!On) return;
            var moved = new List<Transform>(); var parts = new List<UnitPart>();
            foreach (ControlSurface s in craft.GetComponentsInChildren<ControlSurface>(true))
            {
                if (s.pitchRange == 0f || !(s.attachedSurface is AeroPart p) || s.visibleMesh == null || s.visibleMesh == p.gameObject) continue;
                Transform turn = s.visibleMesh.transform, lift = p.liftNormal; string side = p.name.EndsWith("L", StringComparison.Ordinal) ? "L" : "R";
                // Turns about the hinge; what already hangs on it stays where it is.
                Model.Mark hinge = Dress.Mark("stab_hinge_" + side);
                if (hinge != null) { var kids = turn.Cast<Transform>().Select(t => (t, t.position, t.rotation)).ToArray(); turn.SetPositionAndRotation(Dress.World(hinge.At), hinge.Turn); foreach (var k in kids) k.t.SetPositionAndRotation(k.position, k.rotation); }
                if (lift == null || lift == p.transform) { lift = new GameObject(Heli.Key + " lift").transform; p.liftNormal = lift; }
                lift.SetParent(turn, false); lift.position = p.centerOfMass != null ? p.centerOfMass.position : p.transform.position; lift.rotation = Quaternion.identity;
                p.centerOfLift = Vector3.zero;
                // The game's own component writes its object's angle in every physics step, whatever its ranges. It gets an empty one to turn.
                var idle = new GameObject(Heli.Key + " idle surface"); idle.transform.SetParent(p.transform, false);
                s.visibleMesh = idle; s.pitchRange = s.rollRange = s.yawRange = s.brakeRange = 0f;
                moved.Add(turn); parts.Add(p);
            }
            if (moved.Count == 0) throw new Exception("no elevators found to turn into a stabilator");
            var m = craft.gameObject.AddComponent<StabilatorMotor>(); m.Craft = craft; m.Turns = moved.ToArray(); m.Parts = parts.ToArray(); m.Rest = moved.Select(t => t.localRotation).ToArray();
            if (foot != null) { m.Foot = foot; m.Head = head; m.Pins = moved.Select(t => t.InverseTransformPoint(foot.position)).ToArray(); foot = head = null; }
        }

        /// <summary>After a hot reload: the build before's motor on this helicopter becomes ours, from the angle it has.</summary>
        internal static bool Adopt(Aircraft a)
        {
            if (!On || a.TryGetComponent(out StabilatorMotor _)) return false;
            MonoBehaviour was = Rotor.Foreign(a.gameObject, typeof(StabilatorMotor)); if (was == null) return false;
            var m = a.gameObject.AddComponent<StabilatorMotor>(); m.Turns = (Transform[])Rotor.Read(was, nameof(m.Turns)); m.Parts = (UnitPart[])Rotor.Read(was, nameof(m.Parts)); m.Rest = (Quaternion[])Rotor.Read(was, nameof(m.Rest)); m.Craft = a;
            m.Begin((float)HarmonyLib.AccessTools.Property(was.GetType(), nameof(m.Angle)).GetValue(was));
            // That build's cockpit still reads its own motor: it stands still, and is told the angle.
            foreach (MonoBehaviour old in a.GetComponents<MonoBehaviour>())
                if (old != null && old.GetType() != typeof(StabilatorMotor) && old.GetType().FullName == typeof(StabilatorMotor).FullName) { old.enabled = false; m.Tell += (Action<float>)Delegate.CreateDelegate(typeof(Action<float>), old, HarmonyLib.AccessTools.PropertySetter(old.GetType(), nameof(m.Angle))); }
            return true;
        }

        /// <summary>Degrees trailing edge down it wants.</summary>
        internal static float Wanted(float airspeed, float lever, float noseUpRate)
        {
            float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(From, To, airspeed));
            return Mathf.Clamp(Mathf.Lerp(Down, Cruise, t) + (Lever * (lever - 0.5f) + PitchRate * noseUpRate) * t, -Up, Down);
        }
    }

    /// <summary>Drives it on each machine by itself, from speed and lever, which every machine knows. It stops where it is when its half comes off.</summary>
    internal sealed class StabilatorMotor : MonoBehaviour
    {
        public Aircraft Craft; public Transform[] Turns; public UnitPart[] Parts; public Quaternion[] Rest;
        /// <summary>Degrees trailing edge down now; for the cockpit's gauge.</summary>
        internal float Angle { get; private set; }
        /// <summary>At least one half is still there.</summary>
        internal bool Whole { get { foreach (UnitPart p in Parts) if (p != null && !p.IsDetached()) return true; return Parts.Length == 0; } }
        public Transform Foot, Head; public Vector3[] Pins;      // the rod: its end on the tail plane, its end in the fin, and where each half holds it
        private bool set; internal Action<float> Tell;
        internal void Begin(float angle) { Angle = angle; set = true; }

        private void FixedUpdate()
        {
            if (Craft == null || Craft.disabled || Craft.cockpit == null || Craft.cockpit.rb == null || !Stabilator.On) return;
            Rigidbody rb = Craft.cockpit.rb; Transform t = Craft.cockpit.xform; Vector3 wind = NetworkSceneSingleton<LevelInfo>.i != null ? NetworkSceneSingleton<LevelInfo>.i.GetWind(t.GlobalPosition()) : Vector3.zero;
            float speed = Mathf.Max(Vector3.Dot(rb.linearVelocity - wind, t.forward), 0f) * Mathf.Sqrt(Mathf.Max(Craft.airDensity, 0f) / 1.225f);      // as the airspeed gauge has it
            float rise = -t.InverseTransformDirection(rb.angularVelocity).x * Mathf.Rad2Deg, want = Stabilator.Wanted(speed, Craft.GetInputs().throttle, rise);
            Angle = set ? Mathf.MoveTowards(Angle, want, Stabilator.Speed * Time.fixedDeltaTime) : want; set = true; Tell?.Invoke(Angle);
            // Trailing edge down is nose up for the surface: backwards about its own right.
            for (int i = 0; i < Turns.Length; i++) if (Turns[i] != null && Parts[i] != null && !Parts[i].IsDetached()) Turns[i].localRotation = Rest[i] * Quaternion.Euler(-Angle, 0f, 0f);
            Rod();
        }

        private void Rod()
        {
            if (Foot == null || Head == null) return; int on = -1;
            for (int i = 0; i < Turns.Length && on < 0; i++) if (Turns[i] != null && Parts[i] != null && !Parts[i].IsDetached()) on = i;
            if (on < 0) { if (Foot.gameObject.activeSelf) Foot.gameObject.SetActive(false); return; }      // both halves gone: only its end in the fin is left
            Foot.position = Turns[on].TransformPoint(Pins[on]); Vector3 way = Head.position - Foot.position; if (way.sqrMagnitude < 1e-6f) return;
            Foot.rotation = Quaternion.LookRotation(way, Head.parent.right); Head.rotation = Quaternion.LookRotation(-way, Head.parent.right);
        }
    }
}
