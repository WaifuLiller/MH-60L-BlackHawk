using HeliKit;

namespace UH60
{
    /// <summary>
    /// Rotors, engines and stabilator of the UH-60L. Geometry, speeds and power are the real ones (UH-60-research\uh60-1-airframe.md); what the game counts in its own way was chosen with
    /// UH60\tools\flysim.py, an offline copy of its flight code. The same numbers stand there under UH60: change both.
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
            // Set against the flight manual's power table, 0 to 155 kt at 7.3 and 9.1 t (E:\UH60\flight): within 3 % of torque. The gearbox may give 120 % up to 40 kt and 100 % from 80 kt.
            Rotor.DownwashFactor = 1.5f; Rotor.DragRise = 145f; Rotor.DragRiseFrom = 0.22f; Rotor.FastPower = 0.82f; Rotor.ClimbLoss = 0.28f; Rotor.LeverTime = 0.15f; Rotor.Shudder = 1f;
            Tail.FinShare = 0.3f; Tail.SideAir = 400f; Tail.Astern = 0.9f;

            Tail.Area = 8.8f; Tail.Power = 480000f;                 // up to 17 kN; the real one tops out near 13, but the game's loses more when the rotor slows
            Tail.Gearing = 4.62f; Tail.Pedal = 9000f; Tail.FinAngle = 4f;
            Tail.BlurPlanes = new[] { -0.024f, 0.024f }; Tail.BlurFrom = 0.12f; Tail.BlurTo = 1.70f; Tail.BlurHalf = 0.02f;      // the two crossed pairs; as in blender\tail_blur.py

            Stabilator.On = true; Stabilator.Down = 40f; Stabilator.Up = 9f; Stabilator.Cruise = -3f; Stabilator.From = 15f; Stabilator.To = 41f;      // 30 to 80 knots
            Stabilator.Lever = 8f; Stabilator.PitchRate = 0.2f; Stabilator.Speed = 12f;
        }
    }
}
