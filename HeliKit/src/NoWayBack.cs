using HarmonyLib;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// A round that only just gets through something comes back to the helicopter that fired it. The game takes the armour twice over from what the round had and multiplies the speed by the rest: between once and twice the armour
    /// that is less than nothing, so the round flies backwards for up to a tenth of a second and hurts the cabin side beside the gun (a player's log of 2027-01-02: our 100 against an armour of about 70). Such a round is spent instead.
    /// The rest is the game's own sum. Only for what our helicopter fires.
    /// </summary>
    internal static class NoWayBack
    {
        [HarmonyPatch(typeof(DamageEffects), nameof(DamageEffects.ArmorPenetrate)), HarmonyPrefix]
        private static bool Through(Vector3 position, Vector3 velocity, float muzzleVelocity, float pierceDamage, float blastDamage, PersistentID dealerID)
        {
            if (!UnitRegistry.TryGetUnit(dealerID, out Unit from) || !Heli.Is(from)) return true;
            if (blastDamage > 0f) DamageEffects.BlastFrag(blastDamage, position, dealerID, PersistentID.None);
            for (int i = 0; i < 10 && velocity.sqrMagnitude > muzzleVelocity * muzzleVelocity * 0.1f && Physics.Linecast(position, position + velocity * 0.1f, out RaycastHit hit, ~(int)PhysicsLayers.ExclusionZonesMask); i++)
            {
                IDamageable met = hit.collider.gameObject.GetComponent<IDamageable>(); if (met == null) break;
                float pierce = Mathf.Max(Vector3.Dot(velocity.normalized, -hit.normal), 0.5f) * pierceDamage * (velocity.magnitude / muzzleVelocity);
                met.TakeDamage(pierce, 1f, 0f, 0f, 0f, dealerID);
                float left = pierce - met.GetArmorProperties().pierceArmor * 2f; if (left <= 0f) break;
                velocity *= left / pierce; position = hit.point + 0.1f * velocity.normalized;
            }
            return false;
        }
    }
}
