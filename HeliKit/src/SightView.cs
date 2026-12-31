using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// Where a reflex sight's reticle is seen. Its light leaves the window as if from very far away: whoever looks through sees it in the direction the barrels point, from wherever he looks, and only where that direction goes through the glass.
    /// All in the gun's own frame: x right, y up, z along the barrels, metres. Nothing of the game in it, so that the test (UH60\tools\sighttest) runs the very same code.
    /// </summary>
    internal static class SightView
    {
        /// <summary>Middle of the window, half its width and height, from blender\m134_optic.py. The plane lies inside the lens's dark seat (z 0.148 to 0.160), so that the seat covers the very edge. The hood's wall is thin: what reaches further over than that would hang in the air beside it, so Cut takes it off.</summary>
        internal static Vector3 Window = new Vector3(0.025f, 0.2419f, 0.155f), Half = new Vector3(0.0395f, 0.029f, 0f), Corner = new Vector3(0.031f, 0.021f, 0f);      // Corner: where its cut corners begin
        internal static float Far = 1.5f;                                 // m from the eye to the window: further off nobody aims with it
        internal const float Minute = 0.000290888f;                       // one minute of arc
        internal const float Ring = 17.5f, Dot = 1.5f, Gap = 16f;         // minutes: radii of the ring's outer edge and the dot; degrees left out to each side of up, down, left and right

        // --- the 3x magnifier swung in behind the window. The eye goes close behind it and looks through its open tube; what it enlarges is done by the camera, so the reticle grows with the view, as in the real one.
        /// <summary>Behind the eyepiece, on the middle line of the tube: 9 cm behind the rubber, where the far end of the tube is 7 degrees wide. blender\m134_optic.py has the tube (BORE).</summary>
        internal static Vector3 Close = new Vector3(0.025f, 0.2409f, -0.234f); internal const float Power = 3f;
        /// <summary>Behind the sight without it, and behind the gun without the sight.</summary>
        internal static Vector3 Behind = new Vector3(0.025f, 0.242f, -0.38f), Bare = new Vector3(0f, 0.24f, -0.38f);
        /// <summary>The camera's view through the magnifier. wide: what the game's zoom has made of it, normal: without zoom, least: fully zoomed. Nothing at first and three times as near at the end of the zoom, so that one wheel does both and the guns' surroundings are seen when it is not used.</summary>
        internal static float Field(float wide, float normal, float least) => wide / (1f + (Power - 1f) * (normal - least < 1f ? 1f : Mathf.Clamp01((normal - wide) / (normal - least))));

        /// <summary>eye: of the camera, look: its direction. True: the reticle belongs at at, size times as large as its mesh, which is made for an eye 1 m away.</summary>
        internal static bool Through(Vector3 eye, Vector3 look, out Vector3 at, out float size)
        {
            size = Window.z - eye.z; at = new Vector3(eye.x, eye.y, Window.z); if (size < 0.02f || size > Far || look.z < 0.17f) return false;
            float r = size * (Ring + 3f) * Minute; return Mathf.Abs(eye.x - Window.x) < Half.x + r && Mathf.Abs(eye.y - Window.y) < Half.y + r;
        }

        /// <summary>Is the whole figure inside the glass, so that nothing has to be cut?</summary>
        internal static bool Whole(Vector3 eye, float size)
        {
            float r = size * (Ring + 3f) * Minute, x = Mathf.Abs(eye.x - Window.x) + r, y = Mathf.Abs(eye.y - Window.y) + r; return x < Half.x && y < Half.y && (x - Corner.x) / (Half.x - Corner.x) + (y - Corner.y) / (Half.y - Corner.y) < 1f;
        }

        private static readonly Vector3[] one = new Vector3[16], two = new Vector3[16];
        /// <summary>What of the figure shows through the glass, into cut (room for Most times as many corners). Returns how many corners that are. eye and size as in Through.</summary>
        internal const int Most = 9;
        internal static int Cut(Vector3[] shape, Vector3 eye, float size, Vector3[] cut)
        {
            float x = (Window.x - eye.x) / size, y = (Window.y - eye.y) / size, hx = Half.x / size, hy = Half.y / size, kx = (Half.x - Corner.x) / size, ky = (Half.y - Corner.y) / size; int made = 0;
            for (int i = 0; i < shape.Length; i += 3)
            {
                Vector3[] a = one, b = two; a[0] = shape[i]; a[1] = shape[i + 1]; a[2] = shape[i + 2]; int n = 3;
                for (int e = 0; e < 8 && n > 2; e++)
                {
                    // inside: nx * (px - x) + ny * (py - y) < most
                    float nx, ny, most; if (e < 4) { nx = e == 0 ? 1f : e == 1 ? -1f : 0f; ny = e == 2 ? 1f : e == 3 ? -1f : 0f; most = e < 2 ? hx : hy; } else { nx = ((e & 1) == 0 ? 1f : -1f) * ky; ny = (e < 6 ? 1f : -1f) * kx; most = (hx - kx) * ky + hy * kx; }
                    int m = 0; Vector3 p = a[n - 1]; float dp = nx * (p.x - x) + ny * (p.y - y) - most;
                    for (int k = 0; k < n; k++) { Vector3 q = a[k]; float dq = nx * (q.x - x) + ny * (q.y - y) - most; if (dp < 0f != dq < 0f) b[m++] = p + (q - p) * (dp / (dp - dq)); if (dq < 0f) b[m++] = q; p = q; dp = dq; }
                    Vector3[] c = a; a = b; b = c; n = m;
                }
                for (int k = 2; k < n; k++) { cut[made++] = a[0]; cut[made++] = a[k - 1]; cut[made++] = a[k]; }
            }
            return made;
        }

        /// <summary>Four arcs and a dot for an eye 1 m away, looking along z. thin: minutes that one point of the screen covers; lines are never thinner than 1.3 of them, or they would come and go. Every three corners are a triangle.</summary>
        internal static Vector3[] Shape(float thin)
        {
            const int steps = 8, round = 10; float half = Mathf.Max(0.5f, 0.65f * thin), dot = Mathf.Max(Dot, 0.8f * thin), mid = Ring - 0.5f; var v = new Vector3[4 * steps * 6 + round * 3]; int n = 0;
            Vector3 P(float r, float degrees) { double a = degrees * System.Math.PI / 180.0; return new Vector3((float)System.Math.Cos(a) * r * Minute, (float)System.Math.Sin(a) * r * Minute, 0f); }
            for (int q = 0; q < 4; q++)
                for (int i = 0; i < steps; i++)
                {
                    float a = 90f * q + Gap + (90f - 2f * Gap) * i / steps, b = 90f * q + Gap + (90f - 2f * Gap) * (i + 1) / steps; Vector3 a0 = P(mid - half, a), a1 = P(mid + half, a), b0 = P(mid - half, b), b1 = P(mid + half, b);
                    v[n++] = a0; v[n++] = b1; v[n++] = a1; v[n++] = a0; v[n++] = b0; v[n++] = b1;      // clockwise as the gunner sees it: that is the side Unity draws
                }
            for (int i = 0; i < round; i++) { v[n++] = Vector3.zero; v[n++] = P(dot, 360f * (i + 1) / round); v[n++] = P(dot, 360f * i / round); }
            return v;
        }
    }
}
