using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace HeliKit
{
    /// <summary>The model written by HeliKit\tools\export.py: model.txt lists the pieces and markers, each piece has its .x40m file (see CONTRACT.md). Pictures (.x40t) are loaded when asked for.</summary>
    internal static class Model
    {
        /// <summary>At and Turn are in model space; the mesh's corners are relative to At. Materials: one name per submesh.</summary>
        internal sealed class Piece { internal string Name, Part, Kind, File; internal int Lod; internal Vector3 At; internal Quaternion Turn; internal Mesh Mesh; internal string[] Materials; }
        internal sealed class Mark { internal string Name, Part; internal Vector3 At; internal Quaternion Turn; }
        /// <summary>A mesh file as read, before Unity gets it: also usable outside the game (the round-trip test).</summary>
        internal sealed class Raw { internal Vector3[] Points, Normals; internal Vector4[] Tangents; internal Vector2[] Uvs; internal string[] Names; internal int[][] Triangles; }

        internal static readonly List<Piece> Pieces = new List<Piece>();
        internal static readonly Dictionary<string, Mark> Marks = new Dictionary<string, Mark>();
        private static readonly Dictionary<string, Piece>[] known = Enumerable.Range(0, 8).Select(i => new Dictionary<string, Piece>(StringComparer.Ordinal)).ToArray();      // for Find, by detail level: with and without the _lod ending
        private static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        internal static bool Ready { get; private set; }

        /// <summary>Reads everything; all or nothing. Called again (after a hot reload, or when the files changed) it starts afresh, so whoever holds the old meshes must be gone.</summary>
        internal static void Load()
        {
            Unload();
            if (!Files.Has("model.txt")) throw new FileNotFoundException("The model files are missing: neither attached to the DLL nor in " + Files.Folder);
            try
            {
                Borrowed.Take(); Parse(Files.Lines("model.txt"), Pieces, Marks); Pieces.RemoveAll(p => !Borrowed.Can(p.File));
                foreach (Piece p in Pieces) Know(p);
                // The files are unpacked beside the game, a few ahead; only the shapes themselves have to be made here.
                var ahead = new Task<Raw>[Pieces.Count]; Task<Raw> Start(string file) => Task.Run(() => Read(Files.Read(file), file));
                for (int i = 0; i < ahead.Length; i++)
                {
                    for (int k = i; k < ahead.Length && k < i + Workers * 2; k++) if (ahead[k] == null) ahead[k] = Start(Pieces[k].File);
                    Raw r = ahead[i].GetAwaiter().GetResult(); ahead[i] = null; Pieces[i].Materials = r.Names; Pieces[i].Mesh = Build(r, Pieces[i].Name);
                }
                Ready = true;
            }
            catch { Unload(); throw; }
        }

        internal static void Unload()
        {
            foreach (Waiting w in waiting) try { w.Fill.Wait(); } catch (Exception) { }      // still writing into the pictures that go now
            waiting.Clear(); foreach (Waiting w in again) { try { w.Fill.Wait(); } catch (Exception) { } UnityEngine.Object.Destroy(w.To); } again.Clear(); todo.Clear(); worn.Clear(); Ready = false; Icons.Free(); BootFilm.Free(); SkinMode.Forget(); Rig.Unload(); Rigid.Unload(); GunFire.Unload(); SightDot.Unload(); GunMotion.Unload(); CockpitFit.Unload();
            foreach (Piece p in Pieces) if (p.Mesh != null) UnityEngine.Object.Destroy(p.Mesh);
            foreach (Texture2D t in textures.Values) if (t != null) UnityEngine.Object.Destroy(t);
            Pieces.Clear(); foreach (var k in known) k.Clear(); Marks.Clear(); textures.Clear();
        }

        /// <summary>A marker that has to be there.</summary>
        internal static Mark Need(string name) => Marks.TryGetValue(name, out Mark m) ? m : throw new KeyNotFoundException("the model has no marker " + name);

        /// <summary>A piece by its name without the _lod ending, in this detail level; null when there is none.</summary>
        internal static Piece Find(string name, int lod = 0) => name != null && (uint)lod < known.Length && known[lod].TryGetValue(name, out Piece p) ? p : null;
        /// <summary>The first in the file wins, should two have the same name without the ending.</summary>
        internal static void Know(Piece p)
        {
            if ((uint)p.Lod >= known.Length) throw new FormatException(p.Name + ": detail level " + p.Lod); Dictionary<string, Piece> to = known[p.Lod]; string end = "_lod" + p.Lod;
            if (!to.ContainsKey(p.Name)) to.Add(p.Name, p); if (!p.Name.EndsWith(end, StringComparison.Ordinal)) return; string plain = p.Name.Substring(0, p.Name.Length - end.Length); if (!to.ContainsKey(plain)) to.Add(plain, p);
        }

        /// <summary>Whether Find has it at the finest level, without the search: the aircraft menu asks for dozens in every frame.</summary>
        internal static bool Has(string name) => known[0].ContainsKey(name);

        // --- reading; nothing down to Build needs the engine

        internal static void Parse(string[] lines, List<Piece> pieces, Dictionary<string, Mark> marks)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].Trim().Length == 0 || lines[i][0] == '#') continue;
                string[] c = lines[i].Split('\t'); bool mesh = c[0] == "mesh"; string where = "model.txt line " + (i + 1) + ": ";
                if (!mesh && c[0] != "mark" || c.Length != (mesh ? 13 : 12)) throw new FormatException(where + c.Length + " columns, starts with " + c[0]);
                if (!names.Add(c[1])) throw new FormatException(where + c[1] + " is there twice");
                var f = new float[7];
                // Not the computer's own number style: a German Windows reads 1.5 as 15.
                for (int k = 0; k < 7; k++) if (!float.TryParse(c[5 + k], NumberStyles.Float, CultureInfo.InvariantCulture, out f[k]) || float.IsNaN(f[k]) || float.IsInfinity(f[k])) throw new FormatException(where + c[5 + k] + " is not a number");
                float l = (float)Math.Sqrt(f[3] * f[3] + f[4] * f[4] + f[5] * f[5] + f[6] * f[6]); if (Math.Abs(l - 1f) > 0.01f) throw new FormatException(where + "not a rotation");
                var at = new Vector3(f[0], f[1], f[2]); var turn = new Quaternion(f[3] / l, f[4] / l, f[5] / l, f[6] / l);
                if (mesh) pieces.Add(new Piece { Name = c[1], Part = c[2], Kind = c[3], Lod = int.Parse(c[4], CultureInfo.InvariantCulture), At = at, Turn = turn, File = c[12] });
                else marks.Add(c[1], new Mark { Name = c[1], Part = c[2], At = at, Turn = turn });
            }
        }

        internal static Raw Read(byte[] file, string name)
        {
            using var r = new BinaryReader(new MemoryStream(file)); long Left() => file.Length - r.BaseStream.Position;
            int n = r.ReadInt32(); if (n < 0 || n * 48L > Left()) throw new InvalidDataException(name + " is cut short");
            float[] Floats(int k) { var f = new float[n * k]; Buffer.BlockCopy(r.ReadBytes(n * k * 4), 0, f, 0, n * k * 4); return f; }
            float[] p = Floats(3), no = Floats(3), t = Floats(4), u = Floats(2);
            var m = new Raw { Points = new Vector3[n], Normals = new Vector3[n], Tangents = new Vector4[n], Uvs = new Vector2[n] };
            for (int i = 0; i < n; i++)
            {
                m.Points[i] = new Vector3(p[i * 3], p[i * 3 + 1], p[i * 3 + 2]); m.Normals[i] = new Vector3(no[i * 3], no[i * 3 + 1], no[i * 3 + 2]);
                m.Tangents[i] = new Vector4(t[i * 4], t[i * 4 + 1], t[i * 4 + 2], t[i * 4 + 3]); m.Uvs[i] = new Vector2(u[i * 2], u[i * 2 + 1]);
            }
            int subs = r.ReadInt32(); if (subs < 0 || subs * 8L > Left()) throw new InvalidDataException(name + ": " + subs + " submeshes");
            m.Names = new string[subs]; m.Triangles = new int[subs][];
            for (int s = 0; s < subs; s++)
            {
                int l = r.ReadInt32(); if (l < 0 || l + 4L > Left()) throw new InvalidDataException(name + " is cut short");
                m.Names[s] = Encoding.UTF8.GetString(r.ReadBytes(l));
                int c = r.ReadInt32(); if (c < 0 || c % 3 != 0 || c * 4L > Left()) throw new InvalidDataException(name + " is cut short");
                var tris = new int[c]; Buffer.BlockCopy(r.ReadBytes(c * 4), 0, tris, 0, c * 4);
                foreach (int i in tris) if ((uint)i >= (uint)n) throw new InvalidDataException(name + ": a triangle uses corner " + i + " of " + n);
                m.Triangles[s] = tris;
            }
            if (Left() != 0) throw new InvalidDataException(name + ": " + Left() + " bytes too many");
            return m;
        }

        internal static Mesh Build(Raw r, string name)
        {
            var m = new Mesh { name = Heli.Key + " " + name, indexFormat = r.Points.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16, hideFlags = HideFlags.HideAndDontSave };
            m.vertices = r.Points; m.normals = r.Normals; m.tangents = r.Tangents; m.uv = r.Uvs; m.subMeshCount = r.Triangles.Length;
            for (int s = 0; s < r.Triangles.Length; s++) m.SetTriangles(r.Triangles[s], s, false);
            m.RecalculateBounds();
            m.UploadMeshData(false);      // stays readable: colliders are cooked from it, and parts may be cut or measured
            return m;
        }

        /// <summary>The same shape with only the points its triangles use, in their old order. CombineMeshes takes all points of a piece along for each of its materials.</summary>
        internal static Mesh Tidy(Mesh m)
        {
            int n = m.vertexCount, k = 0; var tris = new int[m.subMeshCount][]; var to = new int[n];
            for (int s = 0; s < tris.Length; s++) { tris[s] = m.GetTriangles(s); foreach (int i in tris[s]) to[i] = 1; }
            for (int i = 0; i < n; i++) to[i] = to[i] == 0 ? -1 : k++; if (k == n || k == 0) return m;
            T[] Used<T>(T[] a) { if (a.Length != n) return a; var b = new T[k]; for (int i = 0; i < n; i++) if (to[i] >= 0) b[to[i]] = a[i]; return b; }
            var t = new Mesh { name = m.name, hideFlags = m.hideFlags, indexFormat = k > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16, vertices = Used(m.vertices), normals = Used(m.normals), tangents = Used(m.tangents), uv = Used(m.uv), subMeshCount = tris.Length };
            for (int s = 0; s < tris.Length; s++) { int[] a = tris[s]; for (int i = 0; i < a.Length; i++) a[i] = to[a[i]]; t.SetTriangles(a, s, false); }
            UnityEngine.Object.DestroyImmediate(m); return t;
        }

        /// <summary>A picture by its name without ending (written by tools\x40files.py); shared, and destroyed by Unload.</summary>
        internal static Texture2D Tex(string name)
        {
            for (int i = 0; i < waiting.Count; i++) if (waiting[i].Name == name) Finish(i);
            return textures.TryGetValue(name, out Texture2D t) && t != null ? t : Load(name, false);
        }
        /// <summary>The same for something that is only drawn with it: while the mod loads, the picture is unpacked beside the game and is there at the end (Together).</summary>
        internal static Texture2D Later(string name) => Borrowed.Theirs(name) is Texture2D game && game != null ? game : textures.TryGetValue(name, out Texture2D t) && t != null ? t : Load(name, together);

        /// <summary>Later for a picture that only the helicopter's own materials show: it follows the game's texture quality. Not for one that is read back, cut up or copied piece by piece.</summary>
        internal static Texture2D Worn(string name) => Borrowed.Theirs(name) is Texture2D game && game != null ? game : textures.TryGetValue(name, out Texture2D t) && t != null ? t : Load(name, together, true);
        /// <summary>One that has been read and is wanted no more.</summary>
        internal static void Drop(string name) { if (!textures.TryGetValue(name, out Texture2D t)) return; textures.Remove(name); UnityEngine.Object.Destroy(t); }

        // --- the game's texture quality. A picture made here takes the limit that holds when it goes to the card, and keeps it: a change later on does nothing to it, though activeMipmapLimit then tells the new one. So they are read again.

        private static readonly HashSet<string> worn = new HashSet<string>(); private static readonly Queue<string> todo = new Queue<string>(); private static readonly List<Waiting> again = new List<Waiting>(); private static int limit, seen; private static float look;
        private static readonly string[] shown = { "_BaseMap", "_MainTex", "_BumpMap", "_MetallicGlossMap", "_EmissionMap" };

        /// <summary>Once a picture of the game: after a change of its texture quality ours are made anew, one at a time, and put in place of the old ones.</summary>
        internal static void Follow()
        {
            if (!Ready || together || worn.Count == 0) return;
            if (again.Count > 0 && again[0].Fill.IsCompleted)
            {
                Waiting w = again[0]; again.RemoveAt(0);
                try { w.Fill.GetAwaiter().GetResult(); w.To.Apply(false, true); Swap(textures.TryGetValue(w.Name, out Texture2D was) ? was : null, w.To); textures[w.Name] = w.To; }
                catch (Exception e) { UnityEngine.Object.Destroy(w.To); Heli.WarnOnce($"{Heli.Key}: {w.Name} keeps its old size: {e.Message}"); }
            }
            while (again.Count < 2 && todo.Count > 0) { string n = todo.Dequeue(); try { Texture2D t = Beside(n, out Task fill); again.Add(new Waiting { Name = n, To = t, Fill = fill }); } catch (Exception e) { Heli.WarnOnce($"{Heli.Key}: {n} keeps its old size: {e.Message}"); } }
            if (again.Count > 0 || Time.unscaledTime < look) return; look = Time.unscaledTime + 1f;
            int now = QualitySettings.globalTextureMipmapLimit; if (now != seen) { seen = now; return; } if (now == limit) return;      // the same twice, a second apart: someone may be going through the list
            Heli.Log.LogInfo($"{Heli.Key}: texture quality changed from {limit} to {now}, {worn.Count} pictures are made anew."); limit = now; foreach (string n in worn) todo.Enqueue(n);
        }
        /// <summary>In every material that shows the one, the other; then the one goes.</summary>
        internal static void Swap(Texture was, Texture to)
        {
            if (was == null) return;
            foreach (Material m in Resources.FindObjectsOfTypeAll<Material>()) foreach (string p in shown) if (m.HasTexture(p) && ReferenceEquals(m.GetTexture(p), was)) m.SetTexture(p, to);
            UnityEngine.Object.Destroy(was);
        }

        private const int Workers = 4, Most = 96 << 20;      // at once; bytes unpacked at a time that the card does not have yet
        private struct Waiting { internal string Name; internal Texture2D To; internal Task Fill; internal int Size; }
        private static readonly List<Waiting> waiting = new List<Waiting>(); private static bool together;
        /// <summary>Pictures asked for with Later during this may be made side by side; at its end all are there. One that cannot be read stays as it is and is told, like any other.</summary>
        internal static void Together(Action load) { together = true; try { load(); } finally { together = false; while (waiting.Count > 0) Finish(0); } }
        private static void Finish(int i)
        {
            Waiting w = waiting[i]; waiting.RemoveAt(i);
            try { w.Fill.GetAwaiter().GetResult(); } catch (Exception e) { Heli.Log.LogError($"{Heli.Key}: the picture {w.Name} cannot be read: {e.Message}"); }
            if (w.To != null) w.To.Apply(false, true);
        }

        private static Texture2D Load(string name, bool later, bool follow = false)
        {
            if (name == "gunner_C" && Borrowed.Makes(name)) { Texture2D ours = Load("gunner_P", false); try { return textures[name] = Borrowed.Paint(ours); } finally { textures.Remove("gunner_P"); UnityEngine.Object.Destroy(ours); } }
            Stream s = Files.Open(name + ".x40t", out int size); try { Texture2D t = Load(name, later, follow, ref s, size); if (follow) { if (worn.Count == 0) limit = QualitySettings.globalTextureMipmapLimit; worn.Add(name); } return t; } finally { s?.Dispose(); }
        }
        /// <summary>One for a material (see Worn) that is not wanted always, at any time: made at once and empty, filled beside the game. The caller waits for fill, then calls Apply(false, true); it is his to destroy, never before fill has ended.</summary>
        internal static Texture2D Beside(string name, out Task fill)
        {
            Stream s = Files.Open(name + ".x40t", out int size); try { Texture2D t = Empty(name, s, size, true, out Unity.Collections.NativeArray<byte> to); Stream mine = s; s = null; fill = Task.Run(() => { using (mine) Fill(mine, to, name); }); return t; } finally { s?.Dispose(); }
        }
        private static Texture2D Empty(string name, Stream s, int size, bool follow, out Unity.Collections.NativeArray<byte> to)
        {
            Texture2D t; using var r = new BinaryReader(s, Encoding.UTF8, true);
            TextureFormat f = r.ReadInt32() switch { 0 => TextureFormat.DXT1, 1 => TextureFormat.BC7, 2 => TextureFormat.BC5, 3 => TextureFormat.RGBA32, 4 => TextureFormat.DXT5, int x => throw new InvalidDataException(name + ".x40t: format " + x) };
            int w = r.ReadInt32(), h = r.ReadInt32(), mips = r.ReadInt32(); bool srgb = r.ReadInt32() != 0;
            t = new Texture2D(w, h, f, mips, !srgb, false, new MipmapLimitDescriptor(follow, null)) { name = Heli.Key + " " + name, anisoLevel = 8, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.HideAndDontSave };
            // Straight into the picture's own memory: together they are half a gigabyte.
            to = t.GetRawTextureData<byte>(); if (to.Length != size - 20) { UnityEngine.Object.Destroy(t); throw new InvalidDataException($"{name}.x40t has {size - 20} bytes, its size asks for {to.Length}"); }
            return t;
        }
        private static Texture2D Load(string name, bool later, bool follow, ref Stream s, int size)
        {
            Texture2D t = Empty(name, s, size, follow, out Unity.Collections.NativeArray<byte> to);
            if (!later) { try { Fill(s, to, name); } catch { UnityEngine.Object.Destroy(t); throw; } t.Apply(false, true); return textures[name] = t; }
            while (waiting.Count >= Workers || waiting.Count > 0 && waiting.Sum(x => (long)x.Size) + size > Most) Finish(0);
            Stream mine = s; s = null; waiting.Add(new Waiting { Name = name, To = t, Size = size, Fill = Task.Run(() => { using (mine) Fill(mine, to, name); }) }); return textures[name] = t;
        }
        private static void Fill(Stream s, Unity.Collections.NativeArray<byte> to, string name)
        {
            var part = new byte[1 << 16]; for (int at = 0; at < to.Length;) { int n = s.Read(part, 0, Math.Min(part.Length, to.Length - at)); if (n <= 0) throw new EndOfStreamException(name + ".x40t is cut short in " + Files.From); Unity.Collections.NativeArray<byte>.Copy(part, 0, to, at, n); at += n; }
        }
    }
}
