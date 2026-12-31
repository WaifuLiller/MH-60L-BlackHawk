using System.Collections;
using HarmonyLib;
using UnityEngine;

namespace HeliKit
{
    /// <summary>Where a tank's fire stands and its leak drips, in the part's own space. The game puts both at the part's origin, which in this hull is inside the cabin. The fire's reach stays there: it burns what is round the tank.</summary>
    internal sealed class TankPlaces : MonoBehaviour { public Vector3 Fire, Leak; }

    /// <summary>An engine's fire leaves through its exhaust. When that is shot off, it comes out of the open end of the cowling instead of standing in the air behind it.</summary>
    internal sealed class EngineFire : MonoBehaviour
    {
        public UnitPart Exhaust; public Transform At; public Vector3 Bare; public Quaternion BareTurn;
        private void Awake() { if (Exhaust != null) Exhaust.OnDetach += Open; }
        private void OnDestroy() { if (Exhaust != null) Exhaust.OnDetach -= Open; }
        private void Open(UnitPart p) { if (At != null) At.SetLocalPositionAndRotation(Bare, BareTurn); }
    }

    /// <summary>What a damaged helicopter shows and does, where the game's own way does not fit ours. Pass to Harmony.PatchAll.</summary>
    internal static class HurtPatch
    {
        [HarmonyPatch(typeof(FuelTank), "IgnitionEffects"), HarmonyPostfix]
        private static void Fire(FuelTank __instance) { if (__instance.fireEffectSpawn != null && __instance.TryGetComponent(out TankPlaces p)) __instance.fireEffectSpawn.transform.localPosition = p.Fire; }
        [HarmonyPatch(typeof(FuelTank), "Fireball"), HarmonyPostfix]
        private static void Ball(FuelTank __instance) { if (__instance.fireballSpawn != null && __instance.TryGetComponent(out TankPlaces p)) __instance.fireballSpawn.transform.localPosition = p.Fire; }
        [HarmonyPatch(typeof(FuelTank), nameof(FuelTank.PunctureTank)), HarmonyPostfix]
        private static void Leak(FuelTank __instance) { if (__instance.leakSystem != null && __instance.TryGetComponent(out TankPlaces p)) __instance.leakSystem.transform.localPosition = p.Leak; }

        /// <summary>The game's tank fire never asks for fuel: it burned until nothing was left of the helicopter, long after its flames had faded. Ours ends soon after the tank is dry.</summary>
        [HarmonyPatch(typeof(FuelTank), "FuelTankFire"), HarmonyPrefix]
        private static bool Burn(FuelTank __instance) { if (!Heli.Is(__instance.aircraft) || !__instance.gameObject.activeInHierarchy) return true;      // the part, not the script: that one sleeps wherever somebody else flies it
            __instance.StartCoroutine(Burning(__instance, true)); return false; }
        /// <summary>The host burns it; the others only see when it goes out.</summary>
        [HarmonyPatch(typeof(FuelTank), nameof(FuelTank.UpdateStatus)), HarmonyPrefix]
        private static void Was(FuelTank __instance, out bool __state) => __state = __instance.onFire;
        [HarmonyPatch(typeof(FuelTank), nameof(FuelTank.UpdateStatus)), HarmonyPostfix]
        private static void Lit(FuelTank __instance, bool __state) { if (!__state && __instance.onFire && Heli.Is(__instance.aircraft) && !__instance.aircraft.IsServer && __instance.gameObject.activeInHierarchy) __instance.StartCoroutine(Burning(__instance, false)); }
        private const float After = 5f;      // s it goes on with what has soaked in
        private static readonly Collider[] near = new Collider[100];
        private static IEnumerator Burning(FuelTank t, bool hurts)
        {
            var second = new WaitForSeconds(1f); float dry = 0f;
            while (t.part != null && dry < After)
            {
                if (WaterManager.IsUnderWater(t.transform.position)) { if (t.fireParticles != null) t.fireParticles.ParentObjectCulled(); break; }
                if (t.aircraft != null && !t.aircraft.LocalSim && t.leakRate > 0f) t.fuelMass = Mathf.Max(t.fuelMass - t.leakRate, 0f);      // the leak runs only where it is flown
                int n = hurts ? Physics.OverlapSphereNonAlloc(t.transform.position, t.part.GetAverageRadius() * 1.5f, near) : 0;
                for (int i = 0; i < n; i++) if (near[i].TryGetComponent(out IDamageable d)) d.TakeDamage(0f, 0f, 1f, t.fireIntensity, 0f, PersistentID.None);
                dry = t.fuelMass <= 0f ? dry + 1f : 0f; yield return second;
            }
            t.onFire = false; DamageParticles p = t.fireParticles; if (p == null) yield break;
            foreach (DamageParticles.SystemBehaviour s in p.systemBehaviours) s.Stop(); if (p.fireLight != null) Object.Destroy(p.fireLight.gameObject);
        }
        /// <summary>An empty tank has nothing to burn.</summary>
        [HarmonyPatch(typeof(Unit), nameof(Unit.FuelTankStatus)), HarmonyPrefix]
        private static void Empty(Unit __instance, DamageableIndex partID, ref bool onFire)
        {
            // Asked where it is flown, for only there the fuel is known to the drop; the answer is the same for everybody.
            if (!onFire || !Heli.Is(__instance)) return; foreach (UnitPart p in __instance.partLookup) if (p != null && p.id.Equals(partID)) { if (p.TryGetComponent(out FuelTank t) && t.fuelMass <= 0f) onFire = false; return; }
        }

        /// <summary>A dead fan is slowed by the last push it had, however small: with the pedals near the middle its blades went on for two minutes. Blades have drag without push, too.</summary>
        [HarmonyPatch(typeof(DuctedFan), "FixedUpdate"), HarmonyPrefix]
        private static void Slow(DuctedFan __instance) { if (__instance.inoperable && __instance.rpm > 0f && Heli.Is(__instance.aircraft) && Mathf.Abs(__instance.currentThrust) < 0.35f * __instance.maxThrust) __instance.currentThrust = 0.35f * __instance.maxThrust; }
    }
}
