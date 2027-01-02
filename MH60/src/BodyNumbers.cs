using HeliKit;
using UnityEngine;

namespace MH60
{
    /// <summary>
    /// Weights, places and wheels of the MH-60L, in model space (m; x right, y up, z forward, the ground under the rotor = 0). MH60\tools\check_parts.py reads this file: after a change, run it.
    /// </summary>
    internal static class BodyNumbers
    {
        internal static void Set()
        {
            Heli.Fit = new Vector3(0f, -1.60f, 0f);
            Heli.Define = Define;

            // name, kg, centre of mass, box its weight is spread over, drag, wing, joint. Drag and wing as the game counts them (m2): it halves the drag areas, so 4.8 in all is the
            // UH-60's flat plate of 2.4. For the rotor head Rotor.HubDrag counts instead of the 1.0 here, with the blades' share in it. The 25 kg of a wing or 12 of a wing tip are the ESSS itself; Stores may take them off again.
            // The centre part's figures are what is left over for 5350 kg without the pilots with the centre of mass at (0, 1.59, -0.49).
            // The hull's side surfaces stand straight along it: the Chicane's lean 5 to 8 degrees, which pushed ours sideways in fast flight (5 degrees of bank at 120 kt, the real one 1.5).
            Dress.Part("root", 1549f, V(0f, 1.182f, -0.341f), V(1.9f, 1.7f, 3.8f), 0.80f, 2.0f, lift: V(0f, 0f, 90f));
            // With both pilots in it, 218 kg at (0, 1.30, 2.75): 109 kg (240 lb) a man with his gear, as the Army's CH-47 manual counts a combat soldier; the UH-60's own figure for crew was not found. The bare part: 330 kg at (0, 1.25, 2.90). A gunner comes with his gun.
            Dress.Part("cockpit_R", 548f, V(0f, 1.270f, 2.840f), V(1.9f, 1.0f, 1.3f), 0.25f);
            Dress.Part("cockpit_F", 180f, V(0f, 0.75f, 2.90f), V(1.9f, 0.4f, 1.3f), 0.15f);
            Dress.Part("canopyframe", 60f, V(0f, 1.70f, 3.10f), V(1.9f, 0.7f, 1.3f), 0.25f, 0.5f, lift: V(0f, 0f, 90f));
            Dress.Part("nose", 130f, V(0f, 0.95f, 3.95f), V(1.4f, 0.9f, 0.9f), 0.30f);
            Dress.Part("turretMount", 40f, V(0f, 0.55f, 3.20f), V(0.6f, 0.25f, 0.7f), 0.02f);
            Dress.Part("shoulder_L", 230f, V(-1.10f, 0.85f, 1.60f), V(0.5f, 1.3f, 1.1f), 0.33f);
            Dress.Part("shoulder_R", 230f, V(1.10f, 0.85f, 1.60f), V(0.5f, 1.3f, 1.1f), 0.33f);
            Dress.Part("engine_L", 280f, V(-0.75f, 2.35f, -0.80f), V(0.6f, 0.6f, 1.4f), 0.08f, joint: 1.5f);
            Dress.Part("engine_R", 280f, V(0.75f, 2.35f, -0.80f), V(0.6f, 0.6f, 1.4f), 0.08f, joint: 1.5f);
            Dress.Part("intake_L", 50f, V(-0.85f, 2.42f, 0.05f), V(0.5f, 0.5f, 0.5f), 0.08f);
            Dress.Part("intake_R", 50f, V(0.85f, 2.42f, 0.05f), V(0.5f, 0.5f, 0.5f), 0.08f);
            Dress.Part("exhaust_L", 70f, V(-0.95f, 2.28f, -2.00f), V(0.7f, 0.6f, 1.0f), 0.13f);
            Dress.Part("exhaust_R", 70f, V(0.95f, 2.28f, -2.00f), V(0.7f, 0.6f, 1.0f), 0.13f);
            Dress.Part("weaponbay_L", 230f, V(-1.05f, 1.25f, -0.20f), V(0.3f, 1.4f, 2.7f), 0.10f);
            Dress.Part("weaponbay_R", 230f, V(1.05f, 1.25f, -0.20f), V(0.3f, 1.4f, 2.7f), 0.10f);
            Dress.Part("wing_L", 25f, V(-1.70f, 1.60f, 1.00f), V(1.4f, 0.3f, 0.6f), 0.05f, 0.3f, lift: V(0f, 0f, 0f));
            Dress.Part("wing_R", 25f, V(1.70f, 1.60f, 1.00f), V(1.4f, 0.3f, 0.6f), 0.05f, 0.3f, lift: V(0f, 0f, 0f));
            Dress.Part("wingtip_L", 12f, V(-2.80f, 1.60f, 1.00f), V(0.8f, 0.3f, 0.6f), 0.04f, 0.2f, lift: V(0f, 0f, 0f));
            Dress.Part("wingtip_R", 12f, V(2.80f, 1.60f, 1.00f), V(0.8f, 0.3f, 0.6f), 0.04f, 0.2f, lift: V(0f, 0f, 0f));
            // Wider than the real head, for its inertia only: PhysX stops any body at 14 rad/s in a step before the joint holds it, and a light head would lose rotor torque to that (tools\flexsim).
            Dress.Part("rotorhub", 480f, V(0f, 3.31f, 0f), V(3.0f, 0.5f, 3.0f), 1.00f);
            Dress.Part("tail_F", 330f, V(0f, 1.45f, -2.60f), V(1.9f, 1.5f, 2.2f), 0.15f, 1.5f, joint: 2f, lift: V(0f, 0f, 90f));
            Dress.Part("tail_R", 200f, V(0f, 1.35f, -5.60f), V(0.8f, 0.9f, 4.2f), 0.15f, joint: 0.35f);      // snaps from about 12 m/s down, where the real one is no longer meant to stay whole; seven times that and it outlived any crash
            Dress.Part("tailrotor", 180f, V(0f, 2.30f, -9.30f), V(0.4f, 2.2f, 1.9f), 0.20f, 1.5f, joint: 1.3f);
            Dress.Part("tailfin", 25f, V(0f, 3.60f, -10.05f), V(0.3f, 0.6f, 1.2f), 0.05f, 0.45f);
            Dress.Part("elevator_L", 26f, V(-1.19f, 1.51f, -9.35f), V(2.0f, 0.15f, 0.9f), 0.02f, 2.09f, at: V(-0.20f, 1.51f, -9.12f));
            Dress.Part("elevator_R", 26f, V(1.19f, 1.51f, -9.35f), V(2.0f, 0.15f, 0.9f), 0.02f, 2.09f, at: V(0.20f, 1.51f, -9.12f));

            // The real tanks are behind the cabin; the game's three sit in the middle and in the cabin walls. Their weight goes where the real ones are, 2.03 m behind the shaft: the
            // manual's Figure 6-2 gives 1,700 lb a moment of 716,000 in lb, so station 421 (shaft 341.2). Loaded, that puts the centre of mass near the real one's 0.49 m.
            Dress.TankAlong = -2.03f;
            Dress.Fuel["root"] = 500f; Dress.Fuel["weaponbay_L"] = 300f; Dress.Fuel["weaponbay_R"] = 300f;

            Dress.Tank = (50f, 0.08f, 50f, 1000f, 10f, 300f, 0.8f);      // one 30 mm shell in the cabin wall, where the tanks are, burned it down two times in three (Chicane 1 in 15); now 1 in 8: hits
            // Fires come out where the skin opens, not in the cabin: the rear roof over the tank bay, and its sides (measured in fire).
            Dress.Burns.Clear(); Dress.Burns["root"] = (V(0f, 2.95f, -1.30f), V(0f, 0.35f, -1.35f));
            foreach (var (side, x) in new[] { ("_L", -1f), ("_R", 1f) }) Dress.Burns["weaponbay" + side] = (V(1.45f * x, 1.55f, -1.40f), V(1.30f * x, 0.55f, -1.40f));
            Dress.OpenEngine = (V(1.23f, 3.07f, -2.00f), V(0.40f, 0.75f, -0.55f));
            Tough();

            Dress.Wheels.Clear();
            Dress.Wheels.Add(Main("L")); Dress.Wheels.Add(Main("R"));
            Dress.Wheels.Add(new Dress.WheelNumbers
            {
                Mark = "wheel_T", Turns = new[] { "tail_wheel" }, Arm = "tail_gear_arm", Radius = 0.19f, Travel = 0.42f, Loaded = 0.10f, Breaks = 0.40f, Spring = 122000f, Damper = 16000f, Mass = 20f,
                Castors = true, Fork = "tail_fork", Trail = 0.284f      // swivels all the way round, the pedals do not reach it; measured on our arm's upright pivot
            });

            // For what the model has no marker for.
            Dress.Place("cam_rear", "nose", V(0f, 1.2f, -10.9f), V(0f, 180f, 0f));

            Dress.Sliding.Clear(); Dress.Sliding.Add(("sliding_door_L", "door_open_L")); Dress.Sliding.Add(("sliding_door_R", "door_open_R"));
            Dress.PelvisUp = 0.085f;                    // the hip point of the figures against the seats' own
            Dress.ScreenAt = V(0.55f, 1.24f, 3.41f); Dress.ScreenSize = 0.6f;      // on the pilot's side of the panel
            Dress.DownwashThrust = 80000f;              // 6.4 t hover at 0.8 of it
            Dress.KeepJammer = false;                   // the MH-60L carries none against radar

            Dress.Looks.Clear();
            // The skin and all that is worth it have pictures (blender\paint.py); these are for the small things, and for a build without the pictures.
            // One picture for the whole aircraft, as the game has it: the three big ones in quarters, the small ones in the last quarter. The rotor blades keep their own: they are seen through when they turn.
            Liveries.Plain = "Night Stalkers Black"; Liveries.Own.Clear(); Liveries.Own.Add(("Army Green", "livery_green", 0.25f, null)); Liveries.Own.Add(("Air Force Gray", "livery_gray", 0.4f, null)); foreach (var (name, files, gloss, side) in new[] { ("BDF Forest", "livery_bdf_forest", 0.25f, "Boscali"), ("BDF Drab", "livery_bdf_drab", 0.25f, "Boscali"), ("BDF Navy", "livery_bdf_navy", 0.35f, "Boscali"), ("BDF Gray", "livery_bdf_gray", 0.35f, "Boscali"), ("PALA Desert Stripe", "livery_pala_stripe", 0.2f, "Primeva"), ("PALA Desert", "livery_pala_desert", 0.2f, "Primeva"), ("PALA Navy", "livery_pala_navy", 0.35f, "Primeva"), ("PALA Black", "livery_pala_black", 0.4f, "Primeva") }) Liveries.Own.Add((name, files, gloss, side)); Liveries.Places.Clear(); foreach (var (set, x, y, size) in new[] { ("hull_front", 0f, 0.5f, 0.5f), ("hull_rear", 0.5f, 0.5f, 0.5f), ("upper", 0f, 0f, 0.5f), ("soar", 0.5f, 0.25f, 0.25f), ("wings", 0.75f, 0.25f, 0.25f), ("gear", 0.5f, 0f, 0.25f), ("rotor_head", 0.75f, 0f, 0.25f) }) Liveries.Places.Add(new Liveries.Place { Set = set, X = x, Y = y, Size = size });
            Look("body", 0.114f, 0.113f, 0.110f, 0f, 0.40f); foreach (string skin in new[] { "hull_front", "hull_rear", "upper", "rotor_head", "blades", "gear", "soar", "wings", "gunner" }) { Dress.Looks[skin] = Dress.Looks["body"]; Dress.Pictured.Add(skin); }
            // The minigun. m134_hot: only the barrel tubes, painted as part of m134; they get red after long fire (GunMotion), m134_hot_E says where.
            Look("m134", 0.050f, 0.051f, 0.055f, 0.35f, 0.42f); Look("m134_mount", 0.075f, 0.075f, 0.076f, 0.30f, 0.35f); Look("m134_hot", 0.060f, 0.060f, 0.066f, 0.70f, 0.45f);
            Look("m134_sight", 0.050f, 0.051f, 0.055f, 0.1f, 0.42f); foreach (string gun in new[] { "m134", "m134_sight", "m134_mount", "m134_hot" }) Dress.Pictured.Add(gun); Dress.Shares["m134_hot"] = "m134";
            Look("dark", 0.13f, 0.13f, 0.135f, 0.6f, 0.4f); Look("bare", 0.62f, 0.62f, 0.61f, 1f, 0.68f); Look("brass", 0.62f, 0.50f, 0.28f, 1f, 0.55f); Look("rope", 0.22f, 0.235f, 0.175f, 0f, 0.10f); Dress.Pictured.Add("rope"); Look("stack", 0.45f, 0.45f, 0.44f, 0.8f, 0.5f); Dress.Pictured.Add("stack");
            Look("in_troops", 0.06f, 0.065f, 0.08f, 0f, 0.15f); Dress.Pictured.Add("in_troops"); Look("rope_bag", 0.30f, 0.21f, 0.12f, 0f, 0.12f); Dress.Pictured.Add("rope_bag"); Look("rope_loops", 0.30f, 0.30f, 0.24f, 0f, 0.15f); Dress.Pictured.Add("rope_loops"); Look("door_belt", 0.52f, 0.50f, 0.44f, 0f, 0.12f); Dress.Pictured.Add("door_belt"); Look("soldier", 0.20f, 0.21f, 0.18f, 0f, 0.15f); Dress.Borrows["soldier"] = "soldier1";      // the men in the cabin: the game's own soldier paint
            Look("black", 0.06f, 0.06f, 0.062f, 0f, 0.2f); Look("rubber", 0.11f, 0.11f, 0.11f, 0f, 0.12f); Look("interior", 0.20f, 0.21f, 0.215f, 0f, 0.15f);
            Look("radome", 0.045f, 0.045f, 0.048f, 0f, 0.82f); Look("lens", 0.05f, 0.07f, 0.17f, 0.3f, 0.93f); Look("lens_green", 0.06f, 0.26f, 0.12f, 0.4f, 0.93f); Look("lens_pink", 0.42f, 0.16f, 0.30f, 0.4f, 0.92f);
            Look("lens_win", 0.35f, 0.35f, 0.37f, 0.3f, 0.93f); Look("lens_big", 0.31f, 0.37f, 0.33f, 0.3f, 0.93f); Look("lens_small", 0.25f, 0.37f, 0.40f, 0.3f, 0.93f); Look("dome", 0.05f, 0.055f, 0.065f, 0f, 0.65f); Look("cone", 0.33f, 0.345f, 0.36f, 0f, 0.25f); Look("anodised", 0.38f, 0.28f, 0.34f, 0.6f, 0.5f);
            Look("helmet", 0.27f, 0.28f, 0.24f, 0f, 0.38f); Look("visor", 0.035f, 0.035f, 0.04f, 0.2f, 0.92f); Look("vest", 0.42f, 0.38f, 0.28f, 0f, 0.12f); Look("cloth", 0.36f, 0.34f, 0.25f, 0f, 0.10f); Look("glove", 0.40f, 0.33f, 0.23f, 0f, 0.16f); Look("blue", 0.08f, 0.25f, 0.52f, 0f, 0.4f); Look("yellow", 0.80f, 0.62f, 0.05f, 0f, 0.4f);
            Look("red", 0.45f, 0.03f, 0.03f, 0f, 0.7f); Look("sealant", 0.50f, 0.21f, 0.07f, 0f, 0.2f); Look("nav_red", 0.10f, 0.006f, 0.008f, 0f, 0.88f); Look("nav_teal", 0.008f, 0.055f, 0.06f, 0f, 0.88f); Look("green_lamp", 0.03f, 0.32f, 0.12f, 0f, 0.7f); Look("white_lamp", 0.72f, 0.72f, 0.70f, 0f, 0.8f); Look("strip", 0.66f, 0.65f, 0.55f, 0f, 0.35f);
            Look("placard", 0.68f, 0.68f, 0.64f, 0f, 0.35f); Look("rim", 0.46f, 0.46f, 0.44f, 0f, 0.3f); Look("glass", 0.05f, 0.06f, 0.06f, 0f, 0.85f);
            Dress.GlassTints.Clear(); Dress.GlassTints["glass_roof"] = new Color32(95, 150, 150, 110); Dress.GlassTints["glass_dircm"] = new Color32(205, 212, 225, 14);
            Look("mirror_eo", 0.26f, 0.34f, 0.54f, 0.75f, 0.88f); Look("ring_eo", 0.80f, 0.68f, 0.50f, 0.3f, 0.5f); Look("line_eo", 0.40f, 0.44f, 0.54f, 0f, 0.35f); Look("lens_violet", 0.333f, 0.271f, 0.496f, 0.3f, 0.93f);      // behind the camera's panes: the mirror-like plate (its navy is what makes the window blue), the main lens's ring, thin lines on the plate, the lenses
            // The camera's windows: the big one clear and nearly grey, the oval one a green face that shows nothing behind it, from every side.
            Dress.GlassCoats.Clear(); Dress.GlassCoats["glass_eo"] = new Color32(70, 72, 96, 50); Dress.GlassCoats["glass_eo_green"] = new Color32(98, 126, 94, 235); Dress.GlassCoats["glass_eo_small"] = new Color32(140, 140, 170, 40);
            Dress.GlassCoats["glass_eo_lens"] = new Color32(52, 40, 96, 60); Dress.GlassCoats["glass_sight_rear"] = new Color32(70, 120, 105, 40); Dress.GlassCoats["glass_sight_front"] = new Color32(70, 150, 110, 90); Dress.GlassCoats["glass_magnifier"] = new Color32(40, 32, 80, 235); Dress.GlassCoats["glass_magnifier_front"] = new Color32(40, 32, 80, 60); Dress.Looks["optics"] = Dress.Looks["black"]; Dress.Looks["optic_mirror"] = Dress.Looks["mirror_eo"]; Dress.Looks["optic_lens"] = Dress.Looks["lens_violet"];
            Dress.Pictured.Add("optics"); Dress.Shares["optic_mirror"] = Dress.Shares["optic_lens"] = "optics"; Dress.Near.Clear(); Dress.Near.Add("camera_glass");
            // The lines above are for a build without our shader; with it (HeliKit's Optic) these count.
            Dress.OpticHead = "camera_ball"; Dress.Eye = (new[] { "camera_housing" }, new[] { "camera_ball", "camera_glass" }, V(0f, -0.019f, 0f), 9.1f, -85f, 15f);      // it turns to what is locked: tools/pack_eye.py
            Dress.OpticHull = V(0.30f, 0.35f, 0.90f); Dress.Optics.Clear();
            Vector4 C(float r, float g, float b, float a) => new Vector4(r, g, b, a);      // linear; not a Color, which Unity would turn into another
            Dress.Optics["optic_mirror"] = new Dress.Optic { Kind = Dress.OpticKind.Mirror, Coat = C(0.17f, 0.25f, 0.52f, 1f), Edge = C(0.36f, 0.31f, 0.48f, 1f), Body = C(0.004f, 0.007f, 0.028f, 1f) };
            Dress.Optics["optic_lens"] = new Dress.Optic { Kind = Dress.OpticKind.Lens, Coat = C(2.4f, 2.4f, 2.4f, 1f), Edge = C(1f, 1f, 1f, 1f), Body = C(0f, 0f, 0f, 1f) };
            Dress.Optics["glass_eo_lens"] = new Dress.Optic { Kind = Dress.OpticKind.Front, Coat = C(1.7f, 1.7f, 1.7f, 1f), Edge = C(1f, 1f, 1f, 1f), Body = C(0f, 0f, 0f, 1f), Queue = -1 };
            Dress.Optics["glass_eo"] = new Dress.Optic { Kind = Dress.OpticKind.Pane, Coat = C(0.30f, 0.42f, 1f, 0.05f), Edge = C(0.65f, 0.40f, 1f, 1f), Body = C(0.002f, 0.003f, 0.010f, 0.10f) };
            Dress.Optics["glass_eo_small"] = new Dress.Optic { Kind = Dress.OpticKind.Pane, Coat = C(0.45f, 0.45f, 1f, 0.05f), Edge = C(0.75f, 0.45f, 1f, 1f), Body = C(0.002f, 0.002f, 0.006f, 0.06f) };
            Dress.Optics["glass_eo_green"] = new Dress.Optic { Kind = Dress.OpticKind.Coated, Coat = C(0.21f, 0.40f, 0.17f, 1f), Edge = C(0.15f, 0.34f, 0.25f, 1f), Body = C(0f, 0f, 0f, 1f) };
            // The small windows and lenses of the missile warners and of the box under the nose, each in a frame of its own. Nothing is seen behind them: a dark glass that mirrors sky and ground.
            Vector3 free = new Vector3(1f, -10000f, -10000f);
            Dress.Optics["lens"] = new Dress.Optic { Over = free, Kind = Dress.OpticKind.Mirror, Coat = C(0.140f, 0.145f, 0.150f, 1f), Edge = C(0.400f, 0.420f, 0.450f, 1f), Body = C(0.012f, 0.011f, 0.012f, 1f) };
            Dress.Optics["lens_win"] = new Dress.Optic { Over = free, Kind = Dress.OpticKind.Mirror, Coat = C(0.350f, 0.370f, 0.430f, 1f), Edge = C(0.500f, 0.500f, 0.560f, 1f), Body = C(0.100f, 0.100f, 0.110f, 1f) };
            Dress.Optics["lens_big"] = new Dress.Optic { Over = free, Kind = Dress.OpticKind.Mirror, Coat = C(0.270f, 0.400f, 0.380f, 1f), Edge = C(0.420f, 0.460f, 0.580f, 1f), Body = C(0.075f, 0.115f, 0.090f, 1f) };
            Dress.Optics["lens_green"] = new Dress.Optic { Over = free, Kind = Dress.OpticKind.Mirror, Coat = C(0.100f, 0.380f, 0.420f, 1f), Edge = C(0.550f, 0.600f, 0.580f, 1f), Body = C(0.010f, 0.070f, 0.085f, 1f) };
            Dress.Optics["lens_small"] = new Dress.Optic { Over = free, Kind = Dress.OpticKind.Mirror, Coat = C(0.280f, 0.420f, 0.450f, 1f), Edge = C(0.600f, 0.620f, 0.600f, 1f), Body = C(0.050f, 0.110f, 0.130f, 1f) };
            Dress.Optics["lens_pink"] = new Dress.Optic { Over = free, Kind = Dress.OpticKind.Mirror, Coat = C(0.750f, 0.350f, 0.650f, 1f), Edge = C(0.900f, 0.750f, 0.550f, 1f), Body = C(0.280f, 0.090f, 0.200f, 1f) };
            // The sight on the door guns: through its window the gunner sees tracers and ground, a little greener; what its back mirrors is the dark cabin. From ahead it throws back green. The magnifier's lenses are dark violet and shut while it is swung out; swung in, the gunner looks through the open tube, and from ahead it still throws back violet.
            Vector3 cabin = new Vector3(0.35f, 500f, 500f), open = new Vector3(1f, -10000f, -10000f);
            Dress.Optics["glass_sight_rear"] = new Dress.Optic { Over = cabin, Kind = Dress.OpticKind.Pane, Coat = C(0.30f, 0.80f, 0.60f, 0.01f), Edge = C(0.30f, 0.60f, 0.50f, 1f), Body = C(0.022f, 0.110f, 0.085f, 0.24f) };
            Dress.Optics["glass_sight_front"] = new Dress.Optic { Over = open, Kind = Dress.OpticKind.Pane, Coat = C(0.16f, 0.62f, 0.38f, 0.26f), Edge = C(0.80f, 0.35f, 0.15f, 1f), Body = C(0.004f, 0.030f, 0.020f, 0.34f) };
            Dress.Optics["glass_magnifier"] = new Dress.Optic { Over = open, Kind = Dress.OpticKind.Coated, Coat = C(0.10f, 0.07f, 0.24f, 1f), Edge = C(0.18f, 0.12f, 0.30f, 1f), Body = C(0f, 0f, 0f, 1f) };
            Dress.Optics["glass_magnifier_front"] = new Dress.Optic { Over = open, Kind = Dress.OpticKind.Pane, Coat = C(0.30f, 0.20f, 0.70f, 0.22f), Edge = C(0.45f, 0.30f, 0.75f, 1f), Body = C(0.004f, 0.003f, 0.010f, 0.45f) };
        }

