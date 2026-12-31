using HarmonyLib;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// The game sends a blast's splinters from the burst towards the middle of a part once for every shape the part has, and takes off its points each time. The base's parts have one shape, ours up to three: a missile hurt the tail
    /// three times over. Only the shape the splinters meet first counts.
    /// </summary>
    internal static class BlastOnce
    {
        [HarmonyPatch(typeof(DamageEffects), nameof(DamageEffects.FragTrace)), HarmonyPrefix]
        private static bool First(Vector3 origin, Vector3 fragVector, Collider fragTarget)
        {
            if (fragTarget == null || !fragTarget.TryGetComponent(out AeroPart part) || !Heli.Is(part.parentUnit)) return true;
            fragTarget.GetComponents(shapes); if (shapes.Count < 2) return true;
            var ray = new Ray(origin, fragVector); float far = fragVector.magnitude, nearest = float.MaxValue; Collider first = null;
            foreach (Collider c in shapes) if (c.enabled && !c.isTrigger && c.Raycast(ray, out RaycastHit hit, far) && hit.distance < nearest) { nearest = hit.distance; first = c; }
            return first == fragTarget;      // none in the way: the game would find none either
        }
        /// <summary>The wave of a bomb asks every shape within its reach, too, and has no line of sight: of each part only the first shape.</summary>
        [HarmonyPatch(typeof(Shockwave.InfluencedObject), nameof(Shockwave.InfluencedObject.IsInteractable)), HarmonyPostfix]
        private static void Wave(ref Shockwave.InfluencedObject __instance, ref bool __result)
        {
            Collider c = __instance.collider; if (!__result || c == null || !c.TryGetComponent(out AeroPart part) || !Heli.Is(part.parentUnit)) return;
            c.GetComponents(shapes); foreach (Collider s in shapes) if (s.enabled && !s.isTrigger) { __result = s == c; return; }
        }
        private static readonly System.Collections.Generic.List<Collider> shapes = new System.Collections.Generic.List<Collider>();
    }
}
