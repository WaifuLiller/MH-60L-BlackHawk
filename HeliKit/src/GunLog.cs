using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// What became of the door guns, for the log a player sends: for the player's own helicopter and the one in the aircraft menu, a line for each door when the weapons have been hung up, one a few seconds later, and one when something changes after that.
    /// Every gun's shapes are noted when it is built, so a warning names what is missing of them; what the player has put away by clicking is no fault. Only reads. Looks once a second at most.
    /// Pass this class to Harmony.PatchAll; Step from the plugin's Update.
    /// </summary>
    internal static class GunLog
    {
        private struct Shape { internal int[] Way; internal string Name; }
        private static readonly Dictionary<string, Shape[]> built = new Dictionary<string, Shape[]>();

        private sealed class Door { internal HardpointSet Set; internal GameObject Gun; internal List<Renderer> Shapes; internal int Away; internal string Fault = ""; internal bool Emptied; }
        private sealed class Watch { internal Aircraft Craft; internal float Since, Later; internal bool Told; internal string Who; internal Door[] Doors; internal int Lines; internal HardpointSet[] Emptied; }
        private static readonly List<Watch> watches = new List<Watch>(); private static float next; private static bool broken, others; private static string menu;
        private const float Settle = 5f, Wait = 10f; private const int Most = 20;

        // --- what a gun is made of

        /// <summary>From DoorGuns, when a gun's template is done.</summary>
        internal static void Made(WeaponMount m)
        {
            try { Transform root = m.prefab.transform; built[m.jsonKey] = Drawn(root).Where(r => Why(r, root) == null).Select(r => new Shape { Way = Way(r.transform, root), Name = r.name }).ToArray(); }
            catch (Exception e) { Fail(e); }
        }
        private static IEnumerable<Renderer> Drawn(Transform root) => root.GetComponentsInChildren<Renderer>(true).Where(r => r is MeshRenderer || r is SkinnedMeshRenderer);
        private static int[] Way(Transform t, Transform root) { var w = new List<int>(); for (; t != root; t = t.parent) w.Insert(0, t.GetSiblingIndex()); return w.ToArray(); }
        private static Renderer Find(Transform root, Shape s)
        {
            Transform t = root; foreach (int i in s.Way) { t = i < t.childCount ? t.GetChild(i) : null; if (t == null) break; }
            return t != null && t.name == s.Name && t.TryGetComponent(out Renderer r) ? r : Drawn(root).FirstOrDefault(x => x.name == s.Name);
        }

        /// <summary>Why it is not drawn, or null. root: up to where it is asked whether something is switched off; null: all the way.</summary>
        private static string Why(Renderer r, Transform root)
        {
            for (Transform t = r.transform; t != null && t != root; t = t.parent) if (!t.gameObject.activeSelf) { if (t.TryGetComponent(out SkinPiece _)) { if (root != null) continue; return Put; } return t == r.transform ? "off" : "off with " + t.name; }
            if (!r.enabled) return "not drawn"; if (r.forceRenderingOff) return "drawing blocked";
            Mesh mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.TryGetComponent(out MeshFilter f) ? f.sharedMesh : null; if (mesh == null) return "no shape"; if (mesh.vertexCount == 0) return "empty shape";
            Material m = r.sharedMaterial; if (m == null) return "no material"; if (m.shader == null || !m.shader.isSupported || m.shader.name.Contains("InternalError")) return "bad shader";
            return r.transform.lossyScale.magnitude < 0.01f ? "size zero" : null;
        }
        private const string Put = "put away";

        // --- what hangs there

        private static string Name(WeaponMount m) => m == null ? "nothing" : string.IsNullOrEmpty(m.jsonKey) ? m.name : m.jsonKey;
        private static WeaponMount Asked(Aircraft a, int i) => a.loadout != null && i < a.loadout.mounts.Count ? a.loadout.mounts[i].WeaponMount : null;
        private static bool IsDoor(HardpointSet s) => s != null && (s.name == DoorGuns.LeftPlace || s.name == DoorGuns.RightPlace);

        private static Door[] Doors(Aircraft a)
        {
            return a.weaponManager.hardpointSets.Where(IsDoor).Select(s =>
            {
                var d = new Door { Set = s }; Read(d); return d;
            }).ToArray();
        }
        private static void Read(Door d)
        {
            HardpointSet s = d.Set; d.Shapes = null; d.Gun = s.hardpoints.Count > 0 ? s.hardpoints[0].GetSpawnedPrefab() : null; if (d.Gun == null) { d.Gun = null; return; }
            d.Shapes = built.TryGetValue(Name(s.hardpoints[0].mount.WeaponMount), out Shape[] all) ? all.Select(x => Find(d.Gun.transform, x)).ToList() : Drawn(d.Gun.transform).ToList();
        }

        /// <summary>What is wrong there, or nothing. Away: how many shapes the player has put away.</summary>
        private static string Fault(Aircraft a, Door d)
        {
            HardpointSet[] sets = a.weaponManager.hardpointSets; int i = Array.IndexOf(sets, d.Set); d.Away = 0; if (i < 0) return "the place itself is gone";
            WeaponMount asked = Asked(a, i); if (d.Set.hardpoints.Count == 0) return "the place has nothing to hang a gun on"; Hardpoint h = d.Set.hardpoints[0];
            if (h.part == null || h.part.IsDetached()) return Off; if (h.transform == null) return "the point it hangs on is gone";
            if (a.loadout != null && i >= a.loadout.mounts.Count) return $"the loadout has only {a.loadout.mounts.Count} of {sets.Length} places";
            GameObject g = h.GetSpawnedPrefab();
            if (g == null)
            {
                if (asked == null) return d.Gun is null ? "" : "the gun is gone"; if (!(d.Gun is null)) return "the gun is gone: something has destroyed it";
                if (d.Emptied) return "NO GUN THERE: something emptied this place before the gun was hung up"; return !WeaponChecker.MountAllowedHQ(DoorGuns.Mirror(d.Set, asked) ?? asked, a.NetworkHQ) ? "NO GUN THERE: this side may not use it in this mission" : "NO GUN THERE, though one was asked for";
            }
            var bad = new List<string>(); WeaponMount hangs = h.mount.WeaponMount, due = DoorGuns.Mirror(d.Set, asked) ?? asked; if (hangs != due) bad.Add("it should be " + Name(due));
            if (!g.activeInHierarchy) bad.Add("switched off"); if (g.transform.localPosition.magnitude > 0.1f) bad.Add($"stands {g.transform.localPosition.magnitude:0.0} m from its place");
            Gun[] guns = g.GetComponentsInChildren<Gun>(true); if (guns.Length == 0) bad.Add("no gun in it, only its looks"); else if (!guns.Any(x => x.gameObject.activeInHierarchy)) bad.Add("the gun is switched off");      // not by enabled: the game turns that off on every gun that is not firing
            if (d.Shapes == null || d.Shapes.Count == 0) { bad.Add("IT CANNOT BE SEEN: it has no shapes"); return string.Join("; ", bad); }
            var hidden = new List<(string Name, string Why)>(); built.TryGetValue(Name(hangs), out Shape[] all); bool known = all != null && all.Length == d.Shapes.Count;
            for (int k = 0; k < d.Shapes.Count; k++) { Renderer r = d.Shapes[k]; string why = r == null ? "gone" : Why(r, null); if (why == Put) d.Away++; else if (why != null) hidden.Add((r != null ? r.name : known ? all[k].Name : "a shape", why)); }
            if (hidden.Count > 0) bad.Add((hidden.Count + d.Away >= d.Shapes.Count ? $"IT CANNOT BE SEEN: all {hidden.Count} shapes hidden" : $"{hidden.Count} of {d.Shapes.Count} shapes hidden") + $": {Short(hidden)}"); return string.Join("; ", bad);
        }
        private const string Off = "the part of the helicopter it hangs on has come off";

        /// <summary>Those with the same reason together.</summary>
        private static string Short(List<(string Name, string Why)> hidden) => string.Join("; ", hidden.GroupBy(h => h.Why).Select(g => $"{g.Key}: {string.Join(", ", g.Take(8).Select(h => h.Name))}{(g.Count() > 8 ? $" and {g.Count() - 8} more" : "")}"));

        private static string Line(Aircraft a, Door d)
        {
            HardpointSet[] sets = a.weaponManager.hardpointSets; int i = Array.IndexOf(sets, d.Set); WeaponMount asked = i >= 0 ? Asked(a, i) : null; d.Fault = Fault(a, d);
            if (asked == null && d.Gun == null && d.Fault.Length == 0) return d.Set.name + ": none chosen"; string s = $"{d.Set.name}: asked for {Name(asked)}";
            if (d.Gun != null) { Gun g = d.Gun.GetComponentInChildren<Gun>(true); s += $", hangs {Name(d.Set.hardpoints[0].mount.WeaponMount)}, {(d.Gun.activeInHierarchy ? "on" : "off")}, {(g != null ? g.GetAmmoTotal() : 0)} rounds, {d.Shapes.Count(r => r != null && Why(r, null) == null)} of {d.Shapes.Count} shapes drawn{(d.Away > 0 ? $", {d.Away} put away by choice" : "")}"; }
            return s;
        }

        // --- when

        private static void Hung(Aircraft a)
        {
            if (broken || a == null || !Heli.Is(a)) return; watches.RemoveAll(w => w.Craft == null || w.Craft == a); watches.Add(new Watch { Craft = a, Since = Time.unscaledTime, Emptied = emptied.ToArray() }); next = 0f;
        }

        /// <summary>From the plugin's Update.</summary>
        internal static void Step()
        {
            if (watches.Count == 0 || broken || Time.unscaledTime < next) return; next = Time.unscaledTime + 1f;
            try { for (int i = watches.Count - 1; i >= 0; i--) if (!Look(watches[i])) watches.RemoveAt(i); } catch (Exception e) { Fail(e); }
        }
        private static void Fail(Exception e) { if (!broken) Heli.Log.LogWarning($"{Heli.Key}: the door gun log has failed and stops: {e}"); broken = true; watches.Clear(); }

        private static bool Look(Watch w)
        {
            Aircraft a = w.Craft; if (a == null || a.disabled || a.weaponManager == null) return false;
            if (w.Who == null)
            {
                if (!a.networked) w.Who = "in the menu"; else if (GameManager.GetLocalAircraft(out Aircraft own) && own == a) w.Who = "player's own"; else return Time.unscaledTime - w.Since < Wait;      // the game may say a little later whose it is
                w.Doors = Doors(a); foreach (Door d in w.Doors) d.Emptied = w.Emptied.Contains(d.Set); w.Later = Time.unscaledTime + Settle; string[] lines = w.Doors.Select(d => Line(a, d)).ToArray(); string all = string.Join("\n", lines) + string.Join("\n", w.Doors.Select(d => d.Fault));
                if (a.networked) menu = null; else if (all == menu) { w.Told = true; return true; } else menu = all;      // the menu hangs everything up again at every click
                if (lines.Length == 0) Heli.Log.LogWarning($"{Heli.Key} ({w.Who}): this helicopter has no places for door guns.");
                for (int i = 0; i < lines.Length; i++) Say(w, lines[i] + (w.Doors[i].Fault.Length > 0 ? " <- " + w.Doors[i].Fault : ""), w.Doors[i].Fault.Length > 0); return true;
            }
            bool changed = false;
            foreach (Door d in w.Doors) { if (d.Set.hardpoints.Count > 0 && d.Set.hardpoints[0].GetSpawnedPrefab() is GameObject g && g != null && g != d.Gun) Read(d); string f = Fault(a, d); if (f == d.Fault) continue; changed = true; d.Fault = f; Say(w, $"{d.Set.name} changed {Time.unscaledTime - w.Since:0} s after it was hung up: {(f.Length == 0 ? "all there again" : f)}", f.Length > 0 && f != Off); }
            if (!w.Told && Time.unscaledTime >= w.Later) { w.Told = true; if (!changed && a.networked) Say(w, string.Join(" | ", w.Doors.Select(d => $"{d.Set.name}: {(d.Fault.Length > 0 ? "still at fault" : d.Gun == null ? "none" : "still there and seen")}")) + $", {Settle:0} s later", false); }
            return w.Lines < Most;
        }

        private static void Say(Watch w, string what, bool warn)
        {
            string s = $"{Heli.Key} guns ({w.Who}): {what}{(++w.Lines == Most ? ". Nothing more is written about this one" : "")}"; if (!warn) { Heli.Log.LogInfo(s); return; }
            Heli.Log.LogWarning(s); if (others) return; others = true; string[] who = Others(); Heli.Log.LogWarning($"{Heli.Key} guns: other mods that take part when weapons are hung up: {(who.Length > 0 ? string.Join(", ", who) : "none")}");
        }
        private static string[] Others()
        {
            var ours = Harmony.GetPatchInfo(AccessTools.Method(typeof(WeaponManager), nameof(WeaponManager.SpawnWeapons)))?.Finalizers.Where(p => p.PatchMethod.DeclaringType == typeof(GunLog)).Select(p => p.owner).ToArray() ?? new string[0];
            return new[] { AccessTools.Method(typeof(WeaponManager), nameof(WeaponManager.SpawnWeapons)), AccessTools.Method(typeof(WeaponManager), nameof(WeaponManager.LoadHardpointSet)), AccessTools.Method(typeof(HardpointSet), nameof(HardpointSet.SpawnMounts)), AccessTools.Method(typeof(Hardpoint), nameof(Hardpoint.SpawnMount)) }
                .Select(m => m != null ? Harmony.GetPatchInfo(m) : null).Where(p => p != null).SelectMany(p => p.Owners).Distinct().Except(ours).OrderBy(x => x).ToArray();
        }

        // --- the game's side. Finalizers that return nothing: an error goes on as it would have

        private static Exception last; private static readonly List<HardpointSet> emptied = new List<HardpointSet>();

        [HarmonyPatch(typeof(WeaponManager), nameof(WeaponManager.LoadHardpointSet)), HarmonyFinalizer]
        private static void Hanging(WeaponManager __instance, HardpointSet hardpointSet, Loadout.Mount mount, Exception __exception)
        {
            if (broken || __instance == null || !Heli.Is(__instance.aircraft)) return; last = __exception;
            try
            {
                HardpointSet[] sets = __instance.hardpointSets; int i = Array.IndexOf(sets, hardpointSet);
                if (__exception == null) { if (mount.WeaponMount == null && IsDoor(hardpointSet) && i >= 0 && Asked(__instance.aircraft, i) != null) emptied.Add(hardpointSet); return; }      // we never do that to a door gun
                string after = string.Join(", ", sets.Skip(i + 1).Select(s => s.name));
                Heli.Log.LogWarning($"{Heli.Key} guns: {hardpointSet?.name} failed while {Name(mount.WeaponMount)} was hung up; the game now leaves out all after it ({(after.Length > 0 ? after : "none")}): {Brief(__exception)}");
            }
            catch (Exception e) { Fail(e); }
        }

        [HarmonyPatch(typeof(WeaponManager), nameof(WeaponManager.SpawnWeapons)), HarmonyFinalizer]
        private static void HungUp(WeaponManager __instance, Exception __exception)
        {
            if (broken || __instance == null || !Heli.Is(__instance.aircraft)) { last = null; return; }
            try { if (__exception != null && !ReferenceEquals(__exception, last)) Heli.Log.LogWarning($"{Heli.Key} guns: hanging up the weapons failed: {Brief(__exception)}"); last = null; Hung(__instance.aircraft); } catch (Exception e) { Fail(e); } emptied.Clear();
        }
        private static string Brief(Exception e) => $"{e.GetType().Name}: {e.Message} {string.Join(" < ", (e.StackTrace ?? "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).Take(5))}";

        /// <summary>Handed back to the base: taken off on purpose.</summary>
        [HarmonyPatch(typeof(WeaponManager), nameof(WeaponManager.ReturnWeapons)), HarmonyPrefix]
        private static void Returned(WeaponManager __instance) => watches.RemoveAll(w => w.Craft == null || w.Craft == __instance.aircraft);
    }
}
