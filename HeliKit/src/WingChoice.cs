namespace HeliKit
{
    /// <summary>Which of the model's stub wings a loadout gets. Nothing of the engine or the game in it (MH60\tools\wingtest).</summary>
    internal static class WingChoice
    {
        internal const int None = -1, Inner = 1, Outer = 2;      // no wing; the kinds of places, one bit each

        internal static int Kind(string place) => place == "outer" ? Outer : place == "inner" ? Inner : 0;

        /// <summary>
        /// loaded: the kinds of places with something in them. takes: for each wing those it has, 0 when the model lacks it. The first wing that has them all; when none does, the first there is: a model with one wing shows it for every load.
        /// </summary>
        internal static int For(int loaded, int[] takes)
        {
            if (loaded == 0) return None; int any = 0;
            for (int w = takes.Length - 1; w >= 0; w--) if (takes[w] != 0) any = w;
            for (int w = 0; w < takes.Length; w++) if (takes[w] != 0 && (takes[w] & loaded) == loaded) return w;
            return any;
        }
    }
}
