using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Networking;

namespace HeliKit
{
    /// <summary>
    /// Liveries as every aircraft of the game has them: one picture for the whole aircraft, made with the game's own livery project, from the folder Skins or the Workshop, chosen in the aircraft menu's own list and sent to other players by the game.
    /// Only the last step is ours: the game puts the picture on the base aircraft's hidden shapes, we cut it into the pictures our own shapes use. Beside that a folder in Skins may hold a plain livery.png instead of a bundle.
    /// </summary>
    internal static class Liveries
    {
        internal struct Place { internal string Set; internal float X, Y, Size; }      // in the whole picture, 0 to 1, from its lower left corner
        internal static readonly List<Place> Places = new List<Place>();
        internal static string Plain = "Standard";
        /// <summary>Those that come with the mod, after the standard one: name in the list, start of its files (a picture for each place, (files)_(set).x40t; a set without one keeps the standard paint), gloss, and the side it belongs to by the game's name for it (null: both).</summary>
        internal static readonly List<(string Name, string Files, float Gloss, string Side)> Own = new List<(string, string, float, string)>();
        internal const string Picture = "livery.png", Meta = "meta.json"; internal const int Smallest = 1024, Largest = 8192; private const float Usual = 0.4f;

        /// <summary>One livery's pictures, shared by all who wear it.</summary>
        internal sealed class Sheet
        {
            internal string Key, File; internal Texture From; internal string Names; internal int Limit; internal DateTime Written; internal float Gloss = Usual; internal int Users; internal bool Ready;
            internal float Until; internal readonly Dictionary<string, Texture> Cut = new Dictionary<string, Texture>(); internal readonly Dictionary<Material, Material> Own = new Dictionary<Material, Material>();
            internal void Free() { foreach (Texture t in Cut.Values) if (t != null) UnityEngine.Object.Destroy(t); foreach (Material m in Own.Values) if (m != null) { of.Remove(m); UnityEngine.Object.Destroy(m); } Cut.Clear(); Own.Clear(); Ready = false; }
        }

        private static readonly Dictionary<string, Sheet> sheets = new Dictionary<string, Sheet>(); private static readonly Dictionary<Material, Material> of = new Dictionary<Material, Material>();      // our copy -> the paint it is a copy of
        internal static readonly List<LiveryWear> Worn = new List<LiveryWear>(); private static readonly List<Load> loads = new List<Load>(); private static float look; private static int quality;
        private sealed class Load { internal Sheet For; internal DateTime Written; internal UnityWebRequest Web; internal Task<Packed> Work; internal Texture2D Raw; internal string Cache; internal List<(string Set, Texture2D To, Task Fill)> Parts; }
        private sealed class Packed { internal byte[] Bytes; internal int W, H; }

        // --- the menu

        /// <summary>The base's own liveries do not fit: one entry for each side it had, all with our own paint. What the game loads for it still belongs to the hidden shapes.</summary>
        internal static void Fit(Aircraft craft, AircraftDefinition basis, AircraftDefinition d, Encyclopedia e)
        {
            if (Places.Count == 0) return; List<AircraftParameters.Livery> all = d.aircraftParameters.liveries; if (all == null || all.Count == 0) return;
            d.aircraftParameters.liveries = all.GroupBy(l => l.faction).SelectMany(g => new[] { Plain }.Concat(Own.Where(o => o.Side == null || g.Key != null && g.Key.factionName == o.Side).Select(o => o.Name)).Select(n => new AircraftParameters.Livery { name = n, faction = g.Key, assetReference = g.First().assetReference })).ToList();
        }

        // --- which one

