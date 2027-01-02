using System;
using System.Collections.Generic;
using UnityEngine;

namespace HeliKit
{
    /// <summary>Moves and lights the controls of one cockpit.</summary>
    internal sealed class ClickMoves
    {
        private const float Speed = 420f;      // degrees a second
        private static readonly int emission = Shader.PropertyToID("_EmissionColor");
        internal static CautionLight Caution = new CautionLight(); private static Aircraft heard;
        private readonly Transform[] parts; private readonly Vector3[] at; private readonly Quaternion[] rest; private readonly float[] turned, into, slid; private readonly int[] way;
        private readonly List<(Renderer r, Material plain, Material lit, ClickControl of)> lamps = new List<(Renderer, Material, Material, ClickControl)>(); private readonly List<bool> shines = new List<bool>(); private float light = -1f;

        internal ClickMoves(Transform[] parts)
        {
            this.parts = parts; int n = parts.Length; at = new Vector3[n]; rest = new Quaternion[n]; turned = new float[n]; into = new float[n]; slid = new float[n]; way = new int[n];
            for (int i = 0; i < n && i < Click.Controls.Count; i++)
            {
                if (parts[i] == null) continue; at[i] = parts[i].localPosition; rest[i] = parts[i].localRotation; ClickControl c = Click.Controls[i]; turned[i] = c.Turn != null ? c.Turn() : 0f; slid[i] = c.Slid != null && c.Slid() ? 1f : 0f; Put(i, c);
                if (!c.Lights && c.Lit == null) continue;
                foreach (Renderer r in parts[i].GetComponentsInChildren<MeshRenderer>(true))
                {
                    // The writing is painted on the cap: lit up, the cap's own picture shines, so the letters do and the dark cap hardly.
                    Material m = r.sharedMaterial; if (m == null || !m.HasProperty("_EmissionMap") || !m.HasProperty("_BaseMap")) continue;
                    var l = new Material(m) { name = m.name + " lit", hideFlags = HideFlags.HideAndDontSave }; l.EnableKeyword("_EMISSION"); l.SetTexture("_EmissionMap", m.GetTexture("_BaseMap")); l.SetTextureScale("_EmissionMap", m.GetTextureScale("_BaseMap")); l.SetTextureOffset("_EmissionMap", m.GetTextureOffset("_BaseMap")); lamps.Add((r, m, l, c)); shines.Add(false);
                }
            }
        }

        /// <summary>From the displays, which read the helicopter anyway.</summary>
        internal static void Hear(Aircraft craft, Flight f)
        {
            if (Click.Controls.Count == 0 || !GameManager.IsLocalAircraft(craft)) return; if (heard != craft) { heard = craft; Caution = new CautionLight(); }
            if (Time.timeScale > 0f) Caution.Hear(f.Words, f.Weight, f.WordCount, Time.unscaledDeltaTime);
        }

        /// <summary>pressed: the control held down, or -1; half: which side of a rocker.</summary>
        internal void Step(int pressed, int half, float dt, ClickSound sound)
        {
            for (int i = 0; i < parts.Length && i < Click.Controls.Count; i++)
            {
                if (parts[i] == null) continue; ClickControl c = Click.Controls[i]; float was = into[i], angle = turned[i], far = slid[i]; bool goes = i == pressed && (c.Rock != 0f || c.In != Vector3.zero); if (goes) way[i] = half;
                into[i] = Mathf.MoveTowards(was, goes ? 1f : 0f, dt / (goes ? 0.045f : 0.09f)); if (c.Turn != null) turned[i] = Mathf.MoveTowards(angle, c.Turn(), Speed * dt); if (c.Slid != null) slid[i] = Mathf.MoveTowards(far, c.Slid() ? 1f : 0f, dt / 0.16f);
                if (was >= 0.5f && into[i] < 0.5f) sound?.Play(ClickSound.KeyUp, parts[i].position); if (into[i] != was || turned[i] != angle || slid[i] != far) Put(i, c);
            }
            if (lamps.Count == 0) return; float want = Mathf.Lerp(2.2f, 0.27f, Click.Night); if (Mathf.Abs(want - light) > 0.01f) { light = want; foreach (var l in lamps) { Color g = l.of.Glow; l.lit.SetColor(emission, new Color(want * g.r, want * g.g, want * g.b, 1f)); } }
            for (int i = 0; i < lamps.Count; i++) { var l = lamps[i]; bool on = l.of.Lit != null ? l.of.Lit() : Caution.On; if (on != shines[i]) { shines[i] = on; if (l.r != null) l.r.sharedMaterial = on ? l.lit : l.plain; } }
        }

        private void Put(int i, ClickControl c)
        {
            parts[i].localPosition = at[i] + rest[i] * (c.In * into[i] + c.Slide * Mathf.SmoothStep(0f, 1f, slid[i]));
            parts[i].localRotation = rest[i] * (c.Turn != null ? Quaternion.AngleAxis(turned[i], c.Axis) : Quaternion.AngleAxis(c.Rock * into[i] * way[i], Vector3.right));
        }

        internal void Dispose()
        {
            for (int i = 0; i < parts.Length; i++) if (parts[i] != null) { parts[i].localPosition = at[i]; parts[i].localRotation = rest[i]; }
            foreach (var l in lamps) { if (l.r != null) l.r.sharedMaterial = l.plain; if (l.lit != null) UnityEngine.Object.Destroy(l.lit); } lamps.Clear();
        }
    }
}
