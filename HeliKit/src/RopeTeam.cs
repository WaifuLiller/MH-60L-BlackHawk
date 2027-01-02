using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// All men of the player's own helicopter who can leave it by the ropes, the men on the sills and the squad on the cabin's seats: who still sits in his seat, what those outside no longer weigh, and whether the helicopter hangs still enough.
    /// RopeOrder says when somebody goes, Roper how he moves, RopeFlight has him on its rope; with the helicopter on its wheels GetOut has them walk out (Walk). Made at the first throw or the first such order; the mounts of the men are its life: with another loadout there is a new one.
    /// </summary>
    internal sealed class RopeTeam
    {
        private sealed class Seat
        {
            internal string Name, Piece, Belt; internal int Side, Order, Home, First; internal double[][] Room; internal Load Of; internal bool Inside, Gone, Left, Stays, Shut; internal RopeMan Man, Soon;      // Home, First: his own door and when he goes there; Side, Order: the same for now (Ways); Inside: in the cabin, not on the sill; Gone: has had the order for the rope; Left: his feet are off the sill; Stays: his movements failed, he keeps his seat; Shut: no way out for him beside what hangs at his door; Soon: a man of a door, made as soon as he is the next, for those before him go by who follows; he is Man once he goes
            internal bool Waits => !Gone && !Stays;
            /// <summary>He is out of his seat, but has not left the sill: the seat is still his, on the sill as in the cabin.</summary>
            internal bool Keeps => Man != null && !Man.Dead && !Left;
            internal void Forget() { if (Soon != null) Soon.Remove(); Soon = null; }
        }

        /// <summary>What some of the men hang on the helicopter with. The mount of the men in a door is only a weight. A squad's also counts for a capture while the helicopter stands on the ground, and takes off what it weighs itself when it goes: so it has to know what it has lost.</summary>
        private sealed class Load
        {
            private readonly Aircraft craft; private readonly MountedTroops troops; private readonly bool squad; private readonly float man, strength; private readonly int men; private int gone; private float taken;      // kg given off so far
            internal readonly Hardpoint Place; internal float Man => man;
            internal Load(Aircraft craft, Hardpoint place, MountedTroops troops, float man, int men) { this.craft = craft; Place = place; this.troops = troops; squad = troops != null; this.man = man; this.men = men; if (squad) strength = troops.captureStrength; }

            /// <summary>The cabin's part broken off: the game has taken away a squad with all its weight.</summary>
            private bool There => Place.part != null && (!squad || troops != null);
            internal float Share => squad && men > 0 ? strength / men : 1f;
            internal void Lighter() { if (!There) return; float was = Place.part.mass; Place.ModifyMass(-man); was -= Place.part.mass; taken += was; if (squad) { troops.mass -= was; Count(++gone); } }
            internal void Whole() { if (taken != 0f && There) { Place.ModifyMass(taken); if (squad) { troops.mass += taken; Count(0); } } taken = 0f; gone = 0; }
            private void Count(int gone) { float now = strength * (men - gone) / men, by = now - troops.captureStrength; troops.captureStrength = now; if (troops.captureActive) craft.ModifyCaptureStrength(by); troops.weaponStation?.Updated(); }
        }

        private static readonly List<RopeTeam> all = new List<RopeTeam>(); private static bool able, squad, second;
        internal static int Layer { get; private set; } internal static uint Mask { get; private set; }

        /// <summary>The moving figure's files. Without them the men only ride along, and the ropes work as they do without men.</summary>
        internal static void Prepare()
        {
            able = squad = second = false; string[] door = Dress.Whole(DoorTeamSettings.Group) ? DoorTeamSettings.Seats.Select(s => s.seat).ToArray() : new string[0], cabin = Dress.Whole("") ? SquadSettings.Seats.Select(s => s.seat).ToArray() : new string[0]; if (door.Length + cabin.Length == 0) return;
            string[] missing = new[] { "soldier.x40m", "soldier.rig", "soldier_lod1.x40m", "soldier_lod1.rig", "soldier_seats.txt" }.Where(n => !Files.Has(n)).ToArray();
            if (missing.Length > 0) { Heli.Log.LogWarning($"{Heli.Key}: no {string.Join(", ", missing)}; the men stay aboard."); return; }
            Rig near = Rig.Get("soldier"), far = Rig.Get("soldier_lod1"); if (!near.Bones.SequenceEqual(Figure.Names) || !far.Bones.SequenceEqual(Figure.Names)) throw new InvalidDataException("the soldier has other bones than his movements: " + string.Join(" ", near.Bones));
            Figure.Read(Files.Lines("soldier_seats.txt"), near.At); string[] none = door.Where(s => !Figure.Seats.ContainsKey(s)).ToArray(); if (none.Length > 0) throw new InvalidDataException("soldier_seats.txt has no " + string.Join(", ", none));
            none = cabin.Where(s => !Figure.Seats.ContainsKey(s)).ToArray(); squad = cabin.Length > 0 && none.Length == 0; if (none.Length > 0) Heli.Log.LogWarning($"{Heli.Key}: soldier_seats.txt has no {string.Join(", ", none)}; the squad stays aboard.");
            second = squad && SquadSettings.Second.Length > 0 && SquadSettings.Second.All(s => Figure.Seats.ContainsKey(s.seat));
            Renderer like = Dress.Drawn(door.Length > 0 ? DoorTeamSettings.Piece + door[0] : SquadSettings.Man + cabin[0]) ?? throw new Exception("the men are not drawn"); Layer = like.gameObject.layer; Mask = like.renderingLayerMask; able = true;
        }

        private readonly Aircraft craft; private readonly ChoiceLook look; private readonly Transform space; private readonly Seat[] seats; private readonly Load[] loads;      // seats: in the order in which they go
        internal bool Closed { get; private set; }
        internal static Squad Band => GroundMen.Band;      // whom its men keep clear of on the ground: all of the player's of one another
        internal Aircraft Craft => craft; internal Transform Space => space;

        private RopeTeam(Aircraft craft, ChoiceLook look, Transform space, Seat[] seats) { this.craft = craft; this.look = look; this.space = space; this.seats = seats; loads = seats.Select(s => s.Of).Distinct().ToArray(); all.Add(this); }

        /// <summary>The one there is of this helicopter, or a new one: the ropes and the way out on foot have the same men.</summary>
        internal static RopeTeam Of(Aircraft craft, ChoiceLook look, Transform space) { foreach (RopeTeam t in all) if (ReferenceEquals(t.craft, craft)) return t; return For(craft, look, space); }
        /// <summary>The same for the ropes: with two squads nobody goes down them.</summary>
        internal static RopeTeam Roped(Aircraft craft, ChoiceLook look, Transform space) { RopeTeam t = Of(craft, look, space); return t != null && t.Two ? null : t; }

        /// <summary>Two squads: the seats of the second one fill the doorways. They get out on foot; at the ropes they stay seated.</summary>
        internal bool Two { get; private set; }

        /// <summary>Null when nobody is aboard who could go. space: the model's, as a part of the helicopter.</summary>
        internal static RopeTeam For(Aircraft craft, ChoiceLook look, Transform space)
        {
            if (!able || look == null) return null; HardpointSet[] sets = craft.weaponManager.hardpointSets; var seats = new List<Seat>();
            void Add(IEnumerable<Seat> some) { Seat[] s = some.ToArray(); if (s.Length > 0 && s.All(x => look.Seen(x.Piece))) seats.AddRange(s); }
            foreach (string place in new[] { DoorTeamSettings.Left, DoorTeamSettings.Right })
            {
                HardpointSet set = sets.FirstOrDefault(s => s.name == place); WeaponMount m = set?.mount.WeaponMount; if (m == null || set.hardpoints.Count == 0) continue;
                int men = DoorTeamSettings.Teams.FirstOrDefault(t => DoorTeam.Key(t.id) == m.jsonKey).men, side = place == DoorTeamSettings.Right ? 1 : -1; var load = new Load(craft, set.hardpoints[0], null, DoorTeamSettings.Man, 0);
                Add(DoorTeamSettings.Seats.Where(s => s.men == men && s.side == side).Select(s => new Seat { Name = s.seat, Piece = DoorTeamSettings.Piece + s.seat, Side = side, Order = s.order, Room = s.room, Of = load }));
            }
            HardpointSet[] of = !squad ? new HardpointSet[0] : SquadSettings.Of.Select(o => sets.FirstOrDefault(s => s.name == o.place && s.mount.WeaponMount is WeaponMount w && (w.jsonKey == o.mount || w.name == o.mount) && s.hardpoints.Count > 0)).Where(s => s != null).ToArray();
            bool two = of.Length == 2 && second; if (of.Length == 1 || two) for (int i = 0; i < of.Length; i++)
            {
                var sits = i == 0 ? SquadSettings.Seats : SquadSettings.Second; int later = two && i == 0 ? SquadSettings.Second.Length : 0; Hardpoint at = of[i].hardpoints[0]; GameObject hung = at.GetSpawnedPrefab(); MountedTroops troops = hung != null ? hung.GetComponentInChildren<MountedTroops>(true) : null;
                if (troops != null) { var load = new Load(craft, at, troops, troops.info.massPerRound, sits.Length); Add(sits.Select(s => new Seat { Name = s.seat, Piece = SquadSettings.Man + s.seat, Belt = SquadSettings.Belt + s.seat, Side = s.side, Order = s.order + later, Of = load, Inside = true })); }
            }
            Seat[] all = seats.OrderBy(s => s.Order).ToArray(); foreach (Seat s in all) { s.Home = s.Side; s.First = s.Order; } foreach (int side in new[] { 1, -1 }) Turns(all, side); return seats.Count == 0 ? null : new RopeTeam(craft, look, space, all) { Two = two };
        }

        /// <summary>They come to the rope from behind it and from before it in turn: so the next can be in the door while one still sits on the sill. The cabin's rows change places where the last man of the door team sits on the side of the first.</summary>
        private static void Turns(Seat[] all, int side)
        {
            int[] of = Enumerable.Range(0, all.Length).Where(i => all[i].Side == side && all[i].Inside).ToArray(); Seat last = all.LastOrDefault(s => s.Side == side && !s.Inside); if (last == null || of.Length == 0 || Roper.Aft(last.Name, side) != Roper.Aft(all[of[0]].Name, side)) return;
            for (int i = 0; i + 1 < of.Length; i += 2) { Seat s = all[of[i]], o = all[of[i + 1]]; all[of[i]] = o; all[of[i + 1]] = s; int n = s.Order; s.Order = o.Order; o.Order = n; }
        }

        /// <summary>Which doors the men of the cabin go to. only: 0 each to his own; 1 or -1 all to that one, as the other has no rope. Those from the far side come last, the nearest to the door first, so that each finds the seats he passes empty.
        /// Not while one of them is up: he is on his way to a door, and the others follow in their turn. Asked in every picture, and does nothing while all is as it should be.</summary>
        internal void Ways(int only)
        {
            bool any = false; foreach (Seat s in seats) { if (!s.Inside) continue; if (s.Keeps) return; if (!s.Left && s.Side != (only != 0 ? only : s.Home)) any = true; }
            if (!any) return; foreach (Seat s in seats) { if (s.Inside && !s.Left) s.Side = only != 0 ? only : s.Home; s.Order = s.Side == s.Home ? s.First : 20 - s.First; }
            Array.Sort(seats, (a, b) => a.Order != b.Order ? a.Order - b.Order : b.Side - a.Side); foreach (int side in new[] { 1, -1 }) Turns(seats, side);
        }

        internal int Waiting(int side) { int n = 0; foreach (Seat s in seats) if (s.Side == side && s.Waits) n++; return n; }
        internal int Aboard => Waiting(1) + Waiting(-1);
        internal bool Missing { get { foreach (Seat s in seats) if (s.Gone) return true; return false; } }
        /// <summary>Somebody has his hands on that rope, or let go a moment ago.</summary>
        internal bool Taken(int side) { foreach (Seat s in seats) if (s.Side == side && s.Man != null && s.Man.Rides) return true; return false; }
        /// <summary>Taken, and not only by one who still reaches.</summary>
        internal bool Hangs(int side) { foreach (Seat s in seats) if (s.Side == side && s.Man != null && s.Man.Rides && s.Man.Roper.Now > Roper.Phase.Reach) return true; return false; }
        internal bool Hanging { get { foreach (Seat s in seats) if (s.Man != null && s.Man.Roper.OnRope) return true; return false; } }
        /// <summary>Everybody who is on that side's rope is so far down that the next may take it. All who went before him are asked, also those long down: so he learns of them, and kneels clear of each.</summary>
        internal bool Follow(int side)
        {
            Seat next = Next(side); if (next == null) return false; RopeMan man = next.Man ?? next.Soon ?? (next.Inside ? null : next.Soon = new RopeMan(this, next.Name, next.Side, next.Order, false)); if (man == null) return false; bool may = true;
            foreach (Seat s in seats) { if (s == next) break; if (s.Side == side && s.Man != null && !s.Man.Dead && s.Man.Roper.Now > Roper.Phase.Seated && !s.Man.Roper.Lets(man.Roper) && s.Man.Rides) may = false; } return may;
        }
        /// <summary>Somebody is down, but not yet 3 m from where the rope lies.</summary>
        internal bool Near(RopeFlight rope) { foreach (Seat s in seats) if (s.Man != null && s.Man.Roper.Now == Roper.Phase.Clear) { Vector3 d = s.Man.At - rope.Foot; if (d.x * d.x + d.z * d.z < 9f) return true; } return false; }
        private Seat Next(int side) { foreach (Seat s in seats) if (s.Side == side && s.Waits) return s; return null; }
        /// <summary>The next man of that side can take hold: he sits on the sill, or he has come to the door.</summary>
        internal bool There(int side) { Seat s = Next(side); return s != null && (!s.Inside || s.Man != null && s.Man.Roper.AtDoor); }
        /// <summary>And he sits on the sill.</summary>
        internal bool Sill(int side) { Seat s = Next(side); return s != null && !s.Inside; }
        /// <summary>How many who go before him on his side are still on the sill or on their way to it, and not about to leave it.</summary>
        internal int Ahead(RopeMan man) { int n = 0; Seat of = Of(man); if (of != null) foreach (Seat s in seats) { if (s == of) break; if (s.Side == of.Side && !Roper.Parted(Two, s.Name, of.Name, of.Side) && !s.Left && !s.Stays && !(s.Man != null && s.Man.Roper.Leaves)) n++; } return n; }

        private bool steady; private int asked = -1;
        /// <summary>Slow and level enough for men on the ropes, over ground or a deck; a little stricter to become so than to stay so.</summary>
        internal bool Steady
        {
            get
            {
                if (asked == Time.frameCount) return steady; asked = Time.frameCount; if (craft == null || craft.disabled || craft.rb == null) return steady = false;
                Vector3 v = craft.rb.linearVelocity - RopeHover.Below(craft); float k = steady ? 1f : 0.75f; return steady = v.x * v.x + v.z * v.z < 2.25f * k * k && Mathf.Abs(v.y) < 1.5f * k && craft.transform.up.y > (steady ? 0.951f : 0.970f);      // 1.5 m/s; 18 and 14 degrees
            }
        }
        /// <summary>There is a cabin for those who are up in it. In a lost helicopter or a part broken off they are in their seats again, like all who never got up: nobody walks about in a wreck, or stays in the air when it goes.</summary>
        internal bool Holds => !Closed && craft != null && !craft.disabled && space != null && space.gameObject.activeInHierarchy && loads[0].Place.part != null && !loads[0].Place.part.IsDetached();

        /// <summary>Below this place is the sea or a lake and no ground, deck or rig over it. The own helicopter does not count.</summary>
        internal static bool Water(Aircraft craft, Vector3 from)
        {
            float sea = Datum.LocalSeaY + 0.05f, length = 200f; bool low = from.y - length < sea; for (int k = 0; k < 8 && length > 0f; k++)
            {
                if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, length, RopeFlight.Hard, QueryTriggerInteraction.Ignore)) return low; if (!Shells.Own(craft, hit.collider)) return hit.point.y <= sea || hit.collider.gameObject.layer == PhysicsLayers.Water;
                float gone = hit.distance + 0.02f; from.y -= gone; length -= gone;
            }
            return false;
        }
        /// <summary>The same where that side's men would step out: they stay aboard.</summary>
        internal bool Wet(int side) => space != null && Water(craft, space.TransformPoint(new Vector3(side * 1.65f, 1f, 0f)));

        private static readonly System.Random dice = new System.Random(); private int quick = dice.Next(2);
        /// <summary>What Roper makes a man's own ways from: new for each man, even at one door and odd at the other, by chance in every drop.</summary>
        internal int Number(int side) => dice.Next(1 << 29) * 2 + (side > 0 ? quick : 1 - quick);

        /// <summary>The next man of that side takes hold of the rope.</summary>
        internal void Go(int side, RopeFlight rope)
        {
            Seat s = Next(side); if (s == null) return; s.Gone = true; if (s.Man == null) { s.Man = s.Soon ?? new RopeMan(this, s.Name, s.Side, s.Order, false); s.Soon = null; s.Man.Begin(); RopeMen.Add(s.Man); } s.Man.Go(rope);
        }
        /// <summary>Whoever only reaches for a rope sits back, or crouches in the door again.</summary>
        internal void Halt() { foreach (Seat s in seats) if (s.Man != null && s.Man.Roper.Now == Roper.Phase.Reach) s.Man.Roper.Drop(); }
        /// <summary>That side's rope is out: its men in the cabin get up. Asked in every picture; who is on his way already goes on.</summary>
        internal void Up(int side)
        {
            for (int i = 0; i < seats.Length; i++) { Seat s = seats[i]; if (s.Side != side || !s.Inside || !s.Waits) continue; if (s.Man == null) { s.Man = new RopeMan(this, s.Name, s.Side, Rank(i), true); RopeMen.Add(s.Man); } s.Man.Roper.Afoot = false; s.Man.Call(true); }
        }
        /// <summary>All who are up in the cabin go back to their seats.</summary>
        internal void Sit() { foreach (Seat s in seats) if (s.Inside && s.Man != null) s.Man.Call(false); }
        /// <summary>Stopped, they stay where they are in the cabin and hold on.</summary>
        internal void Hold(bool on) { foreach (Seat s in seats) if (s.Inside && s.Man != null) s.Man.Roper.Hold = on; }
        /// <summary>Men of the door team on this side, gone or not.</summary>
        internal int Door(int side) { int n = 0; foreach (Seat s in seats) if (s.Side == side && !s.Inside) n++; return n; }
        private int Rank(int i) { int n = 0; for (int k = 0; k < i; k++) if (seats[k].Side == seats[i].Side) n++; return n; }

        // --- out on foot (GetOut.cs)

        /// <summary>Men who have not left the sill, also those just about to: they can all still sit back.</summary>
        internal int Inside { get { int n = 0; foreach (Seat s in seats) if (!s.Left && !s.Stays) n++; return n; } }
        /// <summary>The same of the men in one door; -1 when there is no team of this helicopter yet.</summary>
        internal static int Sitting(Aircraft craft, int side) { foreach (RopeTeam t in all) if (ReferenceEquals(t.craft, craft)) return t.Sitting(side); return -1; }
        private int Sitting(int side) { int n = 0; foreach (Seat s in seats) if (s.Side == side && !s.Inside && !s.Left) n++; return n; }
        /// <summary>Somebody is between his seat or the door and the ground.</summary>
        internal bool Stepping { get { foreach (Seat s in seats) if (s.Man != null && !s.Man.Dead && s.Man.Roper.Leaving && s.Man.Roper.Now < Roper.Phase.Move) return true; return false; } }
        /// <summary>Somebody is out of his seat and not outside yet: the doors have to stay open for him.</summary>
        internal bool Stirring { get { foreach (Seat s in seats) if (s.Keeps) return true; return Stepping; } }

        /// <summary>That side's men get out on foot. Asked in every picture: those in the cabin get up, and once the door is open the next goes who has room, one in a picture.</summary>
        internal void Walk(int side, bool open, in Roper.Gap gap)
        {
            if (Wet(side)) return; if (Two && gap.SlipX > 0f && !gap.SlipAll) Behind(side); else if (!Two && Roper.RearFirst(gap)) Rows(side);
            for (int i = 0; i < seats.Length; i++) { Seat s = seats[i]; if (s.Side != side || !s.Inside || !s.Waits) continue; if (s.Man == null) { s.Man = new RopeMan(this, s.Name, s.Side, Rank(i), true); if (s.Shut = !s.Man.Roper.Fits(gap)) { s.Man.Remove(); s.Man = null; continue; } RopeMen.Add(s.Man); s.Man.Roper.Lines(gap); } s.Man.Roper.Afoot = true; s.Man.Call(true); }
            if (!open) return;
            for (int i = 0; i < seats.Length; i++) { Seat s = seats[i]; if (s.Side == side && !s.Inside && !s.Stays && !s.Left && s.Man == null) { s.Soon ??= new RopeMan(this, s.Name, s.Side, Rank(i), false); s.Soon.Sits(); } }
            for (int i = 0; i < seats.Length; i++)
            {
                Seat s = seats[i]; if (s.Side != side || s.Stays || s.Left) continue; RopeMan m = s.Man ?? s.Soon; if (m == null) continue;
                if (m.Roper.Now == Roper.Phase.Reach) { if (m.Foot) m.Roper.Exit(gap, 0f, 0f); continue; }      // stopped a moment ago: he goes on
                if (!m.Roper.CanGo || !m.Roper.Footing(gap) || !Free(i, m, gap)) continue;
                int n = 0, me = 0; foreach (Seat o in seats) if (o.Side == side) { if (o == s) me = n; n++; } var order = new string[n]; n = 0; foreach (Seat o in seats) if (o.Side == side) order[n++] = o.Name;
                Roper.Round(order, n, me, side, out float ahead, out float far); s.Gone = true; walked = true; if (s.Man == null) { s.Man = m; s.Soon = null; m.Begin(); RopeMen.Add(m); } m.Walk(gap, ahead, far); return;
            }
        }
        /// <summary>The cabin's rear row before its front one, as long as nobody is up. Such a helicopter has no ropes, so nobody needs the other order again.</summary>
        private void Rows(int side)
        {
            foreach (Seat s in seats) if (s.Side == side && s.Inside && s.Man != null) return;
            for (int i = 0; i < seats.Length; i++) for (int k = i + 1; k < seats.Length; k++) { Seat a = seats[i], b = seats[k]; if (a.Side != side || b.Side != side || !a.Inside || !b.Inside || Roper.Aft(a.Name, side) || !Roper.Aft(b.Name, side)) continue; seats[i] = b; seats[k] = a; int n = a.Order; a.Order = b.Order; b.Order = n; break; }
        }
        /// <summary>Both squads, and those before the middle rows have to go out between hull and weapons: all behind those rows go first, else each in his turn. As long as nobody is up.</summary>
        private void Behind(int side)
        {
            foreach (Seat s in seats) if (s.Side == side && s.Inside && s.Man != null) return;
            for (int i = 1; i < seats.Length; i++) for (int k = i; k > 0; k--)
            {
                Seat b = seats[k]; if (b.Side != side || !b.Inside || !Roper.Aft(b.Name, side)) break; int j = k - 1; while (j >= 0 && (seats[j].Side != side || !seats[j].Inside)) j--; if (j < 0 || Roper.Aft(seats[j].Name, side)) break;
                Seat a = seats[j]; seats[j] = b; seats[k] = a; int n = a.Order; a.Order = b.Order; b.Order = n; k = j + 1;
            }
        }
        /// <summary>Whoever goes before him, or is at the door already, is out of his way.</summary>
        private bool Free(int i, RopeMan m, in Roper.Gap gap)
        {
            for (int k = 0; k < seats.Length; k++) { Seat o = seats[k]; if (k == i || o.Side != seats[i].Side || o.Stays || o.Shut || o.Left && (o.Man == null || o.Man.Dead)) continue; RopeMan q = o.Man ?? o.Soon; if (q != null && q.Roper.Across(m.Roper, gap)) return false; if (q != null && m.Roper.Across(q.Roper, gap)) continue; if (k < i ? q == null || !q.Roper.Passed(m.Roper, gap) : q != null && q.Roper.Now >= Roper.Phase.Reach && !q.Roper.Passed(m.Roper, gap)) return false; } return true;
        }
        /// <summary>Hard things beside the door that the game's rays may not meet: a stub wing and what hangs on it, as boxes in the helicopter's frame.</summary>
        internal Bounds[] Beside = Array.Empty<Bounds>();
        internal bool Blocked(Vector3 a, Vector3 b)
        {
            if (Beside.Length == 0 || space == null) return false; a = space.InverseTransformPoint(a + Vector3.up * 1.2f); b = space.InverseTransformPoint(b + Vector3.up * 1.2f); return DoorGap.Meets(Beside, a, b);
        }

        private bool walked; private float stood; private int asks = -1; private const float Flown = 2.5f;      // walked: some have got out on foot, and it has not flown since; m over the ground
        /// <summary>The game would rearm it here: an ammunition depot, truck, container or ship of its own side is near enough and has something left. The very question the game asks for every aircraft.</summary>
        private bool Supplied => craft.NetworkHQ != null && craft.NetworkHQ.RearmMissionController.TryGetRearmer(craft, out _);
        /// <summary>New men when it has stood on the ground for a while where the game rearms (Supplied; asked once a second), but not where the last ones got out: they come once it has flown and landed again. True in the picture in which they are aboard.</summary>
        internal bool Boards(bool may)
        {
            if (asks == Time.frameCount) return false; asks = Time.frameCount; if (walked && craft.radarAlt > Flown) walked = false;
            stood = may && !walked && Missing && craft.radarAlt < 1f && craft.speed < 1f ? stood + Time.deltaTime : 0f; if (stood < 4f) return false; if (!Supplied) { stood = 3f; return false; } stood = 0f; Fill(); return true;
        }

        private Seat Of(RopeMan man) { foreach (Seat s in seats) if (s.Man == man) return s; return null; }
        /// <summary>The moving figure is drawn from this picture on, so the one in the seat is not.</summary>
        internal void Shown(RopeMan man) { Seat s = Of(man); if (s == null || Closed) return; if (look != null) look.Leaves(s.Piece, true); }
        /// <summary>His belt is undone, or closed again.</summary>
        internal void Belt(RopeMan man, bool open) { Seat s = Of(man); if (s == null || Closed) return; if (look != null) look.Leaves(s.Belt, open); }
        /// <summary>He has sat down again.</summary>
        internal void Back(RopeMan man) { Seat s = Of(man); if (s == null) return; s.Gone = s.Left = false; s.Man = null; if (Closed) return; if (look != null) { look.Leaves(s.Piece, false); if (s.Inside) look.Leaves(s.Belt, false); } }
        /// <summary>Out of the cabin and stopped before he left the sill: he is the next again.</summary>
        internal void Again(RopeMan man) { Seat s = Of(man); if (s != null) s.Gone = false; }
        /// <summary>His movements have failed. In the cabin he keeps his seat, and the others go without him.</summary>
        internal void Fails(RopeMan man) { Seat s = Of(man); if (s == null || !s.Inside || s.Left) return; Back(man); s.Stays = true; }
        /// <summary>His seat is empty: the rope no longer meets his legs.</summary>
        internal void Left(RopeMan man, RopeFlight rope) { Seat s = Of(man); if (s == null || Closed) return; s.Left = true; if (rope != null && !s.Inside) rope.Room(Room(look != null ? look.Room : Array.Empty<double[]>())); }
        /// <summary>His share of what the game gives the squad for a capture. A man of a door is no troops to the game: he counts like one of a squad.</summary>
        internal float Strength(RopeMan man) { Seat s = Of(man); return s != null ? s.Of.Share : 1f; }
        private float busy = -99f;
        /// <summary>s since somebody was on his way out of this helicopter or on its ropes.</summary>
        internal float Quiet => Time.time - busy;
        internal void Busy() { busy = Time.time; }
        /// <summary>His boots are on the ground: the helicopter no longer carries him. Once for each man (RopeMan).</summary>
        internal void Light(RopeMan man) { Seat s = Of(man); if (s != null && !Closed) s.Of.Lighter(); }

        // --- their weight where they are

        private float bears, off; private Vector3 turning, trimmed; private Vector2 pull;
        /// <summary>kNm by which the men pull it over to the right (x) and forwards (y), for the rope hover, which gives way to it.</summary>
        /// <summary>kg that hang on it more (or less, below zero) than the game counts.</summary>
        internal static float Off(Aircraft craft) { foreach (RopeTeam t in all) if (ReferenceEquals(t.craft, craft)) return t.off; return 0f; }
        internal static Vector2 Pull(Aircraft craft) { foreach (RopeTeam t in all) if (ReferenceEquals(t.craft, craft)) return t.pull; return Vector2.zero; }

        /// <summary>
        /// The game holds a man's weight in the middle of the body until his boots are down. Here is what is missing to where it is: push, the kilograms more or less than the game has, and turn, kg m about mid, both in the model's frame with down as gravity goes.
        /// He weighs at his hips in his seat and on his way to the door, then at the hook of his rope, with the pull the rope has from him: less as he drops, more as he brakes.
        /// </summary>
        internal void Burden(Vector3 mid, Vector3 down, out Vector3 push, out Vector3 turn)
        {
            push = turn = Vector3.zero; foreach (Seat s in seats)
            {
                float kg = s.Of.Man; RopeMan m = s.Man; if (m == null || !m.Placed) { if (m != null || !s.Gone && !s.Left) turn += Vector3.Cross(Figure.Seats[s.Name][0].At - mid, down) * kg; continue; } if (m.Dead) continue;
                float hung = m.Roper.Load / Roper.Man, on = kg * m.Roper.Weight; if (!m.Landed) { float hips = m.Roper.Now == Roper.Phase.Fall ? 0f : kg * (1f - hung); push += down * (hips - kg); turn += Vector3.Cross(m.Within - mid, down) * hips; }
                if (hung > 0f) { push += down * on; turn += Vector3.Cross(Hook(s.Side) - mid, down) * on; }
            }
        }
        /// <summary>Where the rope of that side hangs, in the model's frame.</summary>
        private static Vector3 Hook(int side) => new Vector3((float)RopeSettings.EyeX * side, (float)RopeSettings.EyeY, (float)(RopeSettings.EyeZ + RopeSettings.Apart * side));

        /// <summary>In every physics step. Only while somebody is about, and measured from how it was balanced before the first got up: the pilot has trimmed that out. Afterwards he trims out what those who are gone have left behind.</summary>
        internal static void Weigh() { foreach (RopeTeam t in all) t.Bear(Time.fixedDeltaTime); }
        private void Bear(float dt)
        {
            bool begins = bears <= 0f; bears = Holds && (Stirring || Hanging || Quiet < 2f) ? 1f : Mathf.Max(0f, bears - dt / 3f); if (bears <= 0f || !Holds) { bears = off = 0f; turning = Vector3.zero; pull = Vector2.zero; return; }
            var body = loads[0].Place.part.rb; if (body == null || body.isKinematic || !craft.LocalSim) { off = 0f; pull = Vector2.zero; return; }
            Vector3 down = space.InverseTransformDirection(Vector3.down); Burden(space.InverseTransformPoint(body.worldCenterOfMass), down, out Vector3 push, out Vector3 turn); if (begins) trimmed = turn; off = Vector3.Dot(push, down) * bears; turn -= trimmed; turning += (turn - turning) * Mathf.Min(dt / 0.12f, 1f);      // nobody's weight leaps from one place to another
            body.AddForce(space.TransformDirection(push) * (9.81f * bears)); body.AddTorque(space.TransformDirection(turning) * (9.81f * bears)); pull = new Vector2(-turning.z, turning.x) * (0.00981f * bears);
        }

        /// <summary>Of the boxes that stand for the men in the doors those of the ones still there.</summary>
        internal double[][] Room(double[][] men) => men.Where(b => b.Length < 7 || !seats.Any(s => !s.Inside && s.Left && Array.IndexOf(s.Room, b) >= 0)).ToArray();

        /// <summary>New men in the empty seats. Those outside stay there and have nothing more to do with this helicopter; who is still on his way back to his seat goes on.</summary>
        internal void Fill()
        {
            foreach (Load l in loads) l.Whole();
            walked = false; quick = dice.Next(2); foreach (Seat s in seats) { s.Forget(); if (s.Keeps) continue; s.Gone = s.Left = s.Stays = false; s.Man = null; if (look == null) continue; look.Leaves(s.Piece, false); if (s.Inside) look.Leaves(s.Belt, false); }
        }

        /// <summary>The mounts go, and the game takes off all they weighed when they were hung up: so that has to be back on them. From here on this team changes nothing at the helicopter; a man still on a rope finishes, and nobody is left walking in the cabin or half off the sill.</summary>
        internal void Close() { if (Closed) return; Halt(); foreach (Seat s in seats) s.Forget(); foreach (Seat s in seats) if (s.Keeps) { RopeMan m = s.Man; Back(m); m.Remove(); } foreach (Load l in loads) l.Whole(); Closed = true; all.Remove(this); }
        internal static void Unhung(Hardpoint h) { for (int i = all.Count - 1; i >= 0; i--) if (all[i].loads.Any(l => ReferenceEquals(l.Place, h))) all[i].Close(); }

        /// <summary>The mod is being reloaded: without our patch nobody would give the weight back, and nobody would move those outside.</summary>
        internal static void Abandon() { able = false; foreach (RopeTeam t in all.ToArray()) { t.Fill(); t.Close(); } RopeMen.Clear(); }
    }

    /// <summary>Pass this class to Harmony.PatchAll.</summary>
    internal static class TeamPatch
    {
        [HarmonyPatch(typeof(Hardpoint), nameof(Hardpoint.RemoveMount)), HarmonyPrefix]
        private static void Unhung(Hardpoint __instance) => RopeTeam.Unhung(__instance);
    }

    /// <summary>One man out of his seat: a root object of the scene, which the game therefore moves along with its world. All of him is worked out by Roper in world places; this gives it the world and draws the result.</summary>
    internal sealed class RopeMan : IRoperWorld
    {
        internal readonly Roper Roper; private readonly RopeTeam team; private readonly string seat; private readonly bool cabin; private RopeFlight rope; private readonly GameObject root; private Transform[] bones; private SkinnedMeshRenderer near, far;      // cabin: he has a seat inside, and no rope until he takes it in the door
        private Vector3 origin, placeAt, spot, stands; private Quaternion placeTurn = Quaternion.identity; private Rigidbody deck; private int frame = -1; private bool called, left, light, dead;
        internal readonly float Since = Time.time;
        internal bool Rides { get; private set; }      // RopeFlight moves him: from reaching for it until the next may take it
        /// <summary>His rope still hangs and moves him.</summary>
        internal bool Carried => rope != null && rope.Carries;
        internal bool Dead => dead || root == null;
        internal bool Seen => near != null && near.isVisible || far != null && far.isVisible;
        internal Vector3 At => spot;
        /// <summary>His hips in the model's frame, as of the last picture.</summary>
        internal Vector3 Within => Turn.Back(placeTurn) * (spot - placeAt);
        /// <summary>He has had a picture in which he was somewhere; before it he still sits.</summary>
        internal bool Placed { get; private set; }
        /// <summary>The helicopter no longer carries him.</summary>
        internal bool Landed => light;
        /// <summary>He goes without a rope, the helicopter on its wheels.</summary>
        internal bool Foot { get; private set; }
        /// <summary>He is drawn, and the one in his seat is not: from the first picture in which he stirs.</summary>
        internal bool Shown { get; private set; }
        /// <summary>His belt is undone.</summary>
        internal bool Open { get; private set; }
        /// <summary>A man of the cabin who has not left the sill yet.</summary>
        internal bool Aboard => cabin && Roper.Now <= Roper.Phase.Reach;

        // --- on the ground (GroundMen.cs)

        internal Aircraft Craft => team.Craft; internal PersistentID CraftId { get; private set; } internal FactionHQ Side { get; private set; } internal float Strength { get; private set; }      // with whom he came, and what he counts for in a capture
        internal PilotDismounted Pilot;      // to whom he is on his way
        /// <summary>He stands on the ground, off the rope.</summary>
        internal bool Counts => !Dead && light && Roper.Clear && Roper.Now != Roper.Phase.Fall && Roper.Now != Roper.Phase.Lying;
        /// <summary>And nobody of his helicopter is on the way down any more, for so many seconds.</summary>
        internal bool Ready(float rest) { bool yes = Counts && Roper.Now >= Roper.Phase.Guard && team.Quiet > rest; if (!yes) Works(); return yes; }
        /// <summary>When he last had something to do, his way down included.</summary>
        internal float Worked { get; private set; } = Time.time; internal void Works() => Worked = Time.time;
        private bool sent, after; private Vector3 goal; private readonly Dictionary<PilotDismounted, (int times, float at, Vector3 place)> lost = new Dictionary<PilotDismounted, (int, float, Vector3)>();      // goal: in the world without its shift; lost: pilots he could not get to: how often, when last, and where they were, without the shift
        internal bool Takes;      // he is on his way to a base that is not his side's yet, or there
        private const float Beside = 6f;      // m from the pilot when his way is at its end: as near as he gets to one on a low roof or a ledge
        /// <summary>He has come as near to this pilot as his way leads, and that is near enough to help him down. Farther off he gives him up (Send).</summary>
        internal bool With(Vector3 pilot) => after && Pilot != null && Roper.Goes == Roper.Going.Arrived && (pilot - At).sqrMagnitude <= Beside * Beside;
        /// <summary>He goes there; the same order again changes nothing.</summary>
        internal void Send(Vector3 to, float near)
        {
            // Arrived and yet not with him: he is on a roof over his head, say.
            if (after && Pilot != null && (Roper.Goes == Roper.Going.Cannot || Roper.Goes == Roper.Going.Arrived && (to - At).sqrMagnitude > Beside * Beside && (to - Datum.originPosition - goal).sqrMagnitude < 9f)) { lost.TryGetValue(Pilot, out var was); lost[Pilot] = (was.times + 1, Time.time, to - Datum.originPosition); }
            Vector3 g = to - Datum.originPosition, d = g - goal; d.y = 0f; if (sent && d.sqrMagnitude < 9f && after == (Pilot != null)) return; sent = true; goal = g; after = Pilot != null;
            RopeTeam.Band.Add(Roper); Roper.Move(to, near);
        }
        /// <summary>Nothing to do any more: on the way to a pilot who is gone he stops; to a base he goes on.</summary>
        internal void Stay() { if (!sent) return; if (after) { Roper.Halt(); sent = false; } }
        /// <summary>He may try to get to this pilot: once more a minute after he has found no way, for something may have stood in it, then only when the pilot is somewhere else; or he would go back and forth for ever.</summary>
        internal bool Can(PilotDismounted p) => !lost.TryGetValue(p, out var was) || was.times < 2 && Time.time - was.at > 60f || (p.transform.position - Datum.originPosition - was.place).sqrMagnitude > 900f;


        internal RopeMan(RopeTeam team, string seat, int side, int order, bool cabin)
        {
            this.team = team; this.seat = seat; this.cabin = cabin; origin = Datum.originPosition; Roper = new Roper(seat, side, order, team.Number(side), this, cabin ? team.Door(side) : 0);
            root = new GameObject(Heli.Key + " soldier") { layer = RopeTeam.Layer }; root.transform.SetPositionAndRotation(team.Space.position, Quaternion.identity); spot = root.transform.position;
        }
        /// <summary>He goes now: the world may have moved since he was made.</summary>
        internal void Begin() { origin = Datum.originPosition; spot = root.transform.position = team.Space.position; }

        /// <summary>He takes hold of this rope, which moves him from now on.</summary>
        internal void Go(RopeFlight rope) { this.rope = rope; Rides = true; rope.Board(this); Roper.Go(); }
        /// <summary>He goes now, on foot, to his place in the half circle (Roper.Round).</summary>
        internal void Walk(in Roper.Gap gap, float ahead, float far) { Foot = true; Roper.Exit(gap, ahead, far); }
        /// <summary>He is only asked whether he could go: where he sits now, without being drawn.</summary>
        internal void Sits() { origin = Datum.originPosition; Roper.Step(0f); }
        /// <summary>Out of his seat and to the door, or back, also with his hands already out for the rope.</summary>
        internal void Call(bool up) { if (called == up || Roper.Now > (up ? Roper.Phase.Door : Roper.Phase.Reach)) return; called = up; if (up) Roper.Up(); else Roper.SitBack(); }

        /// <summary>Made only now, so that the figures of a squad do not all come in one picture.</summary>
        private void Show()
        {
            near = Rig.Get("soldier").Show(root.transform, "figure", RopeTeam.Layer, RopeTeam.Mask, new Bounds(Vector3.zero, Vector3.one * 2.8f)); bones = near.bones;
            Rig r = Rig.Get("soldier_lod1"); var g = new GameObject("figure lod1") { layer = RopeTeam.Layer }; g.transform.SetParent(near.transform, false); far = g.AddComponent<SkinnedMeshRenderer>();
            far.bones = bones; far.sharedMesh = r.Mesh; far.sharedMaterials = r.Materials.Select(m => Dress.Paint(m)).ToArray(); far.rootBone = near.transform; far.localBounds = near.localBounds; far.updateWhenOffscreen = false; far.renderingLayerMask = RopeTeam.Mask;
            var lod = root.AddComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(0.04f, new Renderer[] { near }), new LOD(0.004f, new Renderer[] { far }) }); lod.localReferencePoint = Vector3.zero; lod.size = 1.9f; Shown = true;
        }

        /// <summary>Once a picture: by RopeFlight while he is on its rope, after the rope's points are known, otherwise by RopeMen.</summary>
        internal void Step(float dt)
        {
            if (frame == Time.frameCount || Dead) return; frame = Time.frameCount;
            try { Move(dt); } catch (Exception e) { Heli.Log.LogError($"{Heli.Key}: a soldier is taken away: {e}"); team.Fails(this); Remove(); }
        }

        private void Move(float dt)
        {
            if ((Aboard || Foot && Roper.Now <= Roper.Phase.Reach) && !team.Holds) { team.Back(this); Remove(); return; }
            Vector3 now = Datum.originPosition, by = now - origin; origin = now; if (by != Vector3.zero) { Roper.Shift(by); spot += by; placeAt += by; }
            // On a ship's deck he goes along with it; its turning is left out.
            if (deck != null && Roper.Now > Roper.Phase.Land) { by = deck.transform.TransformPoint(stands) - spot; if (by != Vector3.zero) { Roper.Shift(by); spot += by; } }
            if (dt <= 0f) return; if (light && Roper.Now == Roper.Phase.Guard) { if (!Rests(dt)) { Remove(); return; } } else { falls = looked = 0f; misses = 0; }
            // Settled and out of sight, his shadow too: nobody sees him breathe.
            if (light && Shown && !Seen && Roper.Idle) { missed += dt; if (root.transform.position != spot) root.transform.position = spot; return; }
            if (missed > 0f) { Roper.Missed(missed, dt); missed = 0f; } else Roper.Step(dt); Roper.Phase p = Roper.Now;
            // Back in his seat. One of the cabin is Seated before his belt is open and after it is closed, but moves. The still man differs from him by a few centimetres here and there, which only movement hides: so they change places as he stirs, and again in the last centimetre before he sits still.
            float off = cabin ? Off(Figure.Seats[seat]) : 0f; bool sits = cabin ? Roper.Home || Shown && !called && p == Roper.Phase.Seated && off < Stirs : p == Roper.Phase.Seated;
            if (sits) { team.Back(this); Remove(); return; }
            if (cabin && Open != p > Roper.Phase.Seated) { Open = !Open; team.Belt(this, Open); }
            // Stopped with his hands on their way to the rope he is in the door again, and without one.
            if (cabin && (Rides || Foot) && p < Roper.Phase.Reach) { Rides = Foot = false; rope = null; team.Again(this); }
            if (!left && p >= Roper.Phase.Swing) { left = true; team.Left(this, rope); }
            if (!light && p >= Roper.Phase.Land) { light = true; CraftId = team.Craft.persistentID; Side = team.Craft.NetworkHQ; Strength = team.Strength(this); team.Light(this); }
            if (p > Roper.Phase.Door && p < Roper.Phase.Guard || Roper.Leaving) team.Busy(); if (Foot && p == Roper.Phase.Move && Roper.Leaving && Roper.Band == null) RopeTeam.Band.Add(Roper); spot = Roper.Bones[0].At; Placed = true; if (deck != null) stands = deck.transform.InverseTransformPoint(spot);
            bool first = !Shown; if (first && cabin && off < Stirs) return; if (first) Show(); root.transform.position = spot; for (int i = 0; i < bones.Length; i++) bones[i].SetPositionAndRotation(Roper.Bones[i].At, Roper.Bones[i].Turn);
            if (first) team.Shown(this);
        }

        private float missed;      // s he was not worked out, out of sight
        private float looked, falls; private int misses;      // s since he last looked for the ground under him; m/s
        /// <summary>He kneels: once a second he makes sure that there still is something under him, for a roof or a ship may be shot away. Twice nothing, and he falls to whatever is below. A step or a wave of the deck is no reason: he is only moved when it is more than a metre. False: he is in the water, and gone.</summary>
        private bool Rests(float dt)
        {
            if (falls == 0f && (looked += dt) < 1f) return true; looked = 0f; Vector3 p = Roper.Spot; if (p.y < Datum.LocalSeaY - 1f) return false;
            if (!Physics.Raycast(p + Vector3.up * 0.7f, Vector3.down, out RaycastHit hit, 2000f, RopeFlight.Hard, QueryTriggerInteraction.Ignore)) return true;      // nothing at all, not even the sea: that says nothing about his roof
            float below = p.y - hit.point.y; if (falls == 0f && (below < 1f || ++misses < 2)) { if (below < 1f) misses = 0; return true; }
            deck = null; falls += 9.81f * dt; float by = Mathf.Min(Mathf.Max(0f, below), falls * dt); Roper.Shift(Vector3.down * by); spot.y -= by; if (by < below) return true;
            falls = 0f; misses = 0; deck = hit.rigidbody; return hit.point.y > Datum.LocalSeaY + 0.05f && hit.collider.gameObject.layer != PhysicsLayers.Water;
        }

        /// <summary>How far any part of him is from where it is while he sits, in the helicopter. Whoever waits for his turn breathes and moves by a few millimetres; from Stirs on he gets up.</summary>
        private const float Stirs = 0.01f; private float Off(Pose.Joint[] sat) { ((IRoperWorld)this).Place(out Vector3 at, out Quaternion turn); float most = 0f; for (int i = 0; i < sat.Length; i++) most = Mathf.Max(most, (Roper.Bones[i].At - at - turn * sat[i].At).sqrMagnitude); return Mathf.Sqrt(most); }

        /// <summary>The rope is let go or gone.</summary>
        internal void Fall() { Rides = false; Roper.Drop(); }
        /// <summary>He is off it, and the next may take it. True when RopeFlight needs him no more.</summary>
        internal bool Off() { if (Dead) Rides = false; if (Roper.Clear || Roper.Now > Roper.Phase.Clear) Rides = false; return !Rides && pushes <= 0f; }
        internal void Remove() { dead = true; GroundMen.Gone(Roper); Rides = false; if (root != null) UnityEngine.Object.Destroy(root); }

        private float pushes, pushAt; private Vector3 push, fist;
        /// <summary>His boots push the drawn rope out; when they let it go it swings back within a moment.</summary>
        internal void Push(Vector3[] p, Vector3 mid, Rope.Face floor, float link, float free, float next, float dt)
        {
            if (!Dead && Roper.BootsAt > 0f) { pushes = 1f; pushAt = Roper.BootsAt; push = Roper.Boots - mid - RopeBend.At(p, link, pushAt); fist = Roper.Fisted ? Roper.Fist - mid - RopeBend.At(p, link, Roper.Hands) : Vector3.zero; } else pushes = Mathf.Max(0f, pushes - dt / 0.25f);
            if (pushes > 0f) { float k = Mathf.SmoothStep(0f, 1f, pushes); RopeBend.Hold(p, mid, floor, link, Roper.Hands, fist * k, pushAt, push * k, free, next, Roper.Taut, Roper.Drawn); }
        }

        // --- the world, for Roper

        Vector3 IRoperWorld.Rope(float s) => rope != null ? rope.Point(s) : spot;
        float IRoperWorld.RopeFree => rope != null ? rope.Free : 0f;
        int IRoperWorld.Ahead => team.Ahead(this);
        bool IRoperWorld.Steady => team.Steady && (rope == null ? cabin || Foot : rope.Lies > 0.3f && !rope.Wet);
        void IRoperWorld.Place(out Vector3 at, out Quaternion turn) { if (team.Space != null) { placeAt = team.Space.position; placeTurn = team.Space.rotation; } at = placeAt; turn = placeTurn; }

        /// <summary>From one place on the ground to another: nothing hard in the way of a man (a kerb he can step on does not count), and not from dry land into the sea. Here the own helicopter counts too: he does not run into its wheels when it sits low.</summary>
        bool IRoperWorld.Open(Vector3 from, Vector3 to)
        {
            float sea = Datum.LocalSeaY + 0.05f; if (from.y > sea && to.y <= sea) return false; Vector3 d = to - from; float l = d.magnitude; if (l < 0.01f) return true; if (Foot && team.Blocked(from, to)) return false;
            return !Physics.CapsuleCast(from + Vector3.up * 0.95f, from + Vector3.up * 1.5f, 0.3f, d / l, l, RopeFlight.Hard, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Whatever is hard, through the own helicopter; men and ropes have nothing to hit. He stands on water as on a floor: he cannot swim yet. Only what is under him carries him along: he also asks far ahead for his way.</summary>
        bool IRoperWorld.Ground(Vector3 from, float down, out Vector3 at, out Vector3 normal)
        {
            float sea = Datum.LocalSeaY, length = down; Vector3 p = from, off = from - spot; bool under = off.x * off.x + off.z * off.z < 2.25f; at = default; normal = Vector3.up; if (under) deck = null; bool any = false; RaycastHit hit = default;
            for (int k = 0; k < 8 && length > 0f; k++)
            {
                if (!Physics.Raycast(p, Vector3.down, out hit, length, RopeFlight.Hard, QueryTriggerInteraction.Ignore)) break; if (!Shells.Own(team.Craft, hit.collider)) { any = true; break; }
                float gone = hit.distance + 0.02f; p.y -= gone; length -= gone;
            }
            if (any && hit.point.y >= sea) { at = hit.point; normal = hit.normal; if (under) deck = hit.rigidbody; return true; }
            if (from.y - down > sea) return false; at = new Vector3(from.x, sea, from.z); return true;
        }
    }

    /// <summary>All men out of their seats, also those whose helicopter is long gone. An object of the scene, like them: a mission's end takes them all.</summary>
    internal sealed class RopeMen : MonoBehaviour
    {
        private const int Most = 24; private static RopeMen host; private readonly List<RopeMan> men = new List<RopeMan>();

        private static readonly List<RopeMan> none = new List<RopeMan>(); internal static List<RopeMan> All => host != null ? host.men : none;
        internal static void Add(RopeMan man) { if (host == null) { host = new GameObject(Heli.Key + " soldiers").AddComponent<RopeMen>(); GroundMen.Forget(); } host.men.Add(man); }
        internal static void Clear() { if (host == null) return; foreach (RopeMan m in host.men) m.Remove(); host.men.Clear(); Destroy(host.gameObject); host = null; }


        private void FixedUpdate() => RopeTeam.Weigh();

        private void LateUpdate()
        {
            if (Datum.origin == null) return;
            for (int i = men.Count - 1; i >= 0; i--)
            {
                RopeMan m = men[i]; if (m.Dead) { men.RemoveAt(i); continue; }
                if (m.Rides) { if (m.Carried) continue; m.Fall(); }
                m.Step(Time.deltaTime); if (m.Dead) men.RemoveAt(i);
            }
            GroundMen.Step(men);
            // Who reaches for his rope is as good as outside: so there is room before his feet leave the sill.
            int outside = 0; foreach (RopeMan m in men) if (!m.Aboard || m.Rides) outside++; while (outside > Most && Thin()) outside--;
        }

        /// <summary>One who is out of sight and settled in his place, the oldest and farthest first, then whoever takes a base, for without him it would stop, and whoever is on his way to a pilot only when there is no other; false when there is none: ten metres count as much as a second.</summary>
        private bool Thin()
        {
            CameraStateManager cam = SceneSingleton<CameraStateManager>.i; if (cam == null) return false; Vector3 eye = cam.transform.position; RopeMan worst = null; float most = 0f;
            foreach (RopeMan m in men) { if (m.Seen || m.Rides || m.Roper.Now < Roper.Phase.Guard) continue; float w = Time.time - m.Since + (m.At - eye).magnitude * 0.1f; if (m.Pilot == null) w += m.Takes ? 1e6f : 2e6f; if (w > most) { most = w; worst = m; } }
            if (worst == null) return false; worst.Remove(); men.Remove(worst); return true;
        }
    }
}
