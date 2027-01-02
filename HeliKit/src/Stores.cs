using System;
using System.Collections.Generic;
using System.Linq;
using NuclearOption.SavedMission;
using UnityEngine;

namespace HeliKit
{
    /// <summary>What a mod hangs on its helicopter, set before Registry.Register. Weapons by the game's own names; one this game version lacks is left out with a line in the log.</summary>
    internal static class StoresSettings
    {
        internal sealed class Load { internal string Name, Outer, Inner, Front, Rear, Hook, Gun; internal float Fuel = 1f; internal bool Computer = true, Dircm, Ropes; }

        /// <summary>One sort of stub wing the model may have. Of several the first is shown that has all the places a loadout needs (WingChoice).</summary>
        internal sealed class Wing
        {
            internal string Name = "stub";                                               // also in the markers of places it has elsewhere than the others: pylon_in_NAME_L
            internal string[] Pieces = Array.Empty<string>();                            // how the names of its pieces and hit shapes on the four wing parts begin; none: all that no other wing asks for
            internal string[] Takes = { "inner", "outer" };                              // its places
            internal (string part, float kg, float drag, float area)[] Parts = Array.Empty<(string, float, float, float)>();      // part without its side; kg on top of Dress.Part, drag and wing area in place of it
            internal double[][] Boxes = Array.Empty<double[]>();                         // itself as boxes for the fast ropes, like RopeSettings.Boxes
        }

        internal static Wing[] Wings = { new Wing() };
        internal static float Bare = 90f;                                               // heading from the nose where the door guns' swing ends with a wing on and nothing hanging on that side
        internal static GunReach Worst = new GunReach(60f, 70f);                         // for a weapon that is not in Rooms
        internal static GunReach.Room[] Rooms = Array.Empty<GunReach.Room>();            // how much room each weapon leaves the gun beside it
        internal static DoorGunSettings.Cone Under = new DoorGunSettings.Cone(124f, -68f, 0f);      // which way from the gun an inner store lies; the half angle comes from Rooms
        internal static string[] Inner = Array.Empty<string>(), Outer = Array.Empty<string>(), Front = Array.Empty<string>(), Rear = Array.Empty<string>(), Hook = Array.Empty<string>();
        internal static float TroopScale = 1f, TroopFloor, TroopFront, TroopRear;      // the squads' size; floor and places of their origins (model space)
        internal static bool HookOwn;                                                   // the model has a cargo hook of its own: the game's is only seen while its line is out
        internal static float HookDrop = 0.04f;                                         // the winch's line must start clear of the belly
        internal static Load[] Loads = Array.Empty<Load>();                             // the first is what a player starts with; the computer picks any that is marked for it
    }

