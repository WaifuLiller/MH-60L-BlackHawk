using System;
using System.Collections.Generic;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// The loadout choices for the men in the doors, each door for itself. For the game an extra with nothing but its weight, like the DIRCM: the men are pieces of the model, which Dress.Choices shows, together with open doors and the ropes in their bags.
    /// With ropes aboard they go down them, on the ropes' trigger (RopeTeam.cs). With the helicopter on its wheels they get out on foot (GetOut.cs), and with neither ropes nor a squad aboard they are a "weapon" of their own for that, so that there is something to press.
    /// </summary>
    internal static class DoorTeam
    {
        /// <summary>For Stores, which puts all places in order. Null when there are none.</summary>
        internal static HardpointSet Left, Right;
        internal static string Key(string id) => Heli.Key + "_" + id;
        internal static bool Is(WeaponMount m) => m != null && Array.Exists(DoorTeamSettings.Teams, t => m.jsonKey == Key(t.id));
        private static string HolderName => Heli.Key + " door team";

        internal static void Fit(Aircraft craft, AircraftDefinition basis, AircraftDefinition def, Encyclopedia e)
        {
            Left = Right = null; DropHolders(); RopeTeam.Prepare(); if (string.IsNullOrEmpty(DoorTeamSettings.Left) || !Dress.Whole(DoorTeamSettings.Group)) return;      // Dress has said what is missing
            var holder = new GameObject(HolderName); holder.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(holder); var options = new List<WeaponMount> { null };
            foreach (var t in DoorTeamSettings.Teams)
            {
                var prefab = new GameObject(Key(t.id)); prefab.transform.SetParent(holder.transform, false); prefab.AddComponent<DoorMen>();
                WeaponMount blank = ScriptableObject.CreateInstance<WeaponMount>(), m = Stores.Entry(e, Key(t.id), blank); UnityEngine.Object.Destroy(blank);
                m.prefab = prefab; m.info = null; m.mountName = t.name; m.description = DoorTeamSettings.Text; m.sortWeapons = false; m.GearSafety = m.GroundSafety = false;
                m.emptyMass = m.mass = DoorTeamSettings.Man * t.men; m.emptyCost = 0f; m.ammo = 0; m.drag = m.emptyDrag = 0f; m.RCS = m.emptyRCS = 0f; options.Add(m);
            }
            AeroPart body = Dress.Get(Dress.RootName) ?? throw new Exception("no root part");
            // In the middle of the cabin's part both: the game knows a part's weight, not where in it.
            Transform at = Stores.Place(body, HolderName, Vector3.zero, Quaternion.identity);
            Left = Stores.Set(DoorTeamSettings.Left, DoorTeamSettings.Both, false, options, body, at, -1); Right = Stores.Set(DoorTeamSettings.Right, DoorTeamSettings.Both, true, options, body, at, -1);
        }

        /// <summary>Takes them out of the game's lists again.</summary>
        internal static WeaponMount[] Remove(Encyclopedia e)
        {
            DropHolders(); var gone = new List<WeaponMount>();
            foreach (var t in DoorTeamSettings.Teams) if (Encyclopedia.WeaponLookup.TryGetValue(Key(t.id), out WeaponMount m) && m != null) { e.weaponMounts.Remove(m); Encyclopedia.WeaponLookup.Remove(Key(t.id)); gone.Add(m); }
            return gone.ToArray();
        }

        private static void DropHolders()
        {
            foreach (GameObject g in Resources.FindObjectsOfTypeAll<GameObject>()) if (g != null && g.name == HolderName && g.transform.parent == null) UnityEngine.Object.Destroy(g);
        }
    }
}
