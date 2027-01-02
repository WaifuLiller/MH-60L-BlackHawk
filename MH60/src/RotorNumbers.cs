using HeliKit;

namespace MH60
{
    /// <summary>
    /// Rotors, engines and stabilator of the MH-60L. Geometry, speeds and power are the real ones; what the game counts in its own way was chosen with
    /// MH60\tools\flysim.py, an offline copy of its flight code. The same numbers stand there under MH60: change both.
    /// </summary>
    internal static class RotorNumbers
    {
        internal static void Set()
        {
            Rotor.Blades = 4; Rotor.Anticlockwise = true;
            Rotor.Length = 7.80f; Rotor.HingeOffset = 0.381f;       // 8.18 m radius
            Rotor.Rpm = 258f; Rotor.BladeMass = 101f;               // gives the real blade's flapping inertia, 2050 kg m2
            // 0.05 is what a chord of 0.527 m comes to at a tenth of lift per degree, less the third that the game's three places along the blade add at the tip.
            Rotor.Lift = 0.05f; Rotor.Stall = 13f; Rotor.DragBase = 0.002f; Rotor.DragExponent = 0.2f; Rotor.Washout = 11.5f;
            Rotor.Collective = 12.3f; Rotor.CollectiveMin = 0f; Rotor.Cyclic = 13f; Rotor.PhaseLag = 10f; Rotor.StickRate = 3f;
            Rotor.SpringUp = 40000f; Rotor.SpringDown = 80000f;     // stiffer downwards: the blades hang 0.5 m at rest, clear of the cabin roof
            Rotor.FlapDamp = 24000f;
            Rotor.Power = 2300000f; Rotor.TorqueLimit = 120000f; Rotor.Friction = 3000f;      // up to 2.53 MW, the real gearbox's limit
            Rotor.VortexSpeed = 4f; Rotor.VortexStrength = 12f;     // the Chicane's 25 is harsh for a rotor with a real downwash of 14 m/s
            Rotor.DetachOnEject = false; Rotor.HubDrag = 1.4f;
            Rotor.EnginePower = 1410000f; Rotor.FuelBurn = 0.108f;
            // GE's data sheet for the T700-GE-701C: 0.459 to 0.462 lb per shp and hour at 1,662 to 1,890 shp, met within 2 %. The 170 lb/h of an engine without load is an ASSUMPTION; nothing published was found below 1,662 shp. Both in the hover at 7.3 t: about 470 kg/h.
            FuelBurn.Idle = 0.0214f; FuelBurn.PerWatt = 6.17e-8f;
            Rotor.WarnRpm = 232f; Rotor.GaugeRpm = 270f;            // horn at 90 %
            Rotor.HoverThrottle = 0.65f;
            // Set against the flight manual's power table, 0 to 155 kt at 7.3 and 9.1 t (flight): within 3 % of torque. The gearbox may give 120 % up to 40 kt and 100 % from 80 kt.
            Rotor.DownwashFactor = 1.5f; Rotor.DragRise = 145f; Rotor.DragRiseFrom = 0.22f; Rotor.FastPower = 0.82f; Rotor.ClimbLoss = 0.28f; Rotor.LeverTime = 0.15f; Rotor.Shudder = 1f;
            Rotor.Ease = 0.5f;        // the lean in the hover from 3 to about 1.5 degrees, as the author wants it; the real one has 2 to 3 in flight records, 1 to 2.5 in films
            Tail.FinShare = 0.3f; Tail.SideAir = 400f; Tail.Astern = 0.9f;

            // Folding, for a ship's lifts: about the two real pins, one of which is pulled. Clear of hull, head and each other all the way (work\fold\m1.py)
            RotorFold.Parked = 45f; RotorFold.Pin = 0.364f; RotorFold.Blades = new[]
            {
                new RotorFold.Blade { Swing = -45f, Roll = -55f, SwingFrom = 0.3f, SwingTo = 0.86f, RollFrom = 0.52f, RollTo = 0.96f, Side = -0.052f },
                new RotorFold.Blade { Swing = 45f, Roll = -55f, SwingFrom = 0.34f, SwingTo = 0.9f, RollFrom = 0.56f, RollTo = 1f, Side = 0.052f },
                new RotorFold.Blade { Swing = 125f, Roll = -65f, SwingFrom = 0.04f, SwingTo = 0.86f, RollFrom = 0.5f, RollTo = 0.96f, Side = 0.052f },
                new RotorFold.Blade { Swing = -125f, Roll = -50f, SwingFrom = 0f, SwingTo = 0.82f, RollFrom = 0.46f, RollTo = 0.92f, Side = -0.052f },
            };
            Tail.Parked = 42f;
            Tail.Area = 8.8f; Tail.Power = 480000f;                 // up to 17 kN; the real one tops out near 13, but the game's loses more when the rotor slows
            Tail.Gearing = 4.62f; Tail.Pedal = 9000f; Tail.FinAngle = 4f;
            Tail.BlurPlanes = new[] { -0.024f, 0.024f }; Tail.BlurFrom = 0.12f; Tail.BlurTo = 1.70f; Tail.BlurHalf = 0.02f;      // the two crossed pairs; as in blender\tail_blur.py

            // What is seen to move at the rotors: tools\swash\split.py has the same places. Tail blades: 22 degrees at full left pedal, 10, -2 at full right, simulation figures after NASA's GenHel (TU Delft thesis, table 2.1).
            HeadLinks.On = true; HeadLinks.Horn = new UnityEngine.Vector3(-0.204f, 0f, 0f); HeadLinks.RodFoot = -0.615f; HeadLinks.RingAt = -0.63f; HeadLinks.Scissors = new[] { 121.83f, -58.17f };      // the swashplate: tools\swash\plate.py
            HeadLinks.Mast = new UnityEngine.Vector2(0.130f, -0.483f); HeadLinks.Elbow = new UnityEngine.Vector2(0.315f, -0.435f); HeadLinks.Lug = new UnityEngine.Vector2(0.420f, -0.570f);
            TailPitch.Middle = 10f; TailPitch.Each = 12f; TailPitch.Horn = 0.098f; TailPitch.Axes = new[] { -0.024f, 0.024f, -0.024f, 0.024f };

            Stabilator.On = true; Stabilator.Rod = ("stab_rod", "stab_sleeve"); Stabilator.Down = 40f; Stabilator.Up = 8f; Stabilator.Cruise = -3f; Stabilator.From = 15f; Stabilator.To = 41f;      // 30 to 80 knots
            Stabilator.Lever = 10f; Stabilator.PitchRate = 0.2f; Stabilator.Speed = 12f;
        }
    }
}