    /// <summary>
    /// The helicopter's weapon places in place of the base's: four pylons under the stub wings (Wings.cs), cabin, cargo hook, door guns. The base's chin turret is switched off but stays, as do its bay doors, which nothing opens any more.
    /// The order is on purpose: the first place with something in it is what the player holds at the start, so with only door guns it is the left one; with anything else both gunners work by themselves.
    /// </summary>
    internal static class Stores
    {
        internal static void Fit(Aircraft craft, AircraftDefinition basis, AircraftDefinition def, Encyclopedia e)
        {
            WeaponManager wm = craft.weaponManager; if (wm == null) throw new Exception("no weapon manager");
            foreach (HardpointSet s in wm.hardpointSets) foreach (Hardpoint h in s.hardpoints) foreach (Turret t in h.BuiltInTurrets)
            {
                // Never woken, it asks for nothing. Should the game move parts or its sight onto it, only the turret itself goes.
                if (t == null) continue;
                if (t.GetComponentInChildren<UnitPart>(true) == null && t.GetComponentInChildren<TargetDetector>(true) == null) t.gameObject.SetActive(false); else t.enabled = false;
            }

            var sets = new List<HardpointSet>(); var kinds = new List<string>();
            void Add(HardpointSet s, string kind) { if (s != null) { sets.Add(s); kinds.Add(kind); } }
            // The last number is the light on the base's weapon panel.
            Add(Pylon("pylon_out_L", "Left Outer Pylon", "Outer Pylons", false, StoresSettings.Outer, 6), "outer"); Add(Pylon("pylon_out_R", "Right Outer Pylon", "Outer Pylons", true, StoresSettings.Outer, 0), "outer");
            Add(Pylon("pylon_in_L", "Left Inner Pylon", "Inner Pylons", false, StoresSettings.Inner, 5), "inner"); Add(Pylon("pylon_in_R", "Right Inner Pylon", "Inner Pylons", true, StoresSettings.Inner, 1), "inner");
            var places = new List<(string marker, int kind)>(); foreach (var (marker, kind) in new[] { ("pylon_out_L", "outer"), ("pylon_out_R", "outer"), ("pylon_in_L", "inner"), ("pylon_in_R", "inner") }) if (sets.Any(s => s.hardpoints[0].transform.name == PylonName(marker))) places.Add((marker, WingChoice.Kind(kind)));
            AeroPart body = Dress.Get(Dress.RootName);
            Add(Troops("Cabin Front", StoresSettings.Front, StoresSettings.TroopFront, body), "front"); Add(Troops("Cabin Rear", StoresSettings.Rear, StoresSettings.TroopRear, body), "rear");
            Model.Mark hook = Dress.Mark("hook"); List<WeaponMount> hooks = Options("Cargo Hook", StoresSettings.Hook);
            if (hook != null && hooks.Count > 1) Add(Set("Cargo Hook", null, false, hooks, body, Place(body, Heli.Key + " hook", hook.At - new Vector3(0f, StoresSettings.HookDrop, 0f), Quaternion.identity), -1), "hook");
            int left = -1, right = -1;
            if (DoorGuns.Left != null && DoorGuns.Right != null) { left = sets.Count; Add(DoorGuns.Left, "gunL"); right = sets.Count; Add(DoorGuns.Right, "gunR"); }
            Add(Dircm.Place, "dircm"); Add(Ropes.Place, "ropes"); Add(DoorTeam.Left, "team"); Add(DoorTeam.Right, "team");
            foreach (var (s, doors) in new[] { (Ropes.Place, StubWings.Both), (DoorTeam.Left, 2), (DoorTeam.Right, 1) }) StubWings.Bar(s, kinds, i => sets[i].hardpoints[0].transform.name.EndsWith("_R"), doors);
            if (sets.Count == 0) throw new Exception("nothing to hang weapons on");
            if (sets.Count > Loadout.MAX_MOUNTS) throw new Exception($"{sets.Count} places, the game takes {Loadout.MAX_MOUNTS}");
            wm.hardpointSets = sets.ToArray();
            Loads(def, craft, kinds);
            // Choices the menu kept count for the old places.
            foreach (AircraftDefinition d in GameManager.aircraftCustomization.Keys.Where(d => d != null && d.jsonKey == Heli.Key).ToArray()) GameManager.aircraftCustomization.Remove(d);
            HeliKit.Wings.Fit(craft, sets, places, left, right);
        }

        // --- places

        internal static Transform Place(AeroPart part, string name, Vector3 at, Quaternion turn)
        {
            Transform t = new GameObject(name).transform; t.SetParent(part.transform, false); t.SetPositionAndRotation(Dress.World(at), turn); return t;
        }

        internal static HardpointSet Set(string name, string both, bool secondOfPair, List<WeaponMount> options, AeroPart part, Transform at, int light) => new HardpointSet
        {
            name = name, SymmetryName = both ?? "", SymmetryWithPrev = secondOfPair, precludingHardpointSets = new List<byte>(), weaponOptions = options,
            hardpoints = new List<Hardpoint>
            {
                // No doors: a weapon that wants some opened finds none and fires at once.
                new Hardpoint { transform = at, part = part, bayDoors = Array.Empty<BayDoor>(), BuiltInWeapons = Array.Empty<Weapon>(), BuiltInTurrets = Array.Empty<Turret>(), pylonOptions = Array.Empty<Hardpoint.HardpointPylon>(), HardpointIndex = light }
            }
        };

        private static string PylonName(string marker) => Heli.Key + " " + marker;
        private static HardpointSet Pylon(string marker, string name, string both, bool second, string[] weapons, int light)
        {
            Model.Mark m = Dress.Mark(marker); AeroPart part = m != null ? Dress.Get(m.Part) : null; List<WeaponMount> o = weapons.Length > 0 ? Options(name, weapons) : null;
            return part == null || o == null || o.Count < 2 ? null : Set(name, both, second, o, part, Place(part, PylonName(marker), m.At, m.Turn), light);
        }

        private static HardpointSet Troops(string name, string[] squads, float z, AeroPart body)
        {
            List<WeaponMount> o = Options(name, squads); if (o.Count < 2) return null;
            Transform t = Place(body, Heli.Key + " " + name, new Vector3(0f, StoresSettings.TroopFloor, z), Quaternion.identity); t.localScale = Vector3.one * StoresSettings.TroopScale;
            return Set(name, null, false, o, body, t, -1);
        }

