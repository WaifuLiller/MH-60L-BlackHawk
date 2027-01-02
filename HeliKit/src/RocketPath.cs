using System;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// Where a rocket without a laser spot goes, step by step as the game's Missile moves it: thrust along the nose, gravity, wind, fins that turn the flight towards the nose, and its steering at a point 10 km ahead of the launch.
    /// It starts with the helicopter's own movement, so drift and turns carry over. Knows nothing of the game (test: MH60\tools\hudtest).
    /// </summary>
    internal sealed class RocketPath
    {
        internal struct Motor { internal float Wait, Thrust, Burn, Fuel; }
        internal float Mass, Fins, Torque, P, D, Supersonic; internal Motor[] Motors; internal Func<float, float> Lift, Drag;      // the last two by the angle between nose and flight, in radians
        private const float Longest = 12f;      // s

        /// <summary>Flies from a place until it is so many metres away, or until meets says it has struck something (the part of the last piece that was still free; below 0: nothing). Gives the way from the start.</summary>
        internal Vector3 Fly(Vector3 speed, Vector3 nose, Vector3 up, Vector3 wind, float air, float sound, float metres, float dt, Func<Vector3, Vector3, float> meets, out bool struck)
        {
            Vector3 at = Vector3.zero, last = at, aim = nose * 10000f, turn = Vector3.zero, side = Vector3.Cross(up, nose).normalized; up = Vector3.Cross(nose, side);
            float mass = Mass, wait = Motors.Length > 0 ? Motors[0].Wait : 0f, fuel = Motors.Length > 0 ? Motors[0].Fuel : 0f, wasX = 0f, wasY = 0f; int stage = 0; bool settled = false; struck = false;
            for (int i = 0; i * dt < Longest; i++)
            {
                Vector3 push = Vector3.zero, was = at;
                if (stage < Motors.Length)
                {
                    Motor m = Motors[stage];
                    if (fuel <= 0f) { stage++; if (stage < Motors.Length) { fuel = Motors[stage].Fuel; wait = Motors[stage].Wait; } }
                    else if (wait > 0f) wait -= dt;
                    else { float gone = m.Fuel / m.Burn * dt; fuel -= gone; mass -= gone; push = nose * m.Thrust; }
                }
                // Steering
                Vector3 to = (aim - at).normalized, now = settled ? nose * 0.5f + speed.normalized * 0.5f : nose; if (!settled && (i + 1) * dt > 2f && Vector3.Dot(to, now) > 0.985f) settled = true;
                Vector3 wantTo = to - Vector3.Project(to, now); float x = 30f * Vector3.Dot(wantTo, side), y = 30f * Vector3.Dot(wantTo, up);
                float turnX = Mathf.Clamp(Mathf.Clamp(x, -1f, 1f) * P + (x - wasX) / dt * D, -1f, 1f), turnY = Mathf.Clamp(Mathf.Clamp(y, -1f, 1f) * P + (y - wasY) / dt * D, -1f, 1f); wasX = x; wasY = y;
                // Air
                Vector3 flow = speed - wind; float v = flow.magnitude;
                if (v > 0.1f)
                {
                    Vector3 along = flow / v, across = nose - along * Vector3.Dot(nose, along); float sine = across.magnitude, angle = Mathf.Atan2(sine, Vector3.Dot(nose, along)), force = air * v * v * 0.5f * Fins, slow = Drag(angle) * force;
                    if (Supersonic > 0f) { if (v > 1.1f * sound) slow *= 1f + Supersonic; else if (v > 0.9f * sound) { float k = 1f - Mathf.Abs(sound - v) / (sound * 0.1f); slow *= 1f + k * k * k * (Supersonic + 0.15f); } }
                    push -= along * slow; if (sine > 1e-6f) push += across / sine * (Lift(angle) * force);
                }
                speed += (push / mass + Vector3.down * 9.81f) * dt; at += speed * dt;
                turn += (side * turnX + up * turnY) * (Torque * dt); nose = (nose + turn * dt).normalized;
                if (meets != null && (i & 3) == 3) { float free = meets(last, at); if (free >= 0f) { struck = true; return Vector3.Lerp(last, at, free); } last = at; }
                float d = at.magnitude; if (d >= metres) { float b = was.magnitude; return Vector3.Lerp(was, at, Mathf.Clamp01((metres - b) / Mathf.Max(d - b, 1e-4f))); }
            }
            return at;
        }
    }
}
