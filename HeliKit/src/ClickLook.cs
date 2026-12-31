using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HeliKit
{
    /// <summary>The dot, the thin frame round the control it is on, and the label. Drawn over the picture in screen pixels, all in one mesh with soft edges; takes no clicks from the game.</summary>
    internal sealed class ClickLook : MaskableGraphic
    {
        private static readonly Color Pale = new Color(0.80f, 0.97f, 1f), Ground = new Color(0.02f, 0.03f, 0.04f);
        private const int Sides = 24; private static readonly Vector2[] ring = Ring();
        private readonly Vector2[] corner = new Vector2[4]; private Canvas sheet; private TextMeshProUGUI label; private string shown; private float wide;
        private float alpha, light, scale; private Vector2 dot, middle, box; private bool on, slides, framed, round, boxed; private float ripple, radius, into;
        private static Vector2[] Ring() { var r = new Vector2[Sides]; for (int i = 0; i < r.Length; i++) { float a = i * 2f * Mathf.PI / r.Length; r[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); } return r; }

        internal static ClickLook Make(int order = 50)
        {
            var root = new GameObject(Heli.Key + " pointer", typeof(Canvas)); DontDestroyOnLoad(root); Canvas c = root.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = order;      // 50: under the game's menus and the night goggles' lids
            var g = new GameObject("dot", typeof(RectTransform)); g.transform.SetParent(root.transform, false); ClickLook l = g.AddComponent<ClickLook>(); l.sheet = c; l.raycastTarget = false; l.maskable = false; Corner(l.rectTransform);
            var t = new GameObject("label", typeof(RectTransform)); t.transform.SetParent(root.transform, false); l.label = t.AddComponent<TextMeshProUGUI>(); l.label.raycastTarget = false; l.label.maskable = false; Corner(l.label.rectTransform);
            l.label.rectTransform.pivot = new Vector2(0.5f, 0.5f); l.label.alignment = TextAlignmentOptions.Center; l.label.textWrappingMode = TextWrappingModes.NoWrap; if (GameAssets.i != null && GameAssets.i.playerNameFont != null) l.label.font = GameAssets.i.playerNameFont; l.label.text = ""; return l;
        }
        private static void Corner(RectTransform r) { r.anchorMin = r.anchorMax = r.pivot = Vector2.zero; r.anchoredPosition = Vector2.zero; r.sizeDelta = new Vector2(16f, 16f); }

        internal void Off() { if (sheet != null && sheet.enabled) sheet.enabled = false; }
        internal void Begin(float alpha, float light, float scale) { this.alpha = alpha; this.light = light; this.scale = scale; framed = boxed = dotless = false; edge = null; ripple = -1f; }
        internal void Dot(Vector2 at, bool on, bool slides) { dot = at; this.on = on; this.slides = slides; }
        internal void NoDot() => dotless = true;
        /// <summary>A line all round something, any number of corners. The list is read when it is drawn.</summary>
        internal void Outline(List<Vector2> ring, float into) { edge = ring; this.into = into; }
        private bool dotless; private List<Vector2> edge;
        internal void Ripple(Vector2 at, float t) => ripple = t;

        /// <summary>Frame and Round give back where the label goes: under the middle of the control.</summary>
        internal Vector2 Frame(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float into)
        {
            corner[0] = a; corner[1] = b; corner[2] = c; corner[3] = d; Vector2 m = middle = (a + b + c + d) * 0.25f; float grow = Mathf.Lerp(4f, 0f, into) * scale, low = m.y;
            for (int i = 0; i < 4; i++) { Vector2 o = corner[i] - m; corner[i] = m + o * Mathf.Lerp(1f, 0.94f, into) + new Vector2(Mathf.Sign(o.x), Mathf.Sign(o.y)) * grow; low = Mathf.Min(low, corner[i].y); }
            framed = true; round = false; this.into = into; return new Vector2(m.x, low - 6f * scale);
        }
        internal Vector2 Round(Vector2 m, float r, float into) { middle = m; radius = r * Mathf.Lerp(1.15f, 1f, into) + Mathf.Lerp(5f, 1f, into) * scale; framed = round = true; this.into = into; return new Vector2(m.x, m.y - radius - 6f * scale); }

        internal void Say(string text, Vector2 under)
        {
            if (text == null) { if (label.enabled) label.enabled = false; return; }
            if (!label.enabled) label.enabled = true; float size = Mathf.Round(15f * scale); if (text != shown || label.fontSize != size) { shown = text; label.fontSize = size; label.text = text; wide = label.GetPreferredValues(text).x; }
            box = new Vector2(wide * 0.5f + 7f * scale, 11f * scale); under.y -= box.y; under.x = Mathf.Clamp(under.x, box.x, Mathf.Max(box.x, Screen.width - box.x)); under.y = Mathf.Max(under.y, box.y);
            boxAt = new Vector2(Mathf.Round(under.x), Mathf.Round(under.y)); label.rectTransform.sizeDelta = box * 2f; label.rectTransform.anchoredPosition = boxAt; Color c = Pale * light; c.a = alpha; label.color = c; boxed = true;
        }
        private Vector2 boxAt;

        internal void End() { if (!sheet.enabled) sheet.enabled = true; SetVerticesDirty(); }

        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear(); if (alpha <= 0f) return; Color p = Pale * light; p.a = alpha;
            if (boxed) { Color g = Ground; g.a = 0.62f * alpha; Quad(v, boxAt - box, boxAt + box, g); }
            if (framed)
            {
                Color f = p; f.a *= Mathf.Lerp(0.75f, 1f, into); float w = Mathf.Lerp(1.5f, 2.4f, into) * scale;
                if (round) Loop(v, middle, radius, w, f); else for (int i = 0; i < 4; i++) Line(v, corner[i], corner[(i + 1) % 4], w, f);
            }
            if (edge != null) { Color f = p; f.a *= Mathf.Lerp(0.75f, 1f, into); float w = Mathf.Lerp(1.5f, 2.4f, into) * scale; for (int i = 0; i < edge.Count; i++) Line(v, edge[i], edge[(i + 1) % edge.Count], w, f); }
            if (dotless) return;
            if (ripple >= 0f) { Color r = p; r.a *= 0.8f * (1f - ripple); Loop(v, dot, (4f + 18f * (1f - (1f - ripple) * (1f - ripple))) * scale, 1.6f * scale, r); }
            // A dark rim, so that it can be seen before the sky too.
            float d = (on ? 2.2f : 3f) * scale; Color rim = Ground; rim.a = 0.55f * alpha; if (!slides) d *= 0.8f; Disc(v, dot, d + 1.4f * scale, rim); Disc(v, dot, d, p);
        }

        // --- soft edges: a pixel wide on both sides
        private static void Quad(VertexHelper v, Vector2 a, Vector2 b, Color c) { int i = v.currentVertCount; Put(v, a, c); Put(v, new Vector2(a.x, b.y), c); Put(v, b, c); Put(v, new Vector2(b.x, a.y), c); v.AddTriangle(i, i + 1, i + 2); v.AddTriangle(i + 2, i + 3, i); }
        private static void Put(VertexHelper v, Vector2 at, Color c) => v.AddVert(at, c, Vector4.zero);
        private static void Line(VertexHelper v, Vector2 a, Vector2 b, float w, Color c)
        {
            Vector2 t = (b - a).normalized, n = new Vector2(-t.y, t.x); a -= t * w * 0.5f; b += t * w * 0.5f; Color z = c; z.a = 0f; int i = v.currentVertCount; float h = Mathf.Max(w * 0.5f - 0.5f, 0.1f);
            for (int k = 0; k < 2; k++) { Vector2 e = k == 0 ? a : b; Put(v, e + n * (h + 1f), z); Put(v, e + n * h, c); Put(v, e - n * h, c); Put(v, e - n * (h + 1f), z); }
            for (int k = 0; k < 3; k++) { v.AddTriangle(i + k, i + k + 1, i + k + 5); v.AddTriangle(i + k + 5, i + k + 4, i + k); }
        }
        private static void Loop(VertexHelper v, Vector2 m, float r, float w, Color c)
        {
            Color z = c; z.a = 0f; int i = v.currentVertCount; float h = Mathf.Max(w * 0.5f - 0.5f, 0.1f); foreach (Vector2 d in ring) { Put(v, m + d * (r + h + 1f), z); Put(v, m + d * (r + h), c); Put(v, m + d * (r - h), c); Put(v, m + d * Mathf.Max(r - h - 1f, 0f), z); }
            for (int s = 0; s < Sides; s++) for (int k = 0; k < 3; k++) { int a = i + s * 4 + k, b = i + (s + 1) % Sides * 4 + k; v.AddTriangle(a, a + 1, b + 1); v.AddTriangle(b + 1, b, a); }
        }
        private static void Disc(VertexHelper v, Vector2 m, float r, Color c)
        {
            Color z = c; z.a = 0f; int i = v.currentVertCount; Put(v, m, c); foreach (Vector2 d in ring) { Put(v, m + d * Mathf.Max(r - 0.5f, 0.1f), c); Put(v, m + d * (r + 0.5f), z); }
            for (int s = 0; s < Sides; s++) { int a = i + 1 + s * 2, b = i + 1 + (s + 1) % Sides * 2; v.AddTriangle(i, a, b); v.AddTriangle(a, a + 1, b + 1); v.AddTriangle(b + 1, b, a); }
        }
    }
}
