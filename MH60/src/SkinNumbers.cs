using System;
using System.Linq;
using HeliKit;
using UnityEngine;

namespace MH60
{
    /// <summary>
    /// What can be changed on the Black Hawk with a click in the aircraft menu, the author's list of 2026-12-29. Pieces by their names in the model, places in model space (m). MH60\tools\skintest tries all of it on the model.
    /// To add one: a line with its pieces, each a piece of its own in the model, and the spot to click when it is off. As soon as the model has the pieces it answers; before that the line does no harm. For example
    ///   Off("cutters", "Wire cutters", new[] { "wire_cutter_top", "wire_cutter_low" }, Foot(V(0f, 2.2f, 2.9f), 0.15f));
    /// Pieces of the kind "gun" are switched on the mount (Dress.BySkin), as the sight and the magnifier are.
    /// </summary>
    internal static class SkinNumbers
    {
        internal static void Set(Func<bool> pilotDoorsOff, Func<bool> doorsOpen)
        {
            SkinTable.Choices.Clear(); string[] ways = { "loops", "bags", "floor" };

            // --- the doors start as the two older settings say
            Add(new SkinTable.Choice { Id = "pilot_doors", Name = "Cockpit doors", Start = () => pilotDoorsOff() ? 1 : 0, Feet = new[] { Foot(V(1.08f, 1.45f, 2.95f), 0.38f), Foot(V(-1.08f, 1.45f, 2.95f), 0.38f) },
                Versions = new[] { Of("on", "on", "cockpit_door_L", "cockpit_door_R", "glass_cockpit_door_L", "glass_cockpit_door_R", "door_in_L", "door_in_R"), Of("off", "taken off") } });
            CabinSound.Open = craft => SkinLook.Wears(craft, SkinTable.Find("pilot_doors"), 1);
            SkinTable.Split["cabin_doors"] = new[] { "cabin_door_L", "cabin_door_R" };      // one choice for both, up to 1.4.2
            foreach (int side in new[] { CabinDoors.Left, CabinDoors.Right })
            {
                string s = side == CabinDoors.Left ? "_L" : "_R";
                Add(new SkinTable.Choice { Id = CabinDoors.Choice(side), Name = side == CabinDoors.Left ? "Left cabin door" : "Right cabin door", Start = () => doorsOpen() ? 0 : 1, Also = new[] { "sliding_door" + s, "glass_sliding_door" + s, "sliding_in" + s },
                    Versions = new[] { Of("open", "open"), Of("shut", "shut") }, Wear = (craft, v, atOnce) => { if (craft.TryGetComponent(out HeliBody b)) b.Tell(side, v == 0, atOnce); },
                    Can = (craft, v) => v == 0 || !craft.TryGetComponent(out HeliBody b) || (b.HeldDoors & side) == 0, Why = "stays open with ropes or men in it" });
            }

            // --- there or not
            // Where the hull below would be bare, a cover comes with "off" (tools/pack_covers.py), and that is what is clicked to get the part back.
            Covered("probe", "Refuelling probe", 1 << 16, new[] { "refuel_probe" }, 1 << 20, new[] { "probe_cap" });
            Off("hoist", "Rescue hoist", new[] { "hoist" }, Foot(V(1.05f, 2.15f, 0.35f), 0.20f));
            Off("radar", "Nose radar", new[] { "radar_housing" }, Foot(V(0f, 1.10f, 4.50f), 0.25f));
            Off("cross", "Cross antenna", new[] { "cross_antenna" }, Foot(V(0.19f, 2.44f, 1.63f), 0.14f));
            Off("pod", "Sensors over the windscreen", new[] { "windscreen_pod" }, Foot(V(0f, 2.02f, 3.15f), 0.18f));
            Off("frames", "Side sensor frames", new[] { "side_frame_L", "side_frame_R" }, Foot(V(1.15f, 1.75f, 2.20f), 0.16f), Foot(V(-1.15f, 1.75f, 2.20f), 0.16f)).Versions[0].Brass = 1 << 17;
            Off("rail", "Rail antenna", new[] { "tail_rail_L" }, Foot(V(-0.40f, 0.85f, -4.60f), 0.20f));
            Off("number", "Window number", new[] { "number_sliding_door_L", "number_sliding_door_R" }, Foot(V(1.195f, 1.325f, -0.535f), 0.15f, "sliding_door_R"), Foot(V(-1.195f, 1.325f, -0.535f), 0.15f, "sliding_door_L")).Thin = true;
            // They hold the wings: with a wing on they are there, whatever was chosen, and off again without it.
            SkinTable.Choice horns = Covered("horns", "Wing roots", 1 << 18, new[] { "wing_root_horn_L", "wing_root_horn_R", "wing_root_aerial_L", "wing_root_aerial_R" }, 1 << 19, new[] { "strut_cover_L", "strut_cover_R" });
            horns.Can = (craft, v) => v == 0 || !craft.TryGetComponent(out StubWings w) || !w.Shown; horns.Why = "needed by the wings";
            horns.Tucked = new[] { "wing_root_aerial_L", "wing_root_aerial_R" }; horns.Tuck = craft => craft.TryGetComponent(out StubWings w) && w.Shown;      // the fin and rod on the roots would stick out of the wing's cover

            // How the fast ropes are put away. They draw themselves and ask for the version (RopeWeapon.Choose), so there is no piece to name and the feet are what is clicked. Without ropes none is possible and nothing answers.
            Add(new SkinTable.Choice { Id = RopeStore.Choice, Name = "Fast ropes", Why = "no other way to put them away", Can = (craft, v) => Ropes.Can(craft, ways[v]), Versions = new[] { Of(ways[0], "in loops"), Of(ways[1], "in bags"), Of(ways[2], "on the floor") },
                Feet = new[] { Foot(V(1.40f, 0.95f, -0.80f), 0.36f), Foot(V(-1.40f, 0.95f, -0.80f), 0.36f), Foot(V(1.36f, 0.75f, -0.77f), 0.32f), Foot(V(-1.36f, 0.75f, -0.77f), 0.32f), Foot(V(0.70f, 0.70f, 0f), 0.36f), Foot(V(-0.70f, 0.70f, 0f), 0.36f) }, FootOf = new[] { 0, 0, 1, 1, 2, 2 } });

            // --- the menu's own lists: names, weight and price are theirs
            Add(new SkinTable.Choice { Id = "dircm", Name = "Jammer turrets", Place = "Infrared Countermeasures", Versions = new[] { Of("none", "none", "roof_box", "belly_patch"), Of("fitted", "fitted", "dircm_roof_base", "dircm_roof_glass", "dircm_roof_yaw", "dircm_roof_head", "dircm_belly_base", "dircm_belly_glass", "dircm_belly_yaw", "dircm_belly_head") } });

            // --- on the miniguns, both guns alike. Without the sight there is nothing to magnify behind: the magnifier and its bracket go with it, and come back as they were.
            SkinTable.Choice sight = Off("sight", "Gun sight", Both("sight", "sight_glass"), OnGun(0.025f, 0.205f, 0.050f, 0.09f)); sight.Can = (craft, v) => Miniguns(craft);
            Add(new SkinTable.Choice { Id = "magnifier", Name = "Magnifier", Feet = OnGun(0.078f, 0.225f, -0.060f, 0.07f), Thin = true,      // so small that the spot at its hinge answers too, whichever way it is swung
                Versions = new[] { Of("out", "swung out", Both("magnifier_out", "magnifier_out_glass")), Of("in", "behind the sight", Both("magnifier_in", "magnifier_in_glass")) }, Can = (craft, v) => Miniguns(craft) && SkinLook.Wears(craft, sight, 0) });
            foreach (string s in new[] { "L", "R" })
                Add(new SkinTable.Choice { Id = "gun_" + s, Name = s == "L" ? "Left door gun" : "Right door gun", Place = s == "L" ? "Left Door Gun" : "Right Door Gun", Feet = new[] { Foot(V(s == "L" ? -1.60f : 1.60f, 1.30f, 1.78f), 0.22f) },
                    Versions = new[] { Of("none", "none"), Of("M134", "M134", $"gun_M134_barrel_spin_{s}", $"gun_M134_body_{s}", $"gun_M134_mount_{s}", $"gun_M134_yoke_{s}") } });
        }

