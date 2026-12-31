using HarmonyLib;

namespace HeliKit
{
    /// <summary>
    /// What an engine really burns: a share only to keep itself turning, and the rest in step with its power. The game takes the square of the power, so half power costs a quarter and a full tank lasts for hours.
    /// Our helicopter only. Pass this class to Harmony.PatchAll.
    /// </summary>
    internal static class FuelBurn
    {
        internal static float Idle, PerWatt;      // kg/s of one engine turning without load; kg/s more for each watt it gives. Idle 0 leaves the game's way

        /// <summary>kg/s now; 0 when it is shut down.</summary>
        internal static float Of(TurbineEngine e) => Idle <= 0f ? e.powerRatio * e.maxFuelConsumption : !e.operable || !e.hasFuel || e.aircraft == null || !e.aircraft.Ignition ? 0f : Idle * e.RPMRatio + PerWatt * e.currentPower;

        [HarmonyPatch(typeof(TurbineEngine), "UseFuel"), HarmonyPrefix]
        private static void Real(TurbineEngine __instance, ref float fuelConsumption) { if (Idle > 0f && Heli.Is(__instance.aircraft)) fuelConsumption = Of(__instance); }
    }
}
