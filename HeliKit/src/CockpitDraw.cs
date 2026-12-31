using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace HeliKit
{
    /// <summary>
    /// Draws lines, figures and pictures for the cockpit's displays: a page fills one list of corners, which goes to the graphics card as one mesh. Pixels, y downwards, angles in degrees clockwise from up.
    /// Knows nothing of the game, so that the tests (E:\UH60\interior\unity) run the very same code. No garbage once the lists have grown to their size.
    /// </summary>
    internal sealed class Ink
    {
        internal const int S = 0, M = 1, L = 2, XL = 3;                    // sizes of the letters ...
        private static int[] Caps => LetterSheet.Caps;
        internal const float Left = 0f, Middle = 0.5f, Right = 1f;

        private struct Corner { internal Vector3 At; internal Color Tint; internal Vector2 Uv; }
        private static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float32, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2)
        };
        private const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;

        private Corner[] corners = new Corner[8192]; private ushort[] index = new ushort[16384]; private int count, used;
        private readonly Texture[] sheets = new Texture[32]; private readonly int[] starts = new int[33]; private int batches;
        private float cx0, cy0, cx1, cy1, width, height;
        private Mesh mesh; private Texture2D atlas; private Material material; private CommandBuffer commands; private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private bool flip; private static readonly int mainTex = Shader.PropertyToID("_MainTex");
        internal int Corners => count;

        /// <summary>paint: a material with the UI/Default shader; it is copied.</summary>
        internal Ink(Material paint)
        {
            material = new Material(paint) { name = "HeliKit display ink", hideFlags = HideFlags.HideAndDontSave };
            material.SetInt("_UIVertexColorAlwaysGammaSpace", 0);          // the colours here are linear already
            mesh = new Mesh { name = "HeliKit display", hideFlags = HideFlags.HideAndDontSave }; mesh.MarkDynamic(); mesh.subMeshCount = sheets.Length;      // never changed again: a new count cuts the list of corners short
            commands = new CommandBuffer { name = "HeliKit displays" };
            MakeAtlas(); flip = UpsideDown();
        }

        internal bool Alive => mesh != null && material != null && atlas != null;

        internal void Dispose()
        {
            Kill(mesh); Kill(material); Kill(atlas); mesh = null; material = null; atlas = null; commands?.Release(); commands = null;
        }
        private static void Kill(UnityEngine.Object o) { if (o == null) return; if (Application.isPlaying) UnityEngine.Object.Destroy(o); else UnityEngine.Object.DestroyImmediate(o); }

        /// <summary>Which way up a render texture gets filled depends on the graphics interface: tried out once with a white upper half.</summary>
        private bool UpsideDown()
        {
            var t = new RenderTexture(4, 4, 0, RenderTextureFormat.ARGB32) { hideFlags = HideFlags.HideAndDontSave }; var back = new Texture2D(4, 4, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave }; RenderTexture before = RenderTexture.active;
            try
            {
                Begin(4, 4); Fill(0, 0, 4, 2, Color.white); End(t, Color.black);
                RenderTexture.active = t; back.ReadPixels(new Rect(0, 0, 4, 4), 0, 0, false); Color32[] c = back.GetPixels32();      // row 0 is the lowest
                return c[1].g > c[13].g;
            }
            finally { RenderTexture.active = before; t.Release(); Kill(t); Kill(back); }
        }

        // --- a page

        internal void Begin(int w, int h) { count = used = batches = letters = 0; width = w; height = h; NoClip(); }
        internal void Clip(float x0, float y0, float x1, float y1) { cx0 = x0; cy0 = y0; cx1 = x1; cy1 = y1; }
        internal void NoClip() { cx0 = cy0 = 0f; cx1 = width; cy1 = height; }

        internal void End(RenderTexture to, Color ground)
        {
            RenderTexture before = RenderTexture.active; commands.Clear(); commands.SetRenderTarget(to); commands.ClearRenderTarget(false, true, ground);
            if (count > 0)
            {
                mesh.SetVertexBufferParams(corners.Length, Layout); mesh.SetVertexBufferData(corners, 0, 0, count, 0, Quiet);
                mesh.SetIndexBufferParams(index.Length, IndexFormat.UInt16); mesh.SetIndexBufferData(index, 0, 0, used, Quiet);
                starts[batches] = used; for (int i = 0; i < sheets.Length; i++) mesh.SetSubMesh(i, new SubMeshDescriptor(0, 0), Quiet);      // the last page's pieces first, or a new one lies over them for a moment and Unity warns each time
                for (int i = 0; i < batches; i++) mesh.SetSubMesh(i, new SubMeshDescriptor(starts[i], starts[i + 1] - starts[i]), Quiet);
                commands.SetViewProjectionMatrices(Matrix4x4.identity, flip ? Matrix4x4.Ortho(0f, width, 0f, height, -1f, 1f) : Matrix4x4.Ortho(0f, width, height, 0f, -1f, 1f));
                for (int i = 0; i < batches; i++) { block.SetTexture(mainTex, sheets[i] != null ? sheets[i] : atlas); commands.DrawMesh(mesh, Matrix4x4.identity, material, i, 0, block); }
            }
            if (to.useMipMap && !to.autoGenerateMips) commands.GenerateMips(to);
            Graphics.ExecuteCommandBuffer(commands); RenderTexture.active = before; for (int i = 0; i < batches; i++) sheets[i] = null;
        }

        private void Sheet(Texture t)
        {
            if (batches > 0 && ReferenceEquals(sheets[batches - 1], t)) return;
            if (batches == sheets.Length) return;                          // never so many; what follows would get the wrong picture, not an error
            sheets[batches] = t; starts[batches++] = used;
        }

        private readonly Corner[] poly = new Corner[16], cut = new Corner[16];

        /// <summary>The first n corners of poly, a convex shape, cut off at the clip rectangle.</summary>
        private void Add(int n, Texture sheet)
        {
            Corner[] p = poly; bool inside = true, l = true, r = true, u = true, d = true;
            for (int i = 0; i < n; i++)
            {
                Vector3 a = p[i].At; if (float.IsNaN(a.x + a.y) || float.IsInfinity(a.x + a.y)) return;
                bool ol = a.x < cx0, or = a.x > cx1, ou = a.y < cy0, od = a.y > cy1; l &= ol; r &= or; u &= ou; d &= od; if (ol || or || ou || od) inside = false;
            }
            if (l || r || u || d) return;
            if (!inside) for (int side = 0; side < 4; side++)
            {
                Corner[] to = p == poly ? cut : poly; int m = 0;
                for (int i = 0; i < n; i++)
                {
                    Corner a = p[i], b = p[(i + 1) % n]; float da = Out(a.At, side), db = Out(b.At, side);
                    if (da >= 0f) to[m++] = a;
                    if (da >= 0f != db >= 0f) { float t = da / (da - db); to[m++] = new Corner { At = Vector3.LerpUnclamped(a.At, b.At, t), Tint = Color.LerpUnclamped(a.Tint, b.Tint, t), Uv = Vector2.LerpUnclamped(a.Uv, b.Uv, t) }; }
                }
                p = to; n = m; if (n < 3) return;
            }
            if (count + n > 65000) return;
            if (count + n > corners.Length) Array.Resize(ref corners, corners.Length * 2); if (used + n * 3 > index.Length) Array.Resize(ref index, index.Length * 2);
            Sheet(sheet);
            for (int i = 2; i < n; i++) { index[used++] = (ushort)count; index[used++] = (ushort)(count + i - 1); index[used++] = (ushort)(count + i); }
            for (int i = 0; i < n; i++) corners[count++] = p[i];
        }
        private float Out(Vector3 a, int side) => side == 0 ? a.x - cx0 : side == 1 ? cx1 - a.x : side == 2 ? a.y - cy0 : cy1 - a.y;
        private void Set(int i, float x, float y, Color c, float u, float v) { poly[i].At = new Vector3(x, y, 0f); poly[i].Tint = c; poly[i].Uv = new Vector2(u, v); }

        // --- shapes

        internal void Fill(float x0, float y0, float x1, float y1, Color c) => Quad(x0, y0, x1, y0, x1, y1, x0, y1, c);
        internal void Quad(float ax, float ay, float bx, float by, float qx, float qy, float dx, float dy, Color c)
        {
            Set(0, ax, ay, c, white, white); Set(1, bx, by, c, white, white); Set(2, qx, qy, c, white, white); Set(3, dx, dy, c, white, white); Add(4, atlas);
        }
        /// <summary>From one colour at its first side to another at the side across.</summary>
        internal void Fade(float ax, float ay, float bx, float by, float qx, float qy, float dx, float dy, Color ab, Color qd)
        {
            Set(0, ax, ay, ab, white, white); Set(1, bx, by, ab, white, white); Set(2, qx, qy, qd, white, white); Set(3, dx, dy, qd, white, white); Add(4, atlas);
        }
        /// <summary>With soft edges: the triangle and a thin line round it.</summary>
        internal void Tri(float ax, float ay, float bx, float by, float qx, float qy, Color c, bool full = true)
        {
            if (full) { Set(0, ax, ay, c, white, white); Set(1, bx, by, c, white, white); Set(2, qx, qy, c, white, white); Add(3, atlas); }
            float w = full ? 1f : 2.5f; Line(ax, ay, bx, by, w, c); Line(bx, by, qx, qy, w, c); Line(qx, qy, ax, ay, w, c);
        }
        internal void Box(float x0, float y0, float x1, float y1, float w, Color c)
        {
            Fill(x0, y0, x1, y0 + w, c); Fill(x0, y1 - w, x1, y1, c); Fill(x0, y0 + w, x0 + w, y1 - w, c); Fill(x1 - w, y0 + w, x1, y1 - w, c);
        }

        /// <summary>Soft along its sides. Level and upright ones come out sharp.</summary>
        internal void Line(float x0, float y0, float x1, float y1, float w, Color c)
        {
            float dx = x1 - x0, dy = y1 - y0, l = Mathf.Sqrt(dx * dx + dy * dy); if (l < 0.01f) return;
            Profile(w, out float half, out float u, out float v); float nx = -dy / l * half, ny = dx / l * half, du = half / AtlasW;
            Set(0, x0 + nx, y0 + ny, c, u - du, v); Set(1, x1 + nx, y1 + ny, c, u - du, v); Set(2, x1 - nx, y1 - ny, c, u + du, v); Set(3, x0 - nx, y0 - ny, c, u + du, v); Add(4, atlas);
        }
        internal void Dashed(float x0, float y0, float x1, float y1, float w, Color c, float dash = 10f, float gap = 8f)
        {
            float dx = x1 - x0, dy = y1 - y0, l = Mathf.Sqrt(dx * dx + dy * dy); if (l < 0.01f || l > 5000f) return; dx /= l; dy /= l;
            for (float a = 0f; a < l; a += dash + gap) { float b = Mathf.Min(a + dash, l); Line(x0 + dx * a, y0 + dy * a, x0 + dx * b, y0 + dy * b, w, c); }
        }
        internal void Arc(float x, float y, float r, float from, float to, float w, Color c, bool dashed = false)
        {
            int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(to - from) * Mathf.Deg2Rad * r / 9f), 2, 120); Profile(w, out float half, out float u, out float v); float du = half / AtlasW, a = from * Mathf.Deg2Rad, s0 = Mathf.Sin(a), k0 = -Mathf.Cos(a);
            for (int i = 1; i <= n; i++)
            {
                a = Mathf.Lerp(from, to, i / (float)n) * Mathf.Deg2Rad; float s1 = Mathf.Sin(a), k1 = -Mathf.Cos(a), ri = r - half, ro = r + half;
                if (!dashed || (i & 1) == 0) { Set(0, x + s0 * ri, y + k0 * ri, c, u - du, v); Set(1, x + s1 * ri, y + k1 * ri, c, u - du, v); Set(2, x + s1 * ro, y + k1 * ro, c, u + du, v); Set(3, x + s0 * ro, y + k0 * ro, c, u + du, v); Add(4, atlas); }
                s0 = s1; k0 = k1;
            }
        }
        internal void Circle(float x, float y, float r, float w, Color c) => Arc(x, y, r, 0f, 360f, w, c);
        internal void Disc(float x, float y, float r, Color c)
        {
            const int n = 48; float px = x, py = y - r;
            for (int i = 1; i <= n; i++) { float a = i * 2f * Mathf.PI / n, qx = x + Mathf.Sin(a) * r, qy = y - Mathf.Cos(a) * r; Set(0, x, y, c, white, white); Set(1, px, py, c, white, white); Set(2, qx, qy, c, white, white); Add(3, atlas); px = qx; py = qy; }
            Circle(x, y, r, 1f, c);
        }
        /// <summary>A mark across a circle's line, as on a dial.</summary>
        internal void Tick(float x, float y, float r0, float r1, float angle, float w, Color c)
        {
            float a = angle * Mathf.Deg2Rad, s = Mathf.Sin(a), k = -Mathf.Cos(a); Line(x + s * r0, y + k * r0, x + s * r1, y + k * r1, w, c);
        }

        /// <summary>A picture, or the part uv of it (from below, as Unity counts), upright in this rectangle.</summary>
        internal void Picture(Texture t, float x0, float y0, float x1, float y1, Rect uv, Color c)
        {
            if (t == null) return; Set(0, x0, y0, c, uv.xMin, uv.yMax); Set(1, x1, y0, c, uv.xMax, uv.yMax); Set(2, x1, y1, c, uv.xMax, uv.yMin); Set(3, x0, y1, c, uv.xMin, uv.yMin); Add(4, t);
        }
        /// <summary>The part of a picture that lies round a point of it, turned: a moving map. at: that point (0..1 from below left); acrossU, acrossV: how much of the picture one pixel is.</summary>
        internal void Turned(Texture t, float x, float y, Vector2 at, float acrossU, float acrossV, float angle, Color c)
        {
            if (t == null) return; float a = angle * Mathf.Deg2Rad, s = Mathf.Sin(a), k = Mathf.Cos(a);
            // The whole picture as one quad: outside it there is no map, and clipping cuts it to the window.
            void One(int i, float u, float v) { float e = (u - at.x) / acrossU, n = (v - at.y) / acrossV; Set(i, x + e * k - n * s, y - (e * s + n * k), c, u, v); }
            One(0, 0f, 1f); One(1, 1f, 1f); One(2, 1f, 0f); One(3, 0f, 0f); Add(4, t);
        }

        // --- text: put together piece by piece without making strings, then written

        private readonly char[] letter = new char[128]; private int letters;
        internal Ink Put(string s) { if (s != null) for (int i = 0; i < s.Length && letters < letter.Length; i++) letter[letters++] = s[i]; return this; }
        internal Ink Put(char c) { if (letters < letter.Length) letter[letters++] = c; return this; }
        /// <summary>At most this many letters of it.</summary>
        internal Ink Put(string s, int most) { if (s != null) for (int i = 0; i < s.Length && i < most; i++) Put(s[i]); return this; }
        internal Ink Num(int v, int digits = 1, char pad = '0')
        {
            if (v < 0) { Put('-'); v = v == int.MinValue ? int.MaxValue : -v; }
            int n = 1; for (int t = v; t >= 10; t /= 10) n++; for (int i = n; i < digits; i++) Put(pad);
            int p = 1; for (int i = 1; i < n; i++) p *= 10; for (; p > 0; p /= 10) Put((char)('0' + v / p % 10)); return this;
        }
        internal Ink Num(float v, int digits = 1, char pad = '0') => Num(Whole(v), digits, pad);
        internal Ink Dec(float v, int places = 1)
        {
            int k = places == 2 ? 100 : 10, n = Whole(v * k); if (n < 0) { Put('-'); n = -n; } Num(n / k); Put('.'); return Num(n % k, places);
        }
        internal static int Whole(float v) => float.IsNaN(v) ? 0 : (int)Mathf.Clamp(Mathf.Round(v), -9999999f, 9999999f);

        internal void Text(string s, float x, float y, int size, Color c, float align = Left, float angle = 0f) { letters = 0; Put(s).Text(x, y, size, c, align, angle); }
        /// <summary>Writes what was put before. y: the middle of the letters.</summary>
        internal void Text(float x, float y, int size, Color c, float align = Left, float angle = 0f)
        {
            int cap = Caps[size]; float step = Step(size), l = 0f; for (int i = 0; i < letters; i++) l += Wide(letter[i]) * step; l -= step * Gap;
            float a = angle * Mathf.Deg2Rad, s = Mathf.Sin(a), k = Mathf.Cos(a), at = -l * align, w = cellW[size], h = cap + 2 * Pad; bool level = angle == 0f; if (level) { x = Mathf.Round(x); y = Mathf.Round(y - cap * 0.5f) + cap * 0.5f; }
            for (int i = 0; i < letters; i++)
            {
                char ch = letter[i]; float next = at + Wide(ch) * step; int g = Glyph(ch);
                if (g >= 0)
                {
                    float x0 = at - Pad, y0 = -cap * 0.5f - Pad; if (Wide(ch) < 1f) x0 -= step * 0.25f; if (level) x0 = Mathf.Round(x + x0) - x;
                    Rect r = cells[size, g]; float x1 = x0 + w, y1 = y0 + h;
                    Set(0, x + x0 * k - y0 * s, y + x0 * s + y0 * k, c, r.xMin, r.yMax); Set(1, x + x1 * k - y0 * s, y + x1 * s + y0 * k, c, r.xMax, r.yMax); Set(2, x + x1 * k - y1 * s, y + x1 * s + y1 * k, c, r.xMax, r.yMin); Set(3, x + x0 * k - y1 * s, y + x0 * s + y1 * k, c, r.xMin, r.yMin); Add(4, atlas);
                }
                at = next;
            }
            letters = 0;
        }
        internal static float Step(int size) => Caps[size] * 0.83f;
        internal static float Cap(int size) => Caps[size];
        private const float Gap = 0.3f; private static float Wide(char c) => c == '.' || c == ':' || c == '\'' ? 0.5f : 1f;

        // --- the letters: strokes on a grid 4 wide and 6 high, two digits a point; ~ = round corners. Made here as the font files of others are not ours to ship.

        private static readonly int[] glyphs = MakeGlyphs();
        private static int[] MakeGlyphs() { var g = new int[128]; for (int i = 0; i < 128; i++) g[i] = LetterSheet.Known.IndexOf(char.ToUpperInvariant((char)i)); return g; }
        private static int Glyph(char c) => c == ' ' || c == '\u00a0' ? -1 : c == '\u00b0' ? glyphs['*'] : c == '\u2013' || c == '\u2011' ? glyphs['-'] : c < 128 ? glyphs[c] : glyphs['?'];

        private const int AtlasW = LetterSheet.AtlasW, AtlasH = LetterSheet.AtlasH, Pad = LetterSheet.Pad, Widest = LetterSheet.Widest; private const float white = 0.002f;
        private Rect[,] cells; private int[] cellW; private int profileRow;

        /// <summary>Where the edge of a line this wide is kept in the atlas: every quarter pixel up to 6 wide.</summary>
        private void Profile(float w, out float half, out float u, out float v)
        {
            int i = Mathf.Clamp(Mathf.RoundToInt(w * 4f), 2, Widest); half = i * 0.125f + 1f; u = (8f + i * 16f) / AtlasW; v = (profileRow + 2f) / AtlasH;
        }

        private void MakeAtlas()
        {
            LetterSheet s = LetterSheet.Drawing().GetAwaiter().GetResult(); cells = s.Cells; cellW = s.CellW; profileRow = s.ProfileRow;
            atlas = new Texture2D(AtlasW, AtlasH, TextureFormat.RGBA32, false, true) { name = "HeliKit display letters", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; atlas.SetPixels32(s.Colours); atlas.Apply(false, true);
        }

    }

    /// <summary>All the displays' letters, drawn once: four sizes of 62 take Unity's Mono 0.4 s. Always the same, so every helicopter's displays share them. Drawn beside the game, so nothing in this class may ask the engine for anything, not even to set it up.</summary>
    internal sealed class LetterSheet
    {
        internal readonly Rect[,] Cells = new Rect[4, 64]; internal readonly int[] CellW = new int[4]; internal int ProfileRow; internal Color32[] Colours;
        private static readonly object gate = new object(); private static System.Threading.Tasks.Task<LetterSheet> sheet;
        /// <summary>Starts drawing them, so that they are there when a cockpit is switched on. Displays that need them earlier wait.</summary>
        internal static System.Threading.Tasks.Task<LetterSheet> Drawing() { lock (gate) return sheet ??= System.Threading.Tasks.Task.Run(DrawSheet); }

        internal static readonly int[] Caps = { 20, 27, 38, 56 };           // ... and how high they are
        internal const int AtlasW = 1024, AtlasH = 512, Pad = 3, Widest = 24;
        internal const string Known = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ-+.,:/%()=<>*'?!#[]_|^";
        private static readonly string[] Strokes =
        {
            "~010516364541301001", "152620", "~051636454433 330040", "~051636454433 1333 ~334241301001", "30360242", "460603 ~0333424130 ~301001", "~453616050110304142331302", "064620", "~130405163645443313 ~130201103041423313", "~011030414536160504133344",
            "0004264440 0242", "0006 ~063645443303 ~033342413000", "~4536160501103041", "0006 ~062644422000", "46060040 0333", "460600 0333", "~4536160501103041 414323", "0006 4046 0343", "1030 1636 2620", "~4641301001", "0006 4602 1340", "060040", "0006234640", "00064046",
            "~010516364541301001", "0006 ~063645443303", "~010516364541301001 2240", "0006 ~063645443303 2340", "~4536160504133342 ~3342413010 1001", "0646 2620", "~060110304146", "062046", "0610233046", "0046 0640", "062346 2320", "06460040",
            "1333", "1333 2224", "2020", "2110", "2121 2424", "0046", "0046 ~0506161505 ~3031414030", "~36242230", "~16242210", "0242 0444", "453341", "053301", "~1516262515", "2624", "~051636454422 2020", "2622 2020", "1016 3036 0242 0444", "36161030", "16363010", "0040", "2620", "0326434"
        };

        private static LetterSheet DrawSheet()
        {
            var sheet = new LetterSheet(); Rect[,] cells = sheet.Cells; int[] cellW = sheet.CellW; var a = new byte[AtlasW * AtlasH]; for (int y = 0; y < 6; y++) for (int x = 0; x < 6; x++) a[y * AtlasW + x] = 255;
            int top = 8; sheet.ProfileRow = top;
            for (int i = 0; i <= Widest; i++) for (int x = 0; x < 16; x++) { byte b = (byte)(255f * Mathf.Clamp01(i * 0.125f + 0.5f - Mathf.Abs(x + 0.5f - 8f))); for (int y = 0; y < 4; y++) a[(top + y) * AtlasW + i * 16 + x] = b; }
            top += 6; var points = new System.Collections.Generic.List<Vector2>(); var ends = new System.Collections.Generic.List<int>();
            for (int size = 0; size < Caps.Length; size++)
            {
                int cap = Caps[size], w = cellW[size] = Mathf.CeilToInt(cap * 0.58f) + 2 * Pad, h = cap + 2 * Pad, left = 0; float grid = cap / 6f, half = cap * (size == 3 ? 0.062f : 0.072f) + 0.15f;
                for (int g = 0; g < Known.Length; g++)
                {
                    if (left + w > AtlasW) { left = 0; top += h + 1; }
                    points.Clear(); ends.Clear();
                    foreach (string word in Strokes[g].Split(' ')) { int from = points.Count; Stroke(word, points, grid, cap, half); if (points.Count > from) ends.Add(points.Count); }
                    for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                    {
                        var p = new Vector2(x + 0.5f, y + 0.5f); float d = 1e9f;
                        for (int k = 0, e = 0; k < points.Count; k++) { if (k == ends[e]) e++; Vector2 b = k + 1 < ends[e] ? points[k + 1] : points[k]; d = Mathf.Min(d, Away(p, points[k], b)); }
                        a[(top + y) * AtlasW + left + x] = (byte)(255f * Mathf.Clamp01(half + 0.5f - d));
                    }
                    cells[size, g] = new Rect(left / (float)AtlasW, top / (float)AtlasH, w / (float)AtlasW, h / (float)AtlasH); left += w + 1;
                }
                top += h + 1; if (top > AtlasH) throw new InvalidOperationException("the letters do not fit");
            }
            var c = new Color32[a.Length]; for (int i = 0; i < c.Length; i++) c[i] = new Color32(255, 255, 255, a[i]); sheet.Colours = c; return sheet;
        }

        private static void Stroke(string word, System.Collections.Generic.List<Vector2> to, float grid, int cap, float half)
        {
            bool round = word[0] == '~'; var p = new System.Collections.Generic.List<Vector2>();
            // The strokes' middle lines stay half their width inside the cap height, or round letters would stand out over the others.
            for (int i = round ? 1 : 0; i + 1 < word.Length; i += 2) p.Add(new Vector2(Pad + half + (word[i] - '0') / 4f * (cap * 0.58f - 2f * half), Pad + half + (word[i + 1] - '0') / 6f * (cap - 2f * half)));
            bool ring = p.Count > 3 && (p[0] - p[p.Count - 1]).sqrMagnitude < 0.01f;
            for (int n = 0; round && n < 2; n++)
            {
                var q = new System.Collections.Generic.List<Vector2>(); if (!ring) q.Add(p[0]);
                for (int i = 0; i + 1 < p.Count; i++) { if (ring || i > 0) q.Add(Vector2.Lerp(p[i], p[i + 1], 0.25f)); if (ring || i + 2 < p.Count) q.Add(Vector2.Lerp(p[i], p[i + 1], 0.75f)); }
                if (ring) q.Add(q[0]); else q.Add(p[p.Count - 1]); p = q;
            }
            to.AddRange(p);
        }
        private static float Away(Vector2 p, Vector2 a, Vector2 b) { Vector2 d = b - a; float l = d.sqrMagnitude, t = l > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, d) / l) : 0f; return (p - a - d * t).magnitude; }
    }
}
