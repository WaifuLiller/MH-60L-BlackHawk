namespace HeliKit
{
    internal static partial class CabinDoors
    {
        internal const int Right = 1, Left = 2, Both = 3;
        /// <summary>The choices in SkinTable, by side.</summary>
        internal static string Choice(int side) => side == Left ? "cabin_door_L" : "cabin_door_R";
    }

    /// <summary>Two doors as bits, 1 right and 2 left, of which some are held open. Knows nothing of the game (test: clicktest).</summary>
    internal static class DoorSteps
    {
        /// <summary>Shuts what can be shut; with nothing to shut, opens both.</summary>
        internal static int Together(int open, int held) => (open & ~held) != 0 ? held : 3;
    }
}
