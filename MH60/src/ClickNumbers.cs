using System;
using HeliKit;
using UnityEngine;

namespace MH60
{
    /// <summary>What can be clicked in the cockpit. After CockpitNumbers.Set. Places in model space, as blender\interior\m_panel.py and m_overhead.py have them.</summary>
    internal static class ClickNumbers
    {
        internal static readonly float[] Displays = { -0.548f, -0.336f, 0f, 0.336f, 0.548f };
        /// <summary>The page each of the seven keys below a display brings up, so that each stands under its word: seven keys, six words, the middle one is left over; -1: none, and it cannot be clicked. The keys above the display cannot be used: from the seat the glareshield hides them (tools\clicktest\see.py).</summary>
        internal static readonly int[] KeyPages = { 0, 1, 2, -1, 3, 4, 5 };

        internal static void Set()
        {
            var s = ClickPick.Spots; s.Clear(); Click.Keys.Clear(); Click.KeyPiece = "panel_keys"; Click.Cover = "glareshield"; CockpitFit.Riding.Clear(); CockpitFit.Riding.Add("panel_keys"); Click.Controls.Clear();
            // The panel leans back 30 degrees: up along it, and out of it towards the pilots.
            float k = Mathf.Sqrt(0.75f); Vector3 up = new Vector3(0f, k, 0.5f), outward = new Vector3(0f, 0.5f, -k); Click.KeyIn = outward * -0.004f;
            for (int d = 0; d < Displays.Length; d++)
            {
                Vector3 glass = new Vector3(Displays[d], 1.21f, 3.34f) + up * 0.180f + outward * 0.0261f, row = new Vector3(Displays[d], 1.2762f, 3.3330f);
                // The words along the picture's upper edge: 768 x 1024 pixels on 0.159 x 0.212 m, as Pages.Head writes them; a little higher than their box, it is only 7 mm.
                for (int p = 0; p < Pages.Names.Length; p++) s.Add(new ClickPick.Spot { At = glass + Vector3.right * ((Pages.HeadFirst + p * Pages.HeadStep - 384f) / 768f * 0.159f) + up * ((512f - 22f) / 1024f * 0.212f), Y = up, Half = new Vector2(Pages.HeadClick / 768f * 0.159f, 0.0040f), Act = Click.ShowPage, Which = d, Page = p });
                for (int i = 0; i < KeyPages.Length; i++)
                {
                    Vector3 at = row + Vector3.right * ((i - 3) * 0.0232f); Click.Keys.Add(at);
                    if (KeyPages[i] >= 0) s.Add(new ClickPick.Spot { At = at, Y = up, Half = new Vector2(0.0061f, 0.0053f), Act = Click.ShowPage, Which = d, Page = KeyPages[i], Key = Click.Keys.Count - 1 });
                }
            }
            // The knobs at the end of the two engine levers; they hang from the roof and swing. The game has one ignition for both engines.
            s.Add(new ClickPick.Spot { Rides = "lever_engine_1", At = new Vector3(-0.024f, 1.908f, 3.057f), Ball = true, Half = new Vector2(0.020f, 0f), Act = Click.Engines });
            s.Add(new ClickPick.Spot { Rides = "lever_engine_2", At = new Vector3(0.024f, 1.908f, 3.057f), Ball = true, Half = new Vector2(0.020f, 0f), Act = Click.Engines });
            Controls(up, outward); Warner(outward); Cabin(); Brake();
            // The nose radar's two boxes, on whichever display shows its page.
            Click.Controls.Add(new ClickControl { Says = () => "RADAR RANGE: " + Far(), Do = (w, r) => SetRadarRange(ClickSteps.Next(TerrainRadar.Ranges, TerrainRadar.RangeMiles, w, r)) }); Click.Controls.Add(new ClickControl { Says = () => "CLEARANCE: " + High(), Do = (w, r) => SetRadarClear(ClickSteps.Next(TerrainRadar.Clears, TerrainRadar.ClearFeet, w, r)) });
            for (int d = 0; d < Displays.Length; d++) for (int b = 0; b < 2; b++)
            {
                Rect k2 = b == 0 ? Pages.RangeKey : Pages.ClearKey; Vector3 glass = new Vector3(Displays[d], 1.21f, 3.34f) + up * 0.180f + outward * 0.0261f; const float px = 0.159f / 768f, py = 0.212f / 1024f;
                s.Add(new ClickPick.Spot { At = glass + Vector3.right * ((k2.center.x - 384f) * px) + up * ((512f - k2.center.y) * py), Y = up, Half = new Vector2(k2.width * 0.5f * px, k2.height * 0.5f * py), Act = Click.Use, Which = Click.Controls.Count - 2 + b, On = d, While = Pages.Terrain });
            }
        }
        internal static Action<float> SetRadarRange, SetRadarClear; /// <summary>The player's units; from the plugin. The labels say what the boxes on the page show (TerrainPage: Dial, Shown).</summary>
        internal static Func<bool> Metric = () => false;
        private static string Far() => (Metric() ? TerrainRadar.RangeMiles * 1.852f : TerrainRadar.RangeMiles).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + (Metric() ? " KM" : " NM");
        private static string High() => Metric() ? Mathf.RoundToInt(TerrainRadar.ClearFeet * 0.3048f / 5f) * 5 + " M" : Mathf.RoundToInt(TerrainRadar.ClearFeet) + " FT";

