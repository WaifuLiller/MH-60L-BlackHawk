using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// The game starts every round of a physics step where the muzzle is now, and lets it make up for the time since it was really due (and, when its list of rounds is run after the gun, for a whole step more). The helicopter's own
    /// speed is in that too, so the round leaves the gun's line towards where the helicopter is going: 1 to 2.5 m at 80 m/s. Every round of our guns is put back onto the line of the gun, once, right after its first step: the
    /// streak and the hits both.
    /// </summary>
    internal static class RoundStart
    {
        [HarmonyPatch(typeof(BulletSim), nameof(BulletSim.AddBullet)), HarmonyPostfix]
        private static void Added(BulletSim __instance, float destructTimer) => Tracers.Fired(__instance.gun, __instance.bullets, destructTimer);
    }
}
