using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// How the open ammunition chute hangs: a springy ladder of fixed length between the sill and the gun, lying over what is under it and going round behind the gun's arm. One plain curve between the ends made cusps, where
    /// the frames cut through each other. This is bend() of UH60\blender\m134_mount.py in C#: change both (E:\UH60\m134\code\ladder compares them). Nothing of the game in it.
    /// All in model space with x turned outwards, so both sides are worked out alike.
    /// </summary>
    internal static class Ladder
    {
        internal const int Rounds = 60; private const float Stiff = 0.6f, Weight = 0.0006f, Handle = 0.22f, Sag = 0.20f;
        /// <summary>What lies under it: places (x, lowest middle of the chute, z) and half width; then the sill: height, and x from where it falls away.</summary>
        internal static Vector4[] Ridge = System.Array.Empty<Vector4>(); internal static Vector2 Sill = new Vector2(-9f, 0f);

        private static readonly Vector3[] back = new Vector3[32]; private static readonly float[] X = new float[32], Y = new float[32], Z = new float[32], bx = new float[32], by = new float[32], bz = new float[32];

        /// <summary>Places of p.Length points at equal steps. a, da: start and the way it leaves; b, db: end and the way it arrives; gun, right, up, ahead: the gun's pivot and its axes without the tipping. Plain numbers, as it runs every frame while a gun swings.</summary>
        internal static void Hang(Vector3 a, Vector3 da, Vector3 b, Vector3 db, float length, Vector3 gun, Vector3 right, Vector3 up, Vector3 ahead, Vector3[] p)
        {
            int n = p.Length, parts = Ridge.Length - 1; float l = length / (n - 1); Vector3 low = new Vector3(0f, -Sag, 0f), h1 = a + da * Handle + low, h2 = b - db * Handle + low, second = a + da * l, last = b - db * l;
            for (int i = 0; i < n; i++) { float t = i / (n - 1f), u = 1f - t; Vector3 q = i == 0 ? a : i == 1 ? second : i == n - 2 ? last : i == n - 1 ? b : a * (u * u * u) + h1 * (3f * u * u * t) + h2 * (3f * u * t * t) + b * (t * t * t); X[i] = q.x; Y[i] = q.y; Z[i] = q.z; }
            for (int round = 0; round < Rounds; round++)
            {
                for (int i = 0; i < n; i++) { bx[i] = X[i]; by[i] = Y[i]; bz[i] = Z[i]; }
                for (int i = 2; i < n - 2; i++)
                {
                    const float k6 = Stiff / 6f;
                    float x = bx[i] + k6 * (4f * (bx[i - 1] + bx[i + 1]) - 6f * bx[i] - bx[i - 2] - bx[i + 2]), y = by[i] + k6 * (4f * (by[i - 1] + by[i + 1]) - 6f * by[i] - by[i - 2] - by[i + 2]) - Weight, z = bz[i] + k6 * (4f * (bz[i - 1] + bz[i + 1]) - 6f * bz[i] - bz[i - 2] - bz[i + 2]);
                    // The ground under it: slopes, no steps, so that nothing jumps while the gun swings.
                    float past = x - Sill.y, floor = past > 0f ? Sill.x - 1.6f * past : Sill.x;
                    for (int k = 0; k < parts; k++)
                    {
                        ref Vector4 r0 = ref Ridge[k]; ref Vector4 r1 = ref Ridge[k + 1]; float dx = r1.x - r0.x, dz = r1.z - r0.z, w = ((x - r0.x) * dx + (z - r0.z) * dz) / (dx * dx + dz * dz); w = w < 0f ? 0f : w > 1f ? 1f : w;
                        float top = r0.y + w * (r1.y - r0.y); if (top <= floor) continue; float ox = x - r0.x - w * dx, oz = z - r0.z - w * dz, off = (float)System.Math.Sqrt(ox * ox + oz * oz) - (r0.w + w * (r1.w - r0.w)); if (off > 0f) top -= 1.6f * off; if (top > floor) floor = top;
                    }
                    if (y < floor) y = floor;
                    // Behind the arm, not through it.
                    float ex = x - gun.x, ey = y - gun.y, ez = z - gun.z, gy = ex * up.x + ey * up.y + ez * up.z;
                    if (gy > -0.32f && gy < 0.06f)
                    {
                        float gx = ex * right.x + ey * right.y + ez * right.z, gz = ex * ahead.x + ey * ahead.y + ez * ahead.z, edge = -0.122f; if (gx > 0.19f) edge += 1.5f * (gx - 0.19f); else if (gx < -0.02f) edge += 1.5f * (-0.02f - gx);
                        if (gz > edge && gz < 0.30f) { float m = (edge - gz) * 0.5f; x += ahead.x * m; y += ahead.y * m; z += ahead.z * m; }
                    }
                    X[i] = x; Y[i] = y; Z[i] = z;
                }
                for (int pass = 0; pass < 3; pass++) { for (int i = 1; i < n - 2; i++) Pull(i, n, l); for (int i = n - 3; i > 0; i--) Pull(i, n, l); }      // every step back to its length, forth and back
            }
            for (int i = 0; i < n; i++) p[i] = new Vector3(X[i], Y[i], Z[i]);
        }
        private static void Pull(int i, int n, float l)
        {
            float x = X[i + 1] - X[i], y = Y[i + 1] - Y[i], z = Z[i + 1] - Z[i], e = 1f - l / Mathf.Max((float)System.Math.Sqrt(x * x + y * y + z * z), 1e-9f), u = i > 1 ? 1f : 0f, v = i + 1 < n - 2 ? 1f : 0f; if (u > 0f && v > 0f) u = v = 0.5f;
            u *= e; v *= e; X[i] += x * u; Y[i] += y * u; Z[i] += z * u; X[i + 1] -= x * v; Y[i + 1] -= y * v; Z[i + 1] -= z * v;
        }

        /// <summary>The stiff first piece, from the box to where the bending part starts: the curve of rib() in m134_mount.py. Places p[0..before-1] at equal steps, measured back from from, and their turns, in model space.</summary>
        internal static void FirstPiece(Vector3 from, float step, int before, float side, Vector3[] p, Quaternion[] to)
        {
            const int fine = 200; Vector3 a = DoorGunSettings.FeedBox, a1 = a + new Vector3(0f, DoorGunSettings.FeedRise, 0f), b1 = from - new Vector3(DoorGunSettings.FeedBack, 0f, 0f), last = from, way = new Vector3(1f, 0f, 0f); float gone = 0f; int k = 1;
            for (int i = fine - 1; i >= 0 && k <= before; i--)
            {
                float t = i / (float)fine, u = 1f - t; Vector3 q = a * (u * u * u) + a1 * (3f * u * u * t) + b1 * (3f * u * t * t) + from * (t * t * t), d = last - q; float l = Mathf.Sqrt(Vector3.Dot(d, d)); if (l > 1e-6f) way = d * (1f / l);
                for (; k <= before && gone + l >= k * step; k++) Put(k); gone += l; last = q;
            }
            for (; k <= before; k++) Put(k);      // straight on into the box
            void Put(int j) { Vector3 q = last - way * (j * step - gone), z = new Vector3(way.x * side, way.y, way.z), y = Vector3.Cross(z, new Vector3(0f, 0f, -side)); p[before - j] = new Vector3(q.x * side, q.y, q.z); to[before - j] = Pose.Look(z, y); }
        }

        /// <summary>Turns of the points: z along the chute, y carried along from the first side without twisting, then the rest of the way to the last side spread evenly. Never hint by hint: that flips when a hint lies along the chute.</summary>
        internal static void Frames(Vector3[] p, Vector3 first, Vector3 last, Quaternion[] to)
        {
            int n = p.Length; Vector3 T(int i) => Pose.Unit(p[Mathf.Min(i + 1, n - 1)] - p[Mathf.Max(i - 1, 0)]); Vector3 t = T(0), u = Pose.Unit(first - t * Vector3.Dot(first, t)); back[0] = u;
            for (int i = 1; i < n; i++)
            {
                Vector3 t1 = T(i), a = Vector3.Cross(t, t1); float s = Mathf.Sqrt(Vector3.Dot(a, a)), c = Vector3.Dot(t, t1); if (s > 1e-6f) { a *= 1f / s; u = u * c + Vector3.Cross(a, u) * s + a * (Vector3.Dot(a, u) * (1f - c)); }
                back[i] = u; t = t1;
            }
            Vector3 e = last - t * Vector3.Dot(last, t); float w = Mathf.Atan2(Vector3.Dot(Vector3.Cross(u, e), t), Vector3.Dot(u, e));
            for (int i = 0; i < n; i++) { t = T(i); float q = w * i / (n - 1f); to[i] = Pose.Look(t, back[i] * Mathf.Cos(q) + Vector3.Cross(t, back[i]) * Mathf.Sin(q)); }
        }
    }
}
