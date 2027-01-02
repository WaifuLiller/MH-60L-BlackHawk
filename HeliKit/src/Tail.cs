using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// The tail rotor: the base aircraft's DuctedFan with open blades. The marker tail_hub gives its place and, with its y axis, the way it pushes. The lever arm, and which way a pedal has to change the push,
    /// are worked out from the parts' weights, so they hold for either direction of the main rotor. The game's flight help adds the push that holds against the main rotor by itself.
    /// </summary>
    internal static class Tail
    {
        internal static float Area, Power;                  // m2; W, which sets the largest push: (2.4 Area Power2)^(1/3) N
        internal static float Gearing;                      // turns per turn of the main rotor. The AI takes less than 1000 rpm for a lost tail rotor
        internal static float Pedal;                        // N at full pedal
        internal static float FinShare;                     // N per (m/s)2 of forward speed the pedals' middle takes off for the fin; live
        internal static float SideAir;                      // N per m/s of air through the tail rotor along its push; live
        internal static float Astern;                       // share of the pedals lost flying backwards at 60 kt; live
        internal static float FinAngle;                     // degrees the fin is set to help the tail rotor in fast flight
        internal static readonly System.Collections.Generic.List<string> Carriers = new System.Collections.Generic.List<string>();      // parts it stands still without, besides the base's
        internal static float Parked;                       // degrees it stands at before it turns: with a blade straight aft it reaches into the wall of a ship's lift
        internal static bool SpinBack;                      // turns the blades the other way; only looks. Off: leading edge at the blade's own -x

        internal static float[] BlurPlanes;                 // m along the axis, against the push: where each pair of blades turns. Not set: the blades stay sharp at any speed
        internal static float BlurFrom, BlurTo, BlurHalf;   // m: inner and outer edge of the picture tail_blur_C; how far a disc's front and back lie from its middle

        internal static void Fit(Aircraft craft, AircraftDefinition basis, AircraftDefinition def, Encyclopedia e)
        {
            DuctedFan f = craft.GetComponentsInChildren<DuctedFan>(true).Single(); Model.Mark hub = Dress.Mark("tail_hub"); if (hub == null) throw new Exception("no marker tail_hub");
            if (Area <= 0f || Gearing <= 0f) throw new Exception("the tail rotor's numbers are not set");
            Vector3 at = Dress.World(hub.At), push = hub.Turn * Vector3.up;

            // Turning force about the upright axis for 1 N of push, about the centre of mass with full tanks.
            float turn = Vector3.Cross(at - Centre(craft), push).y; int against = Rotor.Direction;      // what is needed: the hull wants to turn against its rotor
            if (Mathf.Sign(turn) != against) throw new Exception($"the tail rotor pushes the wrong way for a rotor turning {(Rotor.Anticlockwise ? "anticlockwise" : "clockwise")}: tail_hub's y axis is {push}");
            float arm = Mathf.Abs(turn);

            f.criticalParts = f.criticalParts.Concat(Carriers.Select(n => (UnitPart)(Dress.Get(n) ?? throw new Exception("no part " + n + " for the tail rotor")))).Distinct().ToArray();
            f.area = Area; f.nominalPower = Power; f.gearing = Gearing;
            // Full push at the normal speed, a little above which the governor holds the rotor; the game caps the speed here.
            f.maxRPM = Rotor.Rpm * Gearing; f.rpmThreshold = f.maxRPM * 0.6f;
            f.yawCoef = Mathf.Sign(turn) * Pedal;           // right pedal is positive, and so is a turn to the right
            f.thrustVector.SetPositionAndRotation(at, Quaternion.LookRotation(push, Mathf.Abs(push.y) < 0.9f ? Vector3.up : Vector3.forward));
            foreach (HeloControlsFilter c in craft.GetComponentsInChildren<HeloControlsFilter>(true)) { c.tailRotor = null; c.tailRotorDist = arm; }      // RotorPatch.Trim does it, with more in the sum
            foreach (AutopilotHelo a in craft.GetComponentsInChildren<AutopilotHelo>(true)) a.tailRotor = f;
            foreach (RotorTune r in craft.GetComponentsInChildren<RotorTune>(true)) { r.Fan = f; r.Arm = arm; r.Pedal = f.yawCoef; }
            Blades(craft, f, at, push); Fin(craft, turn);

            float rpm = f.maxRPM, most = Mathf.Pow(2.4f * Area * Power * Power, 0.3333f);
            if (rpm < 1050f) Heli.Log.LogWarning($"{Heli.Key}: tail rotor at {rpm:0} rpm, the AI thinks it lost below 1000.");
            Heli.Log.LogInfo($"{Heli.Key}: tail rotor {rpm:0} rpm, up to {most / 1000f:0.0} kN towards {push.ToString("0.00")}, arm {arm:0.00} m, pedal {f.yawCoef:0} N.");
        }

        private static Vector3 Centre(Aircraft craft)
        {
            Vector3 sum = Vector3.zero; float kg = 0f;
            foreach (AeroPart p in craft.GetComponentsInChildren<AeroPart>(true)) { Vector3 at = p.centerOfMass != null ? p.centerOfMass.position : p.transform.position; sum += at * p.mass; kg += p.mass; }
            foreach (FuelTank t in craft.GetComponentsInChildren<FuelTank>(true)) { Vector3 p = t.transform.position; if (Dress.TankAlong.HasValue) p.z = Dress.World(new Vector3(0f, 0f, Dress.TankAlong.Value)).z; sum += p * t.fuelMass; kg += t.fuelMass; }
            return sum / kg;
        }

        private static void Blades(Aircraft craft, DuctedFan f, Vector3 at, Vector3 push)
        {
            Model.Piece[] ps = Model.Pieces.Where(p => p.Kind == "tailblade").ToArray(); if (ps.Length == 0) throw new Exception("the model has no tail rotor blades");
            LODGroup lod = craft.GetComponentInChildren<LODGroup>(true); Transform spin = f.rotator; Renderer old = f.meshRenderer;
            // The game turns the rotator forwards about its own z by adding to its angles, which only goes well when the tilt sits in a parent.
            // Forwards about the axis, a blade pointing along z moves towards x; with its leading edge at -x it has to go the other way, so z points against the push.
            var axis = new GameObject(Heli.Key + " tail axis").transform; axis.SetParent(Carriers.Count > 0 ? Dress.Get(Carriers[0]).transform : f.thrustVector.parent, false);      // it goes with the part that carries it
           
            axis.SetPositionAndRotation(at, Quaternion.LookRotation(SpinBack ? push : -push, Mathf.Abs(push.y) < 0.9f ? Vector3.up : Vector3.forward));
            spin.SetParent(axis, false); spin.localPosition = Vector3.zero; spin.localRotation = Quaternion.identity; spin.localScale = Vector3.one;
            uint mask = old != null ? old.renderingLayerMask : 1u; int layer = spin.gameObject.layer; int coarsest = ps.Max(p => p.Lod);
            var shown = new List<(string, Transform)>(); var blades = new List<Renderer>(); Material smear = f.fastMaterial;
            foreach (Model.Piece p in ps) { Renderer r = Dress.Show(p, spin, p.Name, layer, mask, false); shown.Add((p.Name, r.transform)); if (p.Name.StartsWith("tailblade", StringComparison.Ordinal)) blades.Add(r); Rotor.Watch(lod, r, p.Lod, p.Lod == coarsest ? int.MaxValue : p.Lod); } spin.localRotation = Quaternion.Euler(0f, 0f, Parked); TailPitch.Fit(craft, f, spin, shown.ToArray());
            // The base's own shape: the game puts these back on every frame.
            f.slowMesh = f.fastMesh = null; f.meshFilter.sharedMesh = null; f.fastMaterial = f.slowMaterial;
            int each = ps.Count(p => p.Lod == 0 && p.Name.StartsWith("tailblade", StringComparison.Ordinal));
            var look = axis.gameObject.AddComponent<TailBlur>(); look.Fan = f; look.Spin = spin; look.Gap = 360f / Mathf.Max(each, 1); look.From = f.rpmThreshold; look.Blades = blades.ToArray();
            Material blur = BlurPlanes != null ? Dress.Blur(smear, "tail_blur") : null; if (blur == null) { Heli.Log.LogWarning($"{Heli.Key}: no blur for the tail rotor, its blades stay sharp."); return; }
            var g = new GameObject(Heli.Key + " tail blur") { layer = layer }; g.transform.SetParent(spin, false); g.AddComponent<MeshFilter>().sharedMesh = Dress.Keep(TailBlur.Shape(BlurPlanes, BlurHalf, BlurFrom, BlurTo));
            var disc = g.AddComponent<MeshRenderer>(); disc.sharedMaterial = blur; disc.renderingLayerMask = mask; disc.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; disc.enabled = false; Rotor.Watch(lod, disc, 0, int.MaxValue); look.Disc = disc;
            Heli.Log.LogInfo($"{Heli.Key}: tail rotor blurs above {look.From:0} rpm, {blades.Count} blades, look of {smear.name}.");
        }

        /// <summary>The fin's surfaces push the tail the way the tail rotor does, so it needs less of it in fast flight.</summary>
        private static void Fin(Aircraft craft, float turn)
        {
            foreach (AeroPart p in craft.GetComponentsInChildren<AeroPart>(true))
                if ((p.name == "tailrotor" || p.name == "tailfin") && p.liftNormal != null && p.liftNormal != p.transform)
                    // On its side (its right is up); leaning to the right it pushes to the right, which turns the nose left.
                    p.liftNormal.rotation = Quaternion.Euler(0f, -Mathf.Sign(turn) * FinAngle, 0f) * Quaternion.Euler(0f, 0f, 90f);
        }
    }
}
