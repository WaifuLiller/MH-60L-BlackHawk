using HeliKit;
using UnityEngine;

namespace UH60
{
    /// <summary>The two heads of the special operations Black Hawk's infrared jammer: on the roof behind the mast and under the rear of the cabin, as in the photos (E:\UH60\dircm\REPORT.md). How well it works is made up for the game.</summary>
    internal static class DircmNumbers
    {
        internal static void Set()
        {
            DircmSettings.Place = "Infrared Countermeasures"; DircmSettings.Name = "Jammer Turrets (CIRCM)"; DircmSettings.Mass = 54f;      // "under 120 lb" installed on a Black Hawk
            DircmSettings.Text = "Two turrets that blind incoming heat-seeking and radar guided missiles within 6 km, by themselves. No use against laser, optical or anti-radar missiles, or guns.";
            DircmSettings.Heat = 1f; DircmSettings.Radar = 3f; DircmSettings.Range = 6000f;      // the author's wishes for the game; the real one does nothing to a radar
            // Free directions: rays cast on the model, E:\UH60\dircm\work\vis5.py. The turning rotor head is left out on purpose: behind it nothing covered a missile
            // from ahead with the nose down (flight of 2026-12-27, 0 of 6). Its edges are open most of each turn, its core is not: that part is for the game.
            // Straight behind and level the tail fin covers both: 5 degrees, in which a missile flew all the way in (flight of 2026-12-28). Given to the roof turret, that too is for the game.
            // From the middle of each dome, and 10 degrees past level at most: that far the optics tip. Strictly level, a missile near the horizon kept changing heads (work\sim9.py).
            DircmSettings.Instead = new[] { "roof_box", "belly_patch" };
            DircmSettings.Heads = new[]
            {
                new DircmSettings.Head { At = new Vector3(0f, 2.92f, -1.5f), Look = "dircm_roof", View = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAf///DwDw///+////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////" },
                new DircmSettings.Head { At = new Vector3(0f, 0.478f, -3.0f), Look = "dircm_belly", View = "/////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////3///v///37//79/AH4AAAAAAN4AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" },
            };
        }
    }
}
