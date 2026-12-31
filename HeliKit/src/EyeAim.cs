using System;

namespace HeliKit
{
    /// <summary>
    /// How a camera turret under the nose gets to where it should look: two motors, each with a top speed and a limited push, that brake in time and do not overshoot. No Unity in here, so it can be tried outside the game.
    /// Degrees. Yaw: 0 ahead, 90 right, all the way round. Lift: 0 level, 90 straight up.
    /// </summary>
    internal sealed class EyeAim
    {
        internal float Yaw, Lift, YawRate, LiftRate; internal float Speed = 60f, Most = 120f, Push = 180f, Down = -90f, Up = 20f;

        internal static float Wrap(float a) { a %= 360f; return a > 180f ? a - 360f : a <= -180f ? a + 360f : a; }

        /// <summary>Angles of a direction, x right, y up, z ahead. Straight up or down any yaw will do: it keeps the one it has.</summary>
        internal static void Angles(float x, float y, float z, float now, out float yaw, out float lift)
        {
            const double deg = 180 / Math.PI; double flat = Math.Sqrt((double)x * x + (double)z * z); lift = (float)(Math.Atan2(y, flat) * deg); yaw = flat < 0.02 * Math.Abs(y) || flat == 0 ? now : (float)(Math.Atan2(x, z) * deg);
        }

        /// <summary>One picture further, towards these angles; at a stop it waits there and goes on turning sideways.</summary>
        internal void Step(float yaw, float lift, float dt)
        {
            if (dt <= 0f) return; lift = Math.Max(Down, Math.Min(Up, lift));
            Yaw = Wrap(Yaw + One(Wrap(yaw - Yaw), ref YawRate, dt)); Lift = Math.Max(Down, Math.Min(Up, Lift + One(lift - Lift, ref LiftRate, dt)));
        }

        /// <summary>
        /// The same while the nose moves under it: first back to where it looked in the world (these angles now), then on towards the target. All of it no faster than the motors can turn at most:
        /// nearly straight below, a small roll of the nose swings the direction half way round, and the housing would jump there.
        /// </summary>
        internal void Hold(float heldYaw, float heldLift, float yaw, float lift, float dt)
        {
            if (dt <= 0f) return; float y = Yaw, l = Lift, most = Most * dt; Yaw = heldYaw; Lift = Math.Max(Down, Math.Min(Up, heldLift)); Step(yaw, lift, dt);
            Yaw = Wrap(y + Math.Max(-most, Math.Min(most, Wrap(Yaw - y)))); Lift = l + Math.Max(-most, Math.Min(most, Lift - l));
        }

        /// <summary>Is there nothing left to do?</summary>
        internal bool At(float yaw, float lift) => YawRate == 0f && LiftRate == 0f && Math.Abs(Wrap(yaw - Yaw)) < 0.001f && Math.Abs(lift - Lift) < 0.001f;

        private float One(float left, ref float rate, float dt)
        {
            // As fast as it can still stop from; near the end the rest of the way in one go, or it would creep.
            float want = Math.Sign(left) * Math.Min(Speed, (float)Math.Sqrt(2.0 * 0.8 * Push * Math.Abs(left))), most = Push * dt; rate += Math.Max(-most, Math.Min(most, want - rate)); float way = rate * dt;
            if (Math.Abs(left) <= Math.Max(0.02f, Math.Abs(way)) && Math.Abs(rate) <= Math.Max(6f, 2f * most)) { rate = 0f; return left; }
            return way;
        }
    }
}
