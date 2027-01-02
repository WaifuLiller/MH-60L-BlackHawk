using System;
using System.Linq;
using HeliKit;

namespace MH60
{
    /// <summary>Who sits where in the cabin and in its doors, by loadout, and who goes down the ropes in which order. No engine in it: tools\choicetest and tools\teamtest read this very file.</summary>
    internal static class SquadNumbers
    {
        internal static void Set()
        {
            // Our own seats and men in place of the game's squads, which go on counting for weight and capture. The first squad, from either place, sits in the outer rows (R and F), a second in the middle ones (Q and P).
            // The middle rows stand where the ropes lie and under the bar pushed in. So with two squads the ropes hang in bags outside the doors (RopeNumbers).
            var squads = new[] { ("Cabin Front", "Troopsx8_UtilityHelo1_F"), ("Cabin Rear", "Troopsx8_UtilityHelo1_R") };
            Dress.Choices.Clear();
            Dress.Choices.Add(Squad(new Dress.Choice { Of = squads, Covers = true, Shows = new[] { "troop_seats_F" }, PutsAway = new[] { "cabin_gear_stow" } }, Outer));
            Dress.Choices.Add(Squad(new Dress.Choice { Of = squads, Least = 2, Fills = true, Shows = new[] { "troop_seats_R" }, PutsAway = new[] { "rope_stowed" }.Concat(Doors.SelectMany(d => d.men.Select(s => DoorTeamSettings.Piece + s).Append(d.belt))).ToArray() }, Middle));
            // Only one squad goes down the ropes: a second one sits in the doorways, and then both stay where they are. On foot both get out.
            SquadSettings.Of = squads; SquadSettings.Seats = Outer; SquadSettings.Second = Middle;
            // Men sit on the sills, none to three in each door, chosen door by door: their door open, the ropes in their bags. Not with a second squad, whose rows fill the doorways (StubWings.Full).
            DoorTeamSettings.Left = "Door Team Left"; DoorTeamSettings.Right = "Door Team Right"; DoorTeamSettings.Both = "Door Team"; DoorTeamSettings.Man = 90f;      // as the game counts a man of its squads
            DoorTeamSettings.Text = "Soldiers in the open cabin doors, up to three on each side. They slide down the Fast Ropes, or get out on foot after a landing when you fire. They take bases and rescue pilots. Not beside a weapon on the inner pylon or with two squads in the cabin.";
            // Not the names of 0.25.5, which stood for both doors at once: a mission with one of those comes up with empty doors, not with half a team.
            DoorTeamSettings.Teams = new[] { ("DOORMEN1", "Door Team, 1 man", 1), ("DOORMEN2", "Door Team, 2 men", 2), ("DOORMEN3", "Door Team, 3 men", 3) };
            DoorTeamSettings.Seats = Doors.SelectMany(d => d.men.Select((m, i) => (d.men.Length, m, d.side, i, RopeNumbers.DoorRoom[m]))).ToArray();
            // The belts across a door go when that side's rope is thrown and are back once it is let go.
            foreach (var d in Doors)
            {
                string[] men = d.men.Select(m => DoorTeamSettings.Piece + m).ToArray();
                Dress.Choices.Add(new Dress.Choice { Of = new[] { (d.side > 0 ? DoorTeamSettings.Right : DoorTeamSettings.Left, "MH60L_DOORMEN" + d.men.Length) }, Group = DoorTeamSettings.Group, Opens = d.side > 0 ? CabinDoors.Right : CabinDoors.Left, Fills = true, Room = RopeNumbers.Room(d.men), Shows = men.Append(d.belt).ToArray(), Men = men, Yields = new[] { (d.belt, d.side) } });
            }
        }

        /// <summary>Its eight men, each with his belt: worn, or undone on the seat from the moment he opens it until he is back.</summary>
        private static Dress.Choice Squad(Dress.Choice c, (string seat, int side, int order)[] men)
        {
            c.Men = men.Select(m => SquadSettings.Man + m.seat).ToArray(); c.With = men.SelectMany(m => new[] { (SquadSettings.Belt + m.seat, SquadSettings.Belt + m.seat, false), ("troop_loose_" + m.seat, SquadSettings.Belt + m.seat, true) }).ToArray();
            c.Shows = c.Shows.Concat(c.Men).Concat(c.With.Select(w => w.piece)).ToArray(); return c;
        }

        // The men in one door in the order in which they go. They come to the rope from both sides of it in turn, so that the next can reach for it while the one before swings out: of two the one behind it first; of three the middle one, who is behind it on the left and before it on the right, then the one from its other side.
        private static readonly (int side, string belt, string[] men)[] Doors =
        {
            (-1, "door_belt_L1", new[] { "LM" }), (1, "door_belt_R1", new[] { "RM" }), (-1, "door_belt_L2", new[] { "L1", "L2" }), (1, "door_belt_R2", new[] { "R1", "R2" }), (-1, "door_belt_L3", new[] { "LB", "LC", "LA" }), (1, "door_belt_R3", new[] { "RB", "RA", "RC" })
        };
        // R at the rear wall, looks ahead; F in front, looks aft; 1 far left to 4 far right. In each row the man at the door goes before the one inside, so that whoever gets up finds the seats between him and his door empty.
        private static readonly (string seat, int side, int order)[] Outer = { ("CR1", -1, 3), ("CF1", -1, 4), ("CR2", -1, 5), ("CF2", -1, 6), ("CF4", 1, 3), ("CR4", 1, 4), ("CF3", 1, 5), ("CR3", 1, 6) };
        // Q and P back to back in the middle, Q looks aft, P ahead. They are at the doors and go first: Q out behind the seats, P before them, so on each side two men can leave at once; then R follows Q and F follows P.
        private static readonly (string seat, int side, int order)[] Middle = { ("CP1", -1, 3), ("CQ1", -1, 4), ("CP2", -1, 5), ("CQ2", -1, 6), ("CQ4", 1, 3), ("CP4", 1, 4), ("CQ3", 1, 5), ("CP3", 1, 6) };
    }
}
