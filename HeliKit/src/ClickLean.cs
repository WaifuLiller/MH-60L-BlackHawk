using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// Without a head tracker the overhead panel is seen almost edge on. Whoever looks at its knobs for a moment ducks a little, and comes up again when he looks away. When it ends goes by the direction of the look alone,
    /// not by what lies in it: ducking moves the panel in the view, and it would rock to and fro. All in model space; knows nothing of the game (test: clicktest).
    /// </summary>
    internal sealed class ClickLean
    {
        /// <summary>Middle of the knobs, how far round it a look counts (m), how the head moves. Near 0: no lean.</summary>
        internal static Vector3 At, By; internal static float Near;
        private const float Wait = 0.35f, Takes = 0.45f;      // s: looked at before it starts; about how long it takes
        private float since, speed; private bool on;
        /// <summary>0 upright, 1 leaning.</summary>
        internal float Much { get; private set; }

        /// <summary>eye: where the head would be without the lean.</summary>
        internal void Step(Vector3 eye, Vector3 look, bool may, float dt)
        {
            Vector3 to = At - eye; float aside = Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg)), up = Mathf.Asin(Mathf.Clamp(look.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
            if (!may || Near <= 0f) { on = false; since = 0f; }
            else if (on) on = aside < 40f && up > 6f && up < 68f;
            else
            {
                bool at = false; if (to.y > 0.01f && look.y > 0.01f) { Vector3 hit = eye + look * (to.y / look.y) - At; at = hit.x * hit.x + hit.z * hit.z < Near * Near; }
                since = at ? since + dt : 0f; if (since >= Wait) { on = true; since = 0f; }
            }
            Much = Mathf.SmoothDamp(Much, on ? 1f : 0f, ref speed, Takes * 0.4f, float.PositiveInfinity, Mathf.Max(dt, 1e-4f)); if (!on && Much < 0.001f) { Much = 0f; speed = 0f; }
        }
        internal void Up() { Much = speed = since = 0f; on = false; }
    }
}
