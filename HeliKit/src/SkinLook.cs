using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace HeliKit
{
    internal static partial class Dress
    {
        private static readonly List<(Transform on, string piece)> skins = new List<(Transform, string)>();

        /// <summary>
        /// Carriers for the pieces that come and go by a click, before Draw joins pieces into one mesh: only so can they go alone, at every distance and with their shadow. Pieces that always go together share one.
        /// After all other riders: a carrier hangs on whatever its pieces rode on already, so a number goes on sliding with its door.
        /// </summary>
        private static void SkinRiders()
        {
            skins.Clear(); var has = Model.Pieces.Where(p => p.Kind == "body" || p.Kind == "glass" || p.Kind == "interior").GroupBy(p => Plain(p.Name)).ToDictionary(g => g.Key, g => g.First());
            var named = SkinTable.Choices.Where(c => !c.Loadout && SkinTable.Real(c, has.ContainsKey)).SelectMany(c => c.Versions.SelectMany((v, i) => v.Shows.Select(n => (piece: n, key: c.Id + " " + i + (c.Tucked.Contains(n) ? " tucked" : "")))));
            foreach (var g in named.GroupBy(x => x.piece).Select(x => (piece: x.Key, on: Carrier(has[x.Key], Host(has[x.Key].Part).transform), key: string.Join(", ", x.Select(y => y.key)))).GroupBy(x => (x.on, x.key)).ToArray())
            {
                if (chosen.Contains(g.Key.on)) { Heli.Log.LogWarning($"{Heli.Key}: {string.Join(", ", g.Select(x => x.piece))}: switched by the loadout already, a click cannot change it."); continue; }
                Transform t = new GameObject(Heli.Key + " " + string.Join(", ", g.Select(x => x.piece)) + " by click").transform; t.SetParent(g.Key.on, false); foreach (var x in g) riders[x.piece] = t; skins.Add((t, g.First().piece)); chosen.Add(t);
            }
        }

        /// <summary>For a piece another Fit draws on a mount (the door guns): then a choice may name it too, and it needs a renderer of its own. The mount's template has what a helicopter starts with, for wherever nobody asks SkinLook.</summary>
        internal static void BySkin(string piece, GameObject g) { piece = Plain(piece); if (!(SkinTable.Shown(piece, SkinTable.First) is bool on)) return; g.AddComponent<SkinPiece>().Piece = piece; g.SetActive(on); }

        /// <summary>Registry's last step: what each helicopter needs to wear the choices, and where its pieces are for the mouse.</summary>
        internal static void SkinFit(Aircraft craft, AircraftDefinition basis, AircraftDefinition def, Encyclopedia e)
        {
            if (SkinTable.Choices.Count == 0) return; var look = craft.gameObject.AddComponent<SkinLook>(); look.Craft = craft; look.Things = skins.Select(s => s.on).ToArray(); look.Of = skins.Select(s => s.piece).ToArray();
            // The pieces' turns are those of the model, where the rotor stands straight.
            Transform spin = craft.GetComponentsInChildren<RotorShaft>(true).Single().hubRotator; Quaternion parked = spin.localRotation; spin.localRotation = Quaternion.identity;
            var at = new List<(Transform on, Renderer by, string name, Vector3 at, Quaternion turn)>();
            foreach (var g in Model.Pieces.Where(p => p.Kind == "body" || p.Kind == "glass" || p.Kind == "interior").GroupBy(p => Plain(p.Name)))
            {
                Model.Piece p = g.FirstOrDefault(x => x.Lod == 0); Renderer r = p == null ? null : Drawn(p.Name); if (r == null) continue; Transform on = Carrier(p, Host(p.Part).transform); at.Add((on, r, g.Key, on.InverseTransformPoint(World(p.At)), Quaternion.Inverse(on.rotation) * p.Turn));
            }
            spin.localRotation = parked; look.Hosts = at.Select(a => a.on).ToArray(); look.DrawnBy = at.Select(a => a.by).ToArray(); look.Pieces = at.Select(a => a.name).ToArray(); look.At = at.Select(a => a.at).ToArray(); look.Turn = at.Select(a => a.turn).ToArray();
            // In the menu every part is a body of its own; a foot stays with the part whose middle is nearest.
            // One on a gun rides on a mount that comes and goes: SkinMode finds it.
            Model.Piece Gun(string rides) => rides != null && Model.Find(rides) is Model.Piece q && q.Kind == "gun" ? q : null;
            var feet = SkinTable.Choices.SelectMany((c, k) => c.Feet.Select(f => (k, f, on: Gun(f.rides) != null ? null : f.rides != null && Model.Find(f.rides) is Model.Piece q ? Carrier(q, Host(q.Part).transform) : parts.OrderBy(p => (Parts[p.Key].Centre - f.at).sqrMagnitude).First().Value.transform))).ToArray();
            look.FootOf = feet.Select(f => f.k).ToArray(); look.FootOn = feet.Select(f => f.on).ToArray(); look.FootAt = feet.Select(f => f.on != null ? f.on.InverseTransformPoint(World(f.f.at)) : Gun(f.f.rides) is Model.Piece q ? Quaternion.Inverse(q.Turn) * (f.f.at - q.At) : Vector3.zero).ToArray(); look.FootGun = feet.Select(f => f.on == null ? f.f.rides : "").ToArray(); look.FootSize = feet.Select(f => f.f.radius).ToArray();
        }
    }

    /// <summary>A piece on a mount that a choice of SkinTable speaks of.</summary>
    internal sealed class SkinPiece : MonoBehaviour { public string Piece; }

    /// <summary>
    /// Puts the clicked versions on one helicopter: the player's own and the one in his menu get what he chose, the computer's what they start with. Works when something is chosen, at spawn and when a loadout is hung up, and not in between.
    /// Weight, drag and hit shapes are counted by whole parts of the helicopter and know none of these pieces, so whether one is there never matters to the flight.
    /// </summary>
    internal sealed class SkinLook : MonoBehaviour
    {
        // Unity's own kinds, so that spawning copies them. Things: what is switched, and a piece that rides on it.
        public Aircraft Craft; public Transform[] Things; public string[] Of;
        // For the mouse (SkinMode): all pieces, on what they ride and what draws them; the feet.
        public Transform[] Hosts, FootOn; public Renderer[] DrawnBy; public string[] Pieces, FootGun; public Vector3[] At, FootAt; public Quaternion[] Turn; public int[] FootOf; public float[] FootSize;

        internal static readonly Func<string, bool> InModel = Model.Has;
        private int[] worn; private bool started, was; private Func<SkinTable.Choice, int> wearing;
        /// <summary>It stands in the player's menu.</summary>
        internal bool Menu { get; private set; }
        /// <summary>The fields of hull.sdf that are there, and all of them for a helicopter without choices.</summary>
        internal int Brass { get; private set; } = AllBrass; internal const int AllBrass = 0x7FFF0000;
        /// <summary>Goes up when something on it changed.</summary>
        internal int Turns { get; private set; }

        internal bool Mine => Menu || Craft.Player != null && Craft.Player.IsLocalPlayer;

        /// <summary>Does it carry a mount with such a piece, shown or not.</summary>
        internal static bool Carries(Component craft, string piece)
        {
            if (!craft.TryGetComponent(out Aircraft a) || a.weaponManager == null) return false; foreach (HardpointSet s in a.weaponManager.hardpointSets) foreach (Hardpoint h in s.hardpoints) { GameObject g = h.GetSpawnedPrefab(); if (g == null) continue; g.GetComponentsInChildren(true, found); foreach (SkinPiece p in found) if (p.Piece.StartsWith(piece, StringComparison.Ordinal)) { found.Clear(); return true; } }
            found.Clear(); return false;
        }
        private static readonly List<SkinPiece> found = new List<SkinPiece>();

        private void Awake() { wearing = c => worn[SkinTable.Choices.IndexOf(c)]; SkinTable.Changed += Look; if (Craft.weaponManager != null) Craft.weaponManager.OnWeaponsLoaded += Look; }
        private void OnDestroy() { SkinTable.Changed -= Look; if (Craft != null && Craft.weaponManager != null) Craft.weaponManager.OnWeaponsLoaded -= Look; }
        // By now the game has said whose it is. Asked once more a second later, in case it says so late.
        private void Start() { Look(); started = true; Invoke(nameof(Look), 1f); }
        internal void InMenu() { Menu = true; Look(); }

        /// <summary>The version this helicopter has of that choice.</summary>
        internal int Version(SkinTable.Choice c) => SkinTable.For(c, this, Mine, false, SkinTable.Unset, InModel);
        /// <summary>For a choice that hangs on another one.</summary>
        internal static bool Wears(Component craft, SkinTable.Choice c, int version) => craft.TryGetComponent(out SkinLook l) && l.Version(c) == version;
        /// <summary>For the damage picture: is that choice at its first version.</summary>
        internal bool First(string id) { SkinTable.Choice c = SkinTable.Find(id); return c == null || worn == null || wearing(c) == 0; }

        internal void Look()
        {
            if (this == null) return; List<SkinTable.Choice> all = SkinTable.Choices; bool changed = worn == null || worn.Length != all.Count; if (changed) { worn = new int[all.Count]; for (int k = 0; k < worn.Length; k++) worn[k] = SkinTable.Unset; }
            bool mine = Mine, left = was && !mine; was |= mine;      // one the player has left stays as he flew it
            int brass = AllBrass; for (int k = 0; k < worn.Length; k++)
            {
                if (all[k].Loadout) continue; int v = SkinTable.For(all[k], this, mine, left, worn[k], InModel); for (int i = 0; i < all[k].Versions.Length; i++) if (i != v) brass &= ~all[k].Versions[i].Brass; if (v == worn[k]) continue; worn[k] = v; changed = true; if (v >= 0) all[k].Wear?.Invoke(this, v, !started);
            }
            Brass = brass; if (changed) Turns++;
            for (int i = 0; i < Things.Length; i++) if (Things[i] != null) Switch(Things[i].gameObject, Of[i]);
            // A mount is made anew with every loadout.
            if (Craft.weaponManager != null) foreach (HardpointSet s in Craft.weaponManager.hardpointSets) foreach (Hardpoint h in s.hardpoints) { GameObject g = h.GetSpawnedPrefab(); if (g != null) foreach (SkinPiece p in g.GetComponentsInChildren<SkinPiece>(true)) Switch(p.gameObject, p.Piece); }
        }
        private void Switch(GameObject g, string piece) { bool on = (SkinTable.Shown(piece, wearing) ?? true) && !SkinTable.Hidden(piece, this); if (g.activeSelf != on) g.SetActive(on); }
    }

    /// <summary>Pass this class to Harmony.PatchAll. The mouse is given only to the helicopter that stands in the menu, so there is nothing to ask or do anywhere else.</summary>
    internal static class SkinPatch
    {
        [HarmonyPatch(typeof(AircraftSelectionMenu), nameof(AircraftSelectionMenu.SpawnPreview)), HarmonyPostfix]
        private static void Preview(AircraftSelectionMenu __instance)
        {
            try { Aircraft a = __instance.previewAircraft; if (a == null || !a.TryGetComponent(out SkinLook l) || l.Menu) return; l.InMenu(); SkinMode m = a.gameObject.AddComponent<SkinMode>(); m.Look = l; m.Menu = __instance; }
            catch (Exception e) { Heli.Log.LogError($"{Heli.Key}: the helicopter in the menu cannot be clicked: {e}"); }
        }
    }
}
