using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx; using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace HeliKit
{
    /// <summary>Where another mod's soldiers sit and leave, on the model; set by the helicopter.</summary>
    internal static class GuestSettings
    {
        /// <summary>Hips on the floor plan and the way he faces, degrees: first the rows a single squad of ours takes, then the others.</summary>
        internal static (float x, float z, float yaw)[] Seats = Array.Empty<(float, float, float)>();
        internal static int Row = 8;                     // so many seats are in the first rows
        internal static float Floor, DoorX, DoorZ;       // the sill's edge, right side
        internal static Vector3 RopeEye;                 // where a rope hangs, right side; ropes are this far apart fore and aft: RopeApart * side
        internal static float RopeApart;
        internal static string[] SeatPieces = Array.Empty<string>(), Away = Array.Empty<string>();      // for the first rows and the second; what makes room for each
        internal static string Front, Rear;              // the places of our own squads
    }

    /// <summary>
    /// NOInfantry's squads as passengers ("Infantry Cargo" in its loadout page). That mod knows a fixed list of carriers. It has a way for small helicopters without a rear ramp, eight men who crouch and go out by the side; ours is told to be one of those, with our own seats, doors and rope places.
    /// Everything is looked up by name and nothing of that mod is needed to build or to run; if one name is missing, nothing at all is changed and the squads simply stay away, as before.
    /// Our own soldiers stay as they are: one squad of ours leaves half the seats, two, or a door team, leave none.
    /// </summary>
    internal static class OtherSquads
    {
        private const string Mod = "leo.no.infantry", Space = "NOInfantry.Squads.";
        private enum Bay { None = 0, Unknown = 4, Port = 8, Starboard = 16 }      // that mod's marks for what is taken

        internal static bool On { get; private set; }
        private static bool tried; private static float next; private static Assembly from; private static Harmony harmony;
        private static object layout; private static Type bays; private static bool roping;
        private static FieldInfo figure, cabins, ready, known, doorOffset, members, cables; private static PropertyInfo mounts, offset; private static MethodInfo extend, extra, bikes; private static Func<Aircraft, int> used; private static Func<Aircraft, int, bool> onRope;

        private static bool Ours(AircraftDefinition d) => On && d != null && d.jsonKey == Heli.Key;
        internal static bool Ours(Aircraft a) => a != null && Ours(a.definition);
        internal static bool Guest(HardpointSet s) => On && s?.name != null && s.name.StartsWith("Infantry Cargo ", StringComparison.Ordinal);

        // --- getting in
        /// <summary>Called now and then: that mod makes its squads some time after the game's lists are there.</summary>
        internal static void Tick(string id)
        {
            if (tried && !On || Time.unscaledTime < next) return; next = Time.unscaledTime + 1f;
            if (!tried)
            {
                if (!Chainloader.PluginInfos.TryGetValue(Mod, out PluginInfo mod)) { tried = true; return; }
                if (mod.Instance == null) return; tried = true;
                try { from = mod.Instance.GetType().Assembly; Hook(id); On = true; Heli.Log.LogInfo($"{Heli.Key}: NOInfantry {mod.Metadata.Version} is here, its squads can ride along."); }
                catch (Exception e) { harmony?.UnpatchSelf(); harmony = null; Heli.Log.LogWarning($"{Heli.Key}: this version of NOInfantry is not one its squads can ride along with ({e.Message}). All else works as usual."); return; }
            }
            try { Extend(); } catch (Exception e) { Heli.Log.LogWarning($"{Heli.Key}: no room could be made for NOInfantry's squads: {e.InnerException ?? e}"); Abandon(); tried = true; }
        }

        internal static void Abandon()
        {
            foreach (GuestCabin g in UnityEngine.Object.FindObjectsByType<GuestCabin>(FindObjectsSortMode.None)) { g.Leave(); UnityEngine.Object.Destroy(g); }      // or that helicopter's doors would stay open for good
            try { if (On) Forget(); } catch (Exception) { }
            harmony?.UnpatchSelf(); harmony = null; On = false; tried = false;
        }
        /// <summary>That mod keeps each type's cabin for good, also over a reload of ours, whose new seats it would then never ask for.</summary>
        private static void Forget() { var kept = (IDictionary)cabins.GetValue(null); foreach (object d in kept.Keys.Cast<object>().ToArray()) if (d is AircraftDefinition a && a.jsonKey == Heli.Key) kept.Remove(d); }

        /// <summary>Its loadout places, at the end of ours, so that no place of ours changes its number.</summary>
        private static void Extend()
        {
            if (!(bool)ready.GetValue(null) || Encyclopedia.i == null || !Registry.Registered) return;
            AircraftDefinition d = Encyclopedia.i.aircraft.FirstOrDefault(x => Ours(x)); Aircraft a = d == null || d.unitPrefab == null ? null : d.unitPrefab.GetComponent<Aircraft>(); if (a == null || a.weaponManager.hardpointSets.Any(Guest)) return;
            Hardpoint seed = a.weaponManager.hardpointSets.FirstOrDefault(s => s.name == GuestSettings.Front)?.hardpoints.FirstOrDefault(h => h?.part != null && h.transform != null); if (seed == null) return;
            WeaponMount[] all = ((IEnumerable)mounts.GetValue(null)).Cast<WeaponMount>().Where(m => m != null && Rides(m)).ToArray(); if (all.Length == 0) return;
            if ((bool)extend.Invoke(null, new object[] { d, seed, all, GuestSettings.Seats.Length / 2 })) { object set = known.GetValue(null); set.GetType().GetMethod("Add").Invoke(set, new object[] { d }); }
        }
        private static bool Rides(WeaponMount m)
        {
            UnitDefinition u = m.prefab != null && m.prefab.TryGetComponent(out MountedUnit c) ? c.definition : null; Component squad = u == null || u.unitPrefab == null ? null : u.unitPrefab.GetComponent(squadType);
            return squad != null && Fits(spec.GetValue(squad));
        }
        private static Type squadType; private static PropertyInfo spec;
        private static bool Fits(object team) => team != null && !(bool)bikes.Invoke(null, new[] { team }) && ((Array)members.GetValue(team)).Length <= GuestSettings.Seats.Length;

        // --- the names
        private static Type T(string name) => from.GetType(Space + name) ?? throw new Exception("no " + name);
        private static MethodInfo M(Type t, string name, params Type[] args) => t.GetMethod(name, AccessTools.all, null, args, null) ?? throw new Exception($"no {t.Name}.{name}");
        private static FieldInfo F(Type t, string name) => t.GetField(name, AccessTools.all) ?? throw new Exception($"no {t.Name}.{name}");
        private static PropertyInfo P(Type t, string name) => t.GetProperty(name, AccessTools.all) ?? throw new Exception($"no {t.Name}.{name}");

        /// <summary>For the test: which methods were found and taken.</summary>
        internal static int Hooked { get; private set; }

        internal static void Hook(string id, Assembly mod) { from = mod; Hook(id); On = true; }
        private static void Hook(string id)
        {
            Type craft = typeof(Aircraft), def = typeof(AircraftDefinition), flag = typeof(bool), whole = typeof(int), v3 = typeof(Vector3);
            Type small = T("CompactAirTransport"), cabin = T("Cabin"), lay = T("Cabin+Layout"), team = T("TeamSpec"), occupancy = T("CargoBayOccupancy"), doors = T("IbisDoors"), route = T("DoorRouting"), op = T("DoorOperation"), rope = T("FastRope"), pair = T("PhysicalRopePair"), options = T("NativeInfantryCargoOptions"), catalog = T("Catalog"), config = T("CargoConfiguration"), policy = T("TransportPolicy"), session = T("TransportSession"), panel = T("InfantryCargoPanel");
            bays = T("CargoBayOccupancy+Bays"); squadType = T("Squad"); spec = P(squadType, "Spec");
            foreach (Bay b in Enum.GetValues(typeof(Bay))) if (Enum.GetName(bays, (int)b) != b.ToString()) throw new Exception("other bays");
            ready = F(catalog, "Ready"); mounts = P(catalog, "InfantryMounts"); known = F(small, "registered"); members = F(team, "Members"); bikes = M(T("Motorbikes"), "Is", team); offset = P(policy, "FastRopeDoorOffset"); cables = F(pair, "Cables");
            extend = M(config, "Extend", def, typeof(Hardpoint), typeof(IReadOnlyList<WeaponMount>), whole); used = (Func<Aircraft, int>)M(T("Transport"), "SeatsUsed", craft).CreateDelegate(typeof(Func<Aircraft, int>)); onRope = (Func<Aircraft, int, bool>)M(T("PhysicalRopes"), "UsesSide", craft, whole).CreateDelegate(typeof(Func<Aircraft, int, bool>));
            cabins = F(cabin, "layouts"); Forget(); Room(lay);

            var todo = new List<(MethodInfo of, string before, string after, string last)>();
            void On_(MethodInfo of, string before = null, string after = null, string last = null) => todo.Add((of, before, after, last));
            On_(M(small, "Is", def), after: nameof(Is)); On_(M(T("CompactBench"), "Attach", craft), before: nameof(NotOurCabin)); On_(M(small, "Layout", craft), before: nameof(Layout));
            Type stoop = T("CompactPassage"), one = typeof(float); figure = F(stoop, "model"); On_(M(stoop, "Fit", flag, one, one, one, v3, one), before: nameof(Doorway)); On_(M(T("WeaponAimPose"), "Carry", typeof(string), one, one), before: nameof(Carries)); On_(M(small, "Usable", craft, team), before: nameof(Usable)); On_(M(small, "Occupied", craft, typeof(HardpointSet), typeof(WeaponMount)), before: nameof(Occupied));
            On_(M(small, "Sides", craft, bays), before: nameof(Sides)); On_(M(small, "Passage", craft, v3, v3, flag), before: nameof(Passage)); On_(M(session, "Capacity", craft), before: nameof(Capacity)); On_(M(occupancy, "PhysicalSeat", craft, whole, bays), before: nameof(Seat));
            On_(M(lay, "Seat", whole), before: nameof(Sits)); On_(M(lay, "SeatYaw", whole), before: nameof(Faces));
            On_(M(doors, "Portal", craft, whole, v3.MakeByRefType()), before: nameof(Portal)); On_(M(doors, "Hold", craft, whole), before: nameof(Hold)); On_(M(doors, "Hold", craft), before: nameof(Hold)); On_(M(doors, "Manual", craft), before: nameof(Manual)); On_(M(doors, "SetManual", craft, flag), before: nameof(SetManual));
            On_(M(rope, "Validate", craft, typeof(string).MakeByRefType()), before: nameof(LeanBegins), after: nameof(Blocked), last: nameof(LeanEnds)); On_(M(rope, "Warn", craft), before: nameof(LeanBegins), last: nameof(LeanEnds)); On_(P(policy, "FastRopeMaxTilt").GetGetMethod(true) ?? throw new Exception("no FastRopeMaxTilt"), after: nameof(Tilt));
            On_(M(route, "Mask", craft, op), after: nameof(Mask)); On_(M(route, "Cycle", craft, op), before: nameof(Cycle));
            On_(rope.GetMethod("TryLane", AccessTools.all) ?? throw new Exception("no FastRope.TryLane"), before: nameof(LaneBegins), last: nameof(LaneEnds)); On_(M(pair, "Bind", craft, typeof(uint), typeof(int[])), after: nameof(Hung));
            On_(M(options, "PlayerLoadoutBay", typeof(WeaponSelector)), after: nameof(Keeps)); On_(M(options, "MoveLegacySelections", craft, typeof(NuclearOption.SavedMission.Loadout)), before: nameof(NotOurs));
            On_(M(occupancy, "Description", bays), after: nameof(Says)); On_(P(panel, "Aircraft").GetGetMethod(true) ?? throw new Exception("no Aircraft"), after: nameof(Shown));

            HarmonyMethod H(string name) => name == null ? null : new HarmonyMethod(typeof(OtherSquads), name);
            harmony = new Harmony(id + ".squads"); Hooked = 0; foreach (var (of, before, after, last) in todo) { harmony.Patch(of, H(before), H(after), null, H(last), null); Hooked++; }
        }

        /// <summary>Two benches as that mod counts rows; where the men really sit comes from Sits.</summary>
        private static void Room(Type lay)
        {
            layout = Activator.CreateInstance(lay, true); int rows = GuestSettings.Seats.Length / 2; float rear = GuestSettings.Seats.Min(s => s.z) - 0.1f, front = GuestSettings.Seats.Max(s => s.z) + 0.1f;
            void Set(string n, float v) => F(lay, n).SetValue(layout, v);
            Set("Floor", GuestSettings.Floor); Set("Rear", rear); Set("Front", front); Set("HalfWidth", 0.75f); Set("Pitch", (front - rear - 0.2f) / (rows - 0.5f));      // so narrow that nobody is thought to stand in the middle
        }

        // --- what it asks
        private static void Is(AircraftDefinition __0, ref bool __result) { if (!__result && Ours(__0)) __result = true; }
        private static bool Layout(Aircraft __0, ref object __result) { if (!Ours(__0)) return true; __result = layout; return false; }
        private static bool Usable(Aircraft __0, object __1, ref bool __result) { if (!Ours(__0)) return true; __result = Fits(__1); return false; }
        private static bool Capacity(Aircraft __0, ref int __result) { if (!Ours(__0)) return true; __result = GuestSettings.Seats.Length; return false; }
        private static bool Occupied(Aircraft __0, HardpointSet __1, WeaponMount __2, ref object __result)
        {
            if (!Ours(__0)) return true; Bay b = Bay.None;
            if (__2 != null && __1 != null) b = __1.name == GuestSettings.Front ? Bay.Port : __1.name == GuestSettings.Rear ? Bay.Starboard : DoorTeam.Is(__2) ? Bay.Unknown : Bay.None;
            __result = Enum.ToObject(bays, (int)b); return false;
        }
        private static bool Sides(Aircraft __0, object __1, ref int __result) { if (!Ours(__0)) return true; int b = Convert.ToInt32(__1); __result = b == 0 || b == (int)Bay.Port || b == (int)Bay.Starboard ? 6 : 0; return false; }
        /// <summary>One squad of ours sits in the first rows, whichever place it came from.</summary>
        private static bool Seat(Aircraft __0, int __1, object __2, ref int __result)
        {
            if (!Ours(__0)) return true; int b = Convert.ToInt32(__2); if (b != (int)Bay.Port && b != (int)Bay.Starboard) return true;
            if (__1 < 0 || __1 >= GuestSettings.Seats.Length - GuestSettings.Row) throw new InvalidOperationException("Infantry seat exceeds the free cabin section."); __result = GuestSettings.Row + __1; return false;
        }
        private static (float x, float z, float yaw) At(int seat) => GuestSettings.Seats[Mathf.Clamp(seat, 0, GuestSettings.Seats.Length - 1)];
        private static bool Sits(object __instance, int __0, ref Vector3 __result) { if (!ReferenceEquals(__instance, layout)) return true; var s = At(__0); __result = new Vector3(s.x, GuestSettings.Floor, s.z); return false; }
        private static bool Faces(object __instance, int __0, ref float __result) { if (!ReferenceEquals(__instance, layout)) return true; __result = At(__0).yaw; return false; }

        /// <summary>That mod bends its men deep for the low doorway of its own small helicopters, 0.44 to 0.9 m off the middle and further out, where in ours the outer seats are. Our door is as high as the cabin, so there is no doorway to bend for; under the roof they still bend.
        /// It does not say whose cabin it is, but gives the man's height and distance from the middle in it: that fits only the helicopter he is in.</summary>
        private static void Doorway(object __instance, ref float __2, float __3, float __5)
        {
            tall = false; if (__2 <= 0f || GuestCabin.All.Count == 0 || !(figure.GetValue(__instance) is Transform man) || man == null) return;
            foreach (GuestCabin c in GuestCabin.All) { Vector3 p = c.transform.InverseTransformPoint(man.position); if (Mathf.Abs(p.y - __3) > 0.002f || Mathf.Abs(Mathf.Abs(p.x) - __5) > 0.002f || Mathf.Abs(p.z) > 6f) continue; tall = true; __2 = 0f; return; }
        }
        private static bool tall;
        /// <summary>And what he carries, which comes right after: not tucked away for a doorway either.</summary>
        private static void Carries(ref float __2) { if (__2 > 0f && tall) __2 = 0f; tall = false; }

        /// <summary>Its folding benches stay out: we have seats.</summary>
        private static bool NotOurCabin(Aircraft __0) => !Ours(__0);

        // --- doors
        private static GuestCabin Cabin(Aircraft a) => a.TryGetComponent(out GuestCabin g) ? g : a.gameObject.AddComponent<GuestCabin>();
        private static bool Portal(Aircraft __0, int __1, ref Vector3 __2, ref bool __result)
        {
            if (!Ours(__0)) return true; int side = __1 >= 0 ? 1 : -1; Vector3 at = new Vector3(GuestSettings.DoorX * side, GuestSettings.Floor + 0.025f, GuestSettings.DoorZ);
            // For the way down a rope that mod goes a set distance out from here: so far in that he ends up under our bar. His hands are 1.55 m over his boots, the bar a little lower than that.
            if (roping) at = new Vector3((GuestSettings.RopeEye.x - Mathf.Max(0.75f, (float)offset.GetValue(null))) * side, GuestSettings.Floor - 0.15f, GuestSettings.RopeEye.z + GuestSettings.RopeApart * side);
            __2 = __0.transform.TransformPoint(at); __result = !__0.disabled; return false;
        }
        private static bool Hold(Aircraft __0, ref bool __result) { if (!Ours(__0)) return true; __result = Cabin(__0).Hold(); return false; }
        private static bool Manual(Aircraft __0, ref bool __result) { if (!Ours(__0)) return true; __result = Cabin(__0).Manual; return false; }
        private static bool SetManual(Aircraft __0, bool __1) { if (!Ours(__0)) return true; Cabin(__0).Manual = __1; return false; }
        private static bool Cycle(Aircraft __0, ref string __result) { if (!Ours(__0)) return true; __result = "Squads use both cabin doors of the Black Hawk."; return false; }

        // --- ropes
        private const int Ropes_ = 2;      // DoorOperation.Rope
        private static void Mask(Aircraft __0, object __1, ref int __result) { if (__result != 0 && Convert.ToInt32(__1) == Ropes_ && Ours(__0) && Bars(__0) != null) __result = 0; }
        /// <summary>What keeps its men off the ropes, or null. Our own ropes hang in the same place as theirs.</summary>
        private static string Bars(Aircraft a) => a.TryGetComponent(out StubWings w) && w.Inside ? "No ropes with a weapon on an inner pylon." : a.TryGetComponent(out HeliBody b) && b.Roped as UnityEngine.Object != null && b.Roped is IRopes r && (r.Out(1) || r.Out(-1)) ? "Drop the Black Hawk's own Fast Ropes first: both hang in the same doors." : null;

        // That mod wants the helicopter level within a few degrees (its setting). Ours hangs about 5 degrees to the left in a steady hover, as the real one does against its tail rotor, so for ours the limit is that much wider; never beyond the most its setting allows.
        private const float Hangs = 5f, Widest = 12f; private static int leaning;
        private static void LeanBegins(Aircraft __0, ref bool __state) { __state = Ours(__0); if (__state) leaning++; }
        private static void LeanEnds(bool __state) { if (__state) leaning--; }
        private static void Tilt(ref float __result) { if (leaning > 0) __result = Mathf.Max(__result, Mathf.Min(__result + Hangs, Widest)); }
        private static void Blocked(Aircraft __0, ref string __1, bool __result) { if (!__result && Ours(__0) && Bars(__0) is string why) __1 = why; }
        private static void LaneBegins() => roping = true;
        private static void LaneEnds() => roping = false;
        /// <summary>He walks to the door on the floor, not at the height the rope is reached from.</summary>
        private static bool Passage(Aircraft __0, Vector3 __2, bool __3, ref Vector3 __result)
        {
            if (!Ours(__0)) return true; __result = __2; if (__3) { Vector3 p = __0.transform.InverseTransformPoint(__2); p.y = GuestSettings.Floor + 0.025f; __result = __0.transform.TransformPoint(p); } return false;
        }
        /// <summary>Its ropes hang from our bar, and its own rail at the door goes there too, or away when our ropes, and so our bar, are aboard.</summary>
        private static void Hung(object __instance, Aircraft __0)
        {
            if (!Ours(__0)) return; bool bar = __0.weaponManager.hardpointSets.Any(s => s.name == RopeStore.Place && s.mount.WeaponMount != null); int[] portals = (int[])AccessTools.Field(__instance.GetType(), "Portals").GetValue(__instance); int i = 0;
            foreach (object c in (Array)cables.GetValue(__instance))
            {
                int side = portals[i++]; Vector3 eye = new Vector3(GuestSettings.RopeEye.x * side, GuestSettings.RopeEye.y, GuestSettings.RopeEye.z + GuestSettings.RopeApart * side); AccessTools.Field(c.GetType(), "Anchor").SetValue(c, eye);
                if (!(AccessTools.Field(c.GetType(), "Support").GetValue(c) is GameObject rail) || rail == null) continue; if (bar) { rail.SetActive(false); continue; }
                Vector3 inner = new Vector3(0.9f * side, eye.y, eye.z), way = eye - inner; rail.transform.localPosition = (inner + eye) * 0.5f; rail.transform.localRotation = Quaternion.FromToRotation(Vector3.up, way.normalized); rail.transform.localScale = new Vector3(0.045f, way.magnitude * 0.5f, 0.045f);
            }
        }

        // --- the loadout page
        /// <summary>That mod takes the game's own squads off the pages of its carriers. Ours keep their places: they are another way to go.</summary>
        private static void Keeps(WeaponSelector __0, ref bool __result) { if (__result && Ours(Traverse.Create(__0).Field("aircraft").GetValue<Aircraft>())) __result = false; }
        private static bool NotOurs(Aircraft __0) => !Ours(__0);
        private static float shown = -1f;      // when a page of ours was last asked for its aircraft
        private static void Shown(Aircraft __result) { if (Ours(__result)) shown = Time.unscaledTime; else if (__result != null) shown = -1f; }
        private static void Says(object __0, ref string __result)
        {
            if (shown < 0f || Time.unscaledTime - shown > 0.5f) return; int b = Convert.ToInt32(__0);
            if (b == (int)Bay.Port || b == (int)Bay.Starboard) __result = "One of the Black Hawk's own squads is aboard: half the seats are left."; else if (b != 0) __result = "Full: take out the Black Hawk's own squads and door team first.";
        }

        /// <summary>How many rows of seats that mod's soldiers need: 0, 1 or 2. A page's helicopter flies nowhere, so what hangs there counts too.</summary>
        internal static int Rows(Aircraft a)
        {
            if (!Ours(a)) return 0; int n = 0, own = 0;
            foreach (HardpointSet s in a.weaponManager.hardpointSets) { WeaponMount m = s.mount.WeaponMount; if (m == null) continue; if (s.name == GuestSettings.Front || s.name == GuestSettings.Rear) own++; else if (Guest(s) && m.prefab != null && m.prefab.TryGetComponent(out MountedUnit c) && c.definition?.unitPrefab != null) { Component q = c.definition.unitPrefab.GetComponent(squadType); if (q != null) n += ((Array)members.GetValue(spec.GetValue(q))).Length; } }
            if (a.persistentID.IsValid) n = Mathf.Max(n, used(a)); return n == 0 ? 0 : own > 0 || n > GuestSettings.Row ? 2 : 1;
        }
        internal static bool OnRope(Aircraft a) => On && (onRope(a, 1) || onRope(a, -1));
        /// <summary>The helicopter has just been loaded: seats for its guests.</summary>
        internal static void Loaded(Aircraft a) { if (Ours(a)) Cabin(a).Anew(); }
    }

    /// <summary>On a helicopter that has carried another mod's soldiers: its doors open for them and they find seats.</summary>
    internal sealed class GuestCabin : MonoBehaviour
    {
        private Aircraft craft; private HeliBody body; private ChoiceLook look; private float until, next; private bool open; internal bool Manual;
        internal static readonly List<GuestCabin> All = new List<GuestCabin>();
        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);
        private void Awake() { craft = GetComponent<Aircraft>(); body = GetComponent<HeliBody>(); look = GetComponent<ChoiceLook>(); }
        internal void Anew() { if (look != null) look.Guests = OtherSquads.Rows(craft); next = Time.time + 1f; }

        internal void Leave() { if (open && body != null) body.LetGo(this); open = false; }
        internal bool Hold() { until = Time.time + 0.5f; Slide(); return body == null || body.Wide(CabinDoors.Both); }
        private void Slide()
        {
            bool want = OtherSquads.On && (Manual || Time.time < until || OtherSquads.OnRope(craft)); if (want == open || body == null) return; open = want; if (want) body.KeepOpen(this, CabinDoors.Both); else body.LetGo(this);
        }
        private void LateUpdate()
        {
            if (craft == null || !OtherSquads.On) return; Slide(); if (Time.time < next || look == null) return; next = Time.time + 1f;
            int rows = OtherSquads.Rows(craft); if (rows > look.Guests) { look.Guests = rows; look.Show(); }      // the seats stay when they have left; the next loadout decides anew
        }
    }
}
