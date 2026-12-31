using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace HeliKit
{
    /// <summary>
    /// Mirrors, lenses and panes of a camera with a shader of our own (Optic.shader, in gunfx.bundle): the game's reflection picture is too smooth to be seen as a reflection in something so small.
    /// Without the shader, or where the graphics card refuses it, they get the looks they would have had: Looks, Shares and GlassCoats.
    /// </summary>
    internal static partial class Dress
    {
        internal enum OpticKind { Mirror, Lens, Pane, Coated, Front }
        internal struct Optic { internal OpticKind Kind; internal Vector4 Coat, Edge, Body; internal int Queue; internal Vector3? Over; }
        /// <summary>By the material's name. Coat and Edge: what is thrown back seen straight on and from the side (linear); w of Coat how much. Body: its own colour and how solid. Queue: against the base's panes; one further back is seen through them. Over: for glass that is not in the camera's head but in a frame of its own (a gun sight), what hangs over that, as OpticHull; an end of -10000 m: nothing.</summary>
        internal static readonly Dictionary<string, Optic> Optics = new Dictionary<string, Optic>();
        /// <summary>The piece the optics sit in, by name without the ending for the detail level, and what hangs over it, measured from its middle: height, front end, half width, m.</summary>
        internal static string OpticHead = ""; internal static Vector3 OpticHull = new Vector3(0.3f, 0.35f, 0.9f);

        private static Shader optic; private static bool opticTried; private static readonly int toHead = Shader.PropertyToID("_ToHead"), toNose = Shader.PropertyToID("_ToNose"); private static readonly HashSet<Material> alone = new HashSet<Material>();

        /// <summary>Null: not one of these, or no shader.</summary>
        private static Material OpticPaint(string name, string key)
        {
            if (!Optics.TryGetValue(name, out Optic o)) return null;
            if (!opticTried)
            {
                opticTried = true; optic = GunFire.Take("HeliKit/Optic"); string why = optic == null ? "is not there" : !optic.isSupported ? "does not run on this graphics card" : null;
                if (why != null) { Heli.Log.LogWarning($"{Heli.Key}: the shader for the camera's glass {why}, it gets the game's plain looks."); if (optic != null) UnityEngine.Object.DestroyImmediate(optic, true); optic = null; }
            }
            if (optic == null) return null;
            var m = new Material(optic) { name = Heli.Key + " " + key, hideFlags = HideFlags.HideAndDontSave }; bool solid = o.Kind == OpticKind.Mirror || o.Kind == OpticKind.Lens;
            m.SetFloat("_Kind", (float)o.Kind); m.SetVector("_Coat", o.Coat); m.SetVector("_Edge", o.Edge); m.SetVector("_Body", o.Body); m.SetVector("_Hull", o.Over ?? OpticHull); if (o.Over != null) alone.Add(m); m.SetMatrix(toHead, Matrix4x4.identity); m.SetMatrix(toNose, Matrix4x4.identity);
            m.SetFloat("_Src", (float)BlendMode.One); m.SetFloat("_Dst", (float)(solid ? BlendMode.Zero : BlendMode.OneMinusSrcAlpha)); m.SetFloat("_Depth", solid ? 1f : 0f);
            m.renderQueue = solid ? (int)RenderQueue.Geometry : (pane != null ? pane.renderQueue : (int)RenderQueue.Transparent) + o.Queue; m.SetOverrideTag("RenderType", solid ? "Opaque" : "Transparent");
            string set = Shares.TryGetValue(name, out string other) ? other : name; Texture Map(string end, Color32 none) => Files.Has(set + end + ".x40t") ? Model.Later(set + end) : Tint(none);
            m.SetTexture("_MainTex", Map("_C", new Color32(90, 95, 110, 255))); m.SetTexture("_BumpMap", Map("_N", new Color32(128, 128, 255, 255))); m.SetTexture("_MetallicGlossMap", Map("_MR", new Color32(255, 255, 20, 242)));
            return m;
        }

        /// <summary>Tells the optics on this renderer where the camera's head is, seen from the mesh's own frame. While fitting: the prefab stands at the world's origin.</summary>
        private static void Aim(Renderer r)
        {
            if (optic == null) return; Model.Piece head = null;
            foreach (Material m in r.sharedMaterials)
            {
                if (m == null || m.shader != optic || alone.Contains(m)) continue; head = head ?? Model.Pieces.FirstOrDefault(p => Plain(p.Name) == OpticHead); if (head == null) return;
                m.SetMatrix(toHead, Matrix4x4.TRS(World(head.At), head.Turn, Vector3.one).inverse * r.transform.localToWorldMatrix);
            }
        }

        private static void FreeOptic() { alone.Clear(); if (optic != null) UnityEngine.Object.DestroyImmediate(optic, true); optic = null; opticTried = false; }
    }
}
