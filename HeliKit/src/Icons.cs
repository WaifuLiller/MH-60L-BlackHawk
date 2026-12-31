using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace HeliKit
{
    /// <summary>
    /// The helicopter's own pictures in place of its base's: the map icon (map, aircraft choice, lists) and the HUD's damage picture. Drawn from its model (UH60\blender\icons); without the files it keeps the base's.
    /// The markers in the view are the same triangle for every aircraft and stay the game's.
    /// </summary>
    internal static class Icons
    {
        internal const string Map = "icon_map_C", Bare = "icon_status_C", Winged = "icon_status_wings_C", Parts = "icon_parts_C", List = "icon_parts.txt", Off = "icon_off_C", OffList = "icon_off.txt";
        private static string Winging(string wing) => "icon_status_" + wing + "_C";      // the first wing's is Winged, which also stands in for one that is missing
        private static readonly string[] wings = { "wing_L", "wing_R", "wingtip_L", "wingtip_R" };
        private static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, Rect> places = new Dictionary<string, Rect>();      // of the parts and the warnings, on the drawing: 0 to 1 from the lower left
        private static Sprite baseMap;
        internal static Rect Place(string part) => places[part];

        internal static void Fit(Aircraft craft, AircraftDefinition basis, AircraftDefinition def, Encyclopedia e)
        {
            baseMap = basis.mapIcon;
            if (Files.Has(Map + ".x40t")) { def.mapIcon = Whole(Map); def.mapOrient = true; }
            else Heli.Log.LogWarning($"{Heli.Key}: no {Map}, the map shows the base aircraft's icon.");

            GameObject was = basis.aircraftParameters.StatusDisplay; string[] need = { Bare + ".x40t", Parts + ".x40t", List };
            if (was == null || !was.TryGetComponent(out StatusDisplay _)) throw new Exception("the base aircraft has no damage picture");
            if (!need.All(Files.Has)) { Heli.Log.LogWarning($"{Heli.Key}: no {string.Join(", ", need.Where(n => !Files.Has(n)))}, the damage picture stays the base aircraft's."); return; }
            Load(); LoadOff();
            // Under the switched-off holder, next to the prefab; it goes with it.
            GameObject mine = UnityEngine.Object.Instantiate(was, craft.transform.root); mine.name = Heli.Key + " status picture";
            try { Redraw(mine.GetComponent<StatusDisplay>(), basis.unitPrefab.name); }
            catch { UnityEngine.Object.DestroyImmediate(mine); throw; }
            def.aircraftParameters.StatusDisplay = mine;
        }

        private static void Load()
        {
            places.Clear(); Texture2D all = Tex(Parts); float N(string s) => float.Parse(s, CultureInfo.InvariantCulture);
            foreach (string l in Files.Lines(List).Where(l => l.Length > 0))
            {
                string[] w = l.Split(' ');
                if (w[0][0] == '#') { places[w[0]] = new Rect(N(w[1]), N(w[2]), 0f, 0f); continue; }
                places[w[0]] = new Rect(N(w[5]), N(w[6]), N(w[7]), N(w[8]));
                if (!sprites.ContainsKey(w[0])) sprites[w[0]] = Cut(all, new Rect(N(w[1]), N(w[2]), N(w[3]), N(w[4])), w[0]);
            }
        }

        // What is another drawing where a part has been clicked away (icons\off.py): small pieces of the picture, and the shapes of the parts it sat on.
        internal struct Patch { internal string Off; internal int FromX, FromY, Wide, High, ToX, ToY; }
        internal struct Shape { internal string[] Off; internal string Part; internal Sprite Is; internal Rect At; }
        internal static readonly List<Patch> Patches = new List<Patch>(); internal static readonly List<Shape> Shapes = new List<Shape>(); private static readonly List<Texture2D> made = new List<Texture2D>();
        private static void LoadOff()
        {
            Patches.Clear(); Shapes.Clear(); if (!Files.Has(Off + ".x40t") || !Files.Has(OffList)) return; Texture2D all = Tex(Off); float N(string s) => float.Parse(s, CultureInfo.InvariantCulture); int I(string s) => int.Parse(s, CultureInfo.InvariantCulture);
            foreach (string[] w in Files.Lines(OffList).Select(l => l.Split(' ')))
                if (w[0] == "draw") Patches.Add(new Patch { Off = w[1], FromX = I(w[2]), FromY = I(w[3]), Wide = I(w[4]), High = I(w[5]), ToX = I(w[6]), ToY = I(w[7]) });
                else if (w[0] == "part") { string key = "off " + w[1] + " " + w[2]; if (!sprites.ContainsKey(key)) sprites[key] = Cut(all, new Rect(N(w[3]), N(w[4]), N(w[5]), N(w[6])), key); Shapes.Add(new Shape { Off = w[1].Split('+'), Part = w[2], Is = sprites[key], At = new Rect(N(w[7]), N(w[8]), N(w[9]), N(w[10])) }); }
        }
        /// <summary>This drawing with those pieces put over it. Made once, on the graphics card; the smallest sizes stay as they were, a piece is less than a block there.</summary>
        internal static Sprite Without(Sprite of, List<string> off)
        {
            string key = of.name; foreach (string s in off) if (Patches.Exists(p => p.Off == s)) key += "-" + s; if (key == of.name) return of; if (sprites.TryGetValue(key, out Sprite was) && was != null) return was;
            Texture2D b = of.texture, from = Tex(Off), t = new Texture2D(b.width, b.height, b.format, b.mipmapCount, !b.isDataSRGB) { name = key, hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = b.filterMode, anisoLevel = b.anisoLevel }; made.Add(t); t.Apply(false, true); Graphics.CopyTexture(b, t);
            foreach (Patch p in Patches) if (off.Contains(p.Off)) for (int m = 0; m < 4 && m < b.mipmapCount && m < from.mipmapCount; m++) Graphics.CopyTexture(from, 0, m, p.FromX >> m, p.FromY >> m, p.Wide >> m, p.High >> m, t, 0, m, p.ToX >> m, p.ToY >> m);
            Sprite s2 = Cut(t, new Rect(0f, 0f, t.width, t.height), key); s2.name = key; return sprites[key] = s2;
        }

        private static Texture2D Tex(string name) { Texture2D t = Model.Tex(name); t.wrapMode = TextureWrapMode.Clamp; return t; }
        private static Sprite Whole(string name) { if (sprites.TryGetValue(name, out Sprite s) && s != null) return s; Texture2D t = Tex(name); return sprites[name] = Cut(t, new Rect(0f, 0f, t.width, t.height), name); }
        private static Sprite Cut(Texture2D t, Rect at, string name) { Sprite s = Sprite.Create(t, at, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect); s.name = Heli.Key + " " + name; s.hideFlags = HideFlags.HideAndDontSave; return s; }

        /// <summary>The base's display with our drawing, our parts' shapes, and the warnings moved to our engines and rotors.</summary>
        private static void Redraw(StatusDisplay d, string root)
        {
            Image back = d.aircraftBackground; back.sprite = Whole(Bare); Transform top = back.transform; float red = 30f; Image like = null; var there = new HashSet<string>();
            foreach (PartStatusDisplay p in d.statusDisplays.ToArray())
            {
                if (p.partImage == null) continue;
                string n = p.partImage.name;
                if (!sprites.TryGetValue(n, out Sprite s) || !places.TryGetValue(n, out Rect at)) { d.statusDisplays.Remove(p); p.partImage.gameObject.SetActive(false); continue; }      // a part this helicopter does not show
                // The game finds the part by its object's name, and calls the root after the prefab.
                if (n == root) p.partImage.name = Heli.Key;
                Lay(p.partImage, s, at); like = p.partImage; red = p.redStatusThreshold; there.Add(n);
            }
            if (like == null) throw new Exception("the base aircraft's damage picture has none of our parts");
            foreach (string n in places.Keys.Where(n => n[0] != '#' && !there.Contains(n)).ToArray())
            {
                var g = new GameObject(n, typeof(RectTransform)) { layer = like.gameObject.layer }; g.transform.SetParent(top, false); g.transform.SetSiblingIndex(like.transform.GetSiblingIndex());      // under the warnings
                var i = g.AddComponent<Image>(); i.material = like.material; i.raycastTarget = false; i.color = new Color(1f, 1f, 0f, 0f); Lay(i, sprites[n], places[n]);
                d.statusDisplays.Add(new PartStatusDisplay { partImage = i, redStatusThreshold = red });
            }
            foreach (GameObject f in d.failureIndicators)
            {
                if (f == null) continue;
                string k = f.name.StartsWith("LEFT ENGINE") ? "#engine_L" : f.name.StartsWith("RIGHT ENGINE") ? "#engine_R" : f.name.StartsWith("MAIN ROTOR") ? "#rotor" : f.name.StartsWith("TAIL ROTOR") ? "#tail" : null;
                if (k == null || !places.TryGetValue(k, out Rect at)) { Heli.Log.LogWarning($"{Heli.Key}: the warning \"{f.name}\" stays where the base aircraft has it."); continue; }
                var r = (RectTransform)f.transform; r.anchorMin = r.anchorMax = at.position; r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = Vector2.zero;
            }
            var look = d.gameObject.AddComponent<StatusWings>(); look.Display = d; look.Without = back.sprite; look.With = StoresSettings.Wings.Select((w, i) => i > 0 && Files.Has(Winging(w.Name) + ".x40t") ? Whole(Winging(w.Name)) : Files.Has(Winged + ".x40t") ? Whole(Winged) : back.sprite).ToArray();
            look.Parts = d.statusDisplays.Select(p => p.partImage).Where(i => Array.IndexOf(wings, i.name) >= 0).ToArray();
            look.Has = look.Parts.Select(i => Enumerable.Range(0, look.With.Length).Where(w => Wings.Draws(w, i.name)).Sum(w => 1 << w)).ToArray();
            look.Shaped = d.statusDisplays.Select(p => p.partImage).Where(i => Shapes.Any(s => s.Part == i.name)).ToArray(); look.Plain = look.Shaped.Select(i => i.sprite).ToArray();
        }

        internal static void Lay(Image i, Sprite s, Rect at)
        {
            i.sprite = s; i.type = Image.Type.Simple; i.preserveAspect = false; RectTransform t = i.rectTransform;
            t.pivot = new Vector2(0.5f, 0.5f); t.localRotation = Quaternion.identity; t.localScale = Vector3.one; t.anchorMin = at.min; t.anchorMax = at.max; t.offsetMin = t.offsetMax = Vector2.zero;
        }

        /// <summary>Once no helicopter of this build is left. A menu still open gets the picture of whoever has the helicopter now.</summary>
        internal static void Free()
        {
            if (sprites.Count == 0) return;
            AircraftDefinition now = Encyclopedia.Lookup != null && Encyclopedia.Lookup.TryGetValue(Heli.Key, out UnitDefinition u) ? u as AircraftDefinition : null; var mine = new HashSet<Sprite>(sprites.Values);
            Sprite next = now != null && now.mapIcon != null && !mine.Contains(now.mapIcon) ? now.mapIcon : baseMap;
            if (sprites.TryGetValue(Map, out Sprite map) && map != null) foreach (Image i in Resources.FindObjectsOfTypeAll<Image>()) if (i != null && ReferenceEquals(i.sprite, map)) i.sprite = next;
            foreach (Sprite s in mine) if (s != null) UnityEngine.Object.Destroy(s);
            foreach (Texture2D t in made) if (t != null) UnityEngine.Object.Destroy(t); made.Clear(); Patches.Clear(); Shapes.Clear();
            sprites.Clear(); places.Clear(); baseMap = null;
        }
    }

    /// <summary>The damage picture's drawing with the stub wing the helicopter has on, or without, and without the parts clicked away.</summary>
    internal sealed class StatusWings : MonoBehaviour
    {
        public StatusDisplay Display; public Sprite Without; public Sprite[] With; public Image[] Parts; public int[] Has;      // the wings that have each part, as bits
        public Image[] Shaped; public Sprite[] Plain; private SkinLook skin; private int turns; private readonly List<string> off = new List<string>();
        private StubWings wings; private bool looked; private int on = WingChoice.None;

        private void LateUpdate()
        {
            if (!looked) { if (Display.aircraft == null) return; wings = Display.aircraft.GetComponent<StubWings>(); skin = Display.aircraft.GetComponent<SkinLook>(); looked = true; Show(wings == null ? 0 : wings.Now); }
            if (wings != null && wings.Now != on || skin != null && skin.Turns != turns) Show(wings == null ? on : wings.Now);
        }

        private void Show(int wing) { 
            on = wing; off.Clear(); if (skin != null) { turns = skin.Turns; foreach (SkinTable.Choice c in SkinTable.Choices) if (!c.Loadout && !skin.First(c.Id)) off.Add(c.Id); }
            Display.aircraftBackground.sprite = Icons.Without(wing >= 0 ? With[wing] : Without, off);
            for (int i = 0; i < Shaped.Length; i++) if (Shaped[i] != null)
            {
                int best = -1, most = 0; for (int k = 0; k < Icons.Shapes.Count; k++) { Icons.Shape s = Icons.Shapes[k]; if (s.Part == Shaped[i].name && s.Off.Length > most && Array.TrueForAll(s.Off, off.Contains)) { best = k; most = s.Off.Length; } }
                if (best >= 0) Icons.Lay(Shaped[i], Icons.Shapes[best].Is, Icons.Shapes[best].At); else Icons.Lay(Shaped[i], Plain[i], Icons.Place(Shaped[i].name));
            }
            for (int i = 0; i < Parts.Length; i++) if (Parts[i] != null) Parts[i].enabled = wing >= 0 && (Has[i] & 1 << wing) != 0; }
    }
}
