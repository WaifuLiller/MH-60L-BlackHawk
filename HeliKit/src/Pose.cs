using System.Collections.Generic;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// How a window gunner sits, worked out from where his gun points: MH60\blender\pose.py in C#, line for line; change both (MH60\tools\posetest compares them).
    /// His frame: origin at his hips on the seat, z out of the window, y up, x to his right; metres. Nothing in here needs the engine.
    /// </summary>
    internal static class Pose
    {
        internal struct Joint { internal Vector3 At; internal Quaternion Turn; internal Joint(Vector3 at, Quaternion turn) { At = at; Turn = turn; } }
        internal const float Reach = 0.33f, Floor = -0.415f, FootX = 0.23f, FootZ = -0.10f, Wall = 0.235f, Bar = 0.088f, Spine = 0.51f;

        internal static Vector3 Unit(Vector3 v) { float l = Mathf.Sqrt(v.x * v.x + v.y * v.y + v.z * v.z); return l > 1e-9f ? v * (1f / l) : v; }
        private static float Len(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.y * v.y + v.z * v.z);
        private static float Clamp(float v, float a, float b) => Mathf.Max(a, Mathf.Min(b, v));

        /// <summary>LookRotation without the engine.</summary>
        internal static Quaternion Look(Vector3 z, Vector3 y)
        {
            z = Unit(z); Vector3 x = Vector3.Cross(y, z); x = Len(x) > 1e-6f ? Unit(x) : new Vector3(1f, 0f, 0f); y = Vector3.Cross(z, x);
            float t = x.x + y.y + z.z; Quaternion q;
            if (t > 0f) { float s = Mathf.Sqrt(t + 1f) * 2f; q = new Quaternion((y.z - z.y) / s, (z.x - x.z) / s, (x.y - y.x) / s, 0.25f * s); }
            else if (x.x > y.y && x.x > z.z) { float s = Mathf.Sqrt(1f + x.x - y.y - z.z) * 2f; q = new Quaternion(0.25f * s, (y.x + x.y) / s, (z.x + x.z) / s, (y.z - z.y) / s); }
            else if (y.y > z.z) { float s = Mathf.Sqrt(1f + y.y - x.x - z.z) * 2f; q = new Quaternion((y.x + x.y) / s, 0.25f * s, (z.y + y.z) / s, (z.x - x.z) / s); }
            else { float s = Mathf.Sqrt(1f + z.z - x.x - y.y) * 2f; q = new Quaternion((z.x + x.z) / s, (z.y + y.z) / s, 0.25f * s, (x.y - y.x) / s); }
            return q;
        }

        private static Quaternion Mix(Quaternion a, Quaternion b, float t) => Look(a * Z * (1f - t) + b * Z * t, a * Y * (1f - t) + b * Y * t);
        private static readonly Vector3 X = new Vector3(1f, 0f, 0f), Y = new Vector3(0f, 1f, 0f), Z = new Vector3(0f, 0f, 1f);

        /// <summary>Middle joint of two bones from a towards c, bent towards the pole; c becomes where the end really gets to.</summary>
        private static Vector3 Limb(Vector3 a, ref Vector3 c, float l1, float l2, Vector3 pole)
        {
            Vector3 d = c - a, u = Unit(d); float n = Clamp(Len(d), Mathf.Abs(l1 - l2) + 0.01f, (l1 + l2) * 0.998f); c = a + u * n;
            float k = (l1 * l1 - l2 * l2 + n * n) / (2f * n), h = Mathf.Sqrt(Mathf.Max(l1 * l1 - k * k, 0f)); return a + u * k + Unit(pole - u * Vector3.Dot(pole, u)) * h;
        }

        /// <summary>The names of one side's bones; put together in every picture they were most of the mod's garbage.</summary>
        private sealed class Side { internal readonly string Upper, Fore, Hand, Thigh, Shin, Foot; internal Side(string e) { Upper = "upperarm_" + e; Fore = "forearm_" + e; Hand = "hand_" + e; Thigh = "thigh_" + e; Shin = "shin_" + e; Foot = "foot_" + e; } }
        private static readonly Side Left = new Side("L"), Right = new Side("R");

        /// <summary>J: resting places of the joints. gp, gR: the gun's pivot and turn; grip: the right hand's bar in the gun's frame; shake: moves his shoulders. Fills q with each joint's place and turn, z along the bone.</summary>
        internal static void Solve(Dictionary<string, Vector3> J, Vector3 gp, Quaternion gR, Vector3 grip, Vector3 shake, Dictionary<string, Joint> q)
        {
            float L(string a, string b) => Len(J[a] - J[b]);
            Vector3 barR = gp + gR * grip, barL = gp + gR * new Vector3(-grip.x, grip.y, grip.z), m = (barL + barR) * 0.5f, d = gR * Z, dh = new Vector3(d.x, 0f, d.z); dh = Len(dh) > 0.05f ? Unit(dh) : Z;
            // shoulders: an arm's length behind the grips, but inside the window
            Vector3 face = Unit(Z * 0.45f + dh * 0.55f), s = m - face * (Reach + 0.16f * Mathf.Max(0f, -d.y));
            s.y = Clamp(m.y + 0.02f, 0.40f, 0.54f); s.z = Clamp(s.z, 0f, 0.36f); float w = 0.24f - 0.11f * Clamp((s.z - 0.10f) / 0.20f, 0f, 1f); s.x = Clamp(s.x, -w, w); s += shake;
            Vector3 y = gR * Y, handL = Along(barL, -1f), handR = Along(barR, 1f), wristL = barL - handL * Bar, wristR = barR - handR * Bar, p, c; Quaternion hip, ch;
            Vector3 Along(Vector3 b, float x) { Vector3 z = d * 0.55f + Unit(b - (s + new Vector3(x * 0.156f, 0f, 0f))) * 0.45f; return Unit(z - y * Vector3.Dot(z, y)); }
            for (int turn = 0; ; turn++)      // sit, see whether both hands get there, lean after them if not
            {
                // hips: on the seat, sliding after the shoulders; he gets up when he has to
                p = new Vector3(Clamp(s.x * 0.6f, -0.12f, 0.12f), 0f, Clamp(s.z * 0.45f - 0.05f, -0.06f, 0.12f)); Vector3 v = s - p; float n = Len(v);
                if (n > Spine) p += Unit(v) * (n - Spine);
                else { float h2 = v.x * v.x + v.z * v.z; p.y = Mathf.Max(s.y - Mathf.Sqrt(Mathf.Max(Spine * Spine - h2, 0.04f)), -0.04f); }
                Vector3 lean = Unit(Unit(s - p) * 0.6f + Y * 0.4f); hip = Look(Unit(Z * 0.8f + dh * 0.2f), lean); hip = Look(Vector3.Cross(hip * X, lean), lean); q["pelvis"] = new Joint(p, hip);
                c = p + hip * (J["chest"] - J["pelvis"]); Vector3 up = Unit(s - c); ch = Look(Vector3.Cross(Unit(Vector3.Cross(up, face)), up), up); q["chest"] = new Joint(c, ch);
                if (turn == 5) break;
                Follow(Left, wristL); Follow(Right, wristR); s = new Vector3(Clamp(s.x, -0.30f, 0.30f), Clamp(s.y, 0.36f, 0.66f), Clamp(s.z, -0.05f, 0.52f));
            }
            void Follow(Side e, Vector3 wrist) { Vector3 to = wrist - (c + ch * (J[e.Upper] - J["chest"])); float over = Len(to) - (L(e.Upper, e.Fore) + L(e.Fore, e.Hand)) * 0.985f; if (over > 0f) s += Unit(to) * (over * 0.8f); }
            Vector3 On(string b) => c + ch * (J[b] - J["chest"]);
            // the head looks along the barrels, level
            Vector3 cz = ch * Z; float k = Clamp(Mathf.Acos(Clamp(Vector3.Dot(d, cz), -1f, 1f)) * Mathf.Rad2Deg / 70f, 1f, 9f); Quaternion hd = Look(Unit(cz * (1f - 1f / k) + d * (1f / k)), Unit(Y + ch * Y * 0.35f)), nr = Mix(ch, hd, 0.45f);
            Vector3 nk = On("neck"); q["neck"] = new Joint(nk, nr); q["head"] = new Joint(nk + nr * (J["head"] - J["neck"]), hd);
            Arm(Left, -1f, handL, wristL); Arm(Right, 1f, handR, wristR);

            void Arm(Side e, float x, Vector3 z, Vector3 end)
            {
                string ua = e.Upper, fa = e.Fore, ha = e.Hand, th = e.Thigh, sh = e.Shin, fo = e.Foot;
                Vector3 a = On(ua), el = Limb(a, ref end, L(ua, fa), L(fa, ha), ch * new Vector3(x * 0.55f, -1f, -0.25f)), back = el - (a + end) * 0.5f;
                q[ua] = new Joint(a, Look(el - a, back)); q[fa] = new Joint(el, Look(end - el, back)); q[ha] = new Joint(end, Look(z, y));
                Vector3 t = p + hip * (J[th] - J["pelvis"]), f = new Vector3(x * FootX, Floor, FootZ), kn = Limb(t, ref f, L(th, sh), L(sh, fo), new Vector3(x * 0.35f, 0.4f, 1f));
                Vector3 u = Unit(f - t), o = t + u * Vector3.Dot(kn - t, u), g = kn - o, i = Unit(g), j = Vector3.Cross(u, i); if (j.x * x <= 0f) j = -j; float r = Len(g);
                for (int turn = 1; turn < 13 && kn.z > Wall; turn++) { float r2 = turn * Mathf.PI / 20f; kn = o + (i * Mathf.Cos(r2) + j * Mathf.Sin(r2)) * r; }      // legs apart until the knee is inside
                q[th] = new Joint(t, Look(kn - t, kn - o)); q[sh] = new Joint(kn, Look(f - kn, kn - o)); q[fo] = new Joint(f, Look(new Vector3(x * 0.30f, 0f, 1f), Y));
            }
        }

        internal const float LapUp = 0.25f, LapAhead = 0.25f;
        /// <summary>He hangs in his belt: chest, arms and head sink forward from the waist, the head further.</summary>
        internal static void Slump(Dictionary<string, Joint> q)
        {
            Quaternion Tip(float degrees, float side) { float h = degrees * Mathf.Deg2Rad * 0.5f, s = side * Mathf.Deg2Rad * 0.5f; return new Quaternion(Mathf.Sin(h), 0f, 0f, Mathf.Cos(h)) * new Quaternion(0f, 0f, Mathf.Sin(s), Mathf.Cos(s)); }
            void Turn(string b, Vector3 at, Quaternion t) { Joint j = q[b]; q[b] = new Joint(at + t * (j.At - at), t * j.Turn); }
            Vector3 waist = q["chest"].At; Quaternion bend = Tip(30f, 6f); foreach (string b in upper) Turn(b, waist, bend);
            Vector3 neck = q["neck"].At; Turn("neck", neck, Tip(20f, 4f)); Turn("head", neck, Tip(20f, 4f)); Turn("head", q["head"].At, Tip(25f, 8f));
        }
        private static readonly string[] upper = { "chest", "neck", "head", "upperarm_L", "forearm_L", "hand_L", "upperarm_R", "forearm_R", "hand_R" };

        private static readonly Vector3[] fine = new Vector3[33]; private static readonly float[] way = new float[33];
        /// <summary>Points at equal steps along a hanging curve of this length from a, leaving along da, to b, arriving along db.</summary>
        internal static void Chain(Vector3 a, Vector3 da, Vector3 b, Vector3 db, float length, Vector3[] to)
        {
            float lo = 0.02f, hi = 2f;
            for (int i = 0; i < 12; i++) { float h = (lo + hi) * 0.5f; if (Curve(h) < length) lo = h; else hi = h; }
            for (int i = 0, k = 1; i < to.Length; i++)
            {
                float s = way[32] * i / (to.Length - 1); while (k < 32 && way[k] < s) k++;
                float t = way[k] > way[k - 1] ? Clamp((s - way[k - 1]) / (way[k] - way[k - 1]), 0f, 1f) : 0f; to[i] = fine[k - 1] * (1f - t) + fine[k] * t;
            }
            float Curve(float h)
            {
                Vector3 p1 = a + da * h, p2 = b - db * h;
                for (int i = 0; i < 33; i++) { float t = i / 32f, u = 1f - t; fine[i] = a * (u * u * u) + p1 * (3f * u * u * t) + p2 * (3f * u * t * t) + b * (t * t * t); way[i] = i == 0 ? 0f : way[i - 1] + Len(fine[i] - fine[i - 1]); }
                return way[32];
            }
        }
    }
}
