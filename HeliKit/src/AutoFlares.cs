using System.Collections.Generic;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// Releases flares by itself while a heat-seeking missile the game warns of is after the player's helicopter: one a second, left and right in turn (the author's wish). Not for radar guided ones, which flares do nothing to.
    /// Only when the warning indicator shows R: power, start-up over, off the ground. Uses the game's own ejector, so count, sound and D follow by themselves. Flares released by hand count too: the next one waits a second after them.
    /// </summary>
    internal sealed class AutoFlares
    {
        internal static bool On = true; internal static float Every = 1f;      // settings; s between two flares
        private readonly Aircraft craft; private FlareEjector from; private float nextLook; private bool right = true; private int shown = -1;

        internal AutoFlares(Aircraft a) { craft = a; }

        /// <summary>may: in the air with power, all RIPPLE needs. ready: the indicator shows R.</summary>
        internal void Step(bool ready, bool may)
        {
            float time = Time.timeSinceLevelLoad; if (Rippling(may)) return; if (Pulling(time)) return;
            if (from == null) { if (time < nextLook && nextLook <= time + 1f) return; nextLook = time + 1f; if (craft.countermeasureManager == null || !craft.countermeasureManager.TryGetFlareEjector(out from)) { from = null; return; } }
            if (shown >= 0 && from.ammo != shown) { shown = -1; craft.countermeasureManager.UpdateHUD(); }      // the game counts a flare one step after it was released
            if (!On || !ready || from.ammo <= 0 || !FlareTurn.Due(time, from.lastEjectionTime, Every) || !Hunted()) return;
            if (!Online.Alone) { Pull(time); return; }
            int k = FlareTurn.Pick(from.ejectionPoints.Length, from.ejectionIndex, !right, i => from.ejectionPoints[i].transform != null && from.ejectionPoints[i].part != null && !from.ejectionPoints[i].part.IsDetached(), Right); if (k < 0) return;
            int group = from.ejectionGrouping, before = from.ammo; float last = from.lastEjectionTime;
            try { from.ejectionGrouping = 1; from.ejectionIndex = k; from.Fire(); } finally { from.ejectionGrouping = group; }
            if (from.lastEjectionTime == last) return;      // the game did not let it
            right = Right(k); shown = before; craft.RequestRearm();
        }

        // RIPPLE: the game's own trigger is held until all flares are gone, as if by hand, so together with others everybody sees them too.
        private bool rippling; private float askAgain;
        private bool Rippling(bool may)
        {
            if (!WarnerPanel.Ripple && !rippling) return false; byte? at = from != null ? Station() : null; if (from == null && WarnerPanel.Ripple && craft.countermeasureManager != null && craft.countermeasureManager.TryGetFlareEjector(out from)) at = Station();
            if (!WarnerPanel.Ripple || !may || craft.disabled || at == null || from.ammo <= 0)
            {
                WarnerPanel.Ripple = false; if (!rippling) return false; rippling = false; if (!craft.disabled) Release(); else holds = null; return true;
            }
            if (!rippling) { rippling = true; if (until < 0f) chosen = craft.countermeasureManager.activeIndex ?? at; until = -1f; holds = craft; }
            float now = Time.unscaledTime; if ((!craft.countermeasureTrigger || craft.countermeasureManager.activeIndex != at) && (now >= askAgain || askAgain > now + 1f)) { askAgain = now + 0.2f; craft.Countermeasures(true, at); } return true;      // a host far away takes a moment to answer
        }
        private void Release() { holds = null; craft.Countermeasures(GameManager.flightControlsEnabled && GameManager.playerInput.GetButton("Countermeasures"), chosen); craft.countermeasureManager.UpdateHUD(); craft.RequestRearm(); }
        /// <summary>The player has left this helicopter, or the mod is being unloaded.</summary>
        internal void Close() { if (!rippling) return; rippling = false; WarnerPanel.Ripple = false; if (craft != null && !craft.disabled) Release(); else holds = null; }

        // Together with others a flare thrown here alone would be seen by nobody else, the missile included, which flies at the host. So the game's own trigger is pulled for a moment, as its PopFlares does: it throws them by twos, so half as often.
        private const float Pull_ = 0.2f; private float until = -1f; private byte? chosen;
        private byte? Station() { var all = craft.countermeasureManager.countermeasureStations; for (int i = 0; i < all.Count; i++) if (all[i].countermeasures.Contains(from)) return (byte)i; return null; }
        private void Pull(float time)
        {
            if (craft.countermeasureTrigger || !FlareTurn.Due(time, Mathf.Max(from.lastEjectionTime, pulled), Every * from.ejectionGrouping)) return;
            byte? at = Station(); if (at == null) return; chosen = craft.countermeasureManager.activeIndex ?? at; pulled = time; until = time + Pull_; craft.Countermeasures(true, at); holds = craft;
        }
        private float pulled = -1f; private static Aircraft holds;
        /// <summary>The game lets the trigger go in every frame the player's key is up; not while ours is pulled.</summary>
        internal static bool Holds(Aircraft a) => holds != null && ReferenceEquals(holds, a);
        private bool Pulling(float time)
        {
            if (until < 0f) return false; if (time < until && time > until - 1f) return true;
            until = -1f; if (time < pulled) pulled = -1f; if (craft.disabled) { holds = null; return true; } Release(); return true;
        }

        private bool Right(int i) => craft.transform.InverseTransformPoint(from.ejectionPoints[i].transform.position).x > 0f;

        private bool Hunted()
        {
            List<Missile> known = craft.GetMissileWarningSystem()?.knownMissiles; if (known == null) return false;
            for (int i = 0; i < known.Count; i++) { Missile m = known[i]; if (m != null && !m.disabled && m.targetID == craft.persistentID && m.GetSeekerType() == "IR") return true; }
            return false;
        }
    }
}
