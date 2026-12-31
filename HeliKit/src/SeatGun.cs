using UnityEngine;

namespace HeliKit
{
    /// <summary>A heavy gun that hangs in its mount and is pulled after the eyes: a damped spring for swing and tip, in degrees. Tried in UH60\tools\seatsim ("gun").</summary>
    internal sealed class SeatGun
    {
        private const float Pull = 9f, Damp = 0.62f, Fastest = 160f, Bounce = 0.2f;      // rad/s, share of critical, degrees a second, what is left of the speed at a stop
        internal Vector2 At { get; private set; } private Vector2 speed;

        internal void Rest(Vector2 at) { At = at; speed = Vector2.zero; }

        /// <summary>to: swing, tip. side.x: how far it swings to either side. loose 0: at once; the looser, the slower.</summary>
        internal void Step(Vector2 to, Vector2 side, float low, float high, float loose, float dt)
        {
            if (loose < 0.05f) { Rest(to); return; } float w = Pull / Mathf.Sqrt(loose); int n = Mathf.Max(1, Mathf.CeilToInt(dt / 0.005f)); float h = dt / n;      // small steps, so that it swings the same at any frame rate
            for (int i = 0; i < n; i++)
            {
                speed = Vector2.ClampMagnitude(speed + ((to - At) * (w * w) - speed * (2f * Damp * w)) * h, Fastest); Vector2 a = At + speed * h;
                if (Mathf.Abs(a.x) > side.x) { a.x = Mathf.Clamp(a.x, -side.x, side.x); speed.x *= -Bounce; }
                if (a.y < low || a.y > high) { a.y = Mathf.Clamp(a.y, low, high); speed.y *= -Bounce; }
                At = a;
            }
        }
    }
}