        /// <summary>Before the game loads what was chosen. A folder with a plain picture is no bundle: the game is told to load the standard one, the picture goes on by itself.</summary>
        internal static void Chosen(Aircraft a, ref LiveryKey key)
        {
            if (Places.Count == 0 || !Heli.Is(a)) return; string file = key.Type == LiveryKey.KeyType.AppData ? Plainly(key.AppDataName) : null;
            Sheet ours = file != null ? Sheets(file) : key.Type == LiveryKey.KeyType.Builtin ? Attached(a, key.Index) : null;
            if (ours != null) { LiveryWear on = On(a); on.Wear(ours); on.Due = true; if (file != null) key = new LiveryKey(0); }
            else if (a.TryGetComponent(out LiveryWear w)) { w.Due = false; if (key.Type == LiveryKey.KeyType.Builtin) w.Wear(null); }
        }
        /// <summary>The game has loaded one.</summary>
        internal static void Loaded(Aircraft a, LiveryKey key, LiveryData data)
        {
            if (Places.Count == 0 || !Heli.Is(a)) return; bool own = key.Type != LiveryKey.KeyType.Builtin && data != null && data.Texture != null;
            if (!own) { if (a.TryGetComponent(out LiveryWear w) && !w.Due) w.Wear(null); return; }      // also when the one that was chosen could not be loaded
            string id = key.ToString() + " " + data.Texture.GetInstanceID();
            if (!sheets.TryGetValue(id, out Sheet s)) { s = new Sheet { Key = id, Gloss = data.Glossiness, From = data.Texture, Limit = Quality }; try { Slice(s, data.Texture); } catch (Exception e) { s.Free(); Heli.Log.LogWarning($"{Heli.Key}: livery {data.Texture.name} cannot be used: {e.Message}"); return; } sheets[id] = s; }
            On(a).Wear(s);
        }
        private static LiveryWear On(Aircraft a) => a.TryGetComponent(out LiveryWear w) ? w : a.gameObject.AddComponent<LiveryWear>();

        /// <summary>The name may come from another player: a folder's name and nothing else.</summary>
        internal static bool Fair(string name) => !string.IsNullOrWhiteSpace(name) && name.Length <= 128 && name != "." && name != ".." && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
        private static string Plainly(string name)
        {
            if (!Fair(name)) return null; string folder = Path.Combine(NuclearOption.AddressablePaths.AppDataSkinPath, name), file = Path.Combine(folder, Picture); if (!File.Exists(file) || File.Exists(Path.Combine(folder, "catalog_1.json"))) return null;
            try { return JsonUtility.FromJson<Note>(File.ReadAllText(Path.Combine(folder, Meta))).Aircraft == Heli.Name ? file : null; } catch (Exception) { return null; }
        }
        [Serializable] private sealed class Note { public string DisplayName, Aircraft; public float Glossiness = Usual; }

        // --- cutting

