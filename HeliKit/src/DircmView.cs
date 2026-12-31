using System;

namespace HeliKit
{
    /// <summary>Which directions a head can see past the hull: one bit for every 5 degrees, 36 rows from straight down to straight up, each 72 from the tail round by the left to the tail again. Worked out offline from the shapes.</summary>
    internal static class DircmView
    {
        internal const int Rows = 36, Columns = 72;

        internal static byte[] Read(string text)
        {
            byte[] b = Convert.FromBase64String(text); if (b.Length != Rows * Columns / 8) throw new FormatException($"a view has {b.Length} bytes, not {Rows * Columns / 8}");
            return b;
        }

        /// <summary>Direction in the helicopter's own frame, length 1: x right, y up, z ahead.</summary>
        internal static bool Free(byte[] view, float x, float y, float z)
        {
            const double deg = 180 / Math.PI;
            int row = (int)((Math.Asin(Math.Max(-1.0, Math.Min(1.0, y))) * deg + 90) / 5), column = (int)((Math.Atan2(x, z) * deg + 180) / 5);
            int i = Math.Max(0, Math.Min(Rows - 1, row)) * Columns + Math.Max(0, Math.Min(Columns - 1, column));
            return (view[i >> 3] >> (i & 7) & 1) != 0;
        }

#if !DIRCM_TEST
        internal static bool Free(byte[] view, UnityEngine.Vector3 way) => Free(view, way.x, way.y, way.z);
#endif
    }
}
