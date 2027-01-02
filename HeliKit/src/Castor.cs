using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// A wheel that swivels freely and trails behind its pivot, as a real tail wheel does: the pedals do not reach it, only the way the tail goes turns it, all the way round.
    /// A real crew locks it straight for take-off and landing, or a landing with some drift ends in a spin (UH60\tools\swash\ground.py), and unlocks it to taxi. Here that goes by itself: locked off the ground and when fast, free when slow.
    /// Standing still with the pedals in the middle it is held at the angle it has (the author's wish; a real pin only fits straight): a push from the side does not turn it. A pedal, or rolling off, frees it at once.
    /// With the lever down and the pedals in the middle it is held as soon as it is slow, and stays so whatever the ground does: a ship's deck that tilts and turns would otherwise swing the tail about.
    /// The game rolls and grips along one line; for that a wheel turned past the side is the same as one facing the other way, so its angle there stays within 90 degrees. What is seen turns the whole way.
    /// </summary>
    internal sealed class Castor : MonoBehaviour
    {
        internal const float Creep = 3f, Scrub = 0.15f, Return = 60f, Free = 5f, Fast = 8f, Centred = 8f;      // rad/s with the tyre at its limit standing still; share of that limit it takes to turn it at all; degrees/s back to straight when locked; m/s below which the lock opens; m/s above which it closes, once the wheel stands within so many degrees of straight
        public LandingGear Gear; public Transform Fork, Wheel, Hinge; public float Trail;
        internal float Angle;                               // degrees, to the right above 0
        internal bool Locked = true, Held;                  // Held: standing still, at any angle
        internal float Rest;                                // seconds it has stood with the pedals in the middle
        internal const float Still = 0.1f, Wait = 0.3f, Off = 0.3f, Slides = 1f, Middle = 0.08f, Pedal = 0.12f;      // m/s it counts as standing below; seconds of that before it is held; m/s ahead or back that free it; m/s in any direction that do; pedal that counts as middle, and that frees it

        internal bool Down = true;                          // the lever: nobody means to go anywhere
        private const float Lowered = 0.25f, Raised = 0.3f;      // share of its way at which it counts as down, and no longer. Many levers idle at up to 0.18; the helicopter lifts off at some 0.65
        /// <summary>The main wheels' parking brake. The game sets its own only below 1 m/s over the ground, so never on a ship under way, and with the lever under a tenth.</summary>
        internal bool Parked;
        /// <summary>The handle on the console pushed in: no parking brake at all, the game's own neither. A new helicopter has it pulled.</summary>
        internal bool Pushed;
        internal static Castor Of(Aircraft a) { foreach (Castor c in all) if (c.Gear != null && c.Gear.aircraft == a) return c; return null; }
        private const float Creeps = 2f;      // m/s over the deck at which it lets go again
        internal static bool Park(bool parked, float speed, float pedal, bool down) => down && Mathf.Abs(pedal) < (parked ? Pedal : Middle) && speed < (parked ? Creeps : Slides);
        private static readonly System.Collections.Generic.List<Castor> all = new System.Collections.Generic.List<Castor>();
        private void OnEnable() => all.Add(this);
        private void OnDisable() { all.Remove(this); Parked = false; }
        internal static bool Brakes(Aircraft a) { Castor c = Of(a); return c != null && c.Parked && !c.Pushed; }
        internal static bool Low(bool down, float lever) => lever < (down ? Raised : Lowered);

        /// <summary>Held or not after this step. along: m/s ahead; speed: m/s in any direction; pedal: -1 to 1; down: the lever.</summary>
        internal static bool Hold(bool held, ref float rest, float along, float speed, float pedal, bool down, float dt)
        {
            pedal = Mathf.Abs(pedal); if (down && pedal < (held ? Pedal : Middle) && speed < (held ? Free : Slides)) { rest = Wait; return true; }
            if (held) { if (pedal < Pedal && Mathf.Abs(along) < Off && speed < Slides) return true; rest = 0f; return false; }
            rest = pedal < Middle && speed < Still ? rest + dt : 0f; return rest >= Wait;
        }

        internal static bool Lock(bool locked, float speed, float angle) => locked ? speed > Free : speed > Fast && Mathf.Abs(angle) < Centred;

        /// <summary>One step of a wheel dragged by its pivot without slipping. across, along: speed of the pivot, m/s, to the right and ahead in the aircraft's axes. Exact for a steady speed, so it holds at any step.</summary>
        internal static float Drag(float angle, float across, float along, float trail, float dt)
        {
            float v = Mathf.Sqrt(across * across + along * along); if (v < 0.01f) return angle;
            float off = Mathf.Clamp(Mathf.DeltaAngle(angle, Mathf.Atan2(across, along) * Mathf.Rad2Deg), -179.5f, 179.5f);
            float left = 2f * Mathf.Atan(Mathf.Tan(off * 0.5f * Mathf.Deg2Rad) * Mathf.Exp(-v * dt / trail)) * Mathf.Rad2Deg; return Mathf.DeltaAngle(0f, angle + off - left);
        }
        /// <summary>Held by its tyre and pushed sideways, it turns towards the push. push: share of the tyre's grip, to the wheel's right above 0.</summary>
        internal static float Push(float angle, float push, float dt) => Mathf.DeltaAngle(0f, angle + Mathf.Sign(push) * Mathf.Max(Mathf.Min(Mathf.Abs(push), 1f) - Scrub, 0f) * Creep * Mathf.Rad2Deg * dt);
        internal static float Line(float angle) => angle > 90f ? angle - 180f : angle < -90f ? angle + 180f : angle;

        /// <summary>Before each of the game's steps for this wheel; it goes by the contact of the step before.</summary>
        internal void Step(float dt, float pedal, float lever)
        {
            Down = Low(Down, lever); LandingGear g = Gear; Transform body = g.transform;
            if (!(g.compressionDistance > 0f) || g.contactCollider == null || g.attachedPart == null || g.attachedPart.rb == null) { Locked = true; Held = Parked = false; Rest = 0f; Angle = Mathf.MoveTowards(Angle, 0f, Return * dt); }
            else
            {
                Vector3 at = g.hit.point, v = g.attachedPart.rb.GetPointVelocity(at); Rigidbody under = g.contactCollider.attachedRigidbody; if (under != null) v -= under.GetPointVelocity(at);
                float across = Vector3.Dot(v, body.right), along = Vector3.Dot(v, body.forward), speed = Mathf.Sqrt(across * across + along * along); Locked = Lock(Locked, speed, Angle); Held = Hold(Held, ref Rest, along, speed, pedal, Down, dt); Parked = Park(Parked, speed, pedal, Down); if (!Held) Angle = Locked ? Mathf.MoveTowards(Angle, 0f, Return * dt) : Drag(Angle, across, along, Trail, dt);
                Vector3 ahead = Quaternion.AngleAxis(Angle, body.up) * body.forward, side = Vector3.Cross(body.up, ahead);
                if (!Locked && !Held && Mathf.Abs(g.groundSpeed) < 1f) Angle = Push(Angle, Vector3.Dot(at - g.contactCollider.transform.TransformPoint(g.contactPatch), side) / Mathf.Max(g.contactPatchSize, 0.01f), dt);
                // The game spins it by the aircraft's speed ahead; turned, it rolls its own way.
                if (Wheel != null) Wheel.Rotate((Vector3.Dot(v, ahead) - g.wheelSpeed) / (2f * Mathf.PI * g.wheelRadius) * 360f * dt, 0f, 0f, Space.Self);
            }
            g.steeringAngle = Line(Angle);
        }

        private void LateUpdate()
        {
            if (Fork == null) { enabled = false; return; }
            if (Gear == null || Hinge != null && !Hinge.IsChildOf(Fork.root)) { if (Hinge != null) Fork.SetParent(Hinge, true); enabled = false; return; }      // broken off: it rolls away with the rest
            Fork.localRotation = Quaternion.Euler(0f, Angle, 0f);
        }
    }
}
