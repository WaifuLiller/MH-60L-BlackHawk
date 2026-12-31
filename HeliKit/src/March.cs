using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// Going on foot without an end, in curves, over any ground: the same steps, legs and flight as in Run, but only two steps are ever laid out ahead of the one that is down, so that way, speed and end may change at any time. Every touch is a Mark: when, where his
    /// hips are then, how fast and which way he looks, where the foot stands. Between two marks the hips move with an even gain of speed, so nothing jumps. gait: 0 he walks (one foot is always down), 1 he runs. No engine calls, nothing made anew.
    /// </summary>
    internal sealed class March
    {
        private const float G = 9.81f, Knee1 = 18f, Strike = -9f, Soft = 0.045f, Heel = Run.Heel, Third = 0.3f;
        internal enum Kind { Step, Kneels, Knelt, Stands, Stood }      // the last two before the kneel, or before he stands still
        internal struct Mark { internal float Down, High, Rate, Head, Gait, Edge; internal Vector3 P, V, To, Up; internal Quaternion Lies; internal int Foot; internal Kind Is; }
        private struct Hold { internal Vector3 Ball; internal Quaternion Flat; internal Vector3 Up; internal float Since, Until, Pitch; internal bool Fresh; }
        private struct Swing { internal float From, Thigh, Knee, ThighV, KneeV, Foot, Side; internal Quaternion Flat; }
        private readonly Mark[] marks = new Mark[8]; private readonly Hold[] holds = new Hold[2]; private readonly Swing[] swing = new Swing[2]; private int landed, made; private float time, last, y0, v0, turns0, push, skew; private bool flies;
        internal readonly float[] Pitch = new float[2]; internal readonly bool[] Air = new bool[2]; private readonly float[] thigh = new float[2], knee = new float[2], thighV = new float[2], kneeV = new float[2], side = new float[2];
        internal const float Sinks = 0.52f;      // s of the last step before the kneel
        internal bool Odd;      // the ground was not where the next foot looked for it

        private ref Mark At(int k) => ref marks[k & 7];
        internal Kneel Rests = Kneel.Main;
        internal ref Mark Last => ref At(made);
        internal bool Wants => made < landed + 2 && !Ending(Last.Is);
        internal bool Done => landed == made && Ending(Last.Is);
        internal bool Closing => Last.Is != Kind.Step;
        private static bool Ending(Kind k) => k == Kind.Knelt || k == Kind.Stood;
        internal static Vector3 Dir(float degrees) { float a = degrees * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)); }
        private static Vector3 Right(Vector3 d) => new Vector3(d.z, 0f, -d.x);

        /// <summary>He sets off from where he kneels or stands. first: the foot that goes; leaves: when.</summary>
        internal void Begin(Vector3 hip, Vector3 v, float bearing, float turns, Vector3[] ball, Quaternion[] flat, float[] heel, int first, float leaves, float gait)
        {
            landed = made = 0; time = last = 0f; turns0 = turns; y0 = hip.y; v0 = v.y; flies = Odd = false; for (int q = 0; q < 2; q++) { holds[q] = new Hold { Ball = ball[q], Flat = flat[q], Up = flat[q] * Turn.Y, Since = -9f, Until = q == first ? leaves : 99f, Pitch = heel[q] }; Pitch[q] = heel[q]; Air[q] = false; }
            hip.y = v.y = 0f; int s = 1 - first; At(0) = new Mark { P = hip, V = v, Head = bearing, Foot = s, To = ball[s], Up = holds[s].Up, Lies = flat[s], High = y0, Rate = v0, Gait = gait };
        }
        /// <summary>How this leg stands as he sets off.</summary>
        internal void Begin(int q, Vector3 ankle, Vector3 joint) { Vector3 d = Dir(At(0).Head); Measure(q, ankle - joint, d, Figure.Legs[q], 0f); thighV[q] = kneeV[q] = 0f; side[q] = Vector3.Dot(ankle - At(0).P, Right(d)); }

        /// <summary>This place, well below where the foot was to come down, is the water's surface.</summary>
        private static bool Wet(IRoperWorld world, Vector3 g, float y) => y - g.y > 0.12f && !world.Open(g + Turn.Y * 0.3f, g) && world.Open(g + Turn.Y * 0.3f, g + Turn.Y * 0.1f);      // the second: nothing else is in the way there

        /// <summary>One step more: with this speed and this way to look at its touch, T s after the one before. low: how high above the ground his hips may be then.</summary>
        internal void Add(IRoperWorld world, Vector3 v, float head, float T, float gait, float low, Kind kind)
        {
            Mark a = Last; float now = v.magnitude; Vector3 d = Dir(head), across = Right(d), p = a.P + (a.V + v) * (0.5f * T); int q = 1 - a.Foot; float e = q == 0 ? 1f : -1f, wide = Turn.Mix(0.10f, 0.055f, Turn.Ease(now, 0.5f, 2.5f)); Vector3 b;
            if (kind == Kind.Kneels) b = p + d * (now * Sinks * 0.5f - Rests.Back) + across * (e * (q == 0 ? Rests.WideR : Rests.WideL)); else if (kind == Kind.Knelt) b = p + d * Rests.Ahead + across * (e * (q == 0 ? Rests.WideR : Rests.WideL)); else if (kind == Kind.Stands) b = p + v * (T * 0.5f) + d * 0.08f + across * (e * 0.12f); else if (kind == Kind.Stood) b = p - d * 0.06f + across * (e * 0.12f);
            else b = p + v * (T * Turn.Mix(0.55f, 0.42f, gait) - 0.0034f) + across * (e * wide);
            // The ground is where the last foot's lie says, as far as anybody knows; a step up or down may be there too.
            b.y = a.To.y + Mathf.Max(-0.4f, Mathf.Min(0.4f, Trail.Climb(a.Up, b - Turn.Y * b.y - (a.To - Turn.Y * a.To.y)))); float y = b.y; bool found = world.Ground(b + Turn.Y * 1.0f, 2f, out Vector3 g, out Vector3 up);
            // Below a quay's edge there is water, and it counts as ground: then the foot comes down further in, no more than just past the line he goes on, or the step is shorter.
            Vector3 b0 = b; for (int i = 1; i < 12 && found && Wet(world, g, y); i++) { Vector3 b2 = b0 - across * (e * 0.07f * (i % 3)) - d * (0.13f * (i / 3)); found = world.Ground(b2 + Turn.Y * 1.0f, 2f, out g, out up); if (found && !Wet(world, g, y)) b = b2; }
            if (found && Mathf.Abs(g.y - y) < 0.75f && !Wet(world, g, y)) b.y = g.y; else { up = Turn.Y; b.y = a.To.y; Odd = true; }
            // Half on a kerb and half off it: a little further, and the whole foot is past the edge.
            Vector3 heel = b - d * (Figure.Ball + Heel); if (!Odd && world.Ground(heel + Turn.Y * 0.8f, 1.8f, out Vector3 g2, out _) && Mathf.Abs(g2.y - b.y - Trail.Climb(up, heel - b)) > 0.05f) { Vector3 b2 = b + d * (Figure.Ball + Heel + 0.03f); if (world.Ground(b2 + Turn.Y * 0.8f, 1.8f, out g, out Vector3 up2) && Mathf.Abs(g.y - b.y) < 0.75f && !Wet(world, g, b.y)) { b = g; up = up2; } }
            float edge = b.y - a.To.y - Trail.Climb(a.Up, new Vector3(b.x - a.To.x, 0f, b.z - a.To.z)); if (Mathf.Abs(edge) < 0.06f) edge = 0f;
            float was = a.To.y, rise = b.y - was, run = Mathf.Min(0.84f, Turn.Mix(0.765f, 0.822f, Turn.Ease(now, 0.8f, 2.8f))), base_ = Mathf.Min(low, Turn.Mix(0.80f, run, gait)); float down = a.Down + T;
            // For the foot to come down on its heel before him the hips must not be higher than the leg is long.
            float far = Vector3.Dot(b - p, d) - Figure.Ball, side_ = Mathf.Max(0f, Mathf.Abs(Vector3.Dot(b - p, across)) - 0.1f), l = (Figure.Legs[0].Upper + Figure.Legs[0].Lower) * 0.985f, high = was + rise * (rise > 0f ? 0.5f : 0.85f) + base_; high = Mathf.Min(high, b.y + 0.13f + Mathf.Sqrt(Mathf.Max(0.09f, l * l - far * far - side_ * side_)));
            made++; At(made) = new Mark { Down = down, P = p, V = v, Head = head, Gait = gait, Foot = q, To = b, Up = up, Lies = Roper.Flat(up, head + e * 5f), High = high, Is = kind, Edge = edge, Rate = kind == Kind.Knelt ? -0.35f : 0f };
            // Now the one before last knows how long its foot stays, and with it how the hips come to the next touch.
            int k = made - 1; if (k > landed + 1) return; if (k == landed && made > landed) holds[At(k).Foot].Until = Stays(k); if (k > 0 && k == landed + 1) Close(k);
        }
        private float Stays(int k) { ref Mark m = ref At(k); if (Closing && k >= made - 1 && Ending(Last.Is)) return 99f; float T = At(k + 1).Down - m.Down; return m.Down + T * Turn.Mix(1.18f, Turn.Mix(1.16f, 0.73f, Turn.Ease((m.V + At(k + 1).V).magnitude * 0.5f, 0.6f, 3f)), m.Gait); }
        /// <summary>k: the touch to come, with the one after it known.</summary>
        private void Close(int k)
        {
            ref Mark m = ref At(k); ref Mark b = ref At(k - 1); ref Mark c = ref At(k + 1); ref Hold h = ref holds[b.Foot]; bool fin = k + 1 == made && c.Is != Kind.Step && Ending(c.Is);
            if (h.Until < 90f) { h.Until = Mathf.Min(h.Until, c.Down - 0.2f); h.Until = Leaves(b.Foot, b.Down, h.Until, k); }
            float f = Mathf.Max(0f, m.Down - h.Until); m.Rate = -G * f * 0.5f + 0.7f * (c.High - (k == 1 ? y0 : b.High)) / (c.Down - b.Down) * (f > 0f ? 1f : 0.6f) - 0.10f * (1f - m.Gait); if (fin && m.Is == Kind.Kneels) m.Rate += 0f;
        }
        /// <summary>No foot stays down longer than its leg reaches back to it, with the heel up as far as it goes.</summary>
        private float Leaves(int q, float from, float to, int next)
        {
            Vector3 ankle = Set(holds[q].Ball, holds[q].Flat, 58f), joint = Figure.Rest[Figure.Thigh[q]] - Figure.Rest[0]; float l = Longest(Figure.Legs[q]);
            for (float t = Mathf.Max(from + 0.08f, time); t < to; t += 0.01f)
            {
                int k = t < At(next).Down ? next : next + 1; Vector3 way = Dir(Heading(t, k)), d = Ground(t, k) + Right(way) * joint.x - ankle; float u = (t - At(k - 1).Down) / (At(k).Down - At(k - 1).Down); float h0 = k == 1 ? y0 : At(k - 1).High, h1 = At(k).High; d.y = Turn.Mix(h0, h1, h1 > h0 ? Mathf.Min(1f, u * 1.3f) : u) + 0.01f + joint.y - ankle.y; if (Vector3.Dot(d, way) > 0f && d.sqrMagnitude > l * l) return t;
            }
            return to;
        }

        /// <summary>Which touch comes next at this time.</summary>
        private int Coming(float t) { int k = landed + 1; while (k < made && t > At(k).Down) k++; return k; }
        private Vector3 Ground(float t, int k)
        {
            if (k > made) return Last.P; ref Mark a = ref At(k - 1); ref Mark b = ref At(k); float T = b.Down - a.Down, s = Mathf.Max(0f, Mathf.Min(T, t - a.Down)); return a.P + a.V * s + (b.V - a.V) * (0.5f * s * s / T);
        }
        internal Vector3 Hip() { Vector3 p = Ground(time, Coming(time)); p.y = Height(out _); return p; }
        internal Vector3 Speed() { int k = Coming(time); if (k > made) return Turn.O; ref Mark a = ref At(k - 1); ref Mark b = ref At(k); return Turn.Mix(a.V, b.V, Mathf.Max(0f, Mathf.Min(1f, (time - a.Down) / (b.Down - a.Down)))); }
        /// <summary>m/s2</summary>
        internal Vector3 Gain() { int k = Coming(time); if (k > made) return Turn.O; ref Mark a = ref At(k - 1); ref Mark b = ref At(k); return (b.V - a.V) * (1f / (b.Down - a.Down)); }
        internal float Gait() { int k = Coming(time); if (k > made) return Last.Gait; ref Mark a = ref At(k - 1); ref Mark b = ref At(k); return Turn.Mix(a.Gait, b.Gait, Mathf.Min(1f, (time - a.Down) / (b.Down - a.Down))); }
        private float Turns(int k) => k <= landed ? turns0 : k >= made ? 0f : Mathf.DeltaAngle(At(k - 1).Head, At(k + 1).Head) / (At(k + 1).Down - At(k - 1).Down);
        internal float Heading() => Heading(time, Coming(time));
        private float Heading(float t, int k)
        {
            if (k > made) return Last.Head; float T = At(k).Down - At(k - 1).Down, u = Mathf.Max(0f, Mathf.Min(1f, (t - At(k - 1).Down) / T)), a = u * u, b = a * u, h = At(k - 1).Head; return h + (3f * a - 2f * b) * Mathf.DeltaAngle(h, At(k).Head) + ((b - 2f * a + u) * Turns(k - 1) + (b - a) * Turns(k)) * T;
        }

        /// <summary>Time goes on. Then ask Lands until it says no, laying out the next step each time.</summary>
        internal void Step(float dt) { time += dt; }
        internal bool Lands()
        {
            if (landed >= made || time < At(landed + 1).Down) return false; float t = At(landed + 1).Down, y = HeightAt(t, out float v), w = Turns(landed + 1); y0 = y; v0 = v; turns0 = w; landed++; ref Mark m = ref At(landed); ref Hold h = ref holds[m.Foot]; Air[m.Foot] = false; h = new Hold { Ball = m.To, Flat = m.Lies, Up = m.Up, Until = 99f, Fresh = true };
            // Times are counted from the last touch, so that they stay exact however long he goes.
            time -= t; last -= t; for (int k = landed; k <= made; k++) At(k).Down -= t; for (int q = 0; q < 2; q++) { if (q != m.Foot) { holds[q].Since -= t; holds[q].Until -= t; } swing[q].From -= t; } if (landed < made) holds[m.Foot].Until = Stays(landed); return true;
        }

        /// <summary>What the foot must push so that the hips come to the next touch as high and as fast as they should.</summary>
        internal void Aim()
        {
            int k = landed + 1; flies = false; if (k > made) return; float T = At(k).Down, up = holds[At(landed).Foot].Until, d = Mathf.Min(T, up), f = T - d; flies = f > 0.012f; if (!flies) return;
            const float c = 1f + Third / 3f; float p = Mathf.PI * (At(k).Rate - v0 + G * T) / (2f * d * c), v = v0 - G * d + 2f * p * d * c / Mathf.PI, y = y0 + v0 * d - 0.5f * G * d * d + p * d * d * c / Mathf.PI + v * f - 0.5f * G * f * f; push = p; skew = (At(k).High - y) * 2f * Mathf.PI / (d * d);
        }
        internal float Height(out float v) => HeightAt(time, out v);
        private float HeightAt(float t, out float v)
        {
            int k = landed + 1; if (k > made) { v = v0; return y0; } ref Mark m = ref At(k); float T = m.Down, s = Mathf.Max(0f, Mathf.Min(T, t));
            if (!flies)
            {
                // Walking he goes over the leg he stands on: highest in the middle.
                float u = s / T, a = u * u, b = a * u, w = 1f - u, over = 0.4f * (1f - m.Gait) * Mathf.Min(1f, m.V.magnitude * 0.8f); v = ((6f * a - 6f * u) * (y0 - m.High) / T) + (3f * a - 4f * u + 1f) * v0 + (3f * a - 2f * u) * m.Rate + over * 2f * u * w * (w - u) / T; return (2f * b - 3f * a + 1f) * y0 + (b - 2f * a + u) * T * v0 + (3f * a - 2f * b) * m.High + (b - a) * T * m.Rate + over * a * w * w;
            }
            float d = Mathf.Min(T, holds[At(landed).Foot].Until), q = Mathf.Min(s, d), W = Mathf.PI / d, y = y0 + v0 * q - 0.5f * G * q * q; v = v0 - G * q;
            v += push / W * (1f - Mathf.Cos(W * q)) + push * Third / (3f * W) * (1f - Mathf.Cos(3f * W * q)) + skew / (2f * W) * (1f - Mathf.Cos(2f * W * q)); y += push / W * (q - Mathf.Sin(W * q) / W) + push * Third / (3f * W) * (q - Mathf.Sin(3f * W * q) / (3f * W)) + skew / (2f * W) * (q - Mathf.Sin(2f * W * q) / (2f * W));
            if (s > d) { float f = s - d; y += v * f - 0.5f * G * f * f; v -= G * f; } return y;
        }

        /// <summary>As in Run: the turning of hips and shoulders, 1 when the left foot comes down in front; 1 in the middle of the left foot's stand; 1 at each touch.</summary>
        internal float Stride(float late) => Wave(late); internal float Stand() => Wave(0.5f);
        private float Part() => landed < made ? Mathf.Min(1f, time / At(landed + 1).Down) : 0f;
        internal float Beat(float late) => Mathf.Cos(2f * Mathf.PI * (Part() - late));
        private float Wave(float late) => Mathf.Cos(Mathf.PI * (Part() - late)) * (At(landed).Foot == 1 ? 1f : -1f);

        internal Vector3 Leg(int q, float dt, Vector3 joint, Vector3 hip, out Quaternion foot)
        {
            Figure.Limb l = Figure.Legs[q]; ref Hold h = ref holds[q]; int n = landed + 1; while (n <= made && At(n).Foot != q) n++; float t = time, bearing = Heading(); Vector3 going = Dir(bearing), across = Right(going), ankle, here = Ground(t, Coming(t));
            if (t < h.Until || n > made)
            {
                Air[q] = false; Vector3 b = h.Ball; Quaternion flat = h.Flat; float s = h.Fresh ? t - h.Since : 9f, stand = h.Until - h.Since, p = h.Fresh ? Strike * (1f - Turn.Ease(s, 0f, 0.055f)) : 0f;
                if (p >= 0f)
                {
                    p = n > made ? h.Pitch : Mathf.Max(h.Pitch, 46f * Turn.Ease(t, h.Until - 0.5f * Mathf.Min(stand, 0.3f), h.Until + 0.03f)); float far = (Set(b, flat, p) - joint).magnitude, e = far - Longest(l); far -= e > Soft ? e : e > -Soft ? (e + Soft) * (e + Soft) / (4f * Soft) : 0f;
                    if (n <= made && e > -Soft) { float hi = 74f; for (int i = 0; i < 12; i++) { float m = (p + hi) * 0.5f; if ((Set(b, flat, m) - joint).sqrMagnitude > far * far) p = m; else hi = m; } p = hi; } ankle = Set(b, flat, p);
                }
                else ankle = b + flat * new Vector3(0f, 0f, -Figure.Ball - Heel) + flat * Turn.Nod(p) * new Vector3(0f, Figure.Sole, Heel);
                foot = flat * Turn.Nod(p); Pitch[q] = p; Measure(q, ankle - joint, going, l, dt); side[q] = Vector3.Dot(ankle - here, across); return ankle;
            }
            if (!Air[q]) { Air[q] = true; swing[q] = new Swing { From = Mathf.Max(last, h.Until - 0.05f), Thigh = thigh[q], Knee = knee[q], ThighV = thighV[q], KneeV = kneeV[q], Foot = Pitch[q] - knee[q] + thigh[q], Side = side[q], Flat = h.Flat }; }
            ref Mark m1 = ref At(n); Swing w = swing[q]; float end = m1.Down, T = Mathf.Max(0.05f, end - w.From), u = Mathf.Min(1f, (t - w.From) / T), v = m1.V.magnitude, full = Turn.Ease(v, 0.8f, 3f) * Turn.Ease(T, 0.25f, 0.42f) * m1.Gait, climb = m1.To.y - h.Ball.y; Vector3 go1 = Dir(m1.Head), ac1 = Right(go1), there = joint - hip; there = go1 * Vector3.Dot(there, going) + ac1 * Vector3.Dot(there, across) + Turn.Y * there.y;
            Vector3 flatTo = m1.To + m1.Lies * new Vector3(0f, 0f, -Figure.Ball - Heel) + m1.Lies * Turn.Nod(Strike) * new Vector3(0f, Figure.Sole, Heel), will = m1.P + there; will.y = m1.High + there.y; Angles(flatTo - will, go1, l, out float thigh1, out float knee1);
            float over = Mathf.Max(0f, On(m1.To, m1.Up, h.Ball) - h.Ball.y), topThigh = Mathf.Max(Turn.Mix(Turn.Mix(20f, 30f, m1.Gait), 42f, full) + 75f * over, thigh1 + 4f), topKnee = Mathf.Max(Turn.Mix(62f, 100f, full) + 40f * over, knee1 + 5f); const float a1 = 0.80f, a2 = 0.47f;
            float th = u < a1 ? Curve(u / a1, w.Thigh, w.ThighV * T * a1, topThigh, 0f) : Curve((u - a1) / (1f - a1), topThigh, 0f, thigh1, -v * 45f * T * (1f - a1)), kn = u < a2 ? Curve(u / a2, w.Knee, Mathf.Max(-150f, w.KneeV) * T * a2, topKnee, 0f) : Curve((u - a2) / (1f - a2), topKnee, 0f, knee1, 0f);
            float rt = th * Mathf.Deg2Rad, rs = (th - kn) * Mathf.Deg2Rad; ankle = joint + going * (l.Upper * Mathf.Sin(rt) + l.Lower * Mathf.Sin(rs)) - Turn.Y * (l.Upper * Mathf.Cos(rt) + l.Lower * Mathf.Cos(rs)); float goes = Turn.Mix(w.Side, Vector3.Dot(flatTo - m1.P, ac1), Turn.Ease(u, 0.05f, 0.9f)); ankle += across * (goes - Vector3.Dot(ankle - here, across));
            Quaternion lies = Turn.Mix(w.Flat, m1.Lies, Turn.Ease(u, 0.1f, 0.9f)); float free = Turn.Mix(w.Foot, Strike - knee1 + thigh1, Turn.Ease(u, 0f, 0.6f)) + 7f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, u * 1.1f)) * full, nose = Mathf.Min(kn - th + free, 82f); foot = lies * Turn.Nod(nose);
            float on0 = On(h.Ball, h.Up, ankle), on1 = On(m1.To, m1.Up, ankle); bool dip = On(h.Ball, h.Up, m1.To) < m1.To.y - 0.01f && On(m1.To, m1.Up, h.Ball) < h.Ball.y - 0.01f;      // a dip between: the higher of the two
            float floor = (dip ? Mathf.Max(on0, on1) : Turn.Mix(on0, on1, m1.Edge > 0f && m1.Up.y > 0.999f ? Turn.Ease(u, 0f, 0.35f) : m1.Edge < 0f ? Turn.Ease(u, 0.62f, 1f) : Turn.Ease(u, 0f, climb > 0.25f ? 0.42f : 0.75f))) + 0.042f * Mathf.Min(1f, u / 0.12f) * Mathf.Min(1f, (1f - u) / 0.13f), low = Mathf.Min((ankle + foot * toBall).y, (ankle + foot * toHeel).y), miss = floor - low; ankle.y += 0.5f * (miss + Mathf.Sqrt(miss * miss + 0.0001f * Mathf.Sin(Mathf.PI * u)));
            Pitch[q] = nose; Measure(q, ankle - joint, going, l, dt); side[q] = goes; return ankle;
        }
        internal void Told() => last = time;
        /// <summary>How the feet stand at the end.</summary>
        internal void Feet(Vector3[] ball, Quaternion[] flat, float[] heel) { for (int q = 0; q < 2; q++) { ball[q] = holds[q].Ball; flat[q] = holds[q].Flat; heel[q] = Pitch[q]; } }
        internal void Shift(Vector3 by) { Vector3 f = new Vector3(by.x, 0f, by.z); y0 += by.y; for (int i = 0; i < marks.Length; i++) { marks[i].P += f; marks[i].To += by; marks[i].High += by.y; } for (int q = 0; q < 2; q++) holds[q].Ball += by; }

        private static readonly Vector3 toBall = new Vector3(0f, -Figure.Sole, Figure.Ball), toHeel = new Vector3(0f, -Figure.Sole, -Heel);
        private static float On(Vector3 ball, Vector3 n, Vector3 at) => ball.y - ((at.x - ball.x) * n.x + (at.z - ball.z) * n.z) / Mathf.Max(0.3f, n.y);
        private static Vector3 Set(Vector3 ball, Quaternion flat, float p) => ball - flat * Turn.Nod(p) * toBall;
        private static float Longest(in Figure.Limb l) => Mathf.Sqrt(l.Upper * l.Upper + l.Lower * l.Lower + 2f * l.Upper * l.Lower * Mathf.Cos(Knee1 * Mathf.Deg2Rad));
        private static float Curve(float u, float a, float av, float b, float bv) { float s = u * u, c = s * u; return (2f * c - 3f * s + 1f) * a + (c - 2f * s + u) * av + (3f * s - 2f * c) * b + (c - s) * bv; }
        private static void Angles(Vector3 d, Vector3 going, in Figure.Limb l, out float thigh, out float knee)
        {
            float x = Vector3.Dot(d, going), y = -d.y, n = Mathf.Sqrt(x * x + y * y), m = Mathf.Max(Mathf.Abs(l.Upper - l.Lower) + 0.02f, Mathf.Min(n, (l.Upper + l.Lower) * 0.9995f)), r = Mathf.Acos(Mathf.Max(-1f, Mathf.Min(1f, (m * m - l.Upper * l.Upper - l.Lower * l.Lower) / (2f * l.Upper * l.Lower)))); knee = r * Mathf.Rad2Deg; thigh = (Mathf.Atan2(x, y) + Mathf.Asin(Mathf.Max(-1f, Mathf.Min(1f, l.Lower * Mathf.Sin(r) / m)))) * Mathf.Rad2Deg;
        }
        private void Measure(int q, Vector3 d, Vector3 going, in Figure.Limb l, float dt)
        {
            Angles(d, going, l, out float th, out float kn); if (dt > 0f) { thighV[q] = Mathf.Max(-900f, Mathf.Min(900f, (th - thigh[q]) / dt)); kneeV[q] = Mathf.Max(-900f, Mathf.Min(900f, (kn - knee[q]) / dt)); } thigh[q] = th; knee[q] = kn;
        }
    }
}
