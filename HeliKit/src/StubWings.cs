using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// Shows the stub wing that belongs to the loadout, or none when nothing hangs outside, and gives the door guns the room that leaves. Runs on every copy of the helicopter, also other players' and the computer's: each has the same loadout, so each comes to the same wing.
    /// Decided only when the game hangs up a loadout. Racks fired empty stay in their places and a part shot off takes its own pieces along, so neither changes the wing.
    /// </summary>
    internal sealed class StubWings : MonoBehaviour
    {
        // Unity's own kinds, so that spawning copies them.
        public string Key; public Aircraft Craft; public int Pylons, Left, Right; public int[] Barred = Array.Empty<int>(), Cabin = Array.Empty<int>(); public bool[] OnRight; public AeroPart[] Parts;
        public Renderer[] Looks; public Collider[] Shapes; public int[] LookOf, ShapeOf;      // the wings each belongs to, as bits
        public int[] Kinds, Takes;                                                             // of each place; of each wing, 0 when the model lacks it
        public Transform[] Places; public Vector3[] At; public Quaternion[] Turn;        // for each wing all places, on their parts
        public float[] Kg, Drag, Area;                                                         // for each wing all parts: kg more than the part weighs without; drag and wing area in all
        private float[] kg, drag, area; private Collider[] all; private int loaded;                            // what the parts have of it now

        /// <summary>The wing that is on, or WingChoice.None.</summary>
        internal int Now { get; private set; } = WingChoice.None;
        internal bool Shown => Now >= 0;
        /// <summary>A weapon on an inner pylon: under it nobody can go down a rope.</summary>
        internal bool Inside => (loaded & WingChoice.Inner) != 0;
        internal int Bit => Now < 0 ? 0 : 1 << Now;

        private void Awake()
        {
            Craft.weaponManager.OnWeaponsLoaded += Look; kg = new float[Parts.Length]; drag = Parts.Select(p => p != null ? p.dragArea : 0f).ToArray(); area = Parts.Select(p => p != null ? p.WingArea : 0f).ToArray();
            foreach (Renderer r in Looks) if (r != null) r.enabled = false;
            all = GetComponentsInChildren<Collider>(true).Where(c => !c.isTrigger).ToArray();      // now: once the player flies, the parts are bodies of their own and no longer below this one
        }

        private void OnDestroy() { if (Craft != null && Craft.weaponManager != null) Craft.weaponManager.OnWeaponsLoaded -= Look; }

        /// <summary>Before the game hangs up a loadout (WingPatch): the wing it will have, and the places where that wing has them. Weapons may make bodies and joints of their own where they are hung, so afterwards would be too late.</summary>
        internal void Choose()
        {
            Loadout l = Craft.loadout; loaded = 0; if (l == null) return;
            // As the game does it: what the mission forbids is left off.
            for (int i = 0; i < Pylons && i < l.mounts.Count; i++) if (Hangs(l.mounts[i])) loaded |= Kinds[i];
            Now = WingChoice.For(loaded, Takes); if (Now < 0) return;
            for (int i = 0; i < Pylons; i++) if (Places[i] != null) Places[i].SetLocalPositionAndRotation(At[Now * Pylons + i], Turn[Now * Pylons + i]);
        }

        private bool Hangs(Loadout.Mount m) => m.MountType != MountType.Empty && WeaponChecker.MountAllowedHQ(m.WeaponMount, Craft.NetworkHQ);

        /// <summary>What the loadout has on one side. A rack fired empty counts on: it stays.</summary>
        private IEnumerable<(string[] names, int kind)> Hung(bool right)
        {
            Loadout l = Craft.loadout; if (l == null) yield break;
            for (int i = 0; i < Pylons && i < l.mounts.Count; i++) if (OnRight[i] == right && Hangs(l.mounts[i])) { WeaponMount m = l.mounts[i].WeaponMount; yield return (new[] { m.jsonKey, m.name }, Kinds[i]); }
        }

        private void Look()
        {
            Choose();      // the same again; only a helicopter whose build has been replaced in flight has no patch any more
            HardpointSet[] sets = Craft.weaponManager.hardpointSets; int bit = Bit;
            for (int i = 0; i < Looks.Length; i++) if (Looks[i] != null) Looks[i].enabled = (LookOf[i] & bit) != 0;
            // The parts stay, as the network counts them; without a wing they keep their few kilos but meet neither air nor bullets.
            for (int i = 0; i < Parts.Length; i++)
            {
                AeroPart p = Parts[i]; if (p == null) continue; int at = Now * Parts.Length + i; float k = Shown ? Kg[at] : 0f, d = Shown ? Drag[at] : 0f, a = Shown ? Area[at] : 0f;
                if (d != drag[i]) { p.ModifyDrag(d - drag[i]); drag[i] = d; } if (a != area[i]) { p.ModifyWingArea(a - area[i]); area[i] = a; } if (k != kg[i] && p.rb != null) { p.ModifyMass(k - kg[i]); kg[i] = k; }
            }
            for (int i = 0; i < Shapes.Length; i++)
            {
                Collider c = Shapes[i]; bool on = (ShapeOf[i] & bit) != 0; if (c == null || c.enabled == on) continue; c.enabled = on; if (!on || !c.gameObject.activeInHierarchy) continue;
                // The engine forgets who may touch whom when a collider is switched off, and the wings overlap the cabin.
                foreach (Collider o in all) if (o != null && c != o && o.enabled && o.gameObject.activeInHierarchy) Physics.IgnoreCollision(c, o, true);
            }
            Free(sets, Left, false); Free(sets, Right, true);
        }

        private void Free(HardpointSet[] sets, int i, bool right)
        {
            if (i < 0 || i >= sets.Length) return; GunReach? reach = Shown ? GunReach.For(Hung(right), StoresSettings.Rooms, StoresSettings.Bare, StoresSettings.Worst) : null;
            foreach (Hardpoint h in sets[i].hardpoints) { Turret t = h.GetSpawnedPrefab() != null ? h.GetSpawnedPrefab().GetComponentInChildren<Turret>() : null; if (t != null) DoorGuns.Aim(t, right, reach); }
        }

        /// <summary>For the fast ropes: the wing that is on as boxes in model space, x above 0; the seventh number is the side.</summary>
        internal double[][] Boxes() => Shown ? new double[] { -1, 1 }.SelectMany(side => StoresSettings.Wings[Now].Boxes.Select(b => new[] { b[0], b[1], b[2], b[3], b[4], b[5], side })).ToArray() : Array.Empty<double[]>();

        /// <summary>
        /// A weapon at an inner place hangs before the door, where the men on the ropes come down and where those on the sill have their legs: ropes and door team are greyed out in the menu, or taken out if they were chosen before.
        /// Entered only for them. The game's checks take out whichever of two they come to first, and that would be the weapon.
        /// </summary>
        internal static void Bar(HardpointSet place, List<string> kinds) { if (place != null) for (int i = 0; i < kinds.Count; i++) if (WingChoice.Kind(kinds[i]) == WingChoice.Inner) place.precludingHardpointSets.Add((byte)i); }

        /// <summary>The places of the squads in this build's helicopter, for the menu and the server (WingPatch.Full).</summary>
        internal static int[] Squads = Array.Empty<int>();
        /// <summary>A squad in every place there is for one: the seats fill the doorways, and nobody could go down the ropes or sit on the sills. One squad, in whichever place, takes the outer rows and is in nobody's way.</summary>
        internal static bool Full(Loadout l, int[] squads, Func<Loadout.Mount, bool> there) => l != null && squads.Length > 1 && squads.All(i => i < l.mounts.Count && there(l.mounts[i]));

        /// <summary>The same when the loadout is hung up: missions and the computer's random choice ask nobody. Says what is in the way, or null.</summary>
        internal string LeavesOff(HardpointSet set)
        {
            HardpointSet[] sets = Craft.weaponManager.hardpointSets; if (!Barred.Any(i => i >= 0 && sets[i] == set)) return null;
            if (!Online.Alone) return "nobody else in multiplayer would see it";
            return (loaded & WingChoice.Inner) != 0 ? "a weapon on an inner pylon" : Full(Craft.loadout, Cabin, Hangs) ? "two squads" : null;
        }
    }

    /// <summary>Pass this class to Harmony.PatchAll.</summary>
    internal static class WingPatch
    {
        [HarmonyPatch(typeof(WeaponManager), nameof(WeaponManager.SpawnWeapons)), HarmonyPrefix]
        private static void Choose(WeaponManager __instance) { if (__instance.aircraft != null && __instance.aircraft.TryGetComponent(out StubWings w)) w.Choose(); }

        [HarmonyPatch(typeof(WeaponManager), nameof(WeaponManager.LoadHardpointSet)), HarmonyPrefix]
        private static void LeaveOff(WeaponManager __instance, HardpointSet hardpointSet, ref Loadout.Mount mount)
        {
            if (DoorGuns.Mirror(hardpointSet, mount.WeaponMount) is WeaponMount own) mount = new Loadout.Mount(own);
            if (mount.MountType == MountType.Empty || __instance.aircraft == null || !__instance.aircraft.TryGetComponent(out StubWings w) || !(w.LeavesOff(hardpointSet) is string why)) return;
            mount = Loadout.Mount.Empty; Heli.Log.LogInfo($"{w.Key}: this loadout has {hardpointSet.name} and {why}; {hardpointSet.name} is left off.");
        }

        /// <summary>The game's own list says "with none of these"; for the ropes and the men in the doors it has to be "not with both squads". The menu greys them out by this, and the server takes them out.</summary>
        [HarmonyPatch(typeof(HardpointSet), nameof(HardpointSet.BlockedByOtherHardpoint)), HarmonyPostfix]
        private static void Full(HardpointSet __instance, Loadout loadout, ref bool __result)
        {
            if (!__result && __instance.weaponOptions != null && __instance.weaponOptions.Any(m => m != null && (m.jsonKey == Ropes.Key || DoorTeam.Is(m)))) __result = !Online.Alone || StubWings.Full(loadout, StubWings.Squads, m => m.MountType != MountType.Empty);
        }
    }
}
