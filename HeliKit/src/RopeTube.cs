using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace HeliKit
{
    /// <summary>
    /// The rope's skin round its points: a smooth curve through them and rings that do not twist. Near the camera the rings follow the braid's strands (RopeShape), so its outline is as notched as the real one's;
    /// further off they are round, wider apart and with fewer sides. All rings stand on one grid along the rope, so nothing slides when their number changes; the braid's pictures fit the same grid.
    /// </summary>
    internal sealed class RopeTube
    {
        internal const float Cell = RopeShape.Repeat / RopeShape.Rows, Tile = RopeShape.Repeat * RopeShape.Tiles;      // m between the closest rings; m of rope in the pictures' height
        private const int Near = RopeShape.Sides, Far = 8, Most = 60000; private const float Radius = (float)Rope.Thick * 0.5f;
        internal readonly Vector3[] At; internal readonly Mesh Mesh;
        /// <summary>The ring it starts at; what is above is the top's own piece.</summary>
        internal int From;
        /// <summary>How thick it is against the plain rope, by the way along it in metres; null: the same everywhere.</summary>
        internal Func<float, float> Shape;
        private readonly int n, cells; private readonly float link; private Vector3[] v, no; private Vector4[] t; private Vector2[] uv; private readonly int[] ring, step; private int sides = -1, faces = -1, most;
        private readonly Vector3[] across; private Vector2[] cut;

        internal RopeTube(int points, double length)
        {
            n = points; At = new Vector3[n]; across = new Vector3[n]; link = (float)length / (n - 1); cells = Mathf.Max(1, Mathf.RoundToInt((float)length / Cell)); ring = new int[cells + 2]; step = new int[n];
            Mesh = new Mesh { name = Heli.Key + " fast rope", hideFlags = HideFlags.HideAndDontSave, indexFormat = IndexFormat.UInt16 }; Mesh.MarkDynamic();
        }

        /// <summary>The room it takes, from At.</summary>
        internal Bounds Room()
        {
            Vector3 low = At[0], high = low; for (int i = 1; i < n; i++) { Vector3 p = At[i]; if (p.x < low.x) low.x = p.x; else if (p.x > high.x) high.x = p.x; if (p.y < low.y) low.y = p.y; else if (p.y > high.y) high.y = p.y; if (p.z < low.z) low.z = p.z; else if (p.z > high.z) high.z = p.z; }
            var room = new Bounds((low + high) * 0.5f, high - low + Vector3.one * 0.1f); Mesh.bounds = room; return room;
        }

        /// <summary>Which rings it gets: every cell, every second, every sixth or one for each point, by how far that part is from the eye. True if any part is near enough for the strands.</summary>
        private bool Rings(Vector3? eye, int all, out int count)
        {
            bool near = false;
            for (int i = 0; i < n; i++)
            {
                int s = all; if (eye != null) { float d = (At[i] - eye.Value).sqrMagnitude; s = d < 2.25f ? 1 : d < 16f ? 2 : d < 225f ? 6 : 24; } step[i] = s; near |= s <= 2;
            }
            int most = Most / ((near ? Near : Far) + 1), finest = 1;
            while (true)
            {
                count = 0; int c = From; while (c < cells) { ring[count++] = c; int i = Mathf.Min((int)(c * Cell / link), n - 2), s = Mathf.Max(finest, Mathf.Min(step[i], step[i + 1])); c += s - c % s; }
                ring[count++] = cells; if (count + 1 <= most) return near; finest *= 2;
            }
        }

        private void Room(int rings, int w)
        {
            if (w - 1 != sides)
            {
                sides = w - 1; faces = -1; cut = new Vector2[w]; for (int j = 0; j < w; j++) { float a = j * 2f * Mathf.PI / sides; cut[j] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); }
            }
            int need = rings * w; if (v == null || v.Length < need) { int len = Mathf.Min(Mathf.Max(need, need * 5 / 4), 65000); v = new Vector3[len]; no = new Vector3[len]; t = new Vector4[len]; uv = new Vector2[len]; most = 0; }
        }

        /// <summary>From At. side: any way across the rope's top that does not jump from one picture to the next. eye: where it is looked at from, in At's space; without it all rings stand every so many cells.</summary>
        internal void Build(Vector3 side, Vector3? eye, int all = 2)
        {
            bool near = Rings(eye, all, out int count); int w = (near ? Near : Far) + 1; Room(count + 1, w);
            // The way across is carried from point to point, so that it does not depend on the rings.
            for (int i = 0; i < n; i++)
            {
                Vector3 d = At[Mathf.Min(i + 1, n - 1)] - At[Mathf.Max(i - 1, 0)]; float l = d.magnitude; if (l < 1e-6f) { across[i] = side; continue; } d /= l; side -= d * Vector3.Dot(side, d); l = side.magnitude;
                if (l < 1e-3f) { side = Vector3.Cross(d, Mathf.Abs(d.y) < 0.9f ? Vector3.up : Vector3.right); l = side.magnitude; } side /= l; across[i] = side;
            }
            int parts = count * w > 8000 ? 4 : 1; if (parts == 1) Part(0, count, w); else Parallel.For(0, parts, new ParallelOptions { MaxDegreeOfParallelism = 4 }, k => Part(count * k / parts, count * (k + 1) / parts, w));
            // Closed at the end.
            { int a = (count - 1) * w, b = count * w; Vector3 mid = Vector3.zero, out_ = Vector3.Cross(no[a], no[a + sides / 4]).normalized; for (int j = 0; j < sides; j++) mid += v[a + j]; mid /= sides; for (int j = 0; j < w; j++) { v[b + j] = mid; no[b + j] = out_; t[b + j] = t[a + j]; uv[b + j] = uv[a + j]; } }
            int all_ = (count + 1) * w;
            const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices; most = Mathf.Max(most, all_);
            if (faces != count) Mesh.Clear(false); Mesh.SetVertices(v, 0, all_, quiet); Mesh.SetNormals(no, 0, all_, quiet); Mesh.SetTangents(t, 0, all_, quiet); Mesh.SetUVs(0, uv, 0, all_, quiet); if (faces != count) Faces(count, w); Room();
        }

        private static ushort[] strip = Array.Empty<ushort>(); private static int stripSides;
        private void Faces(int rings, int w)
        {
            // The same for every rope of so many sides; only its length differs.
            int need = rings * sides * 6; if (stripSides != sides || strip.Length < need)
            {
                int r1 = Mathf.Min(rings * 5 / 4, 65000 / w - 1); strip = new ushort[r1 * sides * 6]; stripSides = sides; int k = 0;
                for (int r = 0; r < r1; r++) for (int j = 0; j < sides; j++) { int a = r * w + j, b = a + w; strip[k++] = (ushort)a; strip[k++] = (ushort)(a + 1); strip[k++] = (ushort)b; strip[k++] = (ushort)(a + 1); strip[k++] = (ushort)(b + 1); strip[k++] = (ushort)b; }
            }
            Mesh.SetTriangles(strip, 0, need, 0, false); faces = rings;
        }

        /// <summary>The middle of the rope this many metres along and the axes there; past either end straight on.</summary>
        internal void Spot(float along, out Vector3 m, out Vector3 side, out Vector3 up, out Vector3 d)
        {
            float s = along / link; int i = Mathf.Clamp((int)s, 0, n - 2); float f = Mathf.Clamp01(s - i), f2 = f * f, f3 = f2 * f; Vector3 p1 = At[i], p2 = At[i + 1], p0 = i > 0 ? At[i - 1] : p1 - (p2 - p1), p3 = i < n - 2 ? At[i + 2] : p2 + (p2 - p1);
            m = 0.5f * (2f * p1 + (p2 - p0) * f + (2f * p0 - 5f * p1 + 4f * p2 - p3) * f2 + (3f * p1 - p0 - 3f * p2 + p3) * f3); d = p2 - p0 + (2f * p0 - 5f * p1 + 4f * p2 - p3) * (2f * f) + (3f * p1 - p0 - 3f * p2 + p3) * (3f * f2);
            float l = d.magnitude; d = l > 1e-6f ? d / l : Vector3.up; side = Vector3.Lerp(across[i], across[i + 1], f); side = (side - d * Vector3.Dot(side, d)).normalized; up = Vector3.Cross(d, side); m += d * ((s - i - f) * link);
        }

        private void Part(int from, int to, int w)
        {
            sbyte[] high = RopeShape.High; bool strands = w == Near + 1;
            for (int r = from; r < to; r++)
            {
                int c = ring[r]; float s = Mathf.Min(c * Cell / link, n - 1); int i = Mathf.Min((int)s, n - 2); float f = s - i, f2 = f * f, f3 = f2 * f;
                Vector3 p1 = At[i], p2 = At[i + 1], p0 = i > 0 ? At[i - 1] : p1 - (p2 - p1), p3 = i < n - 2 ? At[i + 2] : p2 + (p2 - p1);
                Vector3 m = 0.5f * (2f * p1 + (p2 - p0) * f + (2f * p0 - 5f * p1 + 4f * p2 - p3) * f2 + (3f * p1 - p0 - 3f * p2 + p3) * f3), d = p2 - p0 + (2f * p0 - 5f * p1 + 4f * p2 - p3) * (2f * f) + (3f * p1 - p0 - 3f * p2 + p3) * (3f * f2);
                float l = d.magnitude; d = l > 1e-6f ? d / l : Vector3.up; Vector3 side = Vector3.Lerp(across[i], across[i + 1], f); side -= d * Vector3.Dot(side, d); side = side.normalized; Vector3 up = Vector3.Cross(d, side);
                float rad = Radius * (Shape != null ? Shape(c * Cell) : 1f), y = c * Cell / Tile; int o = r * w, row = c % RopeShape.Rows * Near; bool raised = strands && Mathf.Min(step[i], step[i + 1]) <= 2;
                for (int j = 0; j < w; j++)
                {
                    Vector2 a = cut[j]; float q = raised ? rad * (1f + high[row + j % Near] * RopeShape.Unit) : rad * RopeShape.Mean;
                    var g = new Vector3(side.x * a.x + up.x * a.y, side.y * a.x + up.y * a.y, side.z * a.x + up.z * a.y); no[o + j] = g; v[o + j] = new Vector3(m.x + g.x * q, m.y + g.y * q, m.z + g.z * q);
                    t[o + j] = new Vector4(up.x * a.x - side.x * a.y, up.y * a.x - side.y * a.y, up.z * a.x - side.z * a.y, 1f); uv[o + j] = new Vector2(j / (float)(w - 1), y);
                }
            }
        }
    }

    /// <summary>A modelled piece that goes with the rope, its top or its end, bent along it. Its file has x and y across the rope and z metres along it, from the top or back from the end.</summary>
    internal sealed class RopePiece
    {
        private const int Steps = 96; private readonly Vector3[] p, no, v, vn; private readonly Vector4[] t, vt; private readonly int[] at; private readonly float[] part; private readonly float low, step; private readonly bool end; internal readonly Mesh Mesh;

        internal RopePiece(Vector3[] points, Vector3[] normals, Vector4[] tangents, Vector2[] uv, int[][] faces, bool end)
        {
            p = points; no = normals; t = tangents; this.end = end; int n = p.Length; v = new Vector3[n]; vn = new Vector3[n]; vt = new Vector4[n]; at = new int[n]; part = new float[n]; low = float.MaxValue; float high = float.MinValue; foreach (Vector3 q in p) { low = Mathf.Min(low, q.z); high = Mathf.Max(high, q.z); } step = (high - low) / (Steps - 1);
            for (int i = 0; i < n; i++) { float s = (p[i].z - low) / step; at[i] = Mathf.Min((int)s, Steps - 2); part[i] = s - at[i]; }
            Mesh = new Mesh { name = Heli.Key + " fast rope piece", hideFlags = HideFlags.HideAndDontSave }; Mesh.MarkDynamic(); Mesh.vertices = p; Mesh.uv = uv; Mesh.subMeshCount = faces.Length; for (int i = 0; i < faces.Length; i++) Mesh.SetTriangles(faces[i], i, false);
        }

        private static readonly Vector3[] m = new Vector3[Steps], a = new Vector3[Steps], b = new Vector3[Steps], c = new Vector3[Steps];
        /// <summary>Not bent now, for nobody sees it: only where it may be, or it would never be seen again.</summary>
        internal void Within(Bounds room) => Mesh.bounds = room;
        /// <summary>After the tube's Build, in the same space.</summary>
        internal void Build(RopeTube rope, float length)
        {
            for (int i = 0; i < Steps; i++) rope.Spot((end ? length : 0f) + low + step * i, out m[i], out a[i], out b[i], out c[i]); var box = new Bounds(m[0], Vector3.zero); for (int i = 1; i < Steps; i++) box.Encapsulate(m[i]); box.Expand(0.2f);
            for (int i = 0; i < p.Length; i++)
            {
                int k = at[i]; float f = part[i], g = 1f - f; Vector3 a0 = a[k], a1 = a[k + 1], b0 = b[k], b1 = b[k + 1], c0 = c[k], c1 = c[k + 1], m0 = m[k], m1 = m[k + 1], q = p[i], r = no[i]; Vector4 w = t[i];
                float ax = a0.x * g + a1.x * f, ay = a0.y * g + a1.y * f, az = a0.z * g + a1.z * f, bx = b0.x * g + b1.x * f, by = b0.y * g + b1.y * f, bz = b0.z * g + b1.z * f, cx = c0.x * g + c1.x * f, cy = c0.y * g + c1.y * f, cz = c0.z * g + c1.z * f;
                v[i] = new Vector3(m0.x * g + m1.x * f + ax * q.x + bx * q.y, m0.y * g + m1.y * f + ay * q.x + by * q.y, m0.z * g + m1.z * f + az * q.x + bz * q.y);
                vn[i] = new Vector3(ax * r.x + bx * r.y + cx * r.z, ay * r.x + by * r.y + cy * r.z, az * r.x + bz * r.y + cz * r.z); vt[i] = new Vector4(ax * w.x + bx * w.y + cx * w.z, ay * w.x + by * w.y + cy * w.z, az * w.x + bz * w.y + cz * w.z, w.w);
            }
            const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices; Mesh.SetVertices(v, 0, v.Length, quiet); Mesh.SetNormals(vn, 0, vn.Length, quiet); Mesh.SetTangents(vt, 0, vt.Length, quiet); Mesh.bounds = box;
        }
    }

    /// <summary>All that is drawn of one rope: the plain rope, its top with the eye and the splice, and its taped end with the loops.</summary>
    internal sealed class RopeSkin
    {
        /// <summary>Makes a piece from its file; set by the mod, for the tests by them.</summary>
        internal static Func<string, bool, RopePiece> Make; internal const int Parts = 3;
        internal readonly RopeTube Tube; internal Vector3[] At => Tube.At; private readonly RopePiece[] near = new RopePiece[2], far = new RopePiece[2]; private readonly bool[] close = { true, true }; private readonly float length; private readonly int n;

        internal RopeSkin(int points, double length)
        {
            n = points; this.length = (float)length; Tube = new RopeTube(points, length) { From = RopeShape.From }; near[0] = Make("rope_top", false); far[0] = Make("rope_top_far", false); near[1] = Make("rope_tail", true); far[1] = Make("rope_tail_far", true);
        }
        internal Mesh this[int part] => part == 0 ? Tube.Mesh : (close[part - 1] ? near : far)[part - 1].Mesh;

        internal void Build(Vector3 side, Vector3? eye)
        {
            Tube.Build(side, eye); for (int i = 0; i < 2; i++) { close[i] = eye == null || (At[i == 0 ? 2 : n - 1] - eye.Value).sqrMagnitude < 49f; (close[i] ? near : far)[i].Build(Tube, length); }
        }
        /// <summary>Instead of Build while nobody sees it.</summary>
        internal Bounds Unseen() { Bounds b = Tube.Room(); b.Expand(0.4f); for (int i = 0; i < 2; i++) (close[i] ? near : far)[i].Within(b); return b; }
        internal void Free(bool drawn = true) { if (drawn) UnityEngine.Object.Destroy(Tube.Mesh); for (int i = 0; i < 2; i++) { if (drawn || !close[i]) UnityEngine.Object.Destroy(near[i].Mesh); if (drawn || close[i]) UnityEngine.Object.Destroy(far[i].Mesh); } }
    }
}
