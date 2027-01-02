using HeliKit;

namespace MH60
{
    /// <summary>How loud the MH-60's own rotor and engine sounds are. Heard, about 4 dB over the Chicane outside and 1 to 2 dB in the cockpit (measured with sfx\tools\level.py): the game's jets are 8 dB over its helicopters.</summary>
    internal static class SoundNumbers
    {
        internal static void Set() { HeliSound.RotorOut = 1f; HeliSound.RotorIn = 0.9f; HeliSound.Slap = 1f; HeliSound.SlapAlways = 0.9f; HeliSound.Turbine = 0.4f; HeliSound.Start = 2f; HeliSound.SlowRotor = true; WiperSound.Loud = 1f; }
    }
}
