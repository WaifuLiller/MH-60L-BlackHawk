using System;
using UnityEngine;

namespace HeliKit
{
    /// <summary>Gives the nose radar the game's ground and the helicopter's flight. Only in the player's own, and only while a display shows its page.</summary>
    internal sealed class TerrainScan
    {
        internal readonly TerrainRadar Radar = new TerrainRadar(); private readonly Aircraft craft; private readonly UnitPart nose; private SkinLook skin;
        private static readonly int mask = (int)PhysicsLayers.StaticsMask | (int)PhysicsLayers.ShipsMask | (int)PhysicsLayers.WaterMask;      // what the game's own radar altimeter looks at
        private const float Top = 6000f;

        /// <summary>The choice in the airbase menu that takes the radar off, and the part it sits on.</summary>
        internal static string Choice = "radar", Part = "nose";

        internal TerrainScan(Aircraft a)
        {
            craft = a; foreach (UnitPart p in a.partLookup) if (p != null && p.name == Part) nose = p;
            Radar.Hit = (from, way, far) =>
            {
                float best = Physics.Raycast(Local(from), way, out RaycastHit h, far, mask) ? h.distance : -1f; if (way.y < 0f && from.y > 0f) { float sea = from.y / -way.y; if (sea < far && (best < 0f || sea < best)) best = sea; } return best;
            };
            Radar.Ground = (x, z) => Physics.Raycast(Local(new Vector3(x, Top, z)), Vector3.down, out RaycastHit h, Top, mask) ? Top - h.distance : 0f;
        }
        private static Vector3 Local(Vector3 p) => p + Datum.originPosition;

        internal static bool Wanted { get { foreach (int p in CockpitFit.Shown) if (p == Pages.Terrain) return true; return false; } }

        internal void Step(Flight f, bool flies)
        {
            f.Radar = Radar; if (skin == null) craft.TryGetComponent(out skin); f.RadarFitted = skin == null || skin.First(Choice); if (!Wanted || !flies || !f.RadarFitted) { Radar.Stop(); return; }
            Rigidbody rb = craft.CockpitRB(); if (rb == null) { Radar.Stop(); return; }
            Transform t = craft.cockpit.transform; GlobalPosition at = t.GlobalPosition(); Vector3 v = rb.linearVelocity; float speed = new Vector2(v.x, v.z).magnitude, track = speed > 3f ? Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg : f.Heading;
            // What the engines have left over goes into height; four fifths of it arrive.
            float spare = 0f; for (int i = 0; i < 2; i++) if (f.Engine[i] == Flight.Runs && f.Torque[i] > 0.05f) spare += f.Power[i] / f.Torque[i] - f.Power[i]; float can = Mathf.Max(v.y, 0f) + spare * 1000f * 0.8f / (Mathf.Max(f.Mass, 3000f) * 9.81f);
            Radar.Update(Time.deltaTime, new Vector3(at.x, at.y, at.z), speed, v.y, track, rb.angularVelocity.y * Mathf.Rad2Deg, Mathf.Max(0f, craft.radarAlt), can, nose == null || nose.IsDetached() || nose.hitPoints <= 0f);
        }
    }
}
