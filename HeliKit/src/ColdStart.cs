using HarmonyLib;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// The player's helicopter starts from cold wherever it stands. The game asks Aircraft.IsLanded, which means slower than 2.5 m/s over the sea bed: on a ship under way it takes a new helicopter for one in flight, gives it
    /// running engines (so the start-up sound never plays) and leaves out the cockpit's start-up. For these two questions the speed is that over the deck.
    /// And the cockpit listens for the first throttle from its second frame on only. A lever moved in the first was not heard: engines switched off, waiting for a first throttle that had been.
    /// </summary>
    [HarmonyPatch]
    internal static class ColdStart
    {
        /// <summary>Speed over the deck of the ship it came from, as long as it stands on it; otherwise the game's.</summary>
        private static float Speed(Aircraft a)
        {
            Hangar from = a.NetworkspawningHangar; if (from == null || !(from.attachedUnit is Ship) || a.radarAlt > a.definition.spawnOffset.y + 1f) return a.speed;      // the game's own line between deck and air
            return Mathf.Min(a.speed, (a.rb.linearVelocity - from.GetVelocity()).magnitude);
        }

        private static void Deck(Aircraft a, ref float was) { if (a == null || !Heli.Is(a) || a.Player == null) return; was = a.speed; a.speed = Speed(a); }

        [HarmonyPatch(typeof(TurbineEngine), "TurbineEngine_OnInitialize"), HarmonyPrefix]
        private static void Engine(TurbineEngine __instance, out float __state) { __state = float.NaN; Deck(__instance.aircraft, ref __state); }
        [HarmonyPatch(typeof(TurbineEngine), "TurbineEngine_OnInitialize"), HarmonyFinalizer]
        private static void EngineDone(TurbineEngine __instance, float __state) { if (!float.IsNaN(__state)) __instance.aircraft.speed = __state; }

        [HarmonyPatch(typeof(BootHandler), "Start"), HarmonyPrefix]
        private static void Boot(out float __state) { __state = float.NaN; if (GameManager.GetLocalAircraft(out Aircraft a)) Deck(a, ref __state); }
        [HarmonyPatch(typeof(BootHandler), "Start"), HarmonyFinalizer]
        private static void BootDone(BootHandler __instance, float __state)
        {
            if (float.IsNaN(__state) || !GameManager.GetLocalAircraft(out Aircraft a)) return; a.speed = __state;
            if (__instance.pilotState != null && __instance.pilotState.hasUsedThrottle) __instance.OnThrottleInit(false);      // it waits, and the throttle has been used
        }

        /// <summary>The sound with the film's first moment, also when the throttle came so early that the engines were never seen to be off.</summary>
        [HarmonyPatch(typeof(BootHandler), "OnThrottleInit"), HarmonyPostfix]
        private static void Go(BootHandler __instance) { if (__instance.aircraft != null && Heli.Is(__instance.aircraft)) StartSound.Of(__instance.aircraft)?.Begin(); }
    }
}
