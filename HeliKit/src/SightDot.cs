using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HeliKit
{
    /// <summary>
    /// The lit reticle in the window of a gun's reflex sight. It hangs on the sight, which sits on the gun's body, so it points where the barrels really are, also while the gun lags behind the eye or shakes. SightView says where it is seen.
    /// Drawn with the lamps' shader for glowing glass. At the edge of the glass it is cut off. It is tested against the depth of the gun, so whatever stands before the window covers it; from ahead only its back would show, and that is not drawn.
    /// Far from the camera it is one distance a frame.
    /// </summary>
    [DefaultExecutionOrder(20)]      // the camera is placed in LateUpdate, at 2
    internal sealed class SightDot : MonoBehaviour
    {
        /// <summary>Times the normal; 0: off.</summary>
        internal static float Bright = 1f;
        /// <summary>How bright it is in the finished picture, 1 = white, in full day and at night; Goggles: times the last when seen with night vision, which shows red as a dim grey or green.</summary>
        internal static float Day = 1.3f, Night = 0.30f, Goggles = 8f;
        internal static Color Red = new Color(1f, 0.045f, 0.02f);

        public GunMotion Motion;      // copied with the template

        private static readonly float[] thin = { 0f, 1.4f, 2.6f, 4f }; private static readonly Mesh[] shapes = new Mesh[4]; private static Material paint; private static readonly List<SightDot> live = new List<SightDot>();
        private Mesh part; private static readonly Vector3[][] points = new Vector3[4][]; private static Vector3[] corners, back; private static int[] order;      // while the edge cuts it: made once, filled again
        private static Vector3[] Points(int i)
        {
            if (corners == null) { int n = SightView.Shape(0f).Length * SightView.Most; back = new Vector3[n]; order = new int[n]; for (int k = 0; k < n; k++) { back[k] = Vector3.back; order[k] = k; } corners = new Vector3[n]; }
            return points[i] ??= SightView.Shape(thin[i]);
        }
        private static readonly int kind = Shader.PropertyToID("_Kind");
        private MeshRenderer dot; private MeshFilter shape; private MaterialPropertyBlock block; private bool shown; private int drawn = -1; private float lit = -1f;

        /// <summary>sight: its frame is the gun's. Switched off with it.</summary>
        internal static void Fit(Transform sight, GunMotion motion) { if (sight != null) sight.gameObject.AddComponent<SightDot>().Motion = motion; }

        /// <summary>Before the lamps' shader goes.</summary>
        internal static void Unload()
        {
            foreach (SightDot s in live) if (s != null) { if (s.dot != null) Destroy(s.dot.gameObject); s.dot = null; if (s.part != null) Destroy(s.part); s.part = null; s.enabled = false; } live.Clear();
            for (int i = 0; i < shapes.Length; i++) { if (shapes[i] != null) DestroyImmediate(shapes[i]); shapes[i] = null; } if (paint != null) DestroyImmediate(paint); paint = null;
        }

        private void OnEnable() { if (!live.Contains(this)) live.Add(this); }
        private void OnDisable() => Show(false);
        private void OnDestroy() { live.Remove(this); if (part != null) Destroy(part); }
        private void Show(bool on) { if (shown == on) return; shown = on; if (dot != null) dot.enabled = on; }

        private void LateUpdate()
        {
            if (Bright <= 0f) { Show(false); return; }
            CameraStateManager cam = SceneSingleton<CameraStateManager>.i; if (cam == null || cam.mainCamera == null) { Show(false); return; }
            Transform t = cam.mainCamera.transform; if ((t.position - transform.position).sqrMagnitude > 4f) { Show(false); return; }      // nearly always
            if (Motion != null) Motion.Now();
            if (!SightView.Through(transform.InverseTransformPoint(t.position), transform.InverseTransformDirection(t.forward), out Vector3 at, out float size) || !Ready()) { Show(false); return; }
            dot.transform.localPosition = at; dot.transform.localScale = new Vector3(size, size, 1f);
            float minutes = 2f * Mathf.Tan(cam.mainCamera.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(cam.mainCamera.pixelHeight, 1) / SightView.Minute; int i = 0; while (i < thin.Length - 1 && thin[i] < minutes) i++;
            if (SightView.Whole(new Vector3(at.x, at.y, 0f), size)) { if (i != drawn) shape.sharedMesh = Figure(drawn = i); }
            else
            {
                int n = SightView.Cut(Points(i), at, size, corners); if (n == 0) { Show(false); return; }
                if (part == null) { part = new Mesh { name = Heli.Key + " reticle, cut", hideFlags = HideFlags.HideAndDontSave }; part.MarkDynamic(); }
                part.Clear(); part.SetVertices(corners, 0, n); part.SetNormals(back, 0, n); part.SetTriangles(order, 0, n, 0, false); part.bounds = new Bounds(Vector3.zero, new Vector3(0.02f, 0.02f, 0.002f)); if (drawn != 9) shape.sharedMesh = part; drawn = 9;
            }
            float now = Light(); if (Mathf.Abs(now - lit) > 0.01f * now) { lit = now; block.SetVector(Lamps.nowId, new Vector4(now, 1f, 0f, 0f)); dot.SetPropertyBlock(block); }
            Show(true);
        }

        /// <summary>Against what the picture is brightened by, so that it looks the same whatever the eye, or the goggles, are used to.</summary>
        private static float Light()
        {
            Lamps.Look(); float more = 1f; ColorAdjustments seen = ExposureController.colorAdjustments; NightVision nv = NightVision.i; if (nv != null && nv.postProcessing != null && nv.postProcessing.enabled && nv.colorAdjustments != null) { seen = nv.colorAdjustments; more = Goggles; }
            return more * Shine(Lamps.Dark, seen != null ? seen.postExposure.value : 0f);
        }
        /// <summary>dark: 0 by day, 1 at night; stops: how far the finished picture is brightened.</summary>
        internal static float Shine(float dark, float stops) => Bright * Day * Mathf.Pow(Night / Day, dark) * Mathf.Pow(2f, -stops);

        private bool Ready()
        {
            if (dot != null) return true; if (paint == null) { if (Lamps.GlassShader == null) return false; paint = Paint(Lamps.GlassShader); }
            var g = new GameObject("reticle") { layer = gameObject.layer }; g.transform.SetParent(transform, false); shape = g.AddComponent<MeshFilter>(); dot = g.AddComponent<MeshRenderer>(); dot.enabled = false; shown = false; dot.sharedMaterials = new[] { paint, paint };      // twice: the first pass also darkens what is behind, or red on a bright sky would be pink
            Plain(dot); block = new MaterialPropertyBlock(); return true;
        }
        internal static Material Paint(Shader glowing) { var m = new Material(glowing) { name = Heli.Key + " reticle", hideFlags = HideFlags.HideAndDontSave, renderQueue = 3020 }; m.SetFloat(kind, 2f); m.SetVector(Lamps.colour, new Vector4(Red.r, Red.g, Red.b, 1f)); return m; }      // after the panes it is seen through
        private static void Plain(MeshRenderer r) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion; }
        internal static Mesh Figure(int i)
        {
            if (shapes[i] != null) return shapes[i]; Vector3[] v = SightView.Shape(thin[i]); var n = new Vector3[v.Length]; var t = new int[v.Length]; for (int k = 0; k < v.Length; k++) { n[k] = Vector3.back; t[k] = k; }
            var m = new Mesh { name = Heli.Key + " reticle", hideFlags = HideFlags.HideAndDontSave, vertices = v, normals = n, triangles = t }; m.UploadMeshData(true); return shapes[i] = m;
        }
    }
}
