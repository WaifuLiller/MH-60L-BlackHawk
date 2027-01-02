using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// The rotor comes up to speed with the start-up sound and is at 100 % as it ends. The game's own soft start lets the torque grow by 3 % a second, which takes the rotor there in about 18 s: here the same soft start is set
    /// so that the speed follows a slow curve. It is torque all the same: pulling the lever early or a dying engine still slows it.
    /// Only with a player aboard: a computer pilot bails out when it still stands 30 s after it appeared (AIHeloTakeoffState).
    /// </summary>
    internal sealed class RotorStart : MonoBehaviour
    {
        public Aircraft Craft; public RotorShaft Shaft; public TurbineEngine Engine; public float Takes;      // s from the engines' start until full speed: the sound's length
        /// <summary>The player's choice: the game's own quicker start, in the air some ten seconds sooner. Also in the middle of a start.</summary>
        internal static bool Fast;
        internal const float Begins = 6f;      // s: the APU alone until then
        private const float Least = 12f;      // s: no quicker than this from standstill to full speed, however late the blades were
        private const float Hold = 2f;      // 1/s: how firmly it is kept on the curve
        private float t, from, begins; private bool was, running; private RotorFold fold;

        /// <summary>On a ship ours fold, and the game does not know: for it they are spread a second after it appeared. Counting on meanwhile, it would throw all the torque in at once when they let go.</summary>
        private bool Folded => (fold != null || Shaft.TryGetComponent(out fold)) && fold.Busy;

        private void FixedUpdate()
        {
            if (Craft == null || Shaft == null || Shaft.detached) return;
            bool on = Craft.Ignition, start = on && !was; was = on;
            if (!on || Fast || Craft.Player == null) { running = false; return; }
            float full = Shaft.angularSpeedNominal, now = Shaft.angularSpeed;
            if (start && Engine != null && Engine.RPMRatio < 0.3f && now < 0.9f * full) { running = true; t = 0f; begins = Begins; from = now / full; }
            if (!running) return;
            t += Time.fixedDeltaTime; bool held = !Shaft.unfolded || Folded; if (held) begins = Mathf.Max(begins, t);      // blades still spreading: it waits, then sets off and catches up, to be there as the sound ends all the same
            float ends = Mathf.Max(Takes, begins + Least);
            if (!held && (t >= ends && now >= 0.99f * full || t > ends + Takes)) { running = false; return; }      // the game's own soft start lets the rest of the torque in, in some 5 s
            float x = Mathf.Clamp01((t - begins) / (ends - begins)), share = from + (1f - from) * x * x * (3f - 2f * x), faster = (1f - from) * 6f * x * (1f - x) / (ends - begins);
            float need = Shaft.momentOfInertia * full * (faster + Hold * (share - now / full)) - Shaft.torqueFromRotors + (x > 0f ? Shaft.shaftFriction : 0f);
            Shaft.startupProgress = Mathf.Clamp(need / Mathf.Max(Shaft.torqueLimit, 1f), 0f, 0.99f);
        }
    }
}
