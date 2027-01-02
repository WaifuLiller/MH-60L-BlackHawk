using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// On the rotor. The game plays the rotor at one loudness for its speed; here it follows the load as well, and the slap of the blades is worked out from the flow through the disc.
    /// A blade slaps when it hits the vortex the one before has left. That needs the wake to stay in the plane of the disc: the air coming up through it (sinking, or the disc tilted back in a flare) has to cancel
    /// the rotor's own wash. Some of it is there in all flight, heard from outside: real ones beat clearly in slow flight and coming towards the camera (MH60\sound\SOURCES.md). A steep climb and a steep dive are quiet, a shallow descent at 50 to 110 knots, a flare and a hard turn are loud. That agrees with NASA's flights of a MH-60A.
    /// </summary>
    internal sealed class RotorVoice : MonoBehaviour
    {
        public RotorShaft Shaft; public AudioSource Rotor, Slap; public float Out, In, Loud, Always; public StartSound Start;
        private const float Placed = 0.35f;      // in the cockpit: how much stays at the rotor's place, the rest is all around
        private const float Sound = 340f;
        private float slap, load = 1f, blend = -1f, heard = 1f; private bool inside;

        // Late: the camera has changed its view by then, and the game has set its pitch and loudness for this frame. What is set here counts for the next.
        private void LateUpdate()
        {
            RotorShaft s = Shaft; if (s == null || Rotor == null) return;
            CameraStateManager cam = SceneSingleton<CameraStateManager>.i; Aircraft a = s.aircraft; if (a == null || cam == null) return;
            if (blend < 0f) blend = Rotor.spatialBlend;
            bool now = cam.currentState == cam.cockpitState && cam.followingUnit == a;
            if (now != inside) { inside = now; Rotor.spatialBlend = now ? Mathf.Min(Placed, blend) : blend; if (Slap != null) Slap.spatialBlend = Rotor.spatialBlend; }

            float dt = Time.deltaTime; if (dt <= 0f) return;
            Rigidbody rb = s.unitPart != null ? s.unitPart.rb : null; float want = 0f, hang = 1f;
            if (rb != null && !s.detached)
            {
                hang = Mathf.Clamp(s.currentThrust / Mathf.Max(a.GetMass() * 9.81f, 1f), 0f, 2f); want = Hit(s, a, rb, hang);
            }
            load = Mathf.Lerp(load, hang, Mathf.Min(1f, dt / 0.25f)); slap = Mathf.Lerp(slap, want, Mathf.Min(1f, dt / (want > slap ? 0.25f : 0.5f)));
            heard = Mathf.MoveTowards(heard, Start != null ? Mathf.Max(Start.Rotor, Mathf.Clamp01((load - 0.75f) / 0.2f)) : 1f, dt / 1.5f);      // behind the engines while they start, all of it as soon as it lifts
            s.volume = heard * (inside ? In : Out) * Mathf.Lerp(0.8f, 1f, Mathf.Clamp01(load));      // blades flat on the ground, 2 dB less

            if (Slap == null) return;
            float some = inside ? slap : Mathf.Max(slap, Always * Mathf.Clamp01((load - 0.5f) / 0.35f));      // none while the wheels carry it
            float ratio = s.angularSpeedRatio * s.condition, v = Rotor.enabled && !s.detached ? Loud * some * Mathf.Clamp01((ratio - 0.6f) * 3.3f) * (inside ? 0.5f : Ahead(a, cam)) : 0f;
            if (v < 0.004f) { if (Slap.isPlaying) Slap.Stop(); return; }
            Slap.pitch = Rotor.pitch; Slap.dopplerLevel = Rotor.dopplerLevel; Slap.volume = v; Slap.mute = Rotor.mute;
            // On the rotor's beat: both files are whole numbers of beats, and the game puts the rotor's somewhere else whenever the view changes.
            int off = Rotor.timeSamples - Slap.timeSamples, beat = HeliSound.Beat; off = ((off % beat) + beat) % beat;
            if (!Slap.isPlaying) { Slap.Play(); Slap.timeSamples = Rotor.timeSamples % Slap.clip.samples; }
            else if (off > 400 && off < beat - 400) Slap.timeSamples = Rotor.timeSamples % Slap.clip.samples;
        }

        /// <summary>0 to 1.</summary>
        private static float Hit(RotorShaft s, Aircraft a, Rigidbody rb, float hang)
        {
            Vector3 wind = NetworkSceneSingleton<LevelInfo>.i != null ? NetworkSceneSingleton<LevelInfo>.i.GetWind(a.GlobalPosition()) : Vector3.zero;
            Vector3 v = rb.linearVelocity - wind, up = s.xform.up; float through = -Vector3.Dot(v, up), along = Vector3.ProjectOnPlane(v, up).magnitude;
            // The slap was set by ear with 1.15 times the ideal wash and none added for climbing; the flight model's own factors must not move it.
            float tip = Mathf.Max(s.angularSpeed * (s.bladeLength + s.hubRadius), 1f), share = along / tip, wash = (s.downdraft - HeliKit.Rotor.ClimbLoss * Mathf.Max(v.y, 0f)) * 1.15f / Mathf.Max(HeliKit.Rotor.DownwashFactor, 0.1f), miss = (wash - through) / 2.2f;      // m/s by which the wake leaves the disc
            float window = Mathf.Clamp01((share - 0.08f) / 0.07f) * Mathf.Clamp01((0.38f - share) / 0.10f), wake = window * Mathf.Exp(-miss * miss) * Mathf.Clamp(hang, 0f, 1.5f);
            float turn = window * Mathf.Clamp01((hang - 1.2f) / 0.6f) * 0.7f;
            float fast = Mathf.Clamp01(((tip + along) / Sound - 0.84f) / 0.08f) * 0.5f;      // near the speed of sound at the blade going forward
            return Mathf.Clamp01(Mathf.Max(wake, turn) + fast);
        }

        /// <summary>It goes forwards and down; from behind little of it is heard.</summary>
        private static float Ahead(Aircraft a, CameraStateManager cam)
        {
            Vector3 to = (cam.transform.position - a.transform.position).normalized; return Mathf.Lerp(0.3f, 1f, 0.5f + 0.5f * Vector3.Dot(to, a.transform.forward));
        }
    }
}
