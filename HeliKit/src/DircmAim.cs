using System;

namespace HeliKit
{
    /// <summary>Angles of a turret's optics: tip away from straight out, 90 looks along the hull; then yaw about the dome's axis, 90 looks right. Up is out for the roof, down for the belly.</summary>
    internal static class DircmAim
    {
        /// <summary>Straight out any yaw will do: it keeps the one it has.</summary>
        internal static void Angles(float x, float y, float z, bool down, float now, out float yaw, out float tip)
        {
            const double deg = 180 / Math.PI; double flat = Math.Sqrt(x * x + z * z);
            tip = (float)(Math.Atan2(flat, down ? -y : y) * deg); yaw = flat < 0.01 ? now : (float)(Math.Atan2(x, z) * deg);
            if (tip > 100f) tip = 100f;      // further it would touch its fork
        }
    }
}
