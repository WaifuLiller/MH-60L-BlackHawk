using System;

namespace HeliKit
{
    /// <summary>Men sitting in the open cabin doors, legs outside. Set before Registry.Register.</summary>
    internal static class DoorTeamSettings
    {
        internal const string Group = "door team";                                       // of the Dress.Choices that show the men
        internal static string Left, Right, Both, Text;                                 // the places in the loadout menu, null: none; Both: their name while they have the same in them, which the menu then shows as one
        internal static (string id, string name, int men)[] Teams = Array.Empty<(string, string, int)>();      // for either door
        internal static float Man = 90f;                                                // kg
        internal static string Piece = "door_man_";                                     // what the men are called in the model, before the seat's name
        /// <summary>Who sits where, for leaving by the ropes (RopeTeam.cs): the seat as in soldier_seats.txt; 1 right, -1 left; 0 the first on his rope; for a team of so many men in his door; his own boxes, the very ones in Dress.Choice.Room, which go when he leaves.</summary>
        internal static (int men, string seat, int side, int order, double[][] room)[] Seats = Array.Empty<(int, string, int, int, double[][])>();
    }

    /// <summary>The squads on the cabin's seats, for leaving by the ropes and on foot (RopeTeam.cs). A second one fills the doorways: then nobody takes a rope, but both get out on foot. Without the pieces and seats named here a squad only rides along. Set before Registry.Register.</summary>
    internal static class SquadSettings
    {
        internal static string Man = "troop_man_";                                      // what the men are called in the model, before the seat's name: the still man, who goes when the moving one takes over
        internal static string Belt = "troop_belt_";                                    // and their belts, which open a moment later (Dress.Choice.With)
        internal static (string place, string mount)[] Of = Array.Empty<(string, string)>();      // where squads can hang
        /// <summary>One man each: the seat as in soldier_seats.txt; 1 right, -1 left; when he goes, among all on his rope, after the men in his door.</summary>
        internal static (string seat, int side, int order)[] Seats = Array.Empty<(string, int, int)>();
        /// <summary>The same of the second squad, whose seats fill the doorways. All of it goes before the first one.</summary>
        internal static (string seat, int side, int order)[] Second = Array.Empty<(string, int, int)>();
    }

    /// <summary>How the fast ropes are put away: "loops", "bags" or "floor".</summary>
    internal static class RopeWays
    {
        /// <summary>full: men sit in a door or in the doorways, who would sit in the heaps on the floor. Then only what hangs will do, whatever was clicked; the floor is left only to a build without the files of both others.</summary>
        internal static bool Can(string way, bool full, bool loops, bool bags) => way == "loops" ? loops : way == "bags" ? bags : !full || !loops && !bags;
        /// <summary>clicked: null when there is no such choice.</summary>
        internal static string Of(string clicked, bool full, bool loops, bool bags)
        {
            string way = clicked ?? (full ? "bags" : "floor"); if (Can(way, full, loops, bags)) return way; return bags ? "bags" : full && loops ? "loops" : "floor";
        }
    }
}
