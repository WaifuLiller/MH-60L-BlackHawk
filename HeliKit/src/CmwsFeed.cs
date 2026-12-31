using System.Collections.Generic;
using UnityEngine;

namespace HeliKit
{
    /// <summary>Tells the missile warning's logic (Cmws) what the game knows, for the player's own helicopter only. Goes on when no display is drawn.</summary>
    internal sealed class CmwsFeed
    {
        internal readonly Cmws Now = new Cmws();
        /// <summary>No weight on the wheels; without wheels, or lying on its side, it is down once it lies still with the ignition off.</summary>
        internal bool Flies { get; private set; }
        internal int Left => flares != null ? flares.ammo : 0;
        /// <summary>The helicopter's own power, whatever the indicator's knob says.</summary>
        internal bool Powered { get; private set; }
        private const float Settled = 0.5f, Down = 3f;      // s without weight on the wheels until it counts as flying; s lying still, ignition off, until it counts as down
        private readonly Aircraft craft; private readonly List<LandingGear> wheels = new List<LandingGear>(); private readonly float begun; private float weighed = float.NegativeInfinity, moved = float.NegativeInfinity, nextLook; private FlareEjector flares; private int tests = WarnerPanel.Tests;

        internal CmwsFeed(Aircraft a)
        {
            craft = a; begun = Time.timeSinceLevelLoad; WarnerPanel.Fresh();
            // In flight the parts are no longer children of the aircraft.
            foreach (UnitPart p in a.partLookup) if (p != null) foreach (LandingGear g in p.GetComponentsInChildren<LandingGear>(true)) if (!wheels.Contains(g)) wheels.Add(g);
        }

        internal void Step()
        {
            // The game destroys a wheel that breaks off. IsLanded() only when no wheel is left: it is true in a low slow hover too.
            WarnerPanel.Now = Time.unscaledTime; float time = Time.timeSinceLevelLoad; bool wheel = false; for (int i = 0; i < wheels.Count; i++) if (wheels[i] != null) { wheel = true; if (wheels[i].WeightOnWheel(0.05f)) { weighed = time; break; } }
            if (time - begun < Settled) return;      // only now it is known whether we began in the air: there is no start-up then
            if (craft.Ignition || !craft.IsLanded()) moved = time;      // for a helicopter lying on its side, wheels in the air
            bool flies = wheel ? time - weighed >= Settled && time - moved < Down : !craft.IsLanded();
            if (flares == null && time >= nextLook) { nextLook = time + 1f; if (craft.countermeasureManager == null || !craft.countermeasureManager.TryGetFlareEjector(out flares)) flares = null; }
            Flies = flies; Powered = craft.Ignition || flies; bool some = flares != null; Now.Armed = AutoFlares.On; Now.Begin(time, Powered && !WarnerPanel.Off, flies, some ? flares.ammo : -1, some ? flares.GetMaxAmmo() : 0); if (tests != WarnerPanel.Tests) { tests = WarnerPanel.Tests; Now.Test(); }
            List<Missile> known = craft.GetMissileWarningSystem()?.knownMissiles; Transform t = craft.cockpit.transform; Vector3 here = t.position;      // the list is the game's: never changed here
            if (known != null) for (int i = 0; i < known.Count; i++)
            {
                Missile m = known[i]; if (m == null || m.disabled || m.targetID != craft.persistentID || m.GetTotalBurnTime() <= 0f) continue;      // no motor: a guided shell, left out (our choice)
                Vector3 v = t.InverseTransformDirection(m.transform.position - here); Now.See(m.persistentID.Id, Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg, Mathf.Atan2(v.y, Mathf.Sqrt(v.x * v.x + v.z * v.z)) * Mathf.Rad2Deg);
            }
            Now.End();
        }
    }
}
