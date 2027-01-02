using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace HeliKit
{
    /// <summary>Is the trigger still held from the last picture, or is this a new press. In real time, or in slow motion a second press would be lost; and the picture after a pause is no new press: the game's clock has stood still meanwhile.</summary>
    internal struct Trigger
    {
        private float last, game; private int frame;
        internal bool Held => frame > 0 && (Time.frameCount - frame <= 1 || Time.unscaledTime - last < 0.15f || Time.time - game <= 2f * Time.deltaTime);
        internal void Down() { last = Time.unscaledTime; game = Time.time; frame = Time.frameCount; }
    }

    /// <summary>
    /// The way out on foot: with the player's own helicopter on its wheels the trigger that throws the ropes, or that of the squad, sends the men out through the doors, stops them and sends the rest.
    /// ExitOrder says what a press means, RopeTeam who goes when, Roper (Exit.cs) how. It sits on the helicopter from the first such press on and does nothing before.
    /// </summary>
    internal sealed class GetOut : MonoBehaviour
    {
        private const int Wheels = 2;                                       // so many have to carry it
        private Aircraft craft; private ChoiceLook look; private HeliBody body; private RopeWeapon ropes; private Transform space; private RopeTeam team; private ExitOrder order = new ExitOrder(); private readonly List<LandingGear> wheels = new List<LandingGear>();
        private bool holds; private Roper.Gap right, left; private int counted = -1;      // holds: the doors and the belts across them are kept open

        private static bool Mine(Aircraft a) => a != null && !a.disabled && a.LocalSim && GameManager.IsLocalAircraft(a) && GameManager.gameState != GameState.Multiplayer;
        private void Say(string text) { if (SceneSingleton<AircraftActionsReport>.i != null) SceneSingleton<AircraftActionsReport>.i.ReportText(text, 3f); }

        // --- the trigger
        private static Trigger trigger; private static bool ours;
        /// <summary>The game asks in every frame the trigger is held. True: this press is for the men on foot, until it is let go.</summary>
        internal static bool Takes(WeaponManager m)
        {
            Aircraft a = m.aircraft; WeaponStation s = m.currentWeaponStation; if (s == null || s.Weapons.Count == 0 || !Mine(a) || GunSeat.In(a) || !a.TryGetComponent(out HeliBody _)) return false;
            bool rope = s.Weapons[0] is RopeWeapon; if (!rope && !(s.Weapons[0] is MenWeapon) && !(s.WeaponInfo != null && s.WeaponInfo.troops)) return false;
            bool held = trigger.Held; trigger.Down(); if (held) return ours;
            if (!a.TryGetComponent(out GetOut g)) { g = a.gameObject.AddComponent<GetOut>(); g.Begin(a); } return ours = g.Press(rope);
        }

        private void Begin(Aircraft a) { craft = a; look = a.GetComponent<ChoiceLook>(); body = a.GetComponent<HeliBody>(); foreach (UnitPart p in a.partLookup) if (p != null) foreach (LandingGear g in p.GetComponentsInChildren<LandingGear>(true)) if (!wheels.Contains(g)) wheels.Add(g); }

        /// <summary>What hangs there now: a new loadout has other men and other ropes.</summary>
        private void Find()
        {
            if (team != null && team.Closed) { team = null; order = new ExitOrder(); }
            if (ropes == null) ropes = craft.weaponManager.hardpointSets.SelectMany(s => s.hardpoints).Select(h => h.GetSpawnedPrefab()).Where(g => g != null).Select(g => g.GetComponent<RopeWeapon>()).FirstOrDefault(r => r != null);
            if (space == null) space = Place(DoorTeamSettings.Left) ?? Place(RopeStore.Place); if (team == null && space != null) team = RopeTeam.Of(craft, look, space);
        }
        /// <summary>Both places are at the model's origin, whether something hangs there or not.</summary>
        private Transform Place(string name) { HardpointSet s = craft.weaponManager.hardpointSets.FirstOrDefault(x => x.name == name); return s != null && s.hardpoints.Count > 0 ? s.hardpoints[0].transform : null; }

        /// <summary>On its wheels, still and level enough, on the ground or on a deck that sails along.</summary>
        internal bool Stands { get { if (team != null ? !team.Steady : craft.speed > 1.5f || craft.transform.up.y < 0.951f) return false; int there = 0, n = 0; foreach (LandingGear g in wheels) { if (g == null || g.attachedPart == null || g.attachedPart.IsDetached()) continue; there++; if (g.WeightOnWheel(0.05f)) n++; } return there >= Wheels ? n >= Wheels : craft.radarAlt < 1f; } }      // with too few wheels left it lies on its belly

        private bool Press(bool rope)
        {
            Find(); bool stands = Stands; int inside = team != null ? team.Inside : 0;
            if (rope && !order.On)
            {
                if (ropes == null || ropes.Hanging) return false; if (inside == 0) { if (!stands || !ropes.Lies) return false; Say(ExitOrder.None); return true; }      // nobody to go: ropes would only fall at the feet of those who are out
                if (!stands) { if (!ropes.Lies || craft.radarAlt >= 1f) return false; Say("Wheels down first: men get out on foot"); return true; }      // so low nobody can slide, and the ropes would only fall into the door
            }
            if (team == null) { Say("These men stay aboard"); return true; }
            if (!order.On && stands && inside > 0 && team.Wet(1) && team.Wet(-1)) { if (rope && ropes.Flying) return false; Say(ExitOrder.Water); return true; }
            bool was = order.On; order.Press(stands, inside); if (order.Now == ExitOrder.Stage.Stopped) team.Halt(); if (order.On && !was) Opens(); Tell(); return true;
        }

        /// <summary>The doors with room for somebody to get out; with none, both as ever.</summary>
        private int Ways { get { int d = (right.High > right.Low ? CabinDoors.Right : 0) | (left.High > left.Low ? CabinDoors.Left : 0); return d != 0 ? d : CabinDoors.Both; } }

        /// <summary>The first order: what is in the way beside the doors, and the doors and belts themselves.</summary>
        private void Opens()
        {
            if (ropes != null) ropes.Aside(); var all = new List<Bounds>(); bool gunR = false, gunL = false; StubWings wings = craft.GetComponent<StubWings>();
            if (wings != null) foreach (double[] b in wings.Boxes()) { var x = new Bounds(); float s = (float)b[6]; x.SetMinMax(new Vector3(s > 0 ? (float)b[0] : -(float)b[1], (float)b[2], (float)b[4]), new Vector3(s > 0 ? (float)b[1] : -(float)b[0], (float)b[3], (float)b[5])); all.Add(x); }
            // What hangs outside: pylons and door guns, as they are drawn.
            foreach (HardpointSet set in craft.weaponManager.hardpointSets) foreach (Hardpoint h in set.hardpoints)
            {
                GameObject g = h.GetSpawnedPrefab(); if (g == null || h.transform == null || Mathf.Abs(space.InverseTransformPoint(h.transform.position).x) < 1f) continue;
                if (Outline(g, out Bounds x)) all.Add(x); if (g.GetComponentInChildren<Turret>() != null || g.GetComponentInChildren<LockedGun>() != null) { if (x.center.x > 0f) gunR = true; else gunL = true; }
            }
            team.Beside = all.ToArray(); Bounds[] whole = all.ToArray(); right = DoorGap.Free(1, team.Beside, ropes != null, team.Two, gunR); left = DoorGap.Free(-1, team.Beside, ropes != null, team.Two, gunL); DoorGap.Slip(ref right, 1, whole, team.Beside); DoorGap.Slip(ref left, -1, whole, team.Beside); holds = true; if (body != null) body.KeepOpen(this, Ways); if (look != null) { look.Walks = true; look.Show(); }
            Heli.Log.LogInfo($"{Heli.Key} on foot: {team.Inside} men get out, {craft.radarAlt:0.0} m radar height; free of the doors: right {right.Low:0.00} to {right.High:0.00}, left {left.Low:0.00} to {left.High:0.00} m; between hull and weapons: {Lane(right)} right, {Lane(left)} left.");
        }

        /// <summary>What of it is solid, as a box in model space. A bending thing such as a gun's ammunition chute goes by its bones: its own box only says when to draw it, reaches metres past it and once shut the whole door. Flames, glares and glass are nothing to walk round.</summary>
        private bool Outline(GameObject g, out Bounds x)
        {
            const float thick = 0.06f; bool any = false; var box = new Bounds(); void Has(Vector3 at) { Vector3 p = space.InverseTransformPoint(at); if (any) box.Encapsulate(p); else { box = new Bounds(p, Vector3.zero); any = true; } }
            foreach (Renderer r in g.GetComponentsInChildren<Renderer>(false))
            {
                if (!r.enabled) continue; if (r is SkinnedMeshRenderer s && s.bones.Length > 0) { foreach (Transform b in s.bones) if (b != null) { Has(b.position - Vector3.one * thick); Has(b.position + Vector3.one * thick); } continue; }
                if (!(r is MeshRenderer || r is SkinnedMeshRenderer) || r.sharedMaterial != null && r.sharedMaterial.renderQueue > 2500) continue; Bounds l = r.localBounds;
                for (int i = 0; i < 8; i++) Has(r.transform.TransformPoint(l.center + Vector3.Scale(l.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))));
            }
            x = box; return any;
        }

        private static string Lane(in Roper.Gap g) => g.SlipX <= 0f ? "nobody" : (g.SlipAll ? "all" : "those in front") + $" at {g.SlipX:0.00} m";

        private void Tell() { string t = order.Said(); if (t == null) return; if (t == ExitOrder.Room && (team.Wet(1) || team.Wet(-1))) t = ExitOrder.Water; Say(t); }

        private void Update()
        {
            if (craft == null) return; if (team != null && team.Closed) { team = null; order = new ExitOrder(); }
            if (team != null)
            {
                bool mine = Mine(craft); if (order.On)
                {
                    if (order.Step(Time.deltaTime, mine && Stands, team.Inside, team.Stepping)) { team.Hold(false); team.Halt(); team.Sit(); } Tell();
                    if (order.On)
                    {
                        bool goes = order.Now == ExitOrder.Stage.Going, open = body == null || body.Wide(Ways); team.Hold(!goes); if (goes) { team.Ways(0); if (right.High > right.Low) team.Walk(1, open, right); if (left.High > left.Low) team.Walk(-1, open, left); }
                    }
                }
                else if (mine && team.Boards(ropes == null || !ropes.Flying)) Say("New men aboard");
                Count();
            }
            if (holds && !order.On && (team == null || !team.Stirring)) Close();
        }
        private void Close() { holds = false; if (body != null) body.LetGo(this); if (look != null) { look.Walks = false; look.Show(); } }
        private static bool reloads;
        /// <summary>The helicopter is gone, and with it its team: without ropes nobody else would let go of it. When the mod is reloaded RopeTeam.Abandon does it, which also fills the seats.</summary>
        private void OnDestroy() { if (holds) Close(); if (!reloads && team != null) team.Close(); }

        /// <summary>The number beside the weapon's name goes down as they leave.</summary>
        private void Count() { int n = team.Inside; if (n == counted) return; counted = n; foreach (WeaponStation s in craft.weaponStations) if (s.Weapons.Count > 0 && s.Weapons[0] is MenWeapon) { s.AccountAmmo(); s.Updated(); } }

        /// <summary>The mod is being reloaded.</summary>
        internal static void Abandon() { reloads = true; foreach (GetOut g in FindObjectsByType<GetOut>(FindObjectsSortMode.None)) DestroyImmediate(g); ours = false; }
    }

    /// <summary>On the mount of the men in a door. When it is hung up without ropes and without a squad, nothing else could be chosen to send them out: then they are a weapon themselves.</summary>
    internal sealed class DoorMen : MonoBehaviour
    {
        private void Awake()
        {
            Aircraft craft = GetComponentInParent<Aircraft>(true); if (craft == null || craft.loadout == null) return;
            foreach (NuclearOption.SavedMission.Loadout.Mount l in craft.loadout.mounts) { WeaponMount m = l.WeaponMount; if (m != null && (m.jsonKey == Ropes.Key || SquadSettings.Of.Any(o => m.jsonKey == o.mount || m.name == o.mount))) return; }
            MenWeapon w = gameObject.AddComponent<MenWeapon>(); w.info = Info(); w.ammo = 1; w.Rearmable = false;
        }

        private static WeaponInfo info;
        private static WeaponInfo Info()
        {
            if (info == null) { info = ScriptableObject.CreateInstance<WeaponInfo>(); info.hideFlags = HideFlags.HideAndDontSave; }
            // Like the ropes: worth nothing against anything, so no computer's pilot chooses it. The picture is that of the game's squad.
            info.name = Heli.Key + "_MEN"; info.weaponName = DoorTeamSettings.Both; info.shortName = "Men"; info.description = DoorTeamSettings.Text; info.fireInterval = 0f; info.muzzleVelocity = 1f; info.useWeaponDoors = false;
            foreach (var o in SquadSettings.Of) if (info.weaponIcon == null && Encyclopedia.WeaponLookup.TryGetValue(o.mount, out WeaponMount m) && m != null && m.info != null) info.weaponIcon = m.info.weaponIcon; return info;
        }
    }

    /// <summary>What the trigger is on while only a door team is aboard; the press itself is taken before it gets here (GetOut.Takes).</summary>
    internal sealed class MenWeapon : Weapon
    {
        private Aircraft craft; private int side, men;
        public override void AttachToHardpoint(Aircraft aircraft, Hardpoint hardpoint, WeaponMount weaponMount)
        {
            base.AttachToHardpoint(aircraft, hardpoint, weaponMount); craft = aircraft; men = DoorTeamSettings.Teams.FirstOrDefault(t => DoorTeam.Key(t.id) == weaponMount.jsonKey).men; HardpointSet of = craft.weaponManager.hardpointSets.FirstOrDefault(s => s.hardpoints.Contains(hardpoint)); side = of != null && of.name == DoorTeamSettings.Right ? 1 : -1;
        }
        private int Now { get { int n = RopeTeam.Sitting(craft, side); return n >= 0 ? n : men; } }
        public override int GetAmmoLoaded() => Now;
        public override int GetAmmoTotal() => Now;
        public override int GetFullAmmo() => men;
    }

    /// <summary>Pass this class to Harmony.PatchAll.</summary>
    internal static class ExitPatch
    {
        [HarmonyPatch(typeof(WeaponManager), nameof(WeaponManager.Fire)), HarmonyPrefix]
        private static bool Trigger(WeaponManager __instance) => !GetOut.Takes(__instance);

        /// <summary>
        /// With ropes aboard their trigger sends the squad out in the air and on the ground, so the squad is no weapon to choose as well. All hang there now and the game is about to number them; the squad itself stays aboard,
        /// with its weight and what it counts for a capture. The first weapon is the one he starts with, and a chosen window gun waits for his trigger: where the squad stood before the guns the ropes do now, so both gunners go on firing by themselves. Without ropes it stays a choice, the only one that lets them out; so it does for the computer, which finds its landings by it, and with other players, where nobody leaves.
        /// </summary>
        [HarmonyPatch(typeof(WeaponManager), "OrganizeWeaponStations"), HarmonyPrefix]
        private static void OnlyRopes(WeaponManager __instance)
        {
            Aircraft a = __instance.aircraft; if (a == null || a.Player == null || GameManager.gameState == GameState.Multiplayer || !Heli.Is(a)) return;
            WeaponStation ropes = a.weaponStations.FirstOrDefault(s => s.Weapons.Any(w => w is RopeWeapon)); if (ropes == null) return;
            if (a.weaponStations.RemoveAll(s => s.WeaponInfo != null && s.WeaponInfo.troops) > 0 && DoorGuns.Of(a.weaponStations[0].WeaponInfo)?.Locked == false) { a.weaponStations.Remove(ropes); a.weaponStations.Insert(0, ropes); }
        }
    }
}
