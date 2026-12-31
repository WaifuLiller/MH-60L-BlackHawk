using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// The main rotor's blades at speed, drawn out along their turn as on film. The game changes shape and paint of each blade piece above 60 % of the speed (slower in slow motion, and never on one that has broken off), so ours only
    /// needs a second shape: the blade's own, many times over a small angle round the shaft, in the game's see-through paint for its own rotors. A flat fan would do from above but vanish from the side; the real shape has its edge and its
    /// twist. It throws no shadow, so the sharp one goes on doing that.
    /// </summary>
    internal static class RotorBlur
    {
        /// <summary>Degrees each blade is drawn out over. 0: sharp. 258 rpm are 15 degrees in a hundredth of a second.</summary>
        internal static float Arc = 8f;
        internal const int Copies = 16;
        private sealed class Smear { internal Mesh Mesh; internal Model.Raw Raw; internal float Axis; internal int Many; }
        private static readonly Dictionary<string, Smear> made = new Dictionary<string, Smear>(); private static Material paint; private static float shown = -1f;

        internal static void Clear() { made.Clear(); paint = null; shown = -1f; }

        /// <summary>What a turning blade piece looks like, or null. axis: how far the shaft is from the piece's own zero, towards the root. only: the paint that is drawn out; what has another (the head's fittings) stays sharp.</summary>
        internal static Mesh Shape(Model.Piece p, float axis, string only)
        {
            if (made.TryGetValue(p.Name, out Smear s) && s.Mesh != null) return s.Mesh;
            Model.Raw raw = Model.Read(Files.Read(p.File), p.File); int blade = Array.IndexOf(raw.Names, only); if (blade != 0) return null;      // the game changes the first paint only
            // Coarser ones where the model has them: sixteen on top of each other hide it.
            Model.Piece q = Model.Pieces.FirstOrDefault(x => x.Lod == 1 && x.Name == p.Name + "_lod1"); if (q != null) { Model.Raw r = Model.Read(Files.Read(q.File), q.File); if (r.Names.SequenceEqual(raw.Names)) raw = r; }
            s = new Smear { Raw = raw, Axis = axis, Many = raw.Points.Length, Mesh = new Mesh { name = "HeliKit " + p.Name + " turning", hideFlags = HideFlags.HideAndDontSave } }; int n = s.Many;
            if (n * (Copies + 1) > 65000) s.Mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            Bend(s); var uv = new Vector2[n * (Copies + 1)]; for (int c = 0; c <= Copies; c++) Array.Copy(raw.Uvs, 0, uv, c * n, n); s.Mesh.uv = uv; s.Mesh.subMeshCount = raw.Triangles.Length;
            for (int m = 0; m < raw.Triangles.Length; m++)
            {
                int[] t = raw.Triangles[m]; if (m != blade) { int mid = Copies * n; s.Mesh.SetTriangles(t.Select(i => i + mid).ToArray(), m, false); continue; }
                var all = new int[t.Length * Copies]; for (int c = 0; c < Copies; c++) for (int i = 0; i < t.Length; i++) all[c * t.Length + i] = t[i] + c * n; s.Mesh.SetTriangles(all, m, false);
            }
            made[p.Name] = s; return Dress.Keep(s.Mesh);
        }

        // Copies of the shape round the shaft, evenly spread, and one more in the middle for what stays sharp.
        private static void Bend(Smear s)
        {
            int n = s.Many; var v = new Vector3[n * (Copies + 1)]; var no = new Vector3[v.Length]; var ta = new Vector4[v.Length]; var at = new Vector3(0f, 0f, -s.Axis);
            for (int c = 0; c <= Copies; c++)
            {
                Quaternion turn = Quaternion.Euler(0f, c == Copies ? 0f : Arc * ((c + 0.5f) / Copies - 0.5f), 0f);
                for (int i = 0; i < n; i++) { int k = c * n + i; v[k] = turn * (s.Raw.Points[i] - at) + at; no[k] = turn * s.Raw.Normals[i]; Vector4 g = s.Raw.Tangents[i]; Vector3 w = turn * new Vector3(g.x, g.y, g.z); ta[k] = new Vector4(w.x, w.y, w.z, g.w); }
            }
            s.Mesh.vertices = v; s.Mesh.normals = no; s.Mesh.tangents = ta; s.Mesh.RecalculateBounds();
        }

        /// <summary>The paint: the blade's own picture, so thin that all copies together cover about as much as a blade that moves that far.</summary>
        internal static Material Paint(Material from, string name)
        {
            if (paint == null) { paint = Dress.Blur(from, name, name + " turning"); Thin(); } return paint;
        }
        private static void Thin() { if (paint != null) paint.SetColor("_BaseColor", new Color(1f, 1f, 1f, Solid(Arc))); shown = Arc; }
        /// <summary>How solid one copy is.</summary>
        internal static float Solid(float arc) => Mathf.Clamp01(Mathf.Max(1.28f / Copies, 1f - arc * 0.5f));

        /// <summary>After a change of the setting; reaches those already flying, as all wear the same shapes.</summary>
        internal static void Now() { if (paint == null || shown == Arc) return; foreach (Smear s in made.Values) if (s.Mesh != null) Bend(s); Thin(); }
    }
}
