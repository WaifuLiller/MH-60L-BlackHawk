using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace HeliKit
{
    internal static partial class Dress
    {
        internal struct Look { internal Color Colour; internal float Metal, Smooth; }
        /// <summary>By the material's name in the model. A material with its own pictures (name_C, name_N, name_MR) gets those instead; one that is neither is painted like "body".</summary>
        internal static readonly Dictionary<string, Look> Looks = new Dictionary<string, Look>();
        /// <summary>For panes that are not plain clear glass, by the material's name: colour, and how much of it covers what is behind.</summary>
        internal static readonly Dictionary<string, Color32> GlassTints = new Dictionary<string, Color32>();
        /// <summary>
        /// Coated panes (camera windows), by the material's name: their colour, and how solid they are straight on. The game's glass is as solid as this plus 1 - cos of the angle it is seen at, and what
        /// it mirrors is scaled by that too (read from the shader in resources.assets). A GlassTints colour counts for less: the base's _Color, with an alpha of 0.196 on the Chicane, is multiplied in; here it is not.
        /// </summary>
        internal static readonly Dictionary<string, Color32> GlassCoats = new Dictionary<string, Color32>();
        /// <summary>Share of the screen's height at which each detail level ends.</summary>
        internal static float[] LodEnds = { 0.15f, 0.05f, 0.015f, 0.0015f };

        private static readonly Dictionary<string, Material> paints = new Dictionary<string, Material>();

        /// <summary>
        /// The base's own shapes go, their renderers stay without a mesh: skins, damage and lights hold on to them and don't ask whether they are still there.
        /// The blades are left to Rotor and Tail, the screen in the cockpit and the pilots are kept.
        /// </summary>
        private static void Hide(Aircraft craft)
        {
            Renderer screen = craft.targetCam != null ? craft.targetCam.targetScreenRenderer : null;
            var blades = new HashSet<Transform>(craft.GetComponentsInChildren<SwashRotor>(true).Select(r => r.transform));
            foreach (DuctedFan f in craft.GetComponentsInChildren<DuctedFan>(true)) if (f.rotator != null) blades.Add(f.rotator);
            bool Blade(Transform t) { for (; t != null && t != craft.transform; t = t.parent) if (blades.Contains(t)) return true; return false; }
            foreach (MeshFilter m in craft.GetComponentsInChildren<MeshFilter>(true))
            {
                if (screen != null && m.transform == screen.transform || Blade(m.transform)) continue;
                m.sharedMesh = null;
            }
        }

        /// <summary>
        /// The model's pieces on their parts. "glass" and "interior" pieces are there twice, as on the game's own aircraft: one the outside sees, and one on the cockpit's layer that is switched on
        /// for the player inside. So is the hull round the cockpit: the inside copy is drawn from both sides, or the doors and the roof would not be there when looked at from within.
        /// </summary>
        private static void Draw(Aircraft craft, Before before)
        {
            MakePaints(before); if (Gunners) { Renderer pilot = craft.pilots.Length > 0 ? craft.pilots[craft.pilots.Length - 1].skinnedMeshRenderer : null; Gunner.Seat(craft, pilot != null ? pilot.gameObject.layer : before.OutsideLayer, before.Mask, p => Host(p).transform, figures); }
            var levels = new List<Renderer>[LodEnds.Length]; for (int i = 0; i < levels.Length; i++) levels[i] = new List<Renderer>();
            var inside = craft.cockpitRenderers.Where(r => r != null && (!r.TryGetComponent(out MeshFilter f) || f.sharedMesh != null)).ToList();
            var outside = new List<Renderer>(); var panes = new List<Renderer>();
            SlidingDoors(); CockpitRiders(craft); TurretRiders(); EyeRiders(craft); Stabilator.RodRiders((n, t) => riders[n] = t); HeadLinks.Riders((n, t) => riders[n] = t); ChoiceRiders(craft); WingRiders(); Wipers wipers = Wipers.Fit(craft, Host("canopyframe").transform, World(Vector3.zero), (n, t) => riders[n] = t); SkinRiders();
            // A display's glass never shares one with what the cockpit's lamps shine on: the lamps leave out the whole renderer (one dead window kept panel, seats and console dark at night).
            // One renderer for all that rides on the same thing: a piece of its own costs a draw call each, and nothing here is ever moved alone.
            foreach (var load in Model.Pieces.Where(p => p.Kind == "body" || p.Kind == "glass" || p.Kind == "interior").GroupBy(p => (on: Carrier(p, Host(p.Part).transform), kind: p.Kind, near: Near.Contains(Plain(p.Name)) ? Plain(p.Name) : null, dark: p.Materials.Any(CockpitFit.Mirrors))))
            {
                Transform on = load.Key.on; string kind = load.Key.kind; int coarsest = load.Max(p => p.Lod); bool only = load.Key.near != null || chosen.Contains(on) && !(kind == "glass" && skins.Exists(s => s.on == on));      // only at the levels the model has it for; a clicked door keeps its pane as far off as the other windows
                foreach (var level in load.GroupBy(p => p.Lod))
                {
                    Model.Piece[] ps = level.ToArray(); string name = ps.Length == 1 ? ps[0].Name : $"{Named(ps[0].Part)} {kind} {level.Key}";
                    Renderer r = Show(ps, on, name, before.OutsideLayer, before.Mask, false);
                    foreach (Model.Piece p in ps) drawn[p.Name] = r;
                    // A level the model has nothing for shows the coarsest it has; furniture is left out far away.
                    for (int i = 0; i < levels.Length; i++) if (level.Key == (only ? i : Mathf.Min(i, coarsest)) && (kind != "interior" || i < 2)) levels[i].Add(r);
                    bool twice = kind != "body" && load.Key.near == null || Cabin(Named(ps[0].Part)); if (!twice) continue;
                    outside.Add(r); if (level.Key > 0) continue;
                    Renderer own = Show(ps, on, name + " inside", before.InsideLayer, before.Mask, true);
                    own.enabled = false; own.shadowCastingMode = ShadowCastingMode.Off; inside.Add(own);
                    if (kind == "glass" && Cabin(Named(ps[0].Part))) panes.Add(own);
                }
            }
            if (wipers != null) wipers.Find();
            // The base's own things in there (stick, screen, crew) get the cockpit's lamps too.
            foreach (Renderer r in inside.Concat(craft.pilots.Where(p => p != null).SelectMany(p => p.GetComponentsInChildren<Renderer>(true)))) if (r != null && !r.sharedMaterials.Any(CockpitFit.IsGlass)) r.renderingLayerMask |= CockpitFit.OwnLight;
            Heli.Log.LogInfo($"{Heli.Key}: the cockpit's lamps shine on {inside.Count(r => (r.renderingLayerMask & CockpitFit.OwnLight) != 0)} of {inside.Count} shapes in there, not on: {string.Join(", ", inside.Where(r => (r.renderingLayerMask & CockpitFit.OwnLight) == 0).Select(r => r.name.Replace(Heli.Key + " ", "")))}.");
            craft.cockpitRenderers = inside.ToArray(); craft.exteriorRenderers = outside.ToArray();
            foreach (Canopy c in craft.GetComponentsInChildren<Canopy>(true)) c.glassRenderers = panes.ToArray();

            LODGroup lod = craft.GetComponentInChildren<LODGroup>(true); if (lod == null) lod = craft.gameObject.AddComponent<LODGroup>();
            // The base's list also has the blades; they stay in it.
            LOD[] old = lod.GetLODs();
            for (int i = 0; i < levels.Length && old.Length > 0; i++)
                levels[i].AddRange(old[Mathf.Min(i < levels.Length - 1 ? 0 : 1, old.Length - 1)].renderers.Where(r => r != null && r.TryGetComponent(out MeshFilter f) && f.sharedMesh != null && !levels[i].Contains(r)));
            for (int i = 0; i < 2 && i < levels.Length; i++) levels[i].AddRange(figures);
            lod.SetLODs(LodEnds.Select((h, i) => new LOD(h, levels[i].ToArray())).ToArray());
            var b = new Bounds(); bool any = false;
            foreach (Model.Piece p in Model.Pieces.Where(p => p.Kind == "body" && p.Lod == 0)) { var at = new Bounds(p.At + p.Turn * p.Mesh.bounds.center, p.Mesh.bounds.size); if (any) b.Encapsulate(at); else b = at; any = true; }
            if (any) { lod.localReferencePoint = lod.transform.InverseTransformPoint(World(b.center)); lod.size = Mathf.Max(b.size.x, b.size.y, b.size.z); }
        }

        private static bool Cabin(string part) => part == "cockpit_R" || part == "cockpit_F" || part == "canopyframe";

        /// <summary>What a piece rides on: a wheel or its strut, the turning rotor head, the moving tail surface, or simply its part.</summary>
        private static Transform Carrier(Model.Piece p, Transform host)
        {
            if (riders.TryGetValue(Plain(p.Name), out Transform t)) return t;
            if (host.TryGetComponent(out RotorShaft shaft) && shaft.hubRotator != null) return shaft.hubRotator;
            if (host.TryGetComponent(out ControlSurface s) && s.visibleMesh != null) return s.visibleMesh.transform;
            return host;
        }

        /// <summary>A piece's name without the ending for its detail level.</summary>
        internal static string Plain(string name) { int i = name.LastIndexOf("_lod", StringComparison.Ordinal); return i > 0 && i == name.Length - 5 ? name.Substring(0, i) : name; }

        /// <summary>Pieces, by name without the ending for the detail level, with a renderer of their own (panes must be sorted by where they are) that is there only at the levels the model has them for.</summary>
        internal static readonly HashSet<string> Near = new HashSet<string>();

        private static readonly Dictionary<string, Renderer> drawn = new Dictionary<string, Renderer>();
        /// <summary>What Dress drew this piece with, on the prefab; null when it is not Dress that draws it. Pieces on the same part share one.</summary>
        internal static Renderer Drawn(string piece) => drawn.TryGetValue(piece, out Renderer r) ? r : null;

        /// <summary>A piece of the model as a child of this transform; for the other Fits too.</summary>
        internal static Renderer Show(Model.Piece p, Transform on, string name, int layer, uint mask, bool inside) => Show(new[] { p }, on, name, layer, mask, inside);

        private static Renderer Show(Model.Piece[] ps, Transform on, string name, int layer, uint mask, bool inside)
        {
            var g = new GameObject(Heli.Key + " " + name) { layer = layer }; Transform t = g.transform; Mesh mesh = ps[0].Mesh; string[] names = ps[0].Materials;
            if (ps.Length == 1) { t.SetPositionAndRotation(World(ps[0].At), ps[0].Turn); t.SetParent(on, true); }
            else { t.SetParent(on, false); mesh = Joined(ps, t, name, out names); }
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = names.Select(m => Paint(m, inside)).ToArray(); r.renderingLayerMask = r.sharedMaterials.Any(CockpitFit.IsGlass) ? mask & ~CockpitFit.OwnLight : mask | CockpitFit.OwnLight; Aim(r);
            return r;
        }

        private static readonly Dictionary<string, (Mesh mesh, string[] names)> joined = new Dictionary<string, (Mesh, string[])>();
        /// <summary>Several pieces in one mesh, one submesh for each material. The inside copy uses the same mesh.</summary>
        private static Mesh Joined(Model.Piece[] ps, Transform t, string name, out string[] names)
        {
            string key = string.Join("|", ps.Select(p => p.Name));
            if (!joined.TryGetValue(key, out var j) || j.mesh == null)
            {
                var by = ps.SelectMany(p => p.Materials.Select((m, i) => (m, c: new CombineInstance { mesh = p.Mesh, subMeshIndex = i, transform = t.worldToLocalMatrix * Matrix4x4.TRS(World(p.At), p.Turn, Vector3.one) }))).GroupBy(x => x.m).ToArray();
                Mesh New(int points) => new Mesh { name = Heli.Key + " " + name, hideFlags = HideFlags.HideAndDontSave, indexFormat = points > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                Mesh[] some = by.Select(g => { Mesh m = New(g.Sum(x => x.c.mesh.vertexCount)); m.CombineMeshes(g.Select(x => x.c).ToArray(), true, true); return m; }).ToArray();
                Mesh all = New(some.Sum(m => m.vertexCount)); all.CombineMeshes(some.Select(m => new CombineInstance { mesh = m }).ToArray(), false, false); all = Model.Tidy(all); all.RecalculateBounds();
                foreach (Mesh m in some) UnityEngine.Object.DestroyImmediate(m);
                baked.Add(all); joined[key] = j = (all, by.Select(g => g.Key).ToArray());
            }
            names = j.names; return j.mesh;
        }

        /// <summary>Doors that slide: every piece whose name ends in the first word goes towards the marker by the way from the door's own pivot to it: first sideways off the hull, then along it.</summary>
        internal static readonly List<(string piece, string openMark)> Sliding = new List<(string, string)>();
        internal static bool DoorsOpen = true;         // may change while flying; a helicopter that was told otherwise goes by that (HeliBody.Open)
        private static readonly List<(Transform door, Vector3 way, Vector3 outward)> doors = new List<(Transform, Vector3, Vector3)>();

        private static void SlidingDoors()
        {
            foreach (var d in Sliding)
            {
                Model.Piece p = Model.Pieces.FirstOrDefault(x => Plain(x.Name) == d.piece); Model.Mark open = Mark(d.openMark); if (p == null || open == null) continue;
                Transform on = Host(p.Part).transform, door = new GameObject(Heli.Key + " " + d.piece + " slides").transform; door.SetParent(on, false);
                foreach (string n in Model.Pieces.Select(x => Plain(x.Name)).Where(x => x.EndsWith(d.piece, StringComparison.Ordinal)).Distinct()) riders[n] = door;
                Vector3 way = open.At - p.At; doors.Add((door, on.InverseTransformVector(way), on.InverseTransformVector(new Vector3(way.x, 0f, 0f))));
            }
        }

        /// <summary>Materials that ought to have pictures: said in the log when they are not in the pack.</summary>
        internal static readonly HashSet<string> Pictured = new HashSet<string>();
        /// <summary>Materials that use another one's pictures: a material of its own only so that the code can tell those faces from the rest.</summary>
        internal static readonly Dictionary<string, string> Shares = new Dictionary<string, string>();
        /// <summary>Materials that look like one of the game's own, by its name there, as long as the pack has no pictures for them: for shapes that use the game's pictures.</summary>
        internal static readonly Dictionary<string, string> Borrows = new Dictionary<string, string>();
        private static Material lit, pane, innerPane;

        private static void MakePaints(Before before)
        {
            int Score(Material m) => (m.IsKeywordEnabled("_NORMALMAP") ? 2 : 0) + (m.IsKeywordEnabled("_METALLICSPECGLOSSMAP") ? 2 : 0) + (m.IsKeywordEnabled("_ALPHATEST_ON") ? -1 : 0);
            Material Best(IEnumerable<Material> from) => from.Where(m => m.shader.name == "Universal Render Pipeline/Lit" && m.renderQueue <= 2450).OrderByDescending(Score).FirstOrDefault();
            // Otherwise from any other unit: they are all in memory by now.
            lit = Best(before.Paints) ?? Best(Resources.FindObjectsOfTypeAll<Material>()); if (lit == null) throw new Exception("no Lit material to copy");
            Heli.Log.LogInfo($"{Heli.Key}: paint copied from {lit.name}.");
            pane = before.Paints.FirstOrDefault(m => m.shader.name == "Shader Graphs/glass"); innerPane = before.Paints.FirstOrDefault(m => m.shader.name == "Shader Graphs/canopy_int");
        }

        /// <summary>The game's look for one of the model's materials; one for all that share the name. Only from Dress.Fit on.</summary>
        internal static Material Paint(string name, bool inside = false)
        {
            if (lit == null) throw new InvalidOperationException("Dress has not run yet");
            bool clear = name.StartsWith("glass", StringComparison.Ordinal); string key = inside ? name + " inside" : name;
            if (paints.TryGetValue(key, out Material m) && m != null) return m;
            Material glass = inside ? innerPane ?? pane : pane; if (!inside && (m = OpticPaint(name, key)) != null) return paints[key] = m;
            if (clear && glass != null)
            {
                m = new Material(glass) { name = Heli.Key + " " + key, hideFlags = HideFlags.HideAndDontSave };
                const string map = "Texture2D_15033af04b7f42909945f09cd1b851a9"; if (m.HasProperty(map)) m.SetTexture(map, Tint(GlassTints.TryGetValue(name, out Color32 own) ? own : inside ? new Color32(150, 185, 175, 0) : new Color32(185, 195, 205, 55)));
                if (m.HasProperty("_Color")) { Color c = m.GetColor("_Color"); m.SetColor("_Color", new Color(0.48f, 0.5f, 0.52f, c.a)); }      // the base's may be tinted
                if (GlassCoats.TryGetValue(name, out Color32 coat))
                {
                    const string metal = "Vector1_5ec4e4d573524154b63367e0518c1a6e"; if (m.HasProperty(map)) m.SetTexture(map, Tint(coat)); if (m.HasProperty(metal)) m.SetFloat(metal, 0.6f);
                    if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white); if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.9f);      // a little under the canopy's 1: the sun in it is wider and weaker. Not all metal: else a pane that looks down on dark ground is black
                }
                if (m.HasProperty("_Cracked_Amount")) m.SetFloat("_Cracked_Amount", 0f);
                return paints[key] = m;
            }
            if (Borrows.TryGetValue(name, out string game) && !Files.Has(name + "_C.x40t"))
            {
                // A copy: ours are destroyed with the build that made them, the game's must not be.
                Material theirs = Resources.FindObjectsOfTypeAll<Material>().FirstOrDefault(x => x.name == game);
                if (theirs != null) { m = new Material(theirs) { name = Heli.Key + " " + key, hideFlags = HideFlags.HideAndDontSave }; if (inside && m.HasProperty("_Cull")) m.SetFloat("_Cull", (float)CullMode.Off); return paints[key] = m; }
                Heli.Log.LogWarning($"{Heli.Key}: the game has no material {game} for {name}, plain colour instead.");
            }
            m = new Material(lit) { name = Heli.Key + " " + key, hideFlags = HideFlags.HideAndDontSave };
            foreach (string k in new[] { "_DETAIL_MULX2", "_DETAIL_SCALED", "_OCCLUSIONMAP", "_PARALLAXMAP", "_EMISSION", "_ALPHATEST_ON", "_NORMALMAP", "_METALLICSPECGLOSSMAP" }) m.DisableKeyword(k);
            if (inside && m.HasProperty("_Cull")) m.SetFloat("_Cull", (float)CullMode.Off);
            void Set(string p, Texture x) { if (m.HasProperty(p)) { m.SetTexture(p, x); m.SetTextureScale(p, Vector2.one); m.SetTextureOffset(p, Vector2.zero); } }
            foreach (string p in new[] { "_BaseMap", "_MainTex", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap", "_EmissionMap", "_DetailAlbedoMap", "_DetailNormalMap" }) Set(p, null);
            string set = Shares.TryGetValue(name, out string other) ? other : name; bool plain = !Files.Has(set + "_C.x40t"); if (plain && Pictured.Contains(name)) Heli.Log.LogWarning($"{Heli.Key}: no picture for {name}, plain colour instead.");
            if (!plain)
            {
                m.SetColor("_BaseColor", Color.white); foreach (string p in new[] { "_BaseMap", "_MainTex" }) Set(p, Model.Worn(set + "_C"));
                if (Files.Has(set + "_N.x40t")) { Set("_BumpMap", Model.Worn(set + "_N")); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP"); }
                if (Files.Has(set + "_MR.x40t")) { Set("_MetallicGlossMap", Model.Worn(set + "_MR")); m.SetFloat("_Smoothness", 1f); m.EnableKeyword("_METALLICSPECGLOSSMAP"); } m = CockpitNight.Glow(m, set);
                return paints[key] = m;
            }
            if (!Looks.TryGetValue(name, out Look look) && !Looks.TryGetValue("body", out look)) look = new Look { Colour = new Color(0.3f, 0.3f, 0.3f), Smooth = 0.25f };
            m.SetColor("_BaseColor", look.Colour); m.SetFloat("_Metallic", look.Metal); m.SetFloat("_Smoothness", look.Smooth);
            return paints[key] = m;
        }

        /// <summary>Our paints so far, and which of the model's pictures each one shows: for the liveries.</summary>
        internal static Dictionary<Material, string> Painted()
        {
            var all = new Dictionary<Material, string>(); foreach (var p in paints) if (p.Value != null) { string n = p.Key.EndsWith(" inside", StringComparison.Ordinal) ? p.Key.Substring(0, p.Key.Length - 7) : p.Key; all[p.Value] = Shares.TryGetValue(n, out string other) ? other : n; }
            return all;
        }

        /// <summary>The base's see-through paint for its own blurred blades, with our picture (name_C, with alpha): so the game lights, sorts and fogs it as it does its own. Null when there is nothing to copy.</summary>
        internal static Material Blur(Material from, string name, string key = null)
        {
            key ??= name; if (paints.TryGetValue(key, out Material m) && m != null) return m;
            if (from == null || from.renderQueue < 2900 || !from.HasProperty("_BaseMap") || !Files.Has(name + "_C.x40t")) return null;
            m = new Material(from) { name = Heli.Key + " " + key, hideFlags = HideFlags.HideAndDontSave };
            foreach (string p in new[] { "_BaseMap", "_MainTex" }) if (m.HasProperty(p)) { m.SetTexture(p, Model.Later(name + "_C")); m.SetTextureScale(p, Vector2.one); m.SetTextureOffset(p, Vector2.zero); }
            // Its switches stay as they are (the game only has the shader variants it uses itself); the map of what shines gets one dull value, black paint.
            if (m.HasProperty("_MetallicGlossMap")) m.SetTexture("_MetallicGlossMap", Tint(new Color32(0, 0, 0, 64)));
            m.SetColor("_BaseColor", Color.white); m.SetFloat("_Metallic", 0f); return paints[key] = m;
        }

        private static readonly Dictionary<Color32, Texture2D> tints = new Dictionary<Color32, Texture2D>();
        private static Texture2D Tint(Color32 c)
        {
            if (tints.TryGetValue(c, out Texture2D t) && t != null) return t;
            t = new Texture2D(1, 1, TextureFormat.RGBA32, false) { name = Heli.Key + " tint", hideFlags = HideFlags.HideAndDontSave }; t.SetPixel(0, 0, c); t.Apply(false, true);
            return tints[c] = t;
        }
    }
}