        /// <summary>
        /// Between the game's transport (Ibis) and its gunship (Chicane), whose armour all of it wore until 0.31: no 12.7 mm round could hurt the crew. Worked out with A\sim.py.
        /// Name, pierce armour and give, blast armour and give, points at which it comes off.
        /// </summary>
        private static void Tough()
        {
            Dress.Hard("pilot", 0f, 1.5f, 100f, 1f);
            Dress.Hard("root", 30f, 10f, 70f, 12f);
            Dress.Hard("cockpit_R", 50f, 6f, 80f, 8f, -200f); Dress.Hard("cockpit_F", 50f, 6f, 80f, 8f, -400f);
            Dress.Hard("canopyframe", 30f, 10f, 70f, 16f, -50f);
            Dress.Hard("nose", 30f, 6f, 70f, 8f, -100f); Dress.Hard("turretMount", 30f, 6f, 80f, 20f, -100f);
            foreach (string s in new[] { "_L", "_R" })
            {
                Dress.Hard("shoulder" + s, 30f, 8f, 80f, 14f, -100f); Dress.Hard("weaponbay" + s, 30f, 10f, 80f, 14f, -150f);
                Dress.Hard("engine" + s, 50f, 6f, 80f, 8f, -100f); Dress.Hard("intake" + s, 50f, 8f, 80f, 14f, -100f); Dress.Hard("exhaust" + s, 40f, 8f, 80f, 14f, -100f);
                Dress.Hard("wing" + s, 30f, 8f, 60f, 6f, -50f); Dress.Hard("elevator" + s, 30f, 8f, 60f, 14f, -60f);
                Dress.Hang("shoulder" + s, "root", "cockpit_R", "cockpit_R");       // the main wheels and gunners' windows: they don't go with the cockpit floor
                Dress.Hang("elevator" + s, "tailrotor", "tail_R", "tailrotor");     // the stabilator sits below, on the tail's end, not on top of the fin
            }
            // What is bolted to an engine lets go of it when it is torn out; else it hangs there by its intake. The base hangs its whole right side on the left engine and shoulder. The exhausts stand on the hull behind the cabin.
            foreach (string s in new[] { "_L", "_R" }) { Dress.Join("intake" + s, 1, "engine" + s, "engine" + s); Dress.Join("weaponbay" + s, 1, "engine" + s, "engine" + s); Dress.Join("weaponbay" + s, 2, "shoulder" + s); Dress.Join("wing" + s, 0, "engine" + s, "engine" + s); Dress.Join("exhaust" + s, 0, "engine" + s, "tail_F"); }
            Dress.Fold = ("tail_R", "tail_F", V(0f, 0.55f, -3.65f), 320000f);
            Dress.DoorsBack = "tail_F"; foreach (string s in new[] { "body", "hull_front", "hull_rear", "upper", "soar", "wings", "gear", "bare", "black", "dark", "interior" }) Dress.SingleSheets.Add(s);
            Dress.Hard("rotorhub", 60f, 12f, 90f, 10f, -100f); Dress.Hard("blade", 30f, 8f, 70f, 3f);
            // The top of the fin carries the tail rotor: as hard as the rest of the tail, and nothing turns without it. The blast armour is the base's: only the counting was wrong (BlastOnce).
            foreach (string t in new[] { "tail_F", "tail_R", "tailrotor", "tailfin" }) Dress.Hard(t, 35f, 15f, 80f, 24f, -80f);
            Tail.Carriers.Clear(); Tail.Carriers.Add("tailfin");
        }

