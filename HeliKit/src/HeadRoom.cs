using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// How far the pilot's head may leave its place (m, right, up and forward of it). The game's own limits hold for its small cockpits; ours is wide, and its console lies behind the pilot's shoulder.
    /// Never less than the game gives. The extra room to the left, down and back closes again towards the roof, the door and the panel. Knows nothing of the game (test: clicktest, build\room3.py measures it against the shapes).
    /// </summary>
    internal static class HeadRoom
    {
        /// <summary>The game's limits, and what is added to them on the left, below and behind.</summary>
        internal const float Side = 0.25f, High = 0.15f, Back = 0.10f, Ahead = 0.45f; internal static float Left, Down, Behind;
        /// <summary>How far down the mouse or stick can turn the view, degrees: the game stops at 65, short of a console right beside the seat.</summary>
        internal const float GamesDown = 65f; internal static float LookDown = GamesDown;

        /// <summary>1 up to a, 0 from b on.</summary>
        private static float Open(float v, float a, float b) => Mathf.Clamp01((b - v) / (b - a));
        internal static Vector3 Limit(Vector3 p)
        {
            float x = Mathf.Clamp(p.x, -Side - Left, Side), z = Mathf.Clamp(p.z, -Back - Behind, Ahead), front = Open(z, 0.15f, 0.30f);
            float y = Mathf.Clamp(p.y, -High - Down * Open(x, 0.05f, 0.20f) * front, High), low = Open(y, -0.05f, 0.05f);
            x = Mathf.Clamp(x, -Side - Left * low * front, Side); return new Vector3(x, y, Mathf.Clamp(z, -Back - Behind * low * Open(x, 0.05f, 0.20f), Ahead));
        }
    }

    /// <summary>
    /// Without a head tracker nothing leans the head over to the console. Whoever looks at it for a moment leans in along his own look, so what he looks at stays where it is in the view, and comes up again when he looks away.
    /// All in model space; knows nothing of the game (test: clicktest).
    /// </summary>
    internal sealed class ConsoleLean
    {
        /// <summary>The console's top: its height, and from where to where (x across, y along). Far 0: no lean.</summary>
        internal static float Top; internal static Vector2 From, To; internal static float Far;
        private const float Wait = 0.35f, Takes = 0.50f;
        private float since, speed, much; private bool on; private Vector3 way, by;
        internal Vector3 By => by * much;

        /// <summary>eye: where the head would be without the lean; rest: its place in the seat.</summary>
        internal void Step(Vector3 eye, Vector3 rest, Vector3 look, bool may, float dt)
        {
            look = look.normalized;
            if (!may || Far <= 0f) { on = false; since = 0f; }
            else if (on) on = look.y < -0.42f && Vector3.Dot(look, way) > 0.5f;
            else
            {
                bool at = false; if (look.y < -0.1f && eye.y > Top) { Vector3 hit = eye + look * ((Top - eye.y) / look.y); at = hit.x > From.x && hit.x < To.x && hit.z > From.y && hit.z < To.y; }
                since = at && much < 0.05f ? since + dt : 0f; if (since >= Wait) { on = true; since = 0f; way = look; by = HeadRoom.Limit(eye - rest + look * Far) - (eye - rest); }
            }
            much = Mathf.SmoothDamp(much, on ? 1f : 0f, ref speed, Takes * 0.4f, float.PositiveInfinity, Mathf.Max(dt, 1e-4f)); if (!on && much < 0.001f) { much = 0f; speed = 0f; }
        }
        internal void Up() { much = speed = since = 0f; on = false; }
    }
}
