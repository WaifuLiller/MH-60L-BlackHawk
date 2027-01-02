using UnityEngine;

namespace HeliKit
{
    /// <summary>The card of a magnetic compass: it floats. It keeps to the earth while the helicopter turns round it, swings a little behind and past, and stays level until it touches its bowl.</summary>
    internal sealed class CompassCard
    {
        private const float Quick = 2.6f, Damped = 0.5f;      // how fast it comes round (1/s), and how much its liquid holds it: under 1 it swings past once
        private float at, rate; private bool known;
        internal float Reading => at;

        /// <summary>A step. heading: degrees; up: the world's up as the helicopter sees it; most: how far the card can lean (degrees). Gives how it stands in the helicopter, from the way it was made: N at the pointer, level.</summary>
        internal Quaternion Step(float heading, Vector3 up, float most, float dt)
        {
            if (!known) { known = true; at = heading; rate = 0f; }
            for (float left = dt; left > 0f; left -= 0.02f) { float d = Mathf.Min(left, 0.02f); rate += (Quick * Quick * Mathf.DeltaAngle(at, heading) - 2f * Damped * Quick * rate) * d; at += rate * d; }
            at = Mathf.Repeat(at, 360f);
            float flat = Mathf.Sqrt(up.x * up.x + up.z * up.z), lean = Mathf.Min(Mathf.Atan2(flat, up.y), most * Mathf.Deg2Rad) * 0.5f, turn = -at * Mathf.Deg2Rad * 0.5f;
            Quaternion level = flat < 1e-5f ? new Quaternion(0f, 0f, 0f, 1f) : new Quaternion(up.z / flat * Mathf.Sin(lean), 0f, -up.x / flat * Mathf.Sin(lean), Mathf.Cos(lean));
            return level * new Quaternion(0f, Mathf.Sin(turn), 0f, Mathf.Cos(turn));
        }
    }
}
