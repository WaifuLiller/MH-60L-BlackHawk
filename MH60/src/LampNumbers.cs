using HeliKit;
using UnityEngine;

namespace MH60
{
    /// <summary>
    /// The lamps outside, where the model has them (blender\gear.py, upper.py). From the operator's manual: landing light 600 W on the left, search light 150 W on the right, red
    /// left, green right, white on the tail, beacons on the fin and under the tail boom with a red and a clear lamp each, green formation lights. How strong and wide position lights are goes by 14 CFR 27.1387-1391,
    /// the flashes by 27.1401 (40 to 100 a minute). The strengths are in the game's own measure, tried out, with those rules' proportions pulled together: in full a landing light is ten thousand times a position light.
    /// </summary>
    internal static class LampNumbers
    {
        private static readonly Color warm = new Color(1f, 0.74f, 0.46f), red = new Color(1f, 0.035f, 0.012f), green = new Color(0.03f, 1f, 0.42f), white = new Color(1f, 0.84f, 0.62f), strobe = new Color(0.86f, 0.93f, 1f), strip = new Color(0.052f, 3.329f, 0.366f);      // strip: comes out of our own shader (Tame takes a tenth) at the hue and strength the game's aircraft show theirs: 0.047, 3.0, 0.33

        internal static void Set()
        {
            Lamps.All.Clear();
            // The hot spot is about 7 degrees to each side, as a sealed beam of this size has; the lens stands 8 degrees down, as on the model.
            Vector3 ahead = new Vector3(0f, -0.139f, 0.990f), down = new Vector3(0f, -0.9925f, 0.1219f);
            Lamps.All.Add(new Lamps.Kind { Name = "landing", With = "landing_light", Part = "nose", Glass = Lamps.Glass.Reflector, At = new Vector3(-0.57f, 0.3732f, 3.3835f), Way = ahead, Size = new Vector3(0.085f, 0.05f, 0f), Colour = warm,
                Shape = new Vector4(0.125f, 0.40f, 0.035f, 0.62f), Eye = 260f, Beam = 260f, Reach = 220f, Shine = 220f, ShineByDay = 60f, Range = 500f, Angle = Lamps.CookieAngle, Inner = Lamps.CookieAngle - 1f, Cookie = true });
            // Stowed in its well, as on the helicopter in the author's picture: it shines down out of it, not ahead.
            Lamps.All.Add(new Lamps.Kind { Name = "search", With = "search_light", Part = "nose", Glass = Lamps.Glass.Reflector, At = new Vector3(0.575f, 0.4405f, 3.277f), Way = down, Size = new Vector3(0.069f, 0.02f, 0f), Colour = warm,
                Shape = new Vector4(0.16f, 0.45f, 0.05f, 0.45f), Eye = 60f, Beam = 60f, Reach = 120f, Shine = 18f, ShineByDay = 9f, Range = 250f, Angle = Lamps.CookieAngle, Inner = Lamps.CookieAngle - 1f, Cookie = true });
            Side("nav_L", "shoulder_L", "gear_fairing_L", "nav_red", new Vector3(-1.452f, 0.605f, 2.262f), new Vector3(0.0225f, 0.031f, 0.0725f), red, -1f);
            Side("nav_R", "shoulder_R", "gear_fairing_R", "nav_teal", new Vector3(1.431f, 0.512f, 2.073f), new Vector3(0.0200f, 0.029f, 0.0725f), green, 1f);
            Lamps.All.Add(new Lamps.Kind { Name = "nav_tail", With = "nav_tail", Part = "tailfin", Piece = "fin_lights", Paint = "white_lamp", At = new Vector3(0f, 3.55f, -10.699f), Way = Vector3.back, Size = new Vector3(0.0255f, 0.025f, 0.030f), Colour = white, Shape = new Vector4(0.17f, 0.50f, 0.05f, -1f), Eye = 5f, Beam = 1.5f, Reach = 9f });
            // One flash a second, the two in turn. The red lamp by night, the clear one by day.
            Beacon("beacon_top", "tailfin", "fin_lights", new Vector3(0f, 3.951f, -10.05f), new Vector3(0.030f, 0.027f, 0.030f), new Vector3(0f, -0.056f, 0f), 0f);
            Beacon("beacon_low", "tail_R", "tail_fittings", new Vector3(0f, 0.394f, -5.28f), new Vector3(0.029f, 0.034f, 0.029f), new Vector3(0f, 0.066f, 0f), 0.5f);
            // Four, as in the operator's manual (TM 1-1520-237-10, 2.73.5): behind the rotor, on the tail's shaft cover, on both halves of the stabilator. Places from photos, see tools\top_shape.py.
            Strip("strip_pylon", "tail_F", "fairing_rear", new Vector3(0.005f, 2.199f, -3.755f), new Vector3(0.030f, 0.059f, 0.105f)); Strip("strip_tail", "tail_R", "shaft_cover", new Vector3(0f, 1.688f, -6.96f), new Vector3(0.031f, 0.022f, 0.141f));
            Strip("strip_stab_L", "elevator_L", "stabilator_L", new Vector3(-2.025f, 1.648f, -9.341f), new Vector3(0.030f, 0.011f, 0.137f)); Strip("strip_stab_R", "elevator_R", "stabilator_R", new Vector3(2.025f, 1.648f, -9.341f), new Vector3(0.030f, 0.011f, 0.137f));
        }

        // Its sector: from dead ahead to 110 degrees back on its own side.
        private static void Side(string name, string part, string piece, string paint, Vector3 at, Vector3 size, Color colour, float s) => Lamps.All.Add(new Lamps.Kind { Name = name, With = name, Part = part, Piece = piece, Paint = paint, At = at, Way = new Vector3(s * 0.819f, 0f, 0.574f), Size = size, Colour = colour,
            Shape = new Vector4(0.34f, 0.67f, 0.05f, -1f), Eye = 7f, Beam = 2f, Reach = 9f, Shine = 1.5f, ShineByDay = 0.3f, Range = 9f, Angle = 168f, Inner = 20f, ShineWay = new Vector3(s * 0.90f, -0.38f, 0.22f), ShineAt = at + new Vector3(s * 0.05f, 0f, 0f) });
        private static void Beacon(string name, string part, string piece, Vector3 at, Vector3 size, Vector3 day, float after) => Lamps.All.Add(new Lamps.Kind { Name = name, Part = part, Piece = piece, Paint = "red", At = at, Way = Vector3.up, Size = size, Colour = red, ByDay = strobe, PieceByDay = day, PaintByDay = "glass_lamp",
            Shape = new Vector4(-2f, -1.5f, 1f, -1f), Eye = 26f, Beam = 6f, Reach = 14f, Every = 1f, Long = 0.11f, After = after });
        private static void Strip(string name, string part, string piece, Vector3 at, Vector3 size) => Lamps.All.Add(new Lamps.Kind { Name = name, Part = part, Glass = Lamps.Glass.Sheet, Piece = piece, Paint = "strip", At = at, Way = Vector3.up, Size = size, Colour = strip });
    }
}
