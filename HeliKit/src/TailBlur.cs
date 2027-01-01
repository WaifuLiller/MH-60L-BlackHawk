using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// How the turning tail rotor looks. At 1,200 rpm it gets on by 119 degrees between two pictures at 60 a second, with a blade every 90: sharp blades would seem to creep, stand still (80 a second) or run backwards.
    /// So, as on the game's own aircraft, from some speed on the blades give way to a blurred disc. The hub, which stays sharp, is turned by no more than the golden section of the gap between two blades from
    /// one picture to the next: always seen as forwards, never twice in the same places. Slower than that it is the true angle.
    /// </summary>
    internal sealed class TailBlur : MonoBehaviour
    {
        public DuctedFan Fan; public Transform Spin; public Renderer[] Blades; public Renderer Disc; public float From, Gap;
        private float angle; private bool fast, set;

        /// <summary>Degrees to turn on. gap: degrees from blade to blade.</summary>
        internal static float Step(float rpm, float gap, float dt) => Mathf.Min(rpm * 6f * dt, gap * 0.381966f);

        private void Awake() { if (Spin != null) angle = Spin.localEulerAngles.z; }

        // After the game's own turning in Update.
        private void LateUpdate()
        {
            if (Fan == null || Spin == null) { enabled = false; return; }
            float rpm = Fan.GetRPM(); angle = Mathf.Repeat(angle + Step(rpm, Gap, Time.deltaTime), 360f); Spin.localRotation = Quaternion.Euler(0f, 0f, angle);
            if (Disc == null) return;
            if (set && Time.timeScale == 0f) return;      // a frozen picture keeps what it showed, as the main rotor does
            bool now = rpm * Time.timeScale > From; if (set && now == fast) return;
            set = true; fast = now; Disc.enabled = now;
            // The blades still throw the shadow.
            foreach (Renderer r in Blades) if (r != null) r.shadowCastingMode = now ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
        }

        /// <summary>Discs round the z axis, seen from both sides. planes: the z of each pair of blades; half: how far its front and back lie from there, as the blades stand askew. A pair of blades repeats every half turn, the next pair stands across.</summary>
        internal static Mesh Shape(float[] planes, float half, float inner, float outer)
        {
            const int n = 72; int sheets = planes.Length * 2; var v = new Vector3[sheets * (n + 1) * 2]; var no = new Vector3[v.Length]; var uv = new Vector2[v.Length]; var t = new int[sheets * n * 6]; int a = 0, b = 0;
            for (int p = 0; p < planes.Length; p++) for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i <= n; i++)
                {
                    float turn = (float)i / n, at = turn * 2f * Mathf.PI, z = planes[p] + side * half; var way = new Vector3(Mathf.Sin(at), Mathf.Cos(at), 0f);
                    v[a] = way * inner + Vector3.forward * z; v[a + 1] = way * outer + Vector3.forward * z; no[a] = no[a + 1] = Vector3.forward * side; uv[a] = new Vector2(turn * 2f + p * 0.5f, 0f); uv[a + 1] = new Vector2(turn * 2f + p * 0.5f, 1f); a += 2;
                    if (i == n) continue; int q = a - 2;
                    if (side < 0) { t[b++] = q; t[b++] = q + 1; t[b++] = q + 3; t[b++] = q; t[b++] = q + 3; t[b++] = q + 2; } else { t[b++] = q; t[b++] = q + 3; t[b++] = q + 1; t[b++] = q; t[b++] = q + 2; t[b++] = q + 3; }
                }
            }
            var m = new Mesh { name = "HeliKit tail blur", hideFlags = HideFlags.HideAndDontSave, vertices = v, normals = no, uv = uv, triangles = t }; m.RecalculateTangents(); m.RecalculateBounds(); return m;
        }
    }
}
