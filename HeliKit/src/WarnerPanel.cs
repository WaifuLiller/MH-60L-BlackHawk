namespace HeliKit
{
    /// <summary>
    /// The controls of the missile warning: the PWR knob of its indicator and the guarded RIPPLE switch, which throws all flares. ARM / SAFE, AUDIO and LAMP are settings (AutoFlares.On, CmwsSpeaker.Loud, CockpitFit.WarnerLight).
    /// These two are not kept: every helicopter comes with the power on and the guard down, so that nobody flies without a warning because of a click long ago. Knows neither the game nor Unity, so that the tests run it alone.
    /// </summary>
    internal static class WarnerPanel
    {
        private const float Springs = 1.2f;      // s the knob stays at TEST before it springs back
        internal static bool Off, Open, Ripple; internal static int Tests; private static float until;
        internal static float Now;      // s, never mind since when; from CmwsFeed

        internal static void Fresh() { Off = Open = Ripple = false; until = 0f; }
        /// <summary>-1 OFF, 0 ON, 1 TEST.</summary>
        internal static int Power => Off ? -1 : Now < until && until - Now <= Springs ? 1 : 0;
        /// <summary>way 1: OFF, ON, TEST; the other way ends at OFF. round: with one button only, a click while it stands at TEST goes on to OFF.</summary>
        internal static void Turn(int way, bool round)
        {
            int at = Power; if (way > 0 && at == 1 && !round) return; at = way > 0 ? at == 1 ? -1 : at + 1 : at == 1 ? 0 : -1;
            bool woke = Off && at == 0; Off = at < 0; until = at == 1 ? Now + Springs : 0f; if (at == 1 || woke) Tests++;      // switched on it runs its start-up, in the air too
        }
        /// <summary>The guard. Shutting it stops the flares.</summary>
        internal static void Lid() { Open = !Open; if (!Open) Ripple = false; }
    }
}
