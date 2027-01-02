using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace HeliKit
{
    /// <summary>
    /// Our men wear bodies of the game (its pilot, its foot soldiers). Those bodies are not in our files: a file of ours that needs one is a recipe (HeliKit\tools\borrow.py) that says which corner of the game's
    /// shape goes where, and has only what we made ourselves in full. The men are put together here from the player's own game. Without the right shapes in the game the files count as missing, and whoever asks does without.
    /// borrowed.txt in the pack lists them: file, number of the shape; and the shapes: "shape", number, name, corners, triangle corners, check sum.
    /// </summary>
    internal static class Borrowed
    {
        private sealed class Shape { internal string Name; internal int Count, Corners; internal uint Sum; internal float Size; internal Vector3[] At, Normal; internal Vector2[] Uv; internal int[] Tri; internal float[] Weight; internal int[] Bone; internal bool Good; }
        private const string List = "borrowed.txt", Pattern = "gunner_P", Cloth = "gunner_C", Folds = "gunner_N"; private const int Wide = 1024;
        private static readonly Dictionary<string, int> needs = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); private static readonly Dictionary<int, Shape> shapes = new Dictionary<int, Shape>();
        private static Material worn; private static bool taken;

        /// <summary>Reads the game's shapes back from the graphics card (the game keeps them nowhere else). On the main thread, before the first of our shapes is asked for.</summary>
        internal static void Take()
        {
            if (taken) return; taken = true; if (!Files.Has(List)) return;
            var clock = System.Diagnostics.Stopwatch.StartNew(); int I(string s) => int.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
            foreach (string l in Files.Lines(List))
            {
                string[] c = l.Split('\t'); if (c.Length < 2) continue;
                if (c[0] == "shape") shapes[I(c[1])] = new Shape { Name = c[2], Count = I(c[3]), Corners = I(c[4]), Sum = uint.Parse(c[5]), Size = I(c[1]) == 0 ? 100f : 1f }; else needs[c[0]] = I(c[1]);
            }
            var all = Resources.FindObjectsOfTypeAll<Mesh>();
            foreach (Shape s in shapes.Values)
            {
                string why = "it is not there";
                foreach (Mesh m in all.Where(x => x.name == s.Name && x.vertexCount == s.Count)) try { Fill(s, m); uint sum = Sum(s); if (s.Tri.Length == s.Corners && sum == s.Sum) { s.Good = true; break; } why = $"it has changed ({s.Tri.Length} triangle corners, sum {sum})"; } catch (Exception e) { why = e.Message; }
                if (!s.Good) Heli.Log.LogWarning($"{Heli.Key}: the game's shape {s.Name} cannot be used, {why}. The men made on it stay away.");
            }
            if (shapes.TryGetValue(0, out Shape body) && body.Good) worn = Resources.FindObjectsOfTypeAll<SkinnedMeshRenderer>().Where(r => r.sharedMesh != null && r.sharedMesh.name == body.Name).Select(r => r.sharedMaterial).FirstOrDefault(m => m != null && m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null);
            Heli.Log.LogInfo($"{Heli.Key}: {shapes.Values.Count(s => s.Good)} of {shapes.Count} bodies taken from the game for our men in {clock.ElapsedMilliseconds} ms.");
        }

        /// <summary>False only for a file that needs a shape we do not have.</summary>
        internal static bool Can(string file) => !needs.TryGetValue(file, out int n) || shapes.TryGetValue(n, out Shape s) && s.Good;

        private static void Fill(Shape s, Mesh m)
        {
            var at = m.GetVertexAttributes(); var streams = new Dictionary<int, byte[]>(); int n = m.vertexCount;
            byte[] Stream(int k)
            {
                if (streams.TryGetValue(k, out byte[] b)) return b;
                using GraphicsBuffer g = m.GetVertexBuffer(k); if (g == null) throw new InvalidOperationException("the graphics card does not give it back"); b = new byte[g.count * g.stride]; g.GetData(b); return streams[k] = b;
            }
            float[] Get(VertexAttribute a, int dim)
            {
                VertexAttributeDescriptor d = at.First(x => x.attribute == a); if (d.format != VertexAttributeFormat.Float32 || d.dimension < dim) throw new InvalidOperationException($"{a} is kept as {d.format}");
                byte[] b = Stream(d.stream); int off = m.GetVertexAttributeOffset(a), step = m.GetVertexBufferStride(d.stream); var f = new float[n * dim]; for (int i = 0; i < n; i++) Buffer.BlockCopy(b, i * step + off, f, i * dim * 4, dim * 4); return f;
            }
            float[] p = Get(VertexAttribute.Position, 3), no = Get(VertexAttribute.Normal, 3), u = Get(VertexAttribute.TexCoord0, 2);
            s.At = new Vector3[n]; s.Normal = new Vector3[n]; s.Uv = new Vector2[n]; for (int i = 0; i < n; i++) { s.At[i] = new Vector3(p[i * 3], p[i * 3 + 1], p[i * 3 + 2]); s.Normal[i] = new Vector3(no[i * 3], no[i * 3 + 1], no[i * 3 + 2]); s.Uv[i] = new Vector2(u[i * 2], u[i * 2 + 1]); }
            using (GraphicsBuffer g = m.GetIndexBuffer())
            {
                var b = new byte[g.count * g.stride]; g.GetData(b); bool wide = m.indexFormat == IndexFormat.UInt32; var t = new List<int>();
                for (int k = 0; k < m.subMeshCount; k++) { SubMeshDescriptor d = m.GetSubMesh(k); for (int i = d.indexStart; i < d.indexStart + d.indexCount; i++) t.Add((wide ? BitConverter.ToInt32(b, i * 4) : BitConverter.ToUInt16(b, i * 2)) + d.baseVertex); }
                s.Tri = t.ToArray();
            }
            if (!at.Any(x => x.attribute == VertexAttribute.BlendIndices)) return;
            s.Weight = Get(VertexAttribute.BlendWeight, 4); VertexAttributeDescriptor q = at.First(x => x.attribute == VertexAttribute.BlendIndices); byte[] j = Stream(q.stream); int o = m.GetVertexAttributeOffset(VertexAttribute.BlendIndices), w = m.GetVertexBufferStride(q.stream);
            int size = q.format == VertexAttributeFormat.UInt32 || q.format == VertexAttributeFormat.SInt32 ? 4 : q.format == VertexAttributeFormat.UInt16 || q.format == VertexAttributeFormat.SInt16 ? 2 : 1; s.Bone = new int[n * 4];
            for (int i = 0; i < n * 4; i++) { int a = i / 4 * w + o + i % 4 * size; s.Bone[i] = size == 4 ? BitConverter.ToInt32(j, a) : size == 2 ? BitConverter.ToUInt16(j, a) : j[a]; }
        }
        /// <summary>FNV over places, picture places and triangles, bit for bit.</summary>
        private static uint Sum(Shape s)
        {
            uint h = 2166136261; void Add(int x) { unchecked { h = (h ^ (uint)x) * 16777619; } } void F(float x) => Add(BitConverter.SingleToInt32Bits(x));
            foreach (Vector3 v in s.At) { F(v.x); F(v.y); F(v.z); } foreach (Vector2 v in s.Uv) { F(v.x); F(v.y); } foreach (int i in s.Tri) Add(i); return h;
        }

        /// <summary>A file as it is, or what its recipe makes. From any thread.</summary>
        internal static byte[] Cook(byte[] f, string name)
        {
            if (f.Length < 12 || f[0] != 'B' || f[3] != '1') return f; string mark = Encoding.ASCII.GetString(f, 0, 4); if (mark != "BOR1" && mark != "BRG1") return f;
            using var r = new BinaryReader(new MemoryStream(f)); r.ReadInt32(); Shape b = shapes.TryGetValue(r.ReadByte(), out Shape x) && x.Good ? x : throw new InvalidOperationException(name + ": the game's shape for it is missing"); return mark == "BOR1" ? Mesh(r, b) : Rig(r, b);
        }
        private static byte[] Mesh(BinaryReader r, Shape b)
        {
            int n = r.ReadInt32(), k = r.ReadInt32(); T[] Array<T>(int c, int size) where T : struct { var a = new T[c]; Buffer.BlockCopy(r.ReadBytes(c * size), 0, a, 0, c * size); return a; }
            float[] m = Array<float>(k * 12, 4), turn = new float[k * 9]; int[] from = Array<int>(n, 4); byte[] g = r.ReadBytes(n); short[] dp = Array<short>(n * 3, 2), dn = Array<short>(n * 3, 2); int own = from.Count(i => i < 0); float[] op = Array<float>(own * 3, 4), on = Array<float>(own * 3, 4), ou = Array<float>(own * 2, 4);
            for (int i = 0; i < k; i++)
            {   // a normal goes by the inverse of the placing, crosswise: the cofactors, without the length
                float A(int y, int z) => m[i * 12 + y * 4 + z]; 
                for (int y = 0; y < 3; y++) for (int z = 0; z < 3; z++) { int y1 = (y + 1) % 3, y2 = (y + 2) % 3, z1 = (z + 1) % 3, z2 = (z + 2) % 3; turn[i * 9 + y * 3 + z] = A(y1, z1) * A(y2, z2) - A(y1, z2) * A(y2, z1); }
            }
            var p = new Vector3[n]; var no = new Vector3[n]; var u = new Vector2[n]; var here = new Dictionary<int, int>(n);
            for (int i = 0, o = 0; i < n; i++)
            {
                if (from[i] < 0) { p[i] = new Vector3(op[o * 3], op[o * 3 + 1], op[o * 3 + 2]); no[i] = new Vector3(on[o * 3], on[o * 3 + 1], on[o * 3 + 2]).normalized; u[i] = new Vector2(ou[o * 2], ou[o * 2 + 1]); o++; continue; }
                Vector3 v = b.At[from[i]] * b.Size, q = b.Normal[from[i]]; int a = g[i] * 12, t = g[i] * 9; here[from[i]] = i; u[i] = b.Uv[from[i]];
                p[i] = new Vector3(m[a] * v.x + m[a + 1] * v.y + m[a + 2] * v.z + m[a + 3] + dp[i] * 1e-5f, m[a + 4] * v.x + m[a + 5] * v.y + m[a + 6] * v.z + m[a + 7] + dp[n + i] * 1e-5f, m[a + 8] * v.x + m[a + 9] * v.y + m[a + 10] * v.z + m[a + 11] + dp[2 * n + i] * 1e-5f);
                var w = new Vector3(turn[t] * q.x + turn[t + 1] * q.y + turn[t + 2] * q.z, turn[t + 3] * q.x + turn[t + 4] * q.y + turn[t + 5] * q.z, turn[t + 6] * q.x + turn[t + 7] * q.y + turn[t + 8] * q.z); w /= Mathf.Max(w.magnitude, 1e-12f);
                no[i] = (w + new Vector3(dn[i], dn[n + i], dn[2 * n + i]) * 1e-4f).normalized;
            }
            int subs = r.ReadInt32(); var names = new byte[subs][]; var tris = new int[subs][];
            for (int s = 0; s < subs; s++)
            {
                names[s] = r.ReadBytes(r.ReadInt32()); int c = r.ReadInt32(); int[] code = Array<int>(c, 4), mine = Array<int>(code.Count(i => i < 0) * 3, 4); var t = tris[s] = new int[c * 3];
                for (int i = 0, o = 0; i < c; i++) if (code[i] < 0) { System.Array.Copy(mine, o, t, i * 3, 3); o += 3; } else { int j = (code[i] >> 1) * 3, back = code[i] & 1; t[i * 3] = here[b.Tri[j + 2 * back]]; t[i * 3 + 1] = here[b.Tri[j + 1]]; t[i * 3 + 2] = here[b.Tri[j + 2 - 2 * back]]; }
            }
            Vector4[] tan = Tangents(p, no, u, tris);
            var to = new MemoryStream(); using var z_ = new BinaryWriter(to); z_.Write(n); foreach (Vector3 v in p) { z_.Write(v.x); z_.Write(v.y); z_.Write(v.z); } foreach (Vector3 v in no) { z_.Write(v.x); z_.Write(v.y); z_.Write(v.z); }
            foreach (Vector4 v in tan) { z_.Write(v.x); z_.Write(v.y); z_.Write(v.z); z_.Write(v.w); } foreach (Vector2 v in u) { z_.Write(v.x); z_.Write(v.y); }
            z_.Write(subs); for (int s = 0; s < subs; s++) { z_.Write(names[s].Length); z_.Write(names[s]); z_.Write(tris[s].Length); foreach (int i in tris[s]) z_.Write(i); } z_.Flush(); return to.ToArray();
        }
        /// <summary>As HeliKit\tools\x40files.py makes them: along the picture's u, w so that cross(N, T) * w goes along v.</summary>
        private static Vector4[] Tangents(Vector3[] p, Vector3[] n, Vector2[] u, int[][] tris)
        {
            var S = new Vector3[p.Length]; var B = new Vector3[p.Length];
            foreach (int[] t in tris) for (int k = 0; k < t.Length; k += 3)
            {
                int a = t[k], b = t[k + 1], c = t[k + 2]; Vector3 e1 = p[b] - p[a], e2 = p[c] - p[a]; Vector2 d1 = u[b] - u[a], d2 = u[c] - u[a]; float r = d1.x * d2.y - d2.x * d1.y; if (Mathf.Abs(r) < 1e-12f) r = 1e-12f; float area = Vector3.Cross(e1, e2).magnitude;
                Vector3 s = (e1 * d2.y - e2 * d1.y) / r, q = (e2 * d1.x - e1 * d2.x) / r; s *= area / Mathf.Max(s.magnitude, 1e-12f); q *= area / Mathf.Max(q.magnitude, 1e-12f); S[a] += s; S[b] += s; S[c] += s; B[a] += q; B[b] += q; B[c] += q;
            }
            var o = new Vector4[p.Length];
            for (int i = 0; i < p.Length; i++)
            {
                Vector3 s = S[i] - n[i] * Vector3.Dot(S[i], n[i]); float l = s.magnitude; if (l < 1e-9f) { s = Vector3.Cross(n[i], Mathf.Abs(n[i].x) < 0.9f ? Vector3.right : Vector3.up); s /= Mathf.Max(s.magnitude, 1e-9f); } else s /= l;
                o[i] = new Vector4(s.x, s.y, s.z, Vector3.Dot(Vector3.Cross(n[i], s), B[i]) < 0f ? -1f : 1f);
            }
            return o;
        }
        private static byte[] Rig(BinaryReader r, Shape b)
        {
            if (b.Weight == null) throw new InvalidOperationException("the game's " + b.Name + " has no bones"); byte[] head = r.ReadBytes(r.ReadInt32()); int n = r.ReadInt32(); var to = new MemoryStream(); using var w = new BinaryWriter(to); w.Write(head); var from = new int[n]; for (int i = 0; i < n; i++) from[i] = r.ReadInt32();
            foreach (int i in from) { if (i < 0) { w.Write(r.ReadBytes(20)); continue; } for (int k = 0; k < 4; k++) w.Write((byte)b.Bone[i * 4 + k]); for (int k = 0; k < 4; k++) w.Write(b.Weight[i * 4 + k]); } w.Flush(); return to.ToArray();
        }

        // --- the gunner's clothes: our camouflage (gunner_P; alpha: 0 cloth, 1 boots, half: no cloth there), shaded by the folds in the game's own picture (MH60\blender\camo.py does the same)
        internal static bool Makes(string picture) => worn != null && (picture == Cloth || picture == Folds) && Files.Has(Pattern + ".x40t");
        /// <summary>The game's picture of the folds, as it is. Not ours to destroy.</summary>
        internal static Texture2D Theirs(string picture) => worn != null && picture == Folds && worn.HasProperty("_BumpMap") ? worn.GetTexture("_BumpMap") as Texture2D : null;
        internal static Texture2D Paint(Texture2D pattern)
        {
            Color32[] c = Pixels(pattern), old = Pixels(worn.GetTexture("_BaseMap")); int n = Wide * Wide; var l = new float[n]; double sum = 0; int boots = 0;
            for (int i = 0; i < n; i++) { l[i] = (old[i].r + old[i].g + old[i].b) / 765f; if (c[i].a > 192) { sum += l[i]; boots++; } }
            float mean = Mathf.Max(boots == 0 ? 1f : (float)(sum / boots), 0.01f); float[] soft = Blur(l, 14f);
            Parallel.For(0, Wide, y =>
            {
                for (int i = y * Wide; i < (y + 1) * Wide; i++)
                {
                    float k = c[i].a > 192 ? Mathf.Clamp(0.35f + l[i] / mean, 0.55f, 1.3f) : c[i].a > 64 ? 1f : 0.35f + 0.65f * Mathf.Clamp((l[i] + 0.03f) / (soft[i] + 0.03f), 0.55f, 1.25f);
                    c[i] = new Color32((byte)Mathf.Min(255f, c[i].r * k), (byte)Mathf.Min(255f, c[i].g * k), (byte)Mathf.Min(255f, c[i].b * k), 255);
                }
            });
            var t = new Texture2D(Wide, Wide, TextureFormat.RGB24, true, false) { name = Heli.Key + " " + Cloth, anisoLevel = 8, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels32(c); t.Apply(true); t.Compress(true); t.Apply(false, true); return t;
        }
        /// <summary>What a picture on the card looks like, bottom row first.</summary>
        private static Color32[] Pixels(Texture t)
        {
            RenderTexture on = RenderTexture.GetTemporary(Wide, Wide, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB), before = RenderTexture.active; var o = new Texture2D(Wide, Wide, TextureFormat.RGBA32, false, false);
            try { Graphics.Blit(t, on); RenderTexture.active = on; o.ReadPixels(new Rect(0, 0, Wide, Wide), 0, 0, false); return o.GetPixels32(); } finally { RenderTexture.active = before; RenderTexture.ReleaseTemporary(on); UnityEngine.Object.Destroy(o); }
        }
        /// <summary>Three running means one after the other: as good as a Gaussian.</summary>
        private static float[] Blur(float[] a, float sigma)
        {
            int h = Mathf.RoundToInt((Mathf.Sqrt(4f * sigma * sigma + 1f) - 1f) / 2f); float over = 1f / (2 * h + 1); var b = new float[a.Length]; a = (float[])a.Clone();      // the caller still needs the sharp one
            for (int pass = 0; pass < 3; pass++) foreach (bool across in new[] { true, false })
            {
                float[] f = a, t = b; int step = across ? 1 : Wide, line = across ? Wide : 1;
                Parallel.For(0, Wide, y => { int o = y * line; float s = 0f; for (int k = -h; k <= h; k++) s += f[o + Mathf.Clamp(k, 0, Wide - 1) * step]; for (int x = 0; x < Wide; x++) { t[o + x * step] = s * over; s += f[o + Mathf.Min(x + h + 1, Wide - 1) * step] - f[o + Mathf.Max(x - h, 0) * step]; } });
                a = t; b = f;
            }
            return a;
        }
    }
}
