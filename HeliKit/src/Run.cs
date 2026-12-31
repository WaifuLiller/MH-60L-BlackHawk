using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// The run from the rope to his place. All steps are laid out once (Plan): when each foot comes down and leaves, and where. From that: how far he is (Along), how high his hips are (Height: he really flies between two steps, and the push of the foot is
    /// what the next step needs), and each foot (Foot): planted it stays where it is and its heel comes up when the leg gets long; in the air the thigh and the knee swing through their angles. Figures from E:\UH60\soldier\run_refs.md, fitted to his legs (.79 m). No engine calls.
    /// </summary>
    internal sealed class Run
    {
        private const float G = 9.81f, Knee1 = 18f, Strike = -9f;      // deg the knee keeps when the leg is longest; deg toes up at the touch
        private const float Soft = 0.045f;      // m before its end the leg begins to give way
        internal const float Heel = 0.08f;                         // m the heel is behind the ankle
        private const int Most = 24;
        internal int Steps { get; private set; }
        internal int Landed { get; private set; }      // how many of them are down
        internal float Lasts { get; private set; }     // s until he stands
        internal float Far { get; private set; }
        internal float Top { get; private set; }       // m/s
        internal readonly float[] Down = new float[Most], Up = new float[Most];
        internal readonly Vector3[] To = new Vector3[Most]; internal readonly Quaternion[] Lies = new Quaternion[Most];
        private readonly Vector3[] normal = new Vector3[Most]; private readonly float[] high = new float[Most], rate = new float[Most];      // of the hips at each touch
        internal readonly float[] Pitch = new float[2]; internal readonly bool[] Air = new bool[2];
        private readonly Vector3[] ball0 = new Vector3[2]; private readonly Quaternion[] flat0 = { Turn.None, Turn.None };
        private readonly float[] thigh = new float[2], knee = new float[2], thighV = new float[2], kneeV = new float[2], side = new float[2];      // of both legs in the last picture
        private struct Swing { internal float From, Thigh, Knee, ThighV, KneeV, Foot, Side; internal Quaternion Flat; } private readonly Swing[] swing = new Swing[2];
        private Vector3 start, going, across, drift; private float lane, up0, accel, brake, y0, v0, since, push, skew, last; private bool flies;

        /// <summary>Right 0, left 1; the last step is the left one's, which stands in front when he kneels.</summary>
        internal int Foot(int k) => ((Steps - 1 - k) & 1) == 0 ? 1 : 0;
        internal Vector3 Going => going;
        internal Kneel Rests = Kneel.Main;      // how he will kneel at the end

        /// <summary>first: the foot that steps out. free: how far the ground is good. v: how his hips move now. quick, brisk: what makes him differ in speed and in steps a second.</summary>
        internal void Plan(IRoperWorld world, Vector3 hip, Vector3 v, Vector3 going, float far, float free, int first, Vector3[] ball, Quaternion[] flat, float bearing, float quick, float brisk)
        {
            this.going = going; across = new Vector3(going.z, 0f, -going.x); start = hip; start.y = 0f; drift = new Vector3(v.x, 0f, v.z) * 0.12f; y0 = hip.y; v0 = v.y; last = 0f; Landed = 0; lane = 0.5f * Vector3.Dot((ball[0] + ball[1]) * 0.5f - hip, across); lane = Mathf.Max(-0.2f, Mathf.Min(0.2f, lane)); far -= Vector3.Dot(drift, going); free -= Vector3.Dot(drift, going);
            float lead = Mathf.Atan2(going.x, going.z) * Mathf.Rad2Deg, rises = 0f; for (int q = 0; q < 2; q++) { ball0[q] = ball[q]; flat0[q] = flat[q]; Pitch[q] = thighV[q] = kneeV[q] = 0f; Air[q] = false; }
            if (far > 2f && world.Ground(start + going * far + Turn.Y * (ball[0].y + 3f), 8f, out Vector3 end, out _)) rises = Mathf.Abs(end.y - ball[0].y) / far;
            float top = 3.48f * quick * (1f - 0.7f * Mathf.Min(0.4f, rises)); Shape(far, top);
            // As many steps as his pace asks for, the right foot first; his place moves by most of a step so that they come out even, their length takes the rest.
            float n = Paces(Reach(1), brisk) + 1f; int best = Mathf.Max(2, (int)(n + 0.5f)); Steps = best; if (Foot(0) != first) Steps = n > best || best <= 2 ? best + 1 : best - 1; Steps = Mathf.Min(Most, Steps);
            far += Mathf.Max(-0.85f, Mathf.Min(0.85f, (Steps - n) * Top * 0.335f * Mathf.Min(1f, far / 4f))); far = Mathf.Max(0.6f, Mathf.Min(far, free)); Shape(far, top);
            float even = (Steps - 1) / Paces(Reach(1), brisk), sum = 0f, until = Reach(1); int k = 0; const float d = 0.01f;
            for (float t = 0f; k < Steps - 1 && t < 20f; t += d) { Along(t + d * 0.5f, out float now); float c = d * even * brisk / Pace(now); while (k < Steps - 1 && sum + c >= k + 1) { Down[k] = t + d * (k + 1 - sum) / c; k++; } sum += c; }
            for (; k < Steps - 1; k++) Down[k] = until; Down[Steps - 1] = Mathf.Max(Down[Steps - 2] + 0.2f, Reach(0));
            for (k = 0; k < Steps; k++)
            {
                float next = k + 1 < Steps ? Down[k + 1] : Down[k] + 0.4f, T = next - Down[k]; Along(Down[k] + T * 0.4f, out float now); Up[k] = Down[k] + T * Turn.Mix(1.16f, 0.73f, Turn.Ease(now, 0.6f, 3f)); if (k + 2 < Steps) Up[k] = Mathf.Min(Up[k], Down[k + 2] - 0.2f); else Up[k] = 99f;
                float x = Along((Down[k] + Mathf.Min(Up[k], next)) * 0.5f, out now) - 0.012f * now / 3.5f; int q = Foot(k); float e = q == 0 ? 1f : -1f, wide = Turn.Mix(0.10f, 0.055f, Turn.Ease(now, 0.5f, 2.5f));
                if (k == Steps - 1) { x = Far + Rests.Ahead; wide = Rests.WideL; } else if (k == Steps - 2) { x = Far - Rests.Back; wide = Rests.WideR; }
                Vector3 p = start + drift + going * x + across * (lane + e * wide); p.y = k > 0 ? To[k - 1].y : ball[1 - q].y; if (world.Ground(p + Turn.Y * 1.3f, 3f, out Vector3 g, out Vector3 up)) p.y = g.y; else up = Turn.Y;
                To[k] = p; normal[k] = up; Lies[k] = Roper.Flat(up, bearing + Mathf.DeltaAngle(bearing, lead) * (k == 0 ? 0.8f : 1f) + e * 5f);
            }
            for (k = 0; k < Steps; k++)
            {
                float was = k > 0 ? To[k - 1].y : ball[1 - Foot(0)].y, rise = To[k].y - was; Along(Down[k], out float now); float f = Flight(k - 1); high[k] = was + rise * (rise > 0f ? 0.5f : 0.85f) + (k == Steps - 1 ? 0.72f : Mathf.Min(k == 0 ? 0.68f : k == 1 ? 0.77f : 0.84f, Turn.Mix(0.765f, 0.822f, Turn.Ease(now, 0.8f, 2.8f)))); if (k == Steps - 1) high[k] = Mathf.Min(high[k], To[k].y + Low(k)); rate[k] = -G * f * 0.5f;
            }
            for (k = 0; k < Steps; k++) rate[k] += k == Steps - 1 ? -0.35f : 0.7f * (high[k + 1] - (k > 0 ? high[k - 1] : y0)) / (Down[k + 1] - (k > 0 ? Down[k - 1] : 0f)) * (Flight(k - 1) > 0f ? 1f : 0.6f);
            // No foot stays down longer than its leg reaches back to it; the one he stood on is turned away from his way, so its heel gives less.
            int st = 1 - Foot(0); up0 = Leaves(ball[st], 0f, Down[0] + 0.05f, 0); for (k = 0; k < Steps - 2; k++) Up[k] = Leaves(To[k], Down[k], Up[k], k + 1);
            // The rear foot of the kneel stays flat: he comes no higher at the end than its leg reaches. Then the same for each step over the real curve of his hips, which is above the straight line just when the foot pushes off; that counts uphill, where the foot behind stands low.
            if (Steps > 1) high[Steps - 1] -= Mathf.Max(0f, Over(Steps - 2, Down[Steps - 1], high[Steps - 1], 0f));
            for (k = 0; k < Steps - 2; k++) { Landed = k + 1; y0 = high[k]; v0 = rate[k]; for (int i = 0; i < 4; i++) { Aim(Down[k]); float t = Mathf.Max(Down[k] + 0.1f, Up[k] - 0.12f); while (t < Up[k] && Over(k, t, Height(t, out _), 74f) <= 0f) t += 0.004f; if (t >= Up[k]) break; Up[k] = t - 0.004f; } }
            Landed = 0; y0 = hip.y; v0 = v.y; Aim(0f);
        }
        /// <summary>By how much hips this high are too high for the leg of step k, its heel raised so far.</summary>
        private float Over(int k, float t, float y, float heel)
        {
            int q = Foot(k); Vector3 d = start + Off(t) + going * Along(t, out _) + across * ((q == 0 ? 1f : -1f) * 0.09f) - Set(To[k], Lies[k], heel); float l = (Figure.Legs[q].Upper + Figure.Legs[q].Lower) * 0.985f; return y + Figure.Rest[Figure.Thigh[q]].y - Figure.Rest[0].y - Set(To[k], Lies[k], heel).y - Mathf.Sqrt(Mathf.Max(0.04f, l * l - d.x * d.x - d.z * d.z));
        }
        private float Leaves(Vector3 ball, float from, float to, int next)
        {
            for (float t = from + 0.1f; t < to; t += 0.01f)
            {
                Vector3 d = start + Off(t) + going * Along(t, out _) - ball; float a = next > 0 ? high[next - 1] : y0, u = Mathf.Min(1f, (t - (next > 0 ? Down[next - 1] : 0f)) / (Down[next] - (next > 0 ? Down[next - 1] : 0f))), h = Turn.Mix(a, high[next], u) - ball.y - 0.16f, l = Longest(Figure.Legs[0]) * (next > 0 ? 1f : 0.95f), e = Mathf.Max(0f, Mathf.Abs(Vector3.Dot(d, across)) - 0.1f), x = Vector3.Dot(d, going);
                if (x > 0f && x * x + e * e > l * l - h * h) return t;
            }
            return to;
        }
        /// <summary>How high his hips may be for the last step, which reaches out for the kneel, to come down on its heel.</summary>
        private float Low(int k) { float x = Vector3.Dot(To[k] - start - drift, going) - Figure.Ball - Along(Down[k], out _), l = (Figure.Legs[0].Upper + Figure.Legs[0].Lower) * 0.985f; return 0.13f + Mathf.Sqrt(Mathf.Max(0.09f, l * l - x * x)); }
        private static float Pace(float v) => 0.365f - 0.0085f * v;
        private float Flight(int k) => k < 0 || k + 1 >= Steps ? 0f : Mathf.Max(0f, Down[k + 1] - Up[k]);
        private float Paces(float until, float brisk) { float n = 0f; const float d = 0.02f; for (float t = d * 0.5f; t < until; t += d) { Along(t, out float v); n += d * brisk / Pace(v); } return n; }
        /// <summary>Speeds up, runs, brakes; on a short way none of it so much.</summary>
        private void Shape(float far, float top)
        {
            Far = far; float k = Mathf.Min(1f, Mathf.Sqrt(far / (top * (0.6f * 1.1f + 0.5f * 1.15f)))); Top = top * k; accel = 1.1f * k; brake = 1.15f * k; Lasts = Mathf.Max(0f, far / Top - 0.6f * accel - 0.5f * brake) + accel + brake;
        }
        /// <summary>When his hips are so far that the last step (0) or the one before it (1) comes down.</summary>
        private float Reach(int k)
        {
            float x = k == 0 ? Mathf.Max(Far - 0.22f, Far * 0.72f) : Mathf.Max(Far - 0.66f, Far * 0.36f), lo = 0f, hi = Lasts; for (int i = 0; i < 14; i++) { float m = (lo + hi) * 0.5f; if (Along(m, out _) < x) lo = m; else hi = m; } return hi;
        }
        /// <summary>How far along his way after this time, and how fast.</summary>
        internal float Along(float t, out float v)
        {
            if (t >= Lasts) { v = 0f; return Far; } if (t < 0f) t = 0f;
            if (t < accel) { float u = t / accel, a = u * u; v = Top * (0.4f * a * (3f - 2f * u) + 0.6f * u * (2f - u)); return Top * accel * (0.4f * a * u * (1f - 0.5f * u) + 0.6f * a * (1f - u / 3f)); }
            float r = (Lasts - t) / brake; if (r < 1f) { float a = r * r; v = Top * (0.5f * a * (3f - 2f * r) + 0.5f * r); return Far - Top * brake * (0.5f * a * r * (1f - 0.5f * r) + 0.25f * a); }
            v = Top; return Top * (t - 0.4f * accel);
        }
        /// <summary>m/s2, forward.</summary>
        internal float Gain(float t) { Along(t - 0.03f, out float a); Along(t + 0.03f, out float b); return (b - a) / 0.06f; }
        /// <summary>What he still had of his old way, and the way over his boots, for they stand beside his line.</summary>
        private Vector3 Off(float t) => drift * (1f - Mathf.Exp(-t / 0.12f)) + across * (lane * Turn.Ease(t, 0f, 0.55f));
        internal Vector3 Hip(float t) { Vector3 p = start + Off(t) + going * Along(t, out _); p.y = Height(t, out _); return p; }

        /// <summary>From the last touch (or the start) to the next: what the foot must push so that the hips come to the next one as high and as fast as they should. The push rises quickly and falls again, nothing while he flies.</summary>
        private void Aim(float from)
        {
            since = from; int k = Landed; if (k >= Steps) return; float T = Down[k] - from, d = k == 0 ? T : Mathf.Min(T, Up[k - 1] - from), f = T - d; flies = f > 0.012f; if (!flies) return;
            const float c = 1f + Third / 3f; float p = Mathf.PI * (rate[k] - v0 + G * T) / (2f * d * c), v = v0 - G * d + 2f * p * d * c / Mathf.PI, y = y0 + v0 * d - 0.5f * G * d * d + p * d * d * c / Mathf.PI + v * f - 0.5f * G * f * f; push = p; skew = (high[k] - y) * 2f * Mathf.PI / (d * d);
        }
        private const float Third = 0.3f;
        internal float Height(float t, out float v)
        {
            int k = Landed; if (k >= Steps) { v = v0; return y0; } float T = Down[k] - since, s = Mathf.Max(0f, Mathf.Min(T, t - since));
            if (!flies)
            {
                float u = s / T, a = u * u, b = a * u; v = ((6f * a - 6f * u) * (y0 - high[k]) / T) + (3f * a - 4f * u + 1f) * v0 + (3f * a - 2f * u) * rate[k];
                return (2f * b - 3f * a + 1f) * y0 + (b - 2f * a + u) * T * v0 + (3f * a - 2f * b) * high[k] + (b - a) * T * rate[k];
            }
            float d = Mathf.Min(T, Up[k - 1] - since), q = Mathf.Min(s, d), w = Mathf.PI / d, y = y0 + v0 * q - 0.5f * G * q * q; v = v0 - G * q;
            v += push / w * (1f - Mathf.Cos(w * q)) + push * Third / (3f * w) * (1f - Mathf.Cos(3f * w * q)) + skew / (2f * w) * (1f - Mathf.Cos(2f * w * q)); y += push / w * (q - Mathf.Sin(w * q) / w) + push * Third / (3f * w) * (q - Mathf.Sin(3f * w * q) / (3f * w)) + skew / (2f * w) * (q - Mathf.Sin(2f * w * q) / (2f * w));
            if (s > d) { float f = s - d; y += v * f - 0.5f * G * f * f; v -= G * f; } return y;
        }
        /// <summary>Counts the touches up to now. True when the last foot is down.</summary>
        internal bool Come(float t)
        {
            while (Landed < Steps && t >= Down[Landed]) { float y = Height(Down[Landed], out float v), at = Down[Landed]; y0 = y; v0 = v; int q = Foot(Landed); Air[q] = false; Landed++; Aim(at); } return Landed >= Steps;
        }
        /// <summary>-1 to 1, the turning of hips and shoulders: 1 when the left foot comes down in front, late: so many steps later.</summary>
        internal float Stride(float t, float late) => Wave(t, late, 0f);
        /// <summary>1 in the middle of the left foot's stand, -1 of the right one's.</summary>
        internal float Stand(float t) => Wave(t, 0f, 0.5f);
        /// <summary>1 at each touch (late: so many steps later), -1 between.</summary>
        internal float Beat(float t, float late) { int k = Landed; float a = k > 0 ? Down[k - 1] : 0f, T = (k < Steps ? Down[k] : a + 0.4f) - a; return Mathf.Cos(2f * Mathf.PI * ((t - a) / T - late)); }
        private float Wave(float t, float late, float shift)
        {
            int k = Landed; float a = k > 0 ? Down[k - 1] : 0f, T = (k < Steps ? Down[k] : a + 0.4f) - a, n = k - 1 + Mathf.Min(1f, (t - a) / T) - late - shift; return Mathf.Cos(Mathf.PI * n) * (Foot(0) == 1 ? 1f : -1f);
        }

        /// <summary>The ankle and the turn of this foot. joint: his hip joint now; there: where the joint will be against the hips when that foot comes down (as it is now).</summary>
        internal Vector3 Leg(int q, float t, float dt, Vector3 joint, Vector3 there, out Quaternion foot)
        {
            // The last landing of this foot, and the one to come.
            int k = Landed - 1; while (k >= 0 && Foot(k) != q) k--; int n = Landed; while (n < Steps && Foot(n) != q) n++;
            float up = k >= 0 ? Up[k] : n == 0 ? 0f : up0; Vector3 ankle; Figure.Limb l = Figure.Legs[q];
            if (t < up || n >= Steps)
            {
                Air[q] = false; Vector3 b = k >= 0 ? To[k] : ball0[q]; Quaternion flat = k >= 0 ? Lies[k] : flat0[q]; float s = k >= 0 ? t - Down[k] : 9f, stand = up - (k >= 0 ? Down[k] : 0f), most = Longest(l), p = k >= 0 ? Strike * (1f - Turn.Ease(s, 0f, 0.055f)) : 0f;
                if (p >= 0f)
                {
                    // The heel comes up late in the stand, and as far as the leg needs it: already before it is long, or the knee would run into its end and the heel snap up.
                    p = n >= Steps ? 0f : 46f * Turn.Ease(t, up - 0.5f * Mathf.Min(stand, 0.3f), up + 0.03f); float far = (Set(b, flat, p) - joint).magnitude, e = far - most; far -= e > Soft ? e : e > -Soft ? (e + Soft) * (e + Soft) / (4f * Soft) : 0f; if (n < Steps && e > -Soft) { float hi = 74f; for (int i = 0; i < 12; i++) { float m = (p + hi) * 0.5f; if ((Set(b, flat, m) - joint).sqrMagnitude > far * far) p = m; else hi = m; } p = hi; }
                    ankle = Set(b, flat, p);
                }
                else { Vector3 h = b + flat * new Vector3(0f, 0f, -Figure.Ball - Heel); ankle = h + flat * Turn.Nod(p) * new Vector3(0f, Figure.Sole, Heel); }
                foot = flat * Turn.Nod(p); Pitch[q] = p; Measure(q, ankle - joint, l, dt); side[q] = Vector3.Dot(ankle - start, across); return ankle;
            }
            if (!Air[q]) { Air[q] = true; swing[q] = new Swing { From = last, Thigh = thigh[q], Knee = knee[q], ThighV = thighV[q], KneeV = kneeV[q], Foot = Pitch[q] - knee[q] + thigh[q], Side = side[q], Flat = k >= 0 ? Lies[k] : flat0[q] }; }
            Swing w = swing[q]; float end = Down[n], T = Mathf.Max(0.05f, end - w.From), u = Mathf.Min(1f, (t - w.From) / T); Along(end, out float v); float full = Turn.Ease(v, 0.8f, 3f) * Turn.Ease(T, 0.25f, 0.42f), climb = To[n].y - (k >= 0 ? To[k].y : ball0[q].y);
            // How the leg comes down: the angles that put the ankle there from where the hips will be then.
            Vector3 flatTo = To[n] + Lies[n] * new Vector3(0f, 0f, -Figure.Ball - Heel) + Lies[n] * Turn.Nod(Strike) * new Vector3(0f, Figure.Sole, Heel), will = start + Off(end) + going * Along(end, out _) + there; will.y = high[n] + there.y; Angles(flatTo - will, l, out float thigh1, out float knee1);
            float over = Mathf.Max(0f, On(To[n], normal[n], k >= 0 ? To[k] : ball0[q]) - (k >= 0 ? To[k].y : ball0[q].y)), topThigh = Mathf.Max(Turn.Mix(30f, 42f, full) + 75f * over, thigh1 + 4f), topKnee = Mathf.Max(Turn.Mix(62f, 100f, full) + 40f * over, knee1 + 5f); const float a1 = 0.80f, a2 = 0.47f;
            float th = u < a1 ? Curve(u / a1, w.Thigh, w.ThighV * T * a1, topThigh, 0f) : Curve((u - a1) / (1f - a1), topThigh, 0f, thigh1, -v * 45f * T * (1f - a1)), kn = u < a2 ? Curve(u / a2, w.Knee, Mathf.Max(-150f, w.KneeV) * T * a2, topKnee, 0f) : Curve((u - a2) / (1f - a2), topKnee, 0f, knee1, 0f);
            float rt = th * Mathf.Deg2Rad, rs = (th - kn) * Mathf.Deg2Rad, ahead = l.Upper * Mathf.Sin(rt) + l.Lower * Mathf.Sin(rs), below = l.Upper * Mathf.Cos(rt) + l.Lower * Mathf.Cos(rs); ankle = joint + going * ahead - Turn.Y * below;
            float goes = Turn.Mix(w.Side, Vector3.Dot(flatTo - start, across), Turn.Ease(u, 0.05f, 0.9f)); ankle += across * (goes - Vector3.Dot(ankle - start, across));
            // The sole stays above the ground he runs over, and above the edge he steps up to (over: how high that is; a slope is none).
            Quaternion lies = Turn.Mix(w.Flat, Lies[n], Turn.Ease(u, 0.1f, 0.9f)); float free = Turn.Mix(w.Foot, Strike - knee1 + thigh1, Turn.Ease(u, 0f, 0.6f)) + 7f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, u * 1.1f)) * full, nose = Mathf.Min(kn - th + free, 82f); foot = lies * Turn.Nod(nose);
            float floor = Turn.Mix(On(k >= 0 ? To[k] : ball0[q], normal[Mathf.Max(0, k)], ankle), On(To[n], normal[n], ankle), Turn.Ease(u, 0f, climb > 0.25f ? 0.42f : 0.75f)) + 0.042f * Mathf.Min(1f, u / 0.12f) * Mathf.Min(1f, (1f - u) / 0.13f), low = Mathf.Min((ankle + foot * toBall).y, (ankle + foot * toHeel).y), miss = floor - low; ankle.y += 0.5f * (miss + Mathf.Sqrt(miss * miss + 0.0001f * Mathf.Sin(Mathf.PI * u)));
            Pitch[q] = nose; Measure(q, ankle - joint, l, dt); side[q] = goes; return ankle;
        }
        /// <summary>How high the ground round this step is there.</summary>
        private static float On(Vector3 ball, Vector3 n, Vector3 at) { return ball.y - ((at.x - ball.x) * n.x + (at.z - ball.z) * n.z) / n.y; }
        internal void Told(float t) => last = t;
        private static readonly Vector3 toBall = new Vector3(0f, -Figure.Sole, Figure.Ball), toHeel = new Vector3(0f, -Figure.Sole, -Heel);
        private static Vector3 Set(Vector3 ball, Quaternion flat, float p) => ball - flat * Turn.Nod(p) * toBall;
        private static float Longest(in Figure.Limb l) => Mathf.Sqrt(l.Upper * l.Upper + l.Lower * l.Lower + 2f * l.Upper * l.Lower * Mathf.Cos(Knee1 * Mathf.Deg2Rad));
        private static float Curve(float u, float a, float av, float b, float bv) { float s = u * u, c = s * u; return (2f * c - 3f * s + 1f) * a + (c - 2f * s + u) * av + (3f * s - 2f * c) * b + (c - s) * bv; }
        /// <summary>The thigh against straight down and the bend of the knee, degrees, seen from the side he runs past.</summary>
        private void Angles(Vector3 d, in Figure.Limb l, out float thigh, out float knee)
        {
            float x = Vector3.Dot(d, going), y = -d.y, n = Mathf.Sqrt(x * x + y * y), m = Mathf.Max(Mathf.Abs(l.Upper - l.Lower) + 0.02f, Mathf.Min(n, (l.Upper + l.Lower) * 0.9995f)), r = Mathf.Acos(Mathf.Max(-1f, Mathf.Min(1f, (m * m - l.Upper * l.Upper - l.Lower * l.Lower) / (2f * l.Upper * l.Lower)))); knee = r * Mathf.Rad2Deg;
            thigh = (Mathf.Atan2(x, y) + Mathf.Asin(Mathf.Max(-1f, Mathf.Min(1f, l.Lower * Mathf.Sin(r) / m)))) * Mathf.Rad2Deg;
        }
        private void Measure(int q, Vector3 d, in Figure.Limb l, float dt)
        {
            Angles(d, l, out float th, out float kn); if (dt > 0f) { thighV[q] = Mathf.Max(-900f, Mathf.Min(900f, (th - thigh[q]) / dt)); kneeV[q] = Mathf.Max(-900f, Mathf.Min(900f, (kn - knee[q]) / dt)); } thigh[q] = th; knee[q] = kn;
        }
        /// <summary>How this leg stands when he sets off.</summary>
        internal void Begin(int q, Vector3 ankle, Vector3 joint) { Measure(q, ankle - joint, Figure.Legs[q], 0f); thighV[q] = kneeV[q] = 0f; side[q] = Vector3.Dot(ankle - start, across); }
        internal void Shift(Vector3 by) { start += new Vector3(by.x, 0f, by.z); y0 += by.y; for (int k = 0; k < Most; k++) { To[k] += by; high[k] += by.y; } for (int q = 0; q < 2; q++) ball0[q] += by; }
    }
}