        private static Dress.WheelNumbers Main(string side) => new Dress.WheelNumbers
        {
            Mark = "wheel_" + side, Turns = new[] { "main_wheel_" + side }, Rides = new[] { "gear_piston_" + side }, Arm = "gear_arm_" + side, Radius = 0.33f, Travel = 0.71f, Loaded = 0.21f, Firm = 0.10f, Breaks = 0.67f, Sleeve = "gear_cylinder_" + side, SleeveRoom = 0.027f, Spring = 256000f, LegTop = V(side == "L" ? -1.17f : 1.17f, 1.75f, 1.085f), Damper = 22000f, Mass = 60f, Brakes = true
        };

        private static void Define(AircraftDefinition d)
        {
            d.length = 19.76f; d.width = 16.36f; d.height = 5.13f;      // rotors turning, as the game measures room by these
            d.radarSize = 0.12f; d.value = 29.5f; d.aircraftParameters.rankRequired = 1; d.manpower = 4f; d.captureCapacity = 11;      // price and rank as the game's Ibis
            d.aircraftInfo.emptyWeight = 5350f; d.aircraftInfo.maxWeight = 9980f; d.aircraftInfo.maxSpeed = 295f; d.aircraftInfo.stallSpeed = 0f;
            d.aircraftParameters.maxSpeed = 82f; d.aircraftParameters.aircraftGLimit = 3f; d.aircraftParameters.DefaultFuelLevel = 1f;
        }

        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        private static void Look(string name, float r, float g, float b, float metal, float smooth) => Dress.Looks[name] = new Dress.Look { Colour = new Color(r, g, b), Metal = metal, Smooth = smooth };
    }
}