        private static string[] Both(params string[] pieces) => pieces.SelectMany(p => new[] { "gun_M134_" + p + "_L", "gun_M134_" + p + "_R" }).ToArray();
        /// <summary>The same spot on both guns, in the gun's own frame (x right, y up, z along the barrels); it is there only while the gun is.</summary>
        private static (Vector3, float, string)[] OnGun(float x, float y, float z, float radius) => new[] { Foot(V(-1.60f - z, 1.42f + y, 1.78f + x), radius, "gun_M134_body_L"), Foot(V(1.60f + z, 1.42f + y, 1.78f - x), radius, "gun_M134_body_R") };
        private static bool Miniguns(Component craft) => SkinLook.Carries(craft, "gun_M134_sight_");

        private static SkinTable.Version Of(string id, string name, params string[] shows) => new SkinTable.Version { Id = id, Name = name, Shows = shows };
        private static SkinTable.Choice Off(string id, string name, string[] pieces, params (Vector3, float, string)[] feet) { var c = new SkinTable.Choice { Id = id, Name = name, Feet = feet, Versions = new[] { Of("on", "on", pieces), Of("off", "off") } }; Add(c); return c; }
        private static SkinTable.Choice Covered(string id, string name, int brass, string[] pieces, int coverBrass, string[] cover) { SkinTable.Choice c = Off(id, name, pieces); c.Versions[0].Brass = brass; c.Versions[1].Shows = cover; c.Versions[1].Brass = coverBrass; return c; }
        private static void Add(SkinTable.Choice c) => SkinTable.Choices.Add(c);
        private static (Vector3, float, string) Foot(Vector3 at, float radius, string rides = null) => (at, radius, rides);
        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
    }
}
