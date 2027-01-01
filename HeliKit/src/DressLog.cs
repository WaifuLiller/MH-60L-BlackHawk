using System.Globalization;
using System.Linq;
using UnityEngine;

namespace HeliKit
{
    /// <summary>Every few seconds one line with what the player's helicopter is doing, for ours and for the unchanged base aircraft: the base's lever in a calm hover shows whether UH60\tools\flysim.py counts as the game does.</summary>
    internal static class FlightLog
    {
        internal static bool On = true; internal static float Every = 5f;

        private static float next; private static Aircraft known; private static RotorShaft shaft; private static DuctedFan tail;

        /// <summary>From the plugin's Update.</summary>
        internal static void Tick()
        {
            if (!On || Time.time < next && next - Time.time <= Every) return;      // a new mission may start the clock again
            next = Time.time + Every;
            if (!GameManager.GetLocalAircraft(out Aircraft a) || a.disabled || a.definition == null || a.definition.jsonKey != Heli.Key && a.definition.jsonKey != Heli.BaseKey) { known = null; return; }
            if (a != known)
            {
                // Flown by the player the parts are no longer children of the aircraft.
                known = a; shaft = a.partLookup.Where(p => p != null).Select(p => p.GetComponentInChildren<RotorShaft>()).FirstOrDefault(r => r != null); tail = a.partLookup.Where(p => p != null).Select(p => p.GetComponentInChildren<DuctedFan>()).FirstOrDefault(r => r != null);
            }
            if (shaft == null || a.cockpit == null || a.cockpit.rb == null) return;
            Rigidbody rb = a.cockpit.rb; Transform t = a.cockpit.xform; ControlInputs i = a.GetInputs(); Vector3 wind = NetworkSceneSingleton<LevelInfo>.i != null ? NetworkSceneSingleton<LevelInfo>.i.GetWind(t.GlobalPosition()) : Vector3.zero;
            Vector3 air = rb.linearVelocity - wind; float kg = a.GetMass(), turn = shaft.angularSpeed; StabilatorMotor stab = a.GetComponent<StabilatorMotor>();
            Heli.Log.LogInfo(string.Format(CultureInfo.InvariantCulture,
                "flight {0}: lever {1:0.000}, stick pitch {2:0.00} roll {3:0.00} yaw {4:0.00} | rotor {5:0.0} rpm, thrust {6:0} N ({7:0.00} of weight), takes {8:0} kW, engines give up to {9:0} kW, wash {10:0.0} m/s, vortex ring {11:0.00} | tail {12:0} rpm, {13:0} N | ground speed {14:0.0}, air speed {15:0.0} (ahead {16:0.0}, right {17:0.0}), climb {18:0.0} m/s, wind {19:0.0} | {20:0.0} m up, nose up {21:0.0}, right side down {22:0.0} deg | {23:0} kg, air {24:0.000}{25}",
                a.definition.jsonKey, i.throttle, i.pitch, i.roll, i.yaw, turn * 9.5493f, shaft.currentThrust, shaft.currentThrust / Mathf.Max(kg * 9.81f, 1f), Mathf.Abs(shaft.torqueFromRotors) * turn / 1000f, shaft.availablePower / 1000f, shaft.downdraft, shaft.VRSSmoothed,
                tail != null ? tail.GetRPM() : 0f, tail != null ? tail.currentThrust : 0f, new Vector2(rb.linearVelocity.x, rb.linearVelocity.z).magnitude, air.magnitude, Vector3.Dot(air, t.forward), Vector3.Dot(air, t.right), rb.linearVelocity.y, wind.magnitude,
                a.radarAlt, Mathf.Asin(Mathf.Clamp(t.forward.y, -1f, 1f)) * Mathf.Rad2Deg, -Mathf.Asin(Mathf.Clamp(t.right.y, -1f, 1f)) * Mathf.Rad2Deg, kg, a.airDensity, stab != null ? string.Format(CultureInfo.InvariantCulture, ", stabilator {0:0.0} deg", stab.Angle) : "") + (shaft.TryGetComponent(out RotorTune tune) ? Rotor.Slips ? string.Format(CultureInfo.InvariantCulture, ", sideslip on, eased {0:0} N", tune.Push * Rotor.Ease) : string.Format(CultureInfo.InvariantCulture, ", sideslip off, taken back {0:0} + {1:0} N", tune.Push, tune.Rest) : ""));
        }
    }
}
