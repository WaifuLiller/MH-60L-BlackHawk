using System;
using System.Linq;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// The tail rotor's blades take their angle from the pedals, all alike, and the beam outside the hub that turns them by four links slides along the shaft. Only looks; the push is the game's.
    /// Left pedal gives more push on a rotor turning anticlockwise: leading edges towards the push, beam outwards.
    /// </summary>
    internal sealed class TailPitch : MonoBehaviour
    {
        internal static float Middle, Each;                 // degrees with the pedals in the middle, and more at full pedal towards more push. Each 0: the blades stand still
        internal static float Horn;                         // m from a blade's turning axis ahead to its link
        internal static float[] Axes;                       // m along the push: where the blades' axes lie, by the blade's number
        internal static float Follow = 0.12f;               // s the pedals take
        internal const string Beam = "tail_beam", Blade = "tailblade_";

        public DuctedFan Fan; public Aircraft Craft; public Transform[] Blades, Beams; public float[] Axis; public Vector3[] Rest, BeamRest; public Quaternion[] Turn;
        private float pedal; private bool set;

        /// <summary>spin: what the pieces hang on.</summary>
        internal static void Fit(Aircraft craft, DuctedFan f, Transform spin, (string name, Transform at)[] shown)
        {
            if (Each == 0f || Axes == null) return;
            var blades = shown.Where(s => s.name.StartsWith(Blade, StringComparison.Ordinal)).ToArray(); var beams = shown.Where(s => Dress.Plain(s.name) == Beam).ToArray();
            if (blades.Length == 0) return; if (beams.Length == 0) Heli.Log.LogWarning($"{Heli.Key}: the model has no {Beam}; only the tail rotor's blades move.");
            TailPitch t = spin.parent.gameObject.AddComponent<TailPitch>(); t.Fan = f; t.Craft = craft; t.Blades = blades.Select(b => b.at).ToArray(); t.Beams = beams.Select(b => b.at).ToArray();
            t.Axis = blades.Select(b => Axes[int.Parse(Dress.Plain(b.name).Substring(Blade.Length)) - 1]).ToArray(); t.Rest = t.Blades.Select(b => b.localPosition).ToArray(); t.Turn = t.Blades.Select(b => b.localRotation).ToArray(); t.BeamRest = t.Beams.Select(b => b.localPosition).ToArray();
        }

        /// <summary>Degrees at a pedal, -1 full left to 1 full right.</summary>
        internal static float Angle(float pedal, int turning) => Middle + Each * Mathf.Clamp(pedal, -1f, 1f) * turning;

        private void LateUpdate()
        {
            if (Fan == null || Craft == null) { enabled = false; return; }
            if (Craft.displayDetail < 0.5f || Time.timeScale == 0f && set) return;
            float to = Fan.controlInputs != null ? Mathf.Clamp(Fan.controlInputs.yaw, -1f, 1f) : 0f, next = set ? Mathf.Lerp(pedal, to, 1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(Follow, 0.01f))) : to; if (Mathf.Abs(next - to) < 0.002f) next = to;
            if (set && next == pedal) return; set = true; pedal = next; float deg = Angle(pedal, Rotor.Direction);
            Quaternion q = Quaternion.Euler(0f, 0f, -deg);      // in the blade's space: z along it, leading edge at -x, y the way it pushes
            for (int i = 0; i < Blades.Length; i++) { var on = new Vector3(0f, Axis[i], 0f); Blades[i].localRotation = Turn[i] * q; Blades[i].localPosition = Rest[i] + Turn[i] * (on - q * on); }
            for (int i = 0; i < Beams.Length; i++) Beams[i].localPosition = BeamRest[i] + Beams[i].localRotation * new Vector3(0f, Horn * Mathf.Sin(deg * Mathf.Deg2Rad), 0f);
        }
    }
}