        /// <summary>On the graphics card, packed as it is, with all its sizes: nothing is unpacked and nothing gets worse.</summary>
        /// <param name="leave">Our own: so many of the largest sizes are left out, as the game's texture quality asks. Below 0: the game's, which has done that by itself.</param>
        private static void Slice(Sheet s, Texture t, int leave = -1)
        {
            int side = t.width; if (t.height != side || (side & (side - 1)) != 0 || side < Smallest || side > Largest) throw new InvalidDataException($"it is {t.width} x {t.height}, it must be 2048 x 2048, 4096 x 4096 or 8192 x 8192");
            if (!(t is Texture2D from)) throw new InvalidDataException("it is no plain picture");
            foreach (Place p in Places)
            {
                if (leave < 0 && from.activeMipmapLimit > 0)      // a low texture setting has left the largest sizes out, and copying piece by piece needs them: drawn instead
                {
                    int m = Mathf.RoundToInt(side * p.Size) >> from.activeMipmapLimit; var d = new RenderTexture(m, m, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = Heli.Key + " livery " + p.Set, useMipMap = true, autoGenerateMips = true, anisoLevel = 8, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                    s.Cut[p.Set] = d; Graphics.Blit(from, d, new Vector2(p.Size, p.Size), new Vector2(p.X, p.Y)); continue;
                }
                int o = Mathf.Max(leave, 0), n = Mathf.RoundToInt(side * p.Size) >> o, sizes = 1; while (n >> sizes >= 4 && sizes + o < from.mipmapCount) sizes++;      // blocks are 4 x 4
                var c = new Texture2D(n, n, from.format, sizes, !from.isDataSRGB) { name = Heli.Key + " livery " + p.Set, anisoLevel = 8, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave }; s.Cut[p.Set] = c; c.Apply(false, true);
                for (int k = 0; k < sizes; k++) Graphics.CopyTexture(from, 0, k + o, Mathf.RoundToInt(side * p.X) >> (k + o), Mathf.RoundToInt(side * p.Y) >> (k + o), n >> k, n >> k, c, 0, k, 0, 0);
            }
            s.Ready = true;
        }

        // --- a plain picture

        private static Sheet Sheets(string file) { if (!sheets.TryGetValue(file, out Sheet s)) { sheets[file] = s = new Sheet { Key = file, File = file }; Start(s); } return s; }

        private static Sheet Attached(Aircraft a, int index)
        {
            List<AircraftParameters.Livery> all = a.GetAircraftParameters().liveries; if (index < 0 || index >= all.Count) return null; string name = all[index].name; int at = Own.FindIndex(o => o.Name == name); if (at < 0) return null;
            string key = "ours " + name; if (sheets.TryGetValue(key, out Sheet s)) return s; s = new Sheet { Key = key, Names = Own[at].Files, Gloss = Own[at].Gloss }; return Fetch(s) ? sheets[key] = s : null;
        }
        private static bool Fetch(Sheet s)
        {
            s.Limit = Quality; var l = new Load { For = s, Parts = new List<(string, Texture2D, Task)>() };
            try { foreach (Place p in Places) if (Files.Has(s.Names + "_" + p.Set + ".x40t")) { Texture2D t = Model.Beside(s.Names + "_" + p.Set, out Task fill); l.Parts.Add((p.Set, t, fill)); } } catch { Drop(l); throw; }
            if (l.Parts.Count == 0) return false; loads.Add(l); return true;
        }

        private static int Quality => QualitySettings.globalTextureMipmapLimit;
        /// <summary>The game's texture quality has changed: made anew, the old pictures stay on until then.</summary>
        private static void Anew(Sheet s)
        {
            s.Limit = Quality;
            try { if (s.File != null) Start(s); else if (s.Names != null) Fetch(s); else if (s.From != null) { s.Ready = false; Again(s); s.Free(); Slice(s, s.From); Again(s); } }
            catch (Exception e) { Heli.Log.LogWarning($"{Heli.Key}: livery {s.Key} cannot be made anew: {e.Message}"); }
        }

        private static void Start(Sheet s)
        {
            s.Limit = Quality; loads.RemoveAll(l => l.For == s && Drop(l)); DateTime at = File.GetLastWriteTimeUtc(s.File); s.Written = at; try { s.Gloss = Mathf.Clamp01(JsonUtility.FromJson<Note>(File.ReadAllText(Path.Combine(Path.GetDirectoryName(s.File), Meta))).Glossiness); } catch (Exception) { s.Gloss = Usual; }
            string cache = Path.Combine(BepInEx.Paths.CachePath, $"{Heli.Key}_livery_{Hash(s.File.ToLowerInvariant() + "|" + at.Ticks + "|" + new FileInfo(s.File).Length):x16}.bin"); var l = new Load { For = s, Written = at, Cache = cache }; loads.Add(l);
            if (File.Exists(cache)) l.Work = Task.Run(() => Read(cache)); else l.Web = Ask(s.File);
        }
        private static UnityWebRequest Ask(string file) { UnityWebRequest w = UnityWebRequestTexture.GetTexture(new Uri(file).AbsoluteUri, false); w.SendWebRequest(); return w; }      // unpacked beside the game
        private static ulong Hash(string s) { ulong h = 14695981039346656037; foreach (char c in s) { h ^= c; h *= 1099511628211; } return h; }
        private static bool Drop(Load l)
        {
            if (l.Parts != null) { foreach (var p in l.Parts) { try { p.Fill.Wait(); } catch (Exception) { } if (p.To != null) UnityEngine.Object.Destroy(p.To); } l.Parts.Clear(); }      // written to until then
            l.Web?.Dispose(); l.Web = null; if (l.Raw != null) { Texture2D raw = l.Raw; if (l.Work != null && !l.Work.IsCompleted) try { l.Work.Wait(); } catch (Exception) { } UnityEngine.Object.Destroy(raw); l.Raw = null; } return true; }

        private static Packed Read(string cache)
        {
            using var r = new BinaryReader(File.OpenRead(cache)); if (r.ReadInt32() != 0x5956494C) throw new InvalidDataException("not a packed livery"); var p = new Packed { W = r.ReadInt32(), H = r.ReadInt32() }; int n = LiveryPacker.Size(p.W, p.H); p.Bytes = r.ReadBytes(n); return p.Bytes.Length == n ? p : throw new InvalidDataException("cut short");
        }
        private static Packed Pack(Unity.Collections.NativeArray<byte> raw, TextureFormat f, int w, int h, string cache)
        {
            int step = f == TextureFormat.RGB24 ? 3 : 4, r = f == TextureFormat.ARGB32 ? 1 : f == TextureFormat.BGRA32 ? 2 : 0, g = f == TextureFormat.ARGB32 ? 2 : 1, b = f == TextureFormat.ARGB32 ? 3 : f == TextureFormat.BGRA32 ? 0 : 2; byte[] from = new byte[w * h * step], to = new byte[w * h * 4];
            Unity.Collections.NativeArray<byte>.Copy(raw, from, from.Length); for (int i = 0, k = 0; k < to.Length; i += step, k += 4) { to[k] = from[i + r]; to[k + 1] = from[i + g]; to[k + 2] = from[i + b]; to[k + 3] = 255; }
            var p = new Packed { Bytes = LiveryPacker.Pack(to, ref w, ref h, true), W = w, H = h };
            // Whole or not at all; a full disk only costs the time again.
            try { Directory.CreateDirectory(Path.GetDirectoryName(cache)); string part = cache + "." + Guid.NewGuid().ToString("N"); using (var o = new BinaryWriter(File.Create(part))) { o.Write(0x5956494C); o.Write(w); o.Write(h); o.Write(p.Bytes); } if (File.Exists(cache)) File.Delete(part); else File.Move(part, cache); } catch (Exception) { }
            return p;
        }

        /// <summary>Once a picture: what has been loaded goes on; in the aircraft menu a picture saved anew does too, so a painter sees it at once.</summary>
        internal static void Step()
        {
            for (int i = loads.Count - 1; i >= 0; i--)
            {
                Load l = loads[i]; string name = l.For.File == null ? l.For.Key : Path.GetFileName(Path.GetDirectoryName(l.For.File)); try { if (!Go(l)) continue; Heli.Log.LogInfo($"{Heli.Key}: livery {name} is on."); }
                catch (Exception e) { Exception x = e.GetBaseException(); if (l.Work != null && l.Raw == null) { try { File.Delete(l.Cache); } catch (Exception) { } l.Work = null; l.Web = Ask(l.For.File); continue; } Heli.Log.LogWarning($"{Heli.Key}: livery {name} cannot be used: {x.Message}"); }
                Drop(l); loads.RemoveAt(i);
            }
            if (sheets.Count == 0 || Time.unscaledTime < look) return; look = Time.unscaledTime + 1f;
            foreach (Sheet s in sheets.Values) if (s.Users <= 0) gone.Add(s); if (gone.Count > Spare) { gone.Sort((x, y) => y.Until.CompareTo(x.Until)); gone.RemoveRange(0, Spare); gone.RemoveAll(s => Time.unscaledTime < s.Until); } else gone.Clear(); foreach (Sheet s in gone) { sheets.Remove(s.Key); loads.RemoveAll(l => l.For == s && Drop(l)); s.Free(); } gone.Clear();
            if (quality != Quality) quality = Quality;      // the same twice, a second apart: someone may be going through the list, and the game has to be done with its own
            else foreach (Sheet s in sheets.Values) if (s.Limit != quality && !loads.Any(l => l.For == s)) Anew(s);
            if (CameraStateManager.cameraMode != CameraMode.selection) return;
            foreach (Sheet s in sheets.Values) if (s.File != null && s.Users > 0 && File.Exists(s.File) && File.GetLastWriteTimeUtc(s.File) != s.Written && !loads.Any(l => l.For == s)) Start(s);
        }
        private static bool Go(Load l)
        {
            if (l.Parts != null)
            {
                int k = l.Parts.FindIndex(p => p.Fill.IsCompleted); if (k < 0) return false; var done = l.Parts[k]; done.Fill.GetAwaiter().GetResult(); done.To.Apply(false, true); l.Parts.RemoveAt(k); if (l.For.Cut.TryGetValue(done.Set, out Texture was)) Model.Swap(was, done.To); l.For.Cut[done.Set] = done.To;      // one a picture of the game: handing it to the card takes a moment
                if (l.Parts.Count > 0) return false; l.For.Ready = true; Again(l.For); return true;
            }
            if (l.Web != null)
            {
                if (!l.Web.isDone) return false; if (l.Web.result != UnityWebRequest.Result.Success) throw new InvalidDataException("the picture cannot be read (" + l.Web.error + ")");
                l.Raw = DownloadHandlerTexture.GetContent(l.Web); l.Web.Dispose(); l.Web = null; Texture2D t = l.Raw; int w = t.width, h = t.height; TextureFormat f = t.format;
                if (w != h || (w & (w - 1)) != 0 || w < Smallest || w > Largest) throw new InvalidDataException($"it is {w} x {h}, it must be 2048 x 2048, 4096 x 4096 or 8192 x 8192");
                if (f != TextureFormat.RGBA32 && f != TextureFormat.ARGB32 && f != TextureFormat.BGRA32 && f != TextureFormat.RGB24) throw new InvalidDataException("pictures of the kind " + f + " are not supported, save it with 8 bits a colour");
                Unity.Collections.NativeArray<byte> raw = t.GetRawTextureData<byte>(); string cache = l.Cache; l.Work = Task.Run(() => Pack(raw, f, w, h, cache)); return false;
            }
            if (!l.Work.IsCompleted) return false; Packed p = l.Work.GetAwaiter().GetResult();
            var whole = new Texture2D(p.W, p.H, TextureFormat.BC7, true, false) { hideFlags = HideFlags.HideAndDontSave };
            try { whole.LoadRawTextureData(p.Bytes); whole.Apply(false, true); l.For.Ready = false; Again(l.For); l.For.Free(); Slice(l.For, whole, l.For.Limit); } finally { UnityEngine.Object.Destroy(whole); }
            Again(l.For); return true;
        }
        /// <summary>Whoever wears it; the standard paint while it is not ready, so that nobody is left with a copy that goes.</summary>
        private static void Again(Sheet s) { foreach (LiveryWear w in Worn) if (w != null && w.Sheet == s) w.Put(); }

        // --- putting it on

        /// <summary>The paint to wear instead of this one; the same when it is not the livery's.</summary>
        internal static Material For(Sheet s, Material m, Dictionary<Material, string> sets)
        {
            if (m == null) return m; if (of.TryGetValue(m, out Material plain)) m = plain; if (s == null || !s.Ready || !sets.TryGetValue(m, out string set) || !s.Cut.TryGetValue(set, out Texture t)) return m;
            if (s.Own.TryGetValue(m, out Material own) && own != null) return own;
            own = new Material(m) { name = m.name, hideFlags = HideFlags.HideAndDontSave }; foreach (string p in new[] { "_BaseMap", "_MainTex" }) if (own.HasProperty(p)) own.SetTexture(p, t);
            own.SetFloat("_Smoothness", 0.75f + 0.625f * s.Gloss);      // the paint's own gloss picture stays, this turns it up or down: 0.4, the usual, leaves it
            of[own] = m; return s.Own[m] = own;
        }

        /// <summary>Nobody wears it any more: the last few stay, the others for a while, for the pieces of a wreck and for whoever goes through the list and back.</summary>
        internal static void Left(Sheet s) { if (s != null && --s.Users <= 0) s.Until = Time.unscaledTime + Stay; }
        private const float Stay = 180f; private const int Spare = 3; private static readonly List<Sheet> gone = new List<Sheet>();
        internal static void Unload() { foreach (LiveryWear w in Worn.ToArray()) if (w != null) w.Wear(null); foreach (Load l in loads) Drop(l); loads.Clear(); foreach (Sheet s in sheets.Values) s.Free(); sheets.Clear(); of.Clear(); Worn.Clear(); }
    }