        // Knobs, light and rocker: tools\cut_controls.py cuts them free and has their places. Angles as seen from the seat of the knob's writing, with the clock from its top.
        /// <summary>The settings they turn; from the plugin.</summary>
        internal static Func<string> Wiper; internal static Action<string> SetWiper; internal static Func<float> Panel; internal static Action<float> SetPanel; internal static Func<int, float> Screen; internal static Action<int, float> SetScreen;
        internal static readonly float[] PanelSteps = { 0f, 0.35f, 0.7f, 1f, 1.4f, 1.8f }, ScreenSteps = { 0.3f, 0.5f, 0.75f, 1f, 1.4f, 2f };      // times the normal; past 1.8 the writing would bloom in the dark (CockpitNight.Legend)
        private static readonly string[] wipers = { "Auto", "Off", "Low", "High" }; private static readonly float[] marks = { -112f, 0f, 68f, 112f }; internal static string Auto = "Auto-Low";      // OFF parks the blades too, so PARK is left out; AUTO is a mark of ours. Auto: the player's own kind of it, kept in the settings

        internal static int WiperAt(string now) => now.StartsWith("Auto") ? 0 : Mathf.Max(0, Array.IndexOf(wipers, now));
        internal static string WiperNext(string now, int way, bool round) { if (now.StartsWith("Auto")) Auto = now; int i = WiperAt(now) + way; i = i < 0 ? 0 : i >= wipers.Length ? round ? 0 : wipers.Length - 1 : i; return i == 0 ? Auto : wipers[i]; }
        private static string Share(float v) => Mathf.RoundToInt(v * 100f) + " %";

