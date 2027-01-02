using System.Linq;
using HeliKit;

namespace MH60
{
    /// <summary>The MH-60L's window guns and store places. Field of fire from the Army manual (TM 1-1520-237-10, chapter 4). MH60\tools\check_guns.py reads this file: keep one number per line and the cones and wings as they are written.</summary>
    internal static class GunNumbers
    {
        internal static void Set()
        {
            // --- the window: degrees from straight out of the side
            DoorGunSettings.Forward = 85f;
            DoorGunSettings.Aft = 75f;
            DoorGunSettings.Up = 1.5f;
            DoorGunSettings.Down = 70f;
            DoorGunSettings.TraverseRate = 60f;      // a man swinging it, a little quicker than the game's mount
            DoorGunSettings.ElevationRate = 45f;
            // Never fire into these: heading from the nose (right side, the left mirrors it), elevation, half angle.
            DoorGunSettings.Blind = new[]
            {
                new DoorGunSettings.Cone(154f, -46f, 26.5f),      // main wheel and its leg
                new DoorGunSettings.Cone(0f, 60f, 61.5f),         // blades drooping over the nose
                new DoorGunSettings.Cone(-60f, -35f, 62f),        // the long fairings along the sill, the probe and the foot of the main leg: ahead and below
            };

            // --- the stub wings: the curved one with one weapon a side, and the one with a straight tube, which has room for a second further out, as soon as something is to hang there. Measured in photos (blender\wings.py, tubewing.py).
            // Weights: 148 lb a side for the MLASS, 721 lb for the whole ESSS with its fittings (compositesworld, airpower.at). Drag is an estimate: a thick short wing that carries next to nothing, and a bare tube across the wind. What is left of Dress.Part's 25 and 12 kg stays on without a wing.
            StoresSettings.Wings = new[]
            {
                new StoresSettings.Wing
                {
                    Name = "curved", Takes = new[] { "inner" },
                    Parts = new[] { ("wing", 67f, 0.12f, 0.2f), ("wingtip", 0f, 0f, 0f) },
                    Boxes = RopeNumbers.Curved,
                },
                new StoresSettings.Wing
                {
                    Name = "tube", Pieces = new[] { "esss_tube_", "col_tube_" }, Takes = new[] { "inner", "outer" },
                    Parts = new[] { ("wing", 100f, 0.10f, 0.2f), ("wingtip", 63f, 0.12f, 0f) },
                    Boxes = RopeNumbers.Tube,
                },
            };
            // How far the guns swing with a wing on. The real mount has a stop with one position for the bare wings and another for what hangs there (TM 1-1520-237-10, 4.15.2, no degrees given); these are worked out from each weapon's measured size, the barrels' own thickness,
            // the spread and our own speed (check_guns.py proves them). Degrees from the nose at the inner and at the outer place; Under: the cone to the rear and below kept clear of it at the inner place. 90 at most: behind that are the men in the doors.
            StoresSettings.Bare = 90f;
            StoresSettings.Worst = new GunReach(70f, 78f);      // any other weapon: room for the widest, deepest and longest of all in one box
            StoresSettings.Under = new DoorGunSettings.Cone(124f, -68f, 0f);
            StoresSettings.Rooms = new[]
            {
                new GunReach.Room { Weapon = "RocketPod1_single", Inner = 75f, Outer = 85f, Under = 40f },
                new GunReach.Room { Weapon = "RocketPod1_triple", Inner = 75f, Outer = 85f, Under = 40f },
                new GunReach.Room { Weapon = "Rocket2_4Pod", Inner = 75f, Outer = 82f, Under = 55f },
                new GunReach.Room { Weapon = "AGM1_double_compact", Inner = 90f, Outer = 90f, Under = 0f },
                new GunReach.Room { Weapon = "AGM1_quad", Inner = 90f, Outer = 90f, Under = 0f },
                new GunReach.Room { Weapon = "AGM_scanner1_double_compact", Inner = 90f, Outer = 90f, Under = 0f },
                new GunReach.Room { Weapon = "ATGM1_quad", Inner = 90f, Outer = 90f, Under = 0f },
                new GunReach.Room { Weapon = "IRMS1_double", Inner = 90f, Outer = 90f, Under = 0f },
                new GunReach.Room { Weapon = "IRMS1_triple", Inner = 90f, Outer = 90f, Under = 0f },
                new GunReach.Room { Weapon = "Gunpod12.7mm", Inner = 90f, Outer = 75f, Under = 66f },
            };
            // What the chute lies on (blender\m134_mount.py RIDGE, SILL): x, lowest middle of the chute, z, half width.
            Ladder.Ridge = new[]
            {
                new UnityEngine.Vector4(1.60f, 1.140f, 1.78f, 0.045f), new UnityEngine.Vector4(1.55f, 1.140f, 1.782f, 0.045f), new UnityEngine.Vector4(1.505f, 1.105f, 1.79f, 0.05f), new UnityEngine.Vector4(1.48f, 1.088f, 1.812f, 0.058f), new UnityEngine.Vector4(1.19f, 1.043f, 2.08f, 0.058f),
            };
            Ladder.Sill = new UnityEngine.Vector2(1.1705f, 1.225f);
            DoorGunSettings.FeedFrom = new UnityEngine.Vector3(1.13f, 1.215f, 1.90f); DoorGunSettings.FeedBox = new UnityEngine.Vector3(1.06f, 0.765f, 1.74f); DoorGunSettings.FeedRise = 0.28f; DoorGunSettings.FeedBack = 0.085f;      // blender\gunner.py CH, as Grip and Feed below

            // --- the guns: rounds a minute, rounds before reloading, spare loads, seconds to reload, empty kg, ...
            DoorGunSettings.Guns = new[]
            {
                new DoorGunSettings.Gun
                {
                    Id = "M134", Name = "7.62mm M134 Minigun", Short = "M134", Text = "Six-barrelled gun in the gunner's window, 6,000 rounds a minute. Fires at soft targets by itself; select it to fire it yourself. Hold Switch View for the gunner's seat.",
                    Rate = 6000f, Belt = 4000, Spare = 0, Reload = 0f, Empty = 184f, Speed = 850f, Range = 1200f, Spread = 4f, Recoil = 12f, Tracer = 10, TracerSize = 1.1f, Surface = 0.15f, Air = 0.08f, Cost = 0.10f,
                    Pitch = 1.10f, Volume = 0.85f, Muzzle = 0.75f, Rotary = true, Spin = 6000f, Sound = "m134",
                    Fire = 1f, Grip = new UnityEngine.Vector3(0.082f, -0.012f, -0.345f), Feed = new UnityEngine.Vector3(-0.080f, -0.100f, -0.105f),
                    // Measured on the model (m134\gun\README.md): the cases leave the big horn's mouth. The links come out of the same horn, as the author wants it: from anywhere else they seem to fall out of nothing. 1.8 cm inside the mouth, so that they are seen coming out.
                    Drop = new UnityEngine.Vector3(-0.135f, -0.0239f, 0.0589f), Throw = new UnityEngine.Vector3(-2.45f, -2.28f, -0.54f), Links = new UnityEngine.Vector3(-0.135f, -0.0239f, 0.0589f), LinksThrow = new UnityEngine.Vector3(-1.9f, -1.8f, -0.42f),
                },
            };
            // The gunship's way: the same minigun pinned straight ahead on its mount, the pair fired by the pilot. Last in the list, so that nothing before it moves. check_guns.py shoots this too.
            DoorGunSettings.Guns = DoorGunSettings.Guns.Append(DoorGunSettings.Guns.First(g => g.Id == "M134").Pinned("M134F", "7.62mm M134 Minigun, Locked", "M134 FWD",
                "Locked straight ahead: aim with the nose. A pair fires together. No gunner.")).ToArray();
            DoorGunSettings.Guns.Last().Empty = 71f;      // without the gunner, and 4 kg less for the fixed gun (Dillon: 25.8 against 30.0 kg)
            DoorGunSettings.RoundMass = 0.03f;      // one linked 7.62 x 51 round
            DoorGunSettings.Pierce = 100f;          // as the game's own 7.5 mm
            DoorGunSettings.Armor = 2f;             // the heaviest armour class a gunner thinks worth shooting at

            // --- stores
            string[] wing = { "RocketPod1_single", "RocketPod1_triple", "Rocket2_4Pod", "AGM1_double_compact", "AGM1_quad", "AGM_scanner1_double_compact", "ATGM1_quad", "IRMS1_double", "IRMS1_triple", "Gunpod12.7mm" };
            StoresSettings.Inner = wing;
            StoresSettings.Outer = wing;
            StoresSettings.Front = new[] { "Troopsx8_UtilityHelo1_F" };
            StoresSettings.Rear = new[] { "Troopsx8_UtilityHelo1_R" };
            StoresSettings.Hook = new[] { "CargoHook" }; StoresSettings.HookOwn = true;
            StoresSettings.TroopScale = 0.75f;      // the game's squad sits 1.8 m high, the cabin is 1.38
            StoresSettings.TroopFloor = 0.60f;      // their boots are 7 cm below their origin at this size, less 4 for the floor
            StoresSettings.TroopFront = 0.61f;
            StoresSettings.TroopRear = -1.20f;
            SquadNumbers.Set();
            StoresSettings.Loads = new[]
            {
                new StoresSettings.Load { Name = "Assault", Dircm = true, Front = "Troopsx8_UtilityHelo1_F", Gun = "M134", Fuel = 0.75f },
                new StoresSettings.Load { Name = "Gunship", Outer = "RocketPod1_triple", Inner = "AGM1_quad", Gun = "M134", Fuel = 0.75f },
                new StoresSettings.Load { Name = "Gunship, Guns Forward", Outer = "RocketPod1_triple", Inner = "AGM1_quad", Gun = "M134F", Fuel = 0.75f, Computer = false },
                new StoresSettings.Load { Name = "Rockets", Outer = "IRMS1_double", Inner = "RocketPod1_triple", Gun = "M134", Fuel = 0.75f },
                new StoresSettings.Load { Name = "Fast Ropes", Dircm = true, Ropes = true, Gun = "M134", Fuel = 0.75f, Computer = false },
                new StoresSettings.Load { Name = "Anti-Armour", Outer = "AGM1_quad", Inner = "AGM1_quad", Gun = "M134", Fuel = 0.75f },
            };
        }
    }
}