    /// <summary>On a helicopter that has or had a livery of its own.</summary>
    internal sealed class LiveryWear : MonoBehaviour
    {
        internal Liveries.Sheet Sheet; internal bool Due;      // Due: ours is what was chosen, whatever the game loads beside it

        private void OnEnable() { if (!Liveries.Worn.Contains(this)) Liveries.Worn.Add(this); }
        internal void Wear(Liveries.Sheet s) { if (s == Sheet) return; Liveries.Sheet before = Sheet; Sheet = s; if (s != null) { s.Users++; OnEnable(); } Put(); Liveries.Left(before); }

        /// <summary>All its shapes, also those switched off: doors, probe and hoist come back by a click. Also on parts that no longer hang under the aircraft, as in the menu and in flight: a picture is ready some frames after it was chosen.</summary>
        internal void Put()
        {
            Dictionary<Material, string> sets = Dress.Painted();
            if (!TryGetComponent(out Aircraft a)) return;
            foreach (Renderer r in Rotor.Everywhere<Renderer>(a))
            {
                Material[] m = r.sharedMaterials; bool other = false; for (int i = 0; i < m.Length; i++) { Material now = Liveries.For(Sheet, m[i], sets); if (ReferenceEquals(now, m[i])) continue; m[i] = now; other = true; }
                if (other) r.sharedMaterials = m;
            }
        }
        private void OnDestroy() { Liveries.Worn.Remove(this); Liveries.Sheet s = Sheet; Sheet = null; Liveries.Left(s); }
    }

