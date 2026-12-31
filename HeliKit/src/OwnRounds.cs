using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// The game's rounds hit whatever is in their way, the helicopter they come from too. The stops and cones of our guns keep them clear of the hull and of blades up to 7 degrees below the hinge, but a hard push or roll brings the
    /// blades 8 to 9 degrees down, into the line of a gun held level, and every such round damaged them. For the first step of a round, the only one that can meet the own helicopter, the shapes of it that lie in the way are on the one
    /// layer the game's rounds do not see.
    /// </summary>
    internal static class OwnRounds
    {
        private const float Wide = 0.05f;      // metres round the line: the step bends it by its fall and drag, millimetres here
        private static readonly RaycastHit[] hits = new RaycastHit[64]; private static readonly List<GameObject> hidden = new List<GameObject>(); private static readonly List<int> layers = new List<int>();

        [HarmonyPatch(typeof(BulletSim.Bullet), nameof(BulletSim.Bullet.TrajectoryTrace)), HarmonyPrefix]
        private static void Before(BulletSim.Bullet __instance, Transform muzzle, WeaponInfo info, Unit owner, float deltaTime)
        {
            if (muzzle == null || owner == null || info == null) return;
            if (DoorGuns.Of(info) != null) Hide(owner, muzzle.position, __instance.velocity * (1.5f * deltaTime));
        }

        /// <summary>Whatever happens in between, the shapes come back.</summary>
        [HarmonyPatch(typeof(BulletSim.Bullet), nameof(BulletSim.Bullet.TrajectoryTrace)), HarmonyFinalizer]
        private static void After() { if (hidden.Count > 0) Show(); }

        /// <summary>
        /// The game fills a gun with spare belts up by whole belts and leaves the one that is in it, begun or empty: up to a belt too many, and at the end the display shows rounds the gun will not fire. Counted anew from the sum, by the
        /// game's own method. A reload under way is over with that, as the game's station already says; otherwise its end would put in a full belt on top.
        /// </summary>
        [HarmonyPatch(typeof(Gun), nameof(Gun.Rearm)), HarmonyPostfix]
        private static void Rearmed(Gun __instance)
        {
            if (__instance.maxMagazines <= 0 || DoorGuns.Of(__instance.info) == null) return; __instance.timeUntilReload = 0f; __instance.RebuildAmmoState(__instance.ammo);
        }

        internal static void Hide(Unit owner, Vector3 from, Vector3 path)
        {
            Show(); float length = path.magnitude; if (length < 1e-3f) return;
            int n = Physics.SphereCastNonAlloc(from, Wide, path / length, hits, length, ~(int)PhysicsLayers.ExclusionZonesMask);
            for (int i = 0; i < n; i++)
            {
                Collider c = hits[i].collider; hits[i] = default; if (c == null || !Shells.Own(owner, c)) continue;
                GameObject g = c.gameObject; if (g.layer == PhysicsLayers.ExclusionZones) continue;      // a second shape of the same part
                hidden.Add(g); layers.Add(g.layer); g.layer = PhysicsLayers.ExclusionZones;
            }
        }

        internal static void Show()
        {
            for (int i = 0; i < hidden.Count; i++) if (hidden[i] != null) hidden[i].layer = layers[i];
            hidden.Clear(); layers.Clear();
        }
    }
}
