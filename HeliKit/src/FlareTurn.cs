namespace HeliKit
{
    /// <summary>When and where the next automatic flare leaves (AutoFlares). Knows neither the game nor Unity, so that the tests run it alone.</summary>
    internal static class FlareTurn
    {
        /// <summary>A second since the last flare, whoever released it. A clock that went back (new level) does not count.</summary>
        internal static bool Due(float time, float last, float every) => last <= 0f || time - last >= every || last > time;

        /// <summary>The next place on the wanted side, going on from where the game is; if that side has none left, any. -1: none at all.</summary>
        internal static int Pick(int count, int next, bool wantRight, System.Func<int, bool> there, System.Func<int, bool> isRight)
        {
            int any = -1; for (int n = 0; n < count; n++) { int i = (next + n) % count; if (!there(i)) continue; if (isRight(i) == wantRight) return i; if (any < 0) any = i; }
            return any;
        }
    }
}
