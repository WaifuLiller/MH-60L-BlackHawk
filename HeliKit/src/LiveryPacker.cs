using System;
using System.Threading.Tasks;

namespace HeliKit
{
    /// <summary>A painter's picture made ready for the graphics card: every size down to 1 x 1, packed as BC7 (mode 6), a quarter of the memory. Rows from the bottom up, as Unity has them. Nothing in here needs the engine: MH60\tools\liverytest tries it.</summary>
    internal static class LiveryPacker
    {
        internal const int Smallest = 64, Largest = 4096;
        internal static int Hands = 3;      // cores at once: the game goes on beside it

        /// <summary>Why a picture of this size cannot be used; null when it can.</summary>
        internal static string Refuses(int w, int h) => (w & (w - 1)) != 0 || (h & (h - 1)) != 0 || w < Smallest || h < Smallest || w > 2 * Largest || h > 2 * Largest ? $"it is {w} x {h}; sides must be 512, 1024, 2048 or 4096" : null;
        internal static int Halvings(int w, int h) => Math.Max(w, h) > Largest ? 1 : 0;
        internal static int Levels(int w, int h) { int n = 1; while (w > 1 || h > 1) { w = Math.Max(1, w / 2); h = Math.Max(1, h / 2); n++; } return n; }
        internal static int Size(int w, int h) { int n = 0; for (; ; ) { n += ((w + 3) / 4) * ((h + 3) / 4) * 16; if (w == 1 && h == 1) return n; w = Math.Max(1, w / 2); h = Math.Max(1, h / 2); } }

        /// <summary>rgba: 4 bytes each, w x h. srgb: a colour picture, whose smaller sizes are mixed as light and not as numbers.</summary>
        internal static byte[] Pack(byte[] rgba, ref int w, ref int h, bool srgb)
        {
            for (int k = Halvings(w, h); k > 0; k--) { rgba = Half(rgba, w, h, srgb); w = Math.Max(1, w / 2); h = Math.Max(1, h / 2); }
            var o = new byte[Size(w, h)]; int at = 0, x = w, y = h;
            for (; ; ) { Blocks(rgba, x, y, o, at); at += ((x + 3) / 4) * ((y + 3) / 4) * 16; if (x == 1 && y == 1) return o; rgba = Half(rgba, x, y, srgb); x = Math.Max(1, x / 2); y = Math.Max(1, y / 2); }
        }

        private static readonly ushort[] light = Light(); private static readonly byte[] back = Back();
        private static ushort[] Light() { var t = new ushort[256]; for (int i = 0; i < 256; i++) { double c = i / 255.0; t[i] = (ushort)Math.Round(16383 * (c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4))); } return t; }
        private static byte[] Back() { var t = new byte[16384]; for (int i = 0; i < t.Length; i++) { double c = i / 16383.0; t[i] = (byte)Math.Round(255 * (c <= 0.0031308 ? c * 12.92 : 1.055 * Math.Pow(c, 1 / 2.4) - 0.055)); } return t; }