        // --- weapons

        /// <summary>A mount by the name missions use, or by its file's name.</summary>
        internal static WeaponMount Find(string key, string file = null)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (Encyclopedia.WeaponLookup.TryGetValue(key, out WeaponMount m) && m != null) return m;
            return Encyclopedia.WeaponLookup.Values.FirstOrDefault(x => x != null && (x.name == key || file != null && x.name == file));
        }

        private static List<WeaponMount> Options(string place, string[] names)
        {
            var got = new List<WeaponMount> { null }; var missing = new List<string>();
            foreach (string n in names) { WeaponMount m = Find(n); if (m != null && m.prefab != null && m.info != null && m.IsAllowed(false)) got.Add(m); else missing.Add(n); }
            if (missing.Count > 0) Heli.Log.LogWarning($"{Heli.Key} {place}: this game version has no {string.Join(", ", missing)}.");
            return got;
        }

        /// <summary>A mount of our own in the game's lists: the one already there after a hot reload, or a new copy at the end, so that no other weapon's network number changes.</summary>
        internal static WeaponMount Entry(Encyclopedia e, string key, WeaponMount like)
        {
            if (!Encyclopedia.WeaponLookup.TryGetValue(key, out WeaponMount m) || m == null)
            {
                m = UnityEngine.Object.Instantiate(like); m.name = m.jsonKey = key; m.dontAutomaticallyAddToEncyclopedia = true;
                Encyclopedia.WeaponLookup[key] = m;
            }
            if (!e.weaponMounts.Contains(m)) e.weaponMounts.Add(m);
            if (!e.IndexLookup.Contains(m)) { ((INetworkDefinition)m).LookupIndex = e.IndexLookup.Count; e.IndexLookup.Add(m); }
            return m;
        }

        // --- ready-made loads

        private static void Loads(AircraftDefinition def, Aircraft craft, List<string> kinds)
        {
            Loadout Make(StoresSettings.Load l) => new Loadout(kinds.Select(k => new Loadout.Mount(Find(k switch
            {
                "outer" => l.Outer, "inner" => l.Inner, "front" => l.Front, "rear" => l.Rear, "hook" => l.Hook, "dircm" => l.Dircm ? Dircm.Key : null, "ropes" => l.Ropes && l.Inner == null ? Ropes.Key : null, "team" => null, _ => l.Gun == null ? null : DoorGuns.Name(l.Gun, false)
            }))).ToList());
            AircraftParameters a = def.aircraftParameters; if (StoresSettings.Loads.Length == 0) { a.StandardLoadouts = Array.Empty<StandardLoadout>(); a.DefaultPlayerLoadout = new Loadout(kinds.Select(_ => Loadout.Mount.Empty).ToList()); return; }
            foreach (StoresSettings.Load l in StoresSettings.Loads) if (l.Ropes && l.Inner != null) Heli.Log.LogWarning($"{Heli.Key} load \"{l.Name}\": no ropes with weapons on the inner pylons, they are left off.");
            a.DefaultPlayerLoadout = Make(StoresSettings.Loads[0]);
            a.StandardLoadouts = StoresSettings.Loads.Select(l => new StandardLoadout { Name = l.Name, loadout = Make(l), FuelRatio = l.Fuel, disabled = !l.Computer }).ToArray();
            float empty = craft.GetComponentsInChildren<AeroPart>(true).Sum(p => p.mass), fuel = craft.GetComponentsInChildren<FuelTank>(true).Sum(t => t.fuelCapacity), most = def.aircraftInfo.maxWeight;
            foreach (StandardLoadout s in a.StandardLoadouts)
            {
                float kg = empty + fuel * s.FuelRatio + s.loadout.mounts.Where(m => m.WeaponMount != null).Sum(m => m.WeaponMount.info == null ? m.WeaponMount.emptyMass : m.WeaponMount.Troops ? m.WeaponMount.emptyMass + m.WeaponMount.info.massPerRound * 8 : Mathf.Max(m.WeaponMount.mass, m.WeaponMount.emptyMass + m.WeaponMount.info.massPerRound * m.WeaponMount.ammo));
                string text = $"{Heli.Key} load \"{s.Name}\": {kg:0} kg of {most:0}."; if (kg > most) Heli.Log.LogWarning(text + " Too heavy."); else Heli.Log.LogInfo(text);
            }
        }
    }
}
