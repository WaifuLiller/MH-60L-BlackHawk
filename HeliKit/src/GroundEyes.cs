using System.Collections.Generic;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// Which ground vehicles measure our distance with a laser. The game has no range finders; real vehicles that aim by eye mostly do, and use them right before they shoot.
    /// So: an enemy vehicle has picked us as its target, has turned a turret to us and sees us. Targets and turrets are the same on every machine of a multiplayer game. Friends never count, nor do units of no side.
    /// Not: launchers that aim by radar or do not aim at all, lasers against missiles. Guns and launchers on a stand are buildings to the game and are left out too, as are ships.
    /// </summary>
    internal sealed class GroundEyes
    {
        private const float Turned = 5f;      // degrees between the turret and where it wants to aim

        private readonly Aircraft craft; private readonly Dictionary<Turret, bool> finders = new Dictionary<Turret, bool>();
        internal GroundEyes(Aircraft a) { craft = a; }

        internal bool On(GroundVehicle v)
        {
            if (v == null || v.disabled || craft.NetworkHQ == null || v.NetworkHQ == null || v.NetworkHQ == craft.NetworkHQ || v.weaponStations == null) return false;
            for (int i = 0; i < v.weaponStations.Count; i++)
            {
                List<Turret> turrets = v.weaponStations[i]?.Turrets; if (turrets == null) continue;
                for (int k = 0; k < turrets.Count; k++)
                {
                    Turret t = turrets[k]; if (t == null || !t.enabled || t.GetTarget() != craft || t.GetAimError() > Turned) continue;
                    if (!finders.TryGetValue(t, out bool has)) finders.Add(t, has = Has(t));
                    if (has && craft.LineOfSight(t.transform.position, 1000f)) return true;
                }
            }
            return false;
        }

        private static bool Has(Turret t)
        {
            if (t.firesWithoutAiming) return false;
            foreach (WeaponStation s in t.GetWeaponStations())
            {
                WeaponInfo w = s?.WeaponInfo; if (w == null) continue;
                if (w.gun) return true;
                if (!w.missile || w.weaponPrefab == null) continue; MissileSeeker m = w.weaponPrefab.GetComponent<MissileSeeker>(); if (m == null) continue;      // not Missile.seeker: that is filled only once the missile is there
                string by = m.GetSeekerType(); if (by == "ARH" || by == "SARH" || by == "ARAD") continue; return true;
            }
            return false;
        }
    }
}