        private static void Controls(Vector3 up, Vector3 outward)
        {
            ClickLean.At = new Vector3(0.117f, 1.935f, 2.754f); ClickLean.Near = 0.10f; ClickLean.By = new Vector3(0f, -0.11f, -0.05f);      // the game itself moves the head 0.2 m inboard for a look that far round
            HeadRoom.Left = 0.15f; HeadRoom.Down = 0.13f; HeadRoom.Behind = 0.10f; HeadRoom.LookDown = 85f; ConsoleLean.Top = 1.11f; ConsoleLean.From = new Vector2(-0.27f, 2.40f); ConsoleLean.To = new Vector2(0.21f, 3.30f); ConsoleLean.Far = 0.30f;      // the pilot's lean over to the console
            Vector3 cap = new Vector3(0f, -0.30f, 0.954f); Vector3 down = Vector3.down;
            foreach (string side in new[] { "L", "R" }) Add(new ClickControl { Piece = "caution_" + side, In = cap * 0.0025f, Lights = true, Says = () => ClickMoves.Caution.On ? "MASTER CAUTION: RESET" : "MASTER CAUTION", Do = (w, r) => ClickMoves.Caution.Press() },
                new ClickPick.Spot { At = new Vector3(side == "L" ? -0.3840f : 0.2829f, 1.5359f, 3.3850f), Y = new Vector3(0f, 0.954f, 0.30f), Half = new Vector2(0.0115f, 0.0130f) });
            // Each display has its own: a knob at its upper left corner, behind the glareshield unless the head is low, and a rocker at each lower corner.
            float[] middles = { -0.548f, -0.336f, 0f, 0.336f, 0.548f };
            for (int i = 0; i < middles.Length; i++)
            {
                int d = i; string says() => "SCREEN: " + Share(Screen(d)); void turn(int way, bool round) => SetScreen(d, ClickSteps.Next(ScreenSteps, Screen(d), way, round));
                Add(new ClickControl { Piece = $"knob_screen_{i + 1}", Axis = outward, Turn = () => -140f + 280f * ClickSteps.Along(ScreenSteps, Screen(d)), Says = says, Do = turn }, new ClickPick.Spot { At = new Vector3(middles[i] - 0.102f, 1.5010f, 3.4650f), Ball = true, Half = new Vector2(0.0085f, 0f) });
                foreach (string side in new[] { "L", "R" })
                {
                    string piece = $"rocker_{i + 1}{side}"; Vector3 rock = new Vector3(middles[i] + (side == "L" ? -0.0958f : 0.0958f), 1.2894f, 3.3406f) + outward * 0.0004f; int at = Click.Controls.Count; Click.Controls.Add(new ClickControl { Piece = piece, Rock = 7f, Says = says, Do = turn }); CockpitFit.Riding.Add(piece);
                    foreach (int half in new[] { 1, -1 }) ClickPick.Spots.Add(new ClickPick.Spot { Rides = piece, At = rock + up * (0.0059f * half), Y = up, Half = new Vector2(0.0061f, 0.0056f), Act = Click.Use, Which = at, Page = half });
                }
            }
            Add(new ClickControl { Piece = "knob_wiper", Axis = down, Turn = () => marks[WiperAt(Wiper())] + 40f, Says = () => "WIPERS: " + wipers[WiperAt(Wiper())].ToUpperInvariant(), Do = (w, r) => SetWiper(WiperNext(Wiper(), w, r)) }, new ClickPick.Spot { At = new Vector3(0.1104f, 1.9350f, 2.7286f), Ball = true, Half = new Vector2(0.0110f, 0f) });
            Add(new ClickControl { Piece = "knob_panel", Axis = down, Turn = () => -140f + 280f * ClickSteps.Along(PanelSteps, Panel()) - 30f, Says = () => "PANEL LIGHTS: " + (Panel() <= 0f ? "OFF" : Share(Panel())) + (Click.Night < 0.05f ? " (AFTER DARK)" : ""), Do = (w, r) => SetPanel(ClickSteps.Next(PanelSteps, Panel(), w, r)) }, new ClickPick.Spot { At = new Vector3(0.1232f, 1.9350f, 2.7798f), Ball = true, Half = new Vector2(0.0110f, 0f) });
        }
        // The missile warning: three knobs on its indicator, and ARM and RIPPLE on the console's flare panel. Cut free by tools\cut_cmws.py. The indicator's voice and light are settings, as is ARM: automatic flares.
        internal static Func<float> Voice, WarnerLight; internal static Action<float> SetVoice, SetWarnerLight; internal static Func<bool> Armed; internal static Action<bool> SetArmed; /// <summary>In the air, with power and flares left: else RIPPLE does nothing.</summary>
        internal static Func<bool> MayRipple = () => true;
        internal static readonly float[] VoiceSteps = { 0f, 0.15f, 0.3f, 0.45f, 0.6f, 0.8f, 1f }; private const float LidOpen = 100f, Throw = 28f;
        private static void Warner(Vector3 outward)
        {
            Vector3 mid = new Vector3(0.335f, 1.238f, 3.3215f), high = new Vector3(0f, Mathf.Sqrt(0.75f), 0.5f); Vector3 on(float x, float y, float z) => mid + Vector3.right * (x / 1000f) + high * (y / 1000f) + outward * (z / 1000f);
            Add(new ClickControl { Piece = "knob_cmws_pwr", Axis = outward, Turn = () => WarnerPanel.Power * 28f, Says = () => "CMWS: " + (WarnerPanel.Power < 0 ? "OFF" : WarnerPanel.Power > 0 ? "TEST" : "ON"), Do = WarnerPanel.Turn }, new ClickPick.Spot { At = on(-47.2f, 0.3f, 6f), Ball = true, Half = new Vector2(0.0084f, 0f) });
            Add(new ClickControl { Piece = "knob_cmws_audio", Axis = outward, Turn = () => -140f + 280f * ClickSteps.Along(VoiceSteps, Voice()), Says = () => "WARNING VOICE: " + (Voice() <= 0f ? "OFF" : Share(Voice())), Do = (w, r) => SetVoice(ClickSteps.Next(VoiceSteps, Voice(), w, r)) }, new ClickPick.Spot { At = on(38.8f, 10.5f, 4f), Ball = true, Half = new Vector2(0.0070f, 0f) });
            Add(new ClickControl { Piece = "knob_cmws_lamp", Axis = outward, Turn = () => -140f + 280f * ClickSteps.Along(ScreenSteps, WarnerLight()), Says = () => "CMWS LIGHT: " + Share(WarnerLight()), Do = (w, r) => SetWarnerLight(ClickSteps.Next(ScreenSteps, WarnerLight(), w, r)) }, new ClickPick.Spot { At = on(38.8f, -9.2f, 4f), Ball = true, Half = new Vector2(0.0070f, 0f) });
            Vector3 up = new Vector3(0f, 0.06834f, 0.99766f), away = new Vector3(0f, 0.99766f, -0.06834f), deck = new Vector3(0.115f, 1.09425f, 2.77721f); Vector3 at(float x, float y, float z) => deck + Vector3.right * (x / 1000f) + up * (y / 1000f) + away * (z / 1000f);
            Add(new ClickControl { Piece = "switch_arm", Axis = Vector3.right, Turn = () => Armed() ? Throw : 0f, Says = () => Armed() ? "FLARES: ARMED (AUTOMATIC)" : "FLARES: SAFE (BY HAND ONLY)", Do = (w, r) => SetArmed(!Armed()) }, new ClickPick.Spot { At = at(0f, -7f, 20f), Ball = true, Half = new Vector2(0.0110f, 0f) });
            Click.Controls.Add(new ClickControl { Piece = "lamp_arm", Says = () => "", Lit = () => Armed() && !WarnerPanel.Off, Glow = new Color(1f, 0.35f, 0.25f) }); CockpitFit.Riding.Add("lamp_arm");
            // The guard: its place rides on the lid, so open it stands up behind the switch, which can only be clicked then.
            Add(new ClickControl { Piece = "guard_ripple", Axis = Vector3.right, Turn = () => WarnerPanel.Open ? LidOpen : 0f, Says = () => WarnerPanel.Open ? "RIPPLE: CLOSE GUARD" : "RIPPLE: OPEN GUARD", Do = (w, r) => WarnerPanel.Lid() }, new ClickPick.Spot { At = at(-43f, -9f, 21f), Ball = true, Half = new Vector2(0.0120f, 0f) });
            Add(new ClickControl { Piece = "switch_ripple", Axis = Vector3.right, Turn = () => WarnerPanel.Ripple ? Throw : 0f, Says = () => WarnerPanel.Ripple ? "RIPPLE: STOP" : MayRipple() ? "RIPPLE: ALL FLARES" : "RIPPLE: IN FLIGHT, WITH FLARES", Do = (w, r) => WarnerPanel.Ripple = !WarnerPanel.Ripple && MayRipple() }, new ClickPick.Spot { At = at(-43f, -9f, 10f), Ball = true, Half = new Vector2(0.0085f, 0f), If = () => WarnerPanel.Open });
        }
        // The cabin doors: a switch each, where two of the console's toggles were (tools\cut_doors.py).
        internal static Func<int> DoorsOpen = () => 3, DoorsHeld = () => 0; internal static Action<int> Door;      // 1 right, 2 left
        private static readonly string[] DoorWays = { "SHUT", "OPEN", "IN USE" };
        private static string Way(int side) => DoorWays[(DoorsHeld() & side) != 0 ? 2 : (DoorsOpen() & side) != 0 ? 1 : 0];
        private static void Cabin()
        {
            foreach (int s in new[] { 2, 1 })
            {
                int side = s; string door = side == 2 ? "LEFT DOOR: " : "RIGHT DOOR: ";
                Add(new ClickControl { Piece = side == 2 ? "switch_door_L" : "switch_door_R", Axis = Vector3.right, Turn = () => (DoorsOpen() & side) != 0 ? Throw : 0f, Says = () => door + Way(side), Do = (w, r) => Door?.Invoke(side) }, new ClickPick.Spot { At = new Vector3(side == 2 ? -0.0170f : 0.0120f, 1.12019f, 2.84861f), Ball = true, Half = new Vector2(0.0100f, 0f) });
            }
        }
        // The parking brake's handle (tools\cut_brake.py): pulled as made, a click pushes it in.
        internal static Func<bool> BrakeOff = () => false; internal static Action BrakeTurn;
        private static void Brake()
        {
            Vector3 away = new Vector3(0f, 0.99766f, -0.06834f), foot = new Vector3(-0.0325f, 1.09562f, 2.79717f);
            Add(new ClickControl { Piece = "handle_brake", Slide = away * -0.025f, Slid = () => BrakeOff(), Says = () => BrakeOff() ? "PARKING BRAKE: OFF" : "PARKING BRAKE: AUTOMATIC", Do = (w, r) => BrakeTurn?.Invoke() }, new ClickPick.Spot { At = foot + away * 0.0745f, Y = new Vector3(0f, 0.06834f, 0.99766f), Half = new Vector2(0.048f, 0.0105f) });
        }
        private static void Add(ClickControl c, ClickPick.Spot s) { s.Rides = c.Piece; s.Act = Click.Use; s.Which = Click.Controls.Count; Click.Controls.Add(c); CockpitFit.Riding.Add(c.Piece); ClickPick.Spots.Add(s); }
    }
}