        internal static byte[] Half(byte[] a, int w, int h, bool srgb)
        {
            int x2 = Math.Max(1, w / 2), y2 = Math.Max(1, h / 2), dx = w > 1 ? 4 : 0, dy = h > 1 ? w * 4 : 0; var o = new byte[x2 * y2 * 4];
            Share(y2, y =>
            {
                int to = y * x2 * 4; for (int x = 0; x < x2; x++, to += 4)
                {
                    int p = (h > 1 ? 2 * y : y) * w * 4 + (w > 1 ? 2 * x : x) * 4;
                    for (int c = 0; c < 4; c++) { int q = p + c; o[to + c] = srgb && c < 3 ? back[(light[a[q]] + light[a[q + dx]] + light[a[q + dy]] + light[a[q + dx + dy]] + 2) >> 2] : (byte)((a[q] + a[q + dx] + a[q + dy] + a[q + dx + dy] + 2) >> 2); }
                }
            });
            return o;
        }
        private static void Share(int n, Action<int> row) { if (n < 32) for (int i = 0; i < n; i++) row(i); else Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = Hands }, row); }

        private static void Blocks(byte[] a, int w, int h, byte[] o, int at) { int bw = (w + 3) / 4, bh = (h + 3) / 4; Share(bh, by => { var s = new Work(); for (int bx = 0; bx < bw; bx++) Block(a, w, h, bx * 4, by * 4, o, at + (by * bw + bx) * 16, s); }); }

        private sealed class Work { internal readonly float[] P = new float[64]; internal readonly int[] E = new int[8], Best = new int[8], Q = new int[16], BestQ = new int[16]; }
        private static readonly int[] weight = { 0, 4, 9, 13, 17, 21, 26, 30, 34, 38, 43, 47, 51, 55, 60, 64 };

        /// <summary>One line through the 16 colours, 16 steps on it. Both ends keep their lowest bit set, so full alpha stays exactly full.</summary>
        private static void Block(byte[] a, int w, int h, int x0, int y0, byte[] o, int at, Work s)
        {
            float[] p = s.P; float m0 = 0, m1 = 0, m2 = 0, m3 = 0;
            for (int i = 0; i < 16; i++) { int q = (Math.Min(y0 + (i >> 2), h - 1) * w + Math.Min(x0 + (i & 3), w - 1)) * 4, k = i * 4; m0 += p[k] = a[q]; m1 += p[k + 1] = a[q + 1]; m2 += p[k + 2] = a[q + 2]; m3 += p[k + 3] = a[q + 3]; }
            m0 /= 16; m1 /= 16; m2 /= 16; m3 /= 16; float a00 = 0, a01 = 0, a02 = 0, a03 = 0, a11 = 0, a12 = 0, a13 = 0, a22 = 0, a23 = 0, a33 = 0;
            for (int k = 0; k < 64; k += 4) { float r = p[k] - m0, g = p[k + 1] - m1, b = p[k + 2] - m2, f = p[k + 3] - m3; a00 += r * r; a01 += r * g; a02 += r * b; a03 += r * f; a11 += g * g; a12 += g * b; a13 += g * f; a22 += b * b; a23 += b * f; a33 += f * f; }
            // The longest direction: from the row of the channel that varies most, a few times through the matrix.
            float v0, v1, v2, v3; if (a00 >= a11 && a00 >= a22 && a00 >= a33) { v0 = a00; v1 = a01; v2 = a02; v3 = a03; } else if (a11 >= a22 && a11 >= a33) { v0 = a01; v1 = a11; v2 = a12; v3 = a13; } else if (a22 >= a33) { v0 = a02; v1 = a12; v2 = a22; v3 = a23; } else { v0 = a03; v1 = a13; v2 = a23; v3 = a33; }
            for (int n = 0; n < 5; n++)
            {
                float t0 = a00 * v0 + a01 * v1 + a02 * v2 + a03 * v3, t1 = a01 * v0 + a11 * v1 + a12 * v2 + a13 * v3, t2 = a02 * v0 + a12 * v1 + a22 * v2 + a23 * v3, t3 = a03 * v0 + a13 * v1 + a23 * v2 + a33 * v3, l = Math.Max(Math.Max(Math.Abs(t0), Math.Abs(t1)), Math.Max(Math.Abs(t2), Math.Abs(t3)));
                if (l < 1e-6f) break; l = 1 / l; v0 = t0 * l; v1 = t1 * l; v2 = t2 * l; v3 = t3 * l;
            }
            float len = v0 * v0 + v1 * v1 + v2 * v2 + v3 * v3, lo = 0, hi = 0; if (len > 1e-9f) { len = (float)(1 / Math.Sqrt(len)); v0 *= len; v1 *= len; v2 *= len; v3 *= len; for (int k = 0; k < 64; k += 4) { float d = (p[k] - m0) * v0 + (p[k + 1] - m1) * v1 + (p[k + 2] - m2) * v2 + (p[k + 3] - m3) * v3; if (d < lo) lo = d; if (d > hi) hi = d; } }
            float best = Try(p, m0 + v0 * lo, m1 + v1 * lo, m2 + v2 * lo, m3 + v3 * lo, m0 + v0 * hi, m1 + v1 * hi, m2 + v2 * hi, m3 + v3 * hi, s.Best, s.BestQ);
            // With the steps each colour got, the ends that fit them best; twice at most, as long as it helps.
            for (int n = 0; n < 2 && best > 16; n++)
            {
                float aa = 0, ab = 0, bb = 0, r0 = 0, g0 = 0, b0 = 0, f0 = 0, r1 = 0, g1 = 0, b1 = 0, f1 = 0;
                for (int i = 0; i < 16; i++) { float t = weight[s.BestQ[i]] / 64f, u = 1 - t; int k = i * 4; aa += u * u; ab += u * t; bb += t * t; r0 += u * p[k]; g0 += u * p[k + 1]; b0 += u * p[k + 2]; f0 += u * p[k + 3]; r1 += t * p[k]; g1 += t * p[k + 1]; b1 += t * p[k + 2]; f1 += t * p[k + 3]; }
                float det = aa * bb - ab * ab; if (Math.Abs(det) < 1e-4f) break; det = 1 / det;
                float e = Try(p, (r0 * bb - r1 * ab) * det, (g0 * bb - g1 * ab) * det, (b0 * bb - b1 * ab) * det, (f0 * bb - f1 * ab) * det, (r1 * aa - r0 * ab) * det, (g1 * aa - g0 * ab) * det, (b1 * aa - b0 * ab) * det, (f1 * aa - f0 * ab) * det, s.E, s.Q);
                if (e >= best) break; best = e; Array.Copy(s.E, s.Best, 8); Array.Copy(s.Q, s.BestQ, 16);
            }
            // The first step's highest bit is not written and must be 0: else the line is read from its other end.
            int[] z = s.Best, y = s.BestQ; bool turn = y[0] > 7; ulong low = 1UL << 6, high = 0; int bit = 7;
            for (int c = 0; c < 4; c++) { ulong first = (ulong)(turn ? z[c + 4] : z[c]) >> 1, second = (ulong)(turn ? z[c] : z[c + 4]) >> 1; low |= first << bit; bit += 7; low |= second << bit; bit += 7; }
            low |= 1UL << 63; high = 1; bit = 1; for (int i = 0; i < 16; i++) { high |= (ulong)(turn ? 15 - y[i] : y[i]) << bit; bit += i == 0 ? 3 : 4; }
            for (int i = 0; i < 8; i++) { o[at + i] = (byte)(low >> (8 * i)); o[at + 8 + i] = (byte)(high >> (8 * i)); }
        }

        private static int End(float v) { int q = (int)Math.Floor((v - 1) * 0.5f + 0.5f); return (q < 0 ? 0 : q > 127 ? 127 : q) * 2 + 1; }
        private static float Try(float[] p, float r0, float g0, float b0, float f0, float r1, float g1, float b1, float f1, int[] e, int[] q)
        {
            e[0] = End(r0); e[1] = End(g0); e[2] = End(b0); e[3] = End(f0); e[4] = End(r1); e[5] = End(g1); e[6] = End(b1); e[7] = End(f1);
            float dr = e[4] - e[0], dg = e[5] - e[1], db = e[6] - e[2], df = e[7] - e[3], l = dr * dr + dg * dg + db * db + df * df, per = l > 0 ? 15 / l : 0, all = 0;
            for (int i = 0; i < 16; i++)
            {
                int k = i * 4; float r = p[k] - e[0], g = p[k + 1] - e[1], b = p[k + 2] - e[2], f = p[k + 3] - e[3]; int n = (int)((r * dr + g * dg + b * db + f * df) * per + 0.5f); n = n < 0 ? 0 : n > 15 ? 15 : n; q[i] = n;
                float t = weight[n] / 64f; r -= t * dr; g -= t * dg; b -= t * db; f -= t * df; all += r * r + g * g + b * b + f * f;
            }
            return all;
        }
    }
}
