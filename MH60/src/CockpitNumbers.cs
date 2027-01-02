using HeliKit;
using UnityEngine;

namespace MH60
{
    /// <summary>What moves, shows and shines in the MH-60's cockpit. After BodyNumbers.Set: it adds to its lists. Places in model space, as notes\seats.md, shell.md and panel_screens.md of the interior have them.</summary>
    internal static class CockpitNumbers
    {
        internal static void Set()
        {
            var m = CockpitFit.Moving; m.Clear();
            foreach (string s in new[] { "L", "R" })
            {
                m.Add(("cyclic_" + s, CockpitFit.Stick, 14f, 11.6f)); m.Add(("collective_" + s, CockpitFit.Lever, 24f, 0f));
                m.Add(("pedal_" + s + "_l", CockpitFit.Pedal, -0.068f, 0f)); m.Add(("pedal_" + s + "_r", CockpitFit.Pedal, 0.068f, 0f));
            }
            // They hang from the roof: FLY 50 degrees forward of straight down, IDLE 10 forward, OFF 20 back.
            m.Add(("lever_engine_1", CockpitFit.Engine1, 70f, 40f)); m.Add(("lever_engine_2", CockpitFit.Engine2, 70f, 40f));
            m.Add(("lever_fuel_1", CockpitFit.Fuel, 35f, 0f)); m.Add(("lever_fuel_2", CockpitFit.Fuel, 35f, 0f));

            m.Add(("compass_card", CockpitFit.Card, 18f, 0f));      // the magnetic compass on the centre post: tools\cut_compass.py

            // Linings go with their doors; those of the cockpit doors are in SkinNumbers.
            var l = CockpitFit.Linings; l.Clear(); l.Add(("sliding_in_L", "sliding_door_L")); l.Add(("sliding_in_R", "sliding_door_R"));

            // The five big ones from left to right first: the player picks their pages. Pixels as wide to high as the glass is.
            var d = CockpitFit.Screens; d.Clear(); for (int i = 1; i <= 5; i++) d.Add(("screen_" + i, -1, 768, 1024));
            d.Add(("screen_cdu_L", CockpitFit.Cdu1, 512, 384)); d.Add(("screen_cdu_R", CockpitFit.Cdu2, 512, 384)); d.Add(("screen_stby", CockpitFit.Standby, 456, 520)); d.Add(("screen_aux_R", CockpitFit.Compass, 456, 520));
            d.Add(("screen_aux_L", CockpitFit.FuelWindow, 320, 240)); d.Add(("screen_clock", CockpitFit.Clock, 256, 128)); d.Add(("screen_cmws", CockpitFit.Cmws, 512, 272)); Dress.Pictured.Add("cmws"); d.Add(("screen_radio_1", CockpitFit.Radio, 256, 128)); d.Add(("screen_radio_2", CockpitFit.Radio + 1, 320, 96)); d.Add(("screen_radio_3", CockpitFit.Radio + 2, 320, 96));
            d.Add(("screen_flares", CockpitFit.Flares, 160, 80));      // over the figure painted there (tools\count_windows.py). The chaff window gets dark glass only: we have none
            CockpitFit.SightScreen = "screen_4"; CockpitFit.SightSize = 0.2f;      // the pilot's inboard one; 0.2: the base's screen, 0.74 wide, just fits in
            Dress.Looks["screen"] = new Dress.Look { Colour = new Color(0.012f, 0.013f, 0.016f), Metal = 0f, Smooth = 0.9f };      // switched off

            // As in the real one (TM 1-1520-237-10: small lamps under the glareshield, floods in the overhead console, utility lamps by the seats), placed and aimed by a simulation on this cockpit (notes\sim.md): panel,
            // console and overhead get about the same, little falls where the glareshield would be in the way, and four reach the cockpit, as many as some players' settings allow. NVIS Green A, as near as a screen comes: (0.05, 1, 0.35) linear.
            // How strong: the simulation set against a picture from the game (work\level.py), so that the black panels come out at about 20 of 255 and the writing stays well above. The game's own cockpit lamp (Cricket) has 0.3 too.
            var a = CockpitFit.Lamps; a.Clear(); var c = new Color(0.248f, 1f, 0.627f); const float bright = 15f;
            foreach (float s in new[] { 1f, -1f }) a.Add(new CockpitFit.Lamp("cockpit_R", new Vector3(0.30f * s, 1.536f, 3.341f), c, 0.95f, 0.0222f * bright, new Vector3(0.92f * s, -0.39f, 0.044f), 13f, 67f));      // under the glareshield's lip, outwards along the panel
            a.Add(new CockpitFit.Lamp("cockpit_R", new Vector3(0f, 1.902f, 2.577f), c, 1.60f, 0.0456f * bright, new Vector3(0f, -0.92f, 0.39f), 70f, 104f));      // overhead flood: console and the middle of the panel
            a.Add(new CockpitFit.Lamp("cockpit_R", new Vector3(0f, 1.246f, 2.710f), c, 1.25f, 0.0286f * bright, new Vector3(0f, 1f, -0.029f), 62f, 78f));      // up at the overhead panel, for the utility lamps and what the console throws back
            a.Add(new CockpitFit.Lamp("root", new Vector3(0f, 1.84f, 0.60f), c, 1.65f, 0.18f, new Vector3(0f, -1f, 0f), 70f, 150f));      // cabin dome, gentler, as helmets come close to it; ends before the cockpit
        }
    }
}