    /// <summary>Pass this class to Harmony.PatchAll.</summary>
    internal static class LiveryPatch
    {
        [HarmonyPatch(typeof(LiveryBehaviour), nameof(LiveryBehaviour.SetKey)), HarmonyPrefix]
        private static void Chosen(Aircraft ___aircraft, ref LiveryKey key) { try { Liveries.Chosen(___aircraft, ref key); } catch (Exception e) { Heli.WarnOnce($"{Heli.Key}: a livery could not be chosen: {e}"); } }

        [HarmonyPatch(typeof(LiveryBehaviour), "SetLivery"), HarmonyPostfix]
        private static void Loaded(LiveryBehaviour __instance, Aircraft ___aircraft, LiveryKey ___key, LiveryData livery) { try { Liveries.Loaded(___aircraft, ___key, livery); } catch (Exception e) { Heli.WarnOnce($"{Heli.Key}: a livery could not be put on: {e}"); } }

        // The game starts every aircraft in a livery drawn by lot, and forgets one picked in the menu unless a weapon is changed after it: the next start is drawn again. Ours starts in the standard paint and keeps what was picked.
        private static string picked;
        [HarmonyPatch(typeof(LoadoutSelector), nameof(LoadoutSelector.LoadDefaults)), HarmonyPrefix]
        private static void Start(LoadoutSelector __instance)
        {
            Aircraft a = __instance.aircraft; if (Liveries.Places.Count == 0 || a == null || !Heli.Is(a) || GameManager.aircraftCustomization.ContainsKey(a.definition)) return;
            AircraftParameters p = a.definition.aircraftParameters; int at = picked == null ? 0 : Mathf.Max(0, __instance.liveryOptions.FindIndex(o => o.label == picked));
            GameManager.aircraftCustomization[a.definition] = new AircraftCustomization(p.DefaultPlayerLoadout, p.DefaultFuelLevel, at);
        }
        [HarmonyPatch(typeof(LoadoutSelector), nameof(LoadoutSelector.SelectLivery)), HarmonyPostfix]
        private static void Picked(LoadoutSelector __instance)
        {
            Aircraft a = __instance.aircraft; if (a == null || !Heli.Is(a)) return; int at = __instance.liveryDropdown.value;
            if (at >= 0 && at < __instance.liveryOptions.Count) picked = __instance.liveryOptions[at].label;
            if (GameManager.aircraftCustomization.TryGetValue(a.definition, out AircraftCustomization c)) c.livery = at;
        }

        /// <summary>Whenever weapons have been hung up: wings and mounts that just came want it too.</summary>
        [HarmonyPatch(typeof(WeaponManager), nameof(WeaponManager.UpdateColorables)), HarmonyPostfix]
        private static void Hung(WeaponManager __instance) { if (__instance.aircraft != null && __instance.aircraft.TryGetComponent(out LiveryWear w) && w.Sheet != null) w.Put(); }
    }
}
