using System;
using System.Collections.Generic;
using UnityEngine;

namespace HeliKit
{
    /// <summary>Light of the cockpit itself after dark: writing lit from behind (the _E pictures) and a few small lamps. All by the game's ambient light, so that it comes up at dusk.</summary>
    internal static class CockpitNight
    {
        /// <summary>
        /// White of a picture shines this bright in the dark. The game's bloom starts at 0.3 in the dark (LevelInfo: 1.3 by day) and is six times as strong there; and night goggles raise it all. So it stays under that.
        /// </summary>
        internal const float Legend = 0.16f;
        internal static readonly Color Tint = new Color(0.45f, 1f, 0.78f);                  // blue-green, as for night goggles
        private static readonly List<Material> glowing = new List<Material>(); private static readonly int emission = Shader.PropertyToID("_EmissionColor"); private static float shown = -1f;

        /// <summary>0 by day, 1 when it is dark.</summary>
        internal static float Dark(float ambient) => 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(GunHeat.DarkAt, GunHeat.LightAt * 0.6f, ambient));

        /// <summary>From Dress.Paint: a set with an _E picture gets a material that can shine. GunGlow.Make knows which versions of the shader the game holds.</summary>
        internal static Material Glow(Material plain, string set)
        {
            if (!Files.Has(set + "_E.x40t")) return plain;
            try
            {
                Material m = GunGlow.Make(plain); m.name = plain.name; m.SetTexture("_EmissionMap", Model.Later(set + "_E")); m.SetTextureScale("_EmissionMap", Vector2.one); m.SetTextureOffset("_EmissionMap", Vector2.zero);
                m.SetColor(emission, Color.black); glowing.Add(m); shown = -1f; UnityEngine.Object.Destroy(plain); return m;
            }
            catch (Exception e) { Heli.WarnOnce($"{Heli.Key}: {set} does not glow at night: {e.Message}"); return plain; }
        }

        /// <summary>One value for all of ours: their materials are shared.</summary>
        internal static void Set(float dark)
        {
            float v = dark * Legend * CockpitFit.NightLight; if (Mathf.Abs(v - shown) < 0.002f && (v > 0f || shown == 0f)) return; shown = v; Color c = Tint * v; c.a = 1f;
            for (int i = glowing.Count - 1; i >= 0; i--) if (glowing[i] != null) glowing[i].SetColor(emission, c); else glowing.RemoveAt(i);
        }
        internal static void Unload() { glowing.Clear(); shown = -1f; }      // the materials are Dress's
    }
}
