using System.Collections.Generic;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// Whether a radar that sees us has also picked us as its target. The game tells that only of radars on the ground and on ships (OnRadarWarning.isTarget), and of a radar that stands apart from its launchers only once a missile flies.
    /// So: of an aircraft its own list of targets, the one it fires at; of a radar on the ground also the launchers around it. Both are the same on every machine of a multiplayer game.
    /// </summary>
    internal static class RadarLock
    {
        private const float Near = 300f;      // m from a radar to its launchers: the game looks no farther (Turret.SearchForRadar)

        internal static bool On(Unit radar, Aircraft us)
        {
            if (radar is Aircraft a) return a.weaponManager != null && a.weaponManager.CheckIsTarget(us);
            List<Unit> units = UnitRegistry.allUnits;
            for (int i = 0; i < units.Count; i++)
            {
                Unit u = units[i]; if (u == null || u.disabled || u is Aircraft || u is Missile || u.NetworkHQ != radar.NetworkHQ || u.weaponStations == null || (u.transform.position - radar.transform.position).sqrMagnitude > Near * Near) continue;
                for (int k = 0; k < u.weaponStations.Count; k++)
                {
                    WeaponStation s = u.weaponStations[k]; if (s == null || s.Turrets == null || !Guided(s.WeaponInfo)) continue;
                    for (int t = 0; t < s.Turrets.Count; t++) if (s.Turrets[t] != null && s.Turrets[t].GetTarget() == us && s.Turrets[t].GetWeaponStation() == s) return true;
                }
            }
            return false;
        }

        /// <summary>A missile that a radar has to guide or start.</summary>
        private static bool Guided(WeaponInfo w)
        {
            if (w == null || !w.missile || w.weaponPrefab == null) return false; MissileSeeker m = w.weaponPrefab.GetComponent<MissileSeeker>(); if (m == null) return false;
            string by = m.GetSeekerType(); return by == "SARH" || by == "ARH";
        }
    }
}
