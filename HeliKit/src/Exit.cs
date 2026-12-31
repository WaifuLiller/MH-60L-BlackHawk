using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// Out on foot, the helicopter on its wheels. Whoever sits on the sill puts both boots on the ground, brings his weight over them and goes. Whoever comes out of the cabin does not sit down first: one boot on the door's rail, the other one past it
    /// and down; he drops the last hand's breadth, takes it with the knee and runs on. First straight out until he is clear of wheel, wing and gun, then to his place in a half circle round his door, never to the tail, where he kneels and looks outwards.
    /// The phases are those of the ropes, so that all who count men need not care: Reach as long as he can still sit back, Swing from when he has let go of the helicopter, then Move (RoperMove.cs) and Guard. No engine calls, nothing made anew but for the way.
    /// </summary>
    internal sealed partial class Roper
    {
        /// <summary>What is free of his door, in the helicopter's frame: z from, to. Less than its whole width with ropes or bags at its rear edge or a wing over its front.</summary>
        internal struct Gap { internal float Low, High, Along, Round, Out, SlipX, SlipBy, SlipTo, SlipZ, SlipOut; internal bool Full, SlipAll; }      // Full: both squads aboard, the middle rows' seats in the doorway: there is one way out behind them and one before them. Along, Round, Out: x beside the hull, z of the corner and x clear of everything, of a way laid round what hangs there; Along 0: straight out. Slip: the same between hull and weapons (DoorGap.Slip), for all or for those before the middle rows; SlipX 0: none; SlipBy: the same behind the wing's foot; SlipTo: so far aft along the hull, from there slanting out to SlipZ
        private const float OffSill = 0.64f, OffRail = 0.44f, Comes = 0.34f;      // s until he can no longer sit back: from the sill, out of the cabin; s in which the cabin's posture turns into this one
        private const float Rail = 0.655f, RailX = 1.085f;                       // its upper side and its middle
        private const float Out1 = 8.5f;                                         // m from the helicopter's middle: his first goal, straight out; he turns off long before it
        private bool exits, via, files, tight; private int lead; private bool slants; private float varies, early, lane, rail, spotX, gapped; private float alley; private Vector3 final_, corner_, clear_, inward_, placed, frameAt, frameV, doorAt_, down_; private Quaternion frameTurn; private readonly Vector3[] onGun = new Vector3[2]; private readonly Quaternion[] onGunT = { Turn.None, Turn.None }; private readonly float[] swivels = new float[2]; private readonly bool[] holdsIt = new bool[2]; private Vector3 gunAt; private Quaternion gunTurn = Turn.None; private float brought;
        /// <summary>He is on his way out on foot, until he kneels at his place for the first time.</summary>
        internal bool Leaving => exits;
        /// <summary>Where he will kneel, while he brakes on his way out; else where he is.</summary>
        internal Vector3 Rests => exits && Now == Phase.Move && !via ? trail.Finish : Spot;
        /// <summary>For a man of the cabin: he will get out on foot, so no hand goes to the bar, and he is quick.</summary>
        internal bool Afoot { set { if (cabin != null) cabin.Afoot = value; } }
        /// <summary>He sits on the sill, or is in the door, and may go.</summary>
        internal bool CanGo => cabin == null ? Now == Phase.Seated : (Now == Phase.Door || Now == Phase.File) && cabin.Near && cabin.Wanted && !cabin.Hangs && world.Ahead == 0;

        /// <summary>He has to go down between the hull and the weapons.</summary>
        internal bool Slips(in Gap gap) => gap.SlipX > 0f && (gap.SlipAll || cabin != null && gap.Full && way < 0f);
        /// <summary>His lane through the door.</summary>
        private float Lane(in Gap gap)
        {
            if (!gap.SlipAll && Slips(gap)) return Past;
            if (gap.Full && cabin != null) { float w = Mathf.Min(way > 0f ? 0.17f : 0.26f, (gap.High - gap.Low) * 0.5f); return Mathf.Max(gap.Low + w, Mathf.Min(gap.High - w, Past)); }
            float z = cabin != null ? -0.040f - 0.085f * side - way * Cabin.Beside : sat.Hip.z, half = Mathf.Min(0.22f, (gap.High - gap.Low) * 0.5f); return Mathf.Max(gap.Low + half, Mathf.Min(gap.High - half, z));
        }
        private float Past => way > 0f ? -0.585f : 0.55f;      // z of the two ways past the middle rows' seats
        /// <summary>What is free outside is near enough to his way past the seats. If not, he cannot get out: he would have to climb over a row of seats.</summary>
        internal bool Fits(in Gap gap) => cabin == null || !gap.Full || Mathf.Abs(Lane(gap) - Past) < 0.5f;
        /// <summary>These two of one side have a way of their own each, and nothing to wait for.</summary>
        internal static bool Parted(bool full, string a, string b, int side) => full && Aft(a, side) != Aft(b, side);
        /// <summary>A wing's weapons leave only a part of the door that is far from where the rope hangs: then he comes to that part at once, before he has got up. No helicopter with ropes has such a door.</summary>
        internal void Lines(in Gap gap) { if (cabin == null) return; if (gap.Full) { cabin.Between(Past); return; } float by = Lane(gap) - (-0.040f - 0.085f * side - way * Cabin.Beside); cabin.Shift(Mathf.Abs(by) > Far ? by : 0f); cabin.Single = RearFirst(gap); }
        private const float Far = 0.4f;
        /// <summary>s into his way out before the next one starts for the door: at once when that one comes from the other side of it.</summary>
        private float Early1 => cabin != null && cabin.Single ? 0.40f : 0.10f;
        /// <summary>That part is the rear edge, before the knees of the rear row: so this whole row has to go before the front one can pass there.</summary>
        internal static bool RearFirst(in Gap gap) => gap.High < -0.15f;
        /// <summary>He sits on the sill, and the way of the other one there leads over his place: so he goes first, whatever the order.</summary>
        internal bool Across(Roper other, in Gap gap) { if (cabin != null || other.cabin != null || Now != Phase.Seated || other.Now != Phase.Seated) return false; float a = other.sat.Hip.z, b = other.Lane(gap), z = sat.Hip.z; return Mathf.Abs(b - a) > 0.4f && (z - a) * (b - a) > 0f && Mathf.Abs(z - a) < Mathf.Abs(b - a) + 0.45f; }
        /// <summary>Ground under his door that he can step down to, neither far below nor far above, and room to go on from there.</summary>
        internal bool Footing(in Gap gap)
        {
            world.Place(out Vector3 a, out Quaternion r); float z = Lane(gap); bool slip = Slips(gap); Vector3 p = a + r * new Vector3(side * (slip ? gap.SlipX : 1.65f), 0f, z), o = r * (slip ? new Vector3(0f, 0f, -0.6f) : new Vector3(side, 0f, 0f)); o.y = 0f; o = Pose.Unit(o);
            if (!world.Ground(p + Turn.Y * 0.9f, 1.6f, out Vector3 g, out Vector3 n) || n.y < 0.72f || g.y - p.y > 0.42f) return false; return world.Ground(p + o + Turn.Y * 1.4f, 2.8f, out Vector3 g2, out _) && world.Open(g + o * 0.3f, g2 + o * 0.3f);
        }
        /// <summary>Somebody who went before him out of the same door is far enough away for him to go too.</summary>
        internal bool Passed(Roper next, in Gap gap)
        {
            // Round a wing's weapons there is one way for all: the next one, who takes about a second to his first step out there, goes when this one will still be ahead of him then: a slow one has to be further on.
            // Between hull and weapons they go last, when nobody comes out across the end of that lane any more.
            bool slip = next.Slips(gap); if (slip && !Slips(gap)) { if (Now < Phase.Land) return false; Vector3 d2 = pose.Hip - at; d2.y = 0f; return !exits || Vector3.Dot(d2, outward) > gap.SlipX + 0.9f; }
            if (exits && files) { Vector3 d1 = turn * new Vector3(side * (slip ? gap.SlipX : 1.85f), 0f, next.Lane(gap)) + at; return Now >= Phase.Move && Filed(Spot) - Filed(d1) > Mathf.Max(0.9f, 2.6f - Speed.magnitude); }
            if (gap.Full && exits && Now == Phase.Move) { Vector3 d0 = pose.Hip - at - turn * new Vector3(side * 1.8f, 0f, next.Lane(gap)); if (d0.x * d0.x + d0.z * d0.z < 0.81f) return false; }      // sixteen behind a wing's weapons would only pile up there
            float apart = Mathf.Abs((exits ? lane : Lane(gap)) - next.Lane(gap)); if (exits && Now <= Phase.Move && cabin == null && next.cabin == null && side > 0 && next.sat.Hip.z < sat.Hip.z && apart < 0.47f && Vector3.Dot(pose.Hip - next.pose.Hip, outward) < 0.75f) return false;      // on the right the rifle of the one behind him would come down on his leg
            if (Now >= Phase.Land) return true; if (gap.Full && apart > 0.6f) return true; if (cabin == null && next.cabin == null && apart > 0.47f) return true;      // side by side on the sill they do not wait for one another
            if (!exits || Now < Phase.Reach || drops || t < 0.12f) return false; Vector3 d = pose.Hip - next.pose.Hip; d.y = 0f; float n = Vector3.Dot(d, outward); return n > (cabin == null && next.cabin == null ? 0.45f : apart > 0.3f ? 0.55f : 0.85f);
        }

        /// <summary>His place in the half circle, as degrees ahead of straight out of the door, and m from it. order: the seats of all of his side who get out, in the order they go; me: which of them. The door men lie spread over all of it as they sit, for they are long gone when the
        /// first man of the cabin comes. Of those who come from this side of the door the first go furthest round. So nobody runs across another's way.</summary>
        internal static void Round(string[] order, int n, int me, int side, out float ahead, out float far)
        {
            int doors = 0, sits = 0, front = 0, back = 0; bool door = order[me][0] != 'C', aft = !door && Aft(order[me], side); for (int i = 0; i < n; i++) if (order[i][0] != 'C') { doors++; if (door && Figure.Seats[order[i]][0].At.z > Figure.Seats[order[me]][0].At.z) sits++; } else if (i < me) { if (Aft(order[i], side)) back++; else front++; }
            int at = 0; if (door) at = Post(sits, doors, n); else { int left = aft ? n - doors - 1 - back : front; for (int i = 0; i < n; i++) { bool taken = false; for (int d = 0; d < doors; d++) taken |= Post(d, doors, n) == i; if (!taken && left-- == 0) { at = i; break; } } }
            const float first = 55f, last = -22f; float step = n > 1 ? Mathf.Min(24f, (first - last) / (n - 1)) : 0f; ahead = (first + last) * 0.5f + step * ((n - 1) * 0.5f - at); int rows = n <= 4 ? 1 : n <= 7 ? 2 : 3; far = rows == 1 ? 8f : 7f + 2.5f * (at % rows);      // about 3 m from man to man, or they would look for other places (Squad.Taken)
        }
        private static int Post(int i, int doors, int n) => doors > 1 ? (i * (n - 1) + (doors - 1) / 2) / (doors - 1) : (n - 1) / 2;

        /// <summary>Go, on foot. ahead, far: his place (Round).</summary>
        internal void Exit(in Gap gap, float ahead, float far)
        {
            if (Now == Phase.Reach) { if (exits && (cabin == null || cabin.Wanted)) drops = false; return; } if (!CanGo) return; exits = true; drops = false; Now = Phase.Reach; t = -0.35f * wait / tempo; sense = 1f; lane = Lane(gap); rail = gap.Full && cabin != null ? Turn.Mix(Past, lane, 0.35f) : lane; slants = rail != lane; lead = cabin != null ? cabin.Behind : Mathf.Abs(sat.Hip.z - lane) < 0.03f && Mathf.Abs(sat.Hip.z - 0.03f) > 0.02f ? Hash(seed, 31) > 0f ? 1 : 0 : side * (sat.Hip.z - lane) > 0f ? 1 : 0; varies = Hash(seed, 32); via = true; brought = 0f; rem = 0f;
            world.Place(out Vector3 a, out Quaternion r); placed = a; tight = Slips(gap); spotX = tight && cabin != null ? gap.SlipX - 0.02f : cabin != null ? 1.80f : 1.34f; float along = tight ? gap.SlipBy : gap.Along, corner = tight ? gap.SlipZ : gap.Round, clear = tight ? gap.SlipOut : gap.Out; Vector3 M(float x, float z) => a + r * new Vector3(side * x, 0f, z); doorAt_ = M(1.1f, lane); Vector3 spot0 = M(spotX, lane); if (world.Ground(spot0 + Turn.Y * 0.9f, 2.2f, out Vector3 g, out Vector3 n)) { spot0.y = g.y; down_ = g; } else { n = Turn.Y; down_ = spot0; }
            float b = ahead * Mathf.Deg2Rad; Vector3 to = M(1.1f + far * Mathf.Cos(b), lane * 0.5f + far * Mathf.Sin(b)), out_ = to - M(0f, 0f); final_ = to;
            if (trail == null) { trail = new Trail(world); march = new March { Rests = kneel }; } alley = Mathf.Abs(gap.SlipTo - corner); files = along != 0f; corner_ = M(along, corner); clear_ = M(clear, corner); inward_ = r * new Vector3(0f, 0f, corner < lane ? 1f : -1f); target = files ? final_ : M(Out1, lane * 1.2f); near_ = 0.8f; faces = true; face = Mathf.Atan2(out_.x, out_.z) * Mathf.Rad2Deg; resent = called = halts = false; Goes = Going.Moving; blocked = asides = 0; went = 0f; spot = spot0; trail.To(spot0, n, target, near_); if (files) { via = false; if (!tight) trail.Lead(M(along, Turn.Mix(lane, corner, 0.25f))); Files(spot0); } left = 0f;
        }
        private void Files(Vector3 p) { float x = Vector3.Dot(p - corner_, outward), z = Vector3.Dot(p - corner_, inward_); if (z > 0.6f && !tight) trail.Lead(corner_ + inward_ * 0.45f); if (x < 0.4f && !tight) trail.Lead(corner_ + outward * 0.45f); trail.Lead(clear_); }
        /// <summary>He is on the laid way; how far along it a place is, m.</summary>
        internal bool Files_ => files && Now == Phase.Move; internal int Side => side;
        internal float Filed(Vector3 p) { Vector3 d = p - corner_; float z = Vector3.Dot(d, inward_), x = Vector3.Dot(d, outward); return x - Mathf.Max(0f, z); }
        /// <summary>On the way between hull and weapons and out behind them: where on it he walks to, and whether he is still beside the hull.</summary>
        private bool Alley(Vector3 p, out Vector3 to, Vector3 else_) { float z = Vector3.Dot(p - corner_, inward_), x = Vector3.Dot(p - corner_, outward); to = else_; if (x > 0.35f) { to = corner_ + outward * (x + 0.6f); to.y = p.y; return false; } to = z > alley + 0.38f ? corner_ + inward_ * (z - 0.40f) : corner_ + outward * 0.6f; to.y = p.y; return true; }
        private void ExitShifts(Vector3 by) { final_ += by; corner_ += by; clear_ += by; placed += by; frameAt += by; doorAt_ += by; down_ += by; }

        /// <summary>x from a to b with these speeds at both ends.</summary>
        private static float Bow(float t, float t0, float a, float va, float t1, float b, float vb) { float T = t1 - t0, u = Mathf.Max(0f, Mathf.Min(1f, (t - t0) / T)), u2 = u * u, u3 = u2 * u; return (2f * u3 - 3f * u2 + 1f) * a + (u3 - 2f * u2 + u) * T * va + (3f * u2 - 2f * u3) * b + (u3 - u2) * T * vb; }

        /// <summary>m/s outward as his boots take him. Before a wing's weapons he comes down softly and already turned towards his way.</summary>
        private float Leaps => tight ? 0.05f : files ? 0.9f : cabin != null ? 1.75f : 1.25f;
        private float Turns => files ? (tight ? 88f : 60f) * (Vector3.Dot(corner_ - doorAt_, Turn.Round(home) * Turn.X) > 0f ? 1f : -1f) : 0f;
        private float Free => cabin != null ? 0.62f : 0.88f;      // s: from here on nothing carries him but his boots
        private float Ducks => cabin == null ? 0f : 1f - Turn.Ease(Mathf.Abs(lane + 0.040f + 0.085f * side), 0.215f, 0.26f);      // the bar the ropes hang from is so near beside him that he stays bent until he is past it
        private const float Tall = 1.25f;      // his hips as he stands on the rail with one leg, nearly upright: his head is out under the door's upper edge by then
        /// <summary>The way of his hips, in the helicopter's frame: out over the sill, then down as a thing falls.</summary>
        private Vector3 Way_(float s, Vector3 from)
        {
            float T = Free, x, y, vx, vy, tall = Tall - 0.06f * Ducks; if (cabin != null) { x = s < 0.34f ? Bow(s, 0f, side * from.x, 1.0f, 0.34f, 1.00f, 1.35f) : Bow(s, 0.34f, 1.00f, 1.35f, T, tight ? spotX - 0.02f : 1.47f, Leaps); y = s < 0.28f ? Bow(s, 0f, from.y, 0f, 0.28f, tall, 0f) : Bow(s, 0.28f, tall, 0f, T, 0.98f, -1.25f); vx = Leaps; vy = -1.25f; }
            else { float hx = side * from.x; x = s < Down1 ? Bow(s, 0f, hx, 0f, Down1, 1.14f, 0.60f) : Bow(s, Down1, 1.14f, 0.60f, T, 1.40f, Leaps); float lies = Perch(Mathf.Min(x, 1.14f)); y = Turn.Mix(lies + (from.y - Perch(hx, true)) * (1f - Turn.Ease(s, 0f, 0.20f)), 0.795f, Turn.Ease(s, Down1, T)); vx = Leaps; vy = 0f; }
            if (s > T) { float f = s - T; x += vx * f; y += vy * f - 0.5f * G * f * f; } return new Vector3(side * x, y, Turn.Mix(from.z, lane, slants ? Turn.Ease(s, 0.10f, 0.62f) : Turn.Ease(s, 0.02f, 0.5f)));
        }

        // --- off the sill: his seat and then his thighs lie on the floor and the rail until the first boot has the ground
        private const float Down1 = 0.48f;      // s: the first boot's ball is down
        private readonly Vector3[] goes = new Vector3[2], sits = new Vector3[2]; private readonly Quaternion[] goesT = new Quaternion[2]; private readonly float[] rolls = new float[2];
        /// <summary>Where his boots are at s, whatever his hips do: from where they hung to the ground, ball first, then the heel.</summary>
        private void Treads(float s, Vector3 A, Quaternion R)
        {
            for (int q = 0; q < 2; q++)
            {
                float e = q == 0 ? 1f : -1f, down = q == lead ? Down1 : Down1 + 0.09f + 0.03f * varies, from = q == lead ? 0f : 0.04f, v = Mathf.Max(0f, Mathf.Min(1f, (s - from) / (down - from))), u = Turn.Ease(v, 0f, 1f), late = v * v * v * Mathf.Sqrt(v) * (4.5f - 3.5f * v); rolls[q] = 45f * (1f - Turn.Ease(s, down, down + 0.22f));
                Vector3 g = A + R * new Vector3(side * (1.36f + 0.02f * e), 0f, lane - side * e * 0.105f), n; if (world.Ground(new Vector3(g.x, down_.y + 0.6f, g.z), 1.4f, out Vector3 h, out n)) g.y = h.y; else { g.y = A.y - 9f; n = Turn.Y; } g.y = Mathf.Max(g.y, A.y - 0.75f);      // he sits back while it climbs: his boots do not stay below
                flat[q] = Flat(n, bearing + e * 6f); ball[q] = g + n * Figure.Sole + flat[q] * toBall; goesT[q] = Turn.Mix(seat.FootTurn[q], flat[q] * Turn.Nod(rolls[q]), u); Vector3 to = ball[q] - flat[q] * Turn.Nod(rolls[q]) * toBall; goes[q] = Turn.Mix(seat.Foot[q], to, u); goes[q].y = Turn.Mix(seat.Foot[q].y, to.y, late); sits[q] = Turn.Back(turn) * (seat.Foot[q] - at); footAt[q] = Turn.Back(R) * (goes[q] - A); footAt[q].y = Mathf.Max(footAt[q].y, Turn.Mix(sits[q].y, to.y - g.y, late) - 0.05f);      // for Perch: when it climbs his legs hang, and that must not throw his hips about
            }
        }
        private readonly Vector3[] footAt = new Vector3[2];
        /// <summary>m from the middle of the thigh to its underside, trousers and all, every 4 cm from the hip.</summary>
        private static readonly float[] under = { 0.082f, 0.088f, 0.092f, 0.096f, 0.099f, 0.099f, 0.092f, 0.082f, 0.069f, 0.056f, 0.051f };
        /// <summary>How high his hips are, that far out, as he lies on the floor with his seat or on the rail with his thighs, his boots where they are.</summary>
        private float Perch(float x, bool sat_ = false)
        {
            float y = 0.58f, step = 0.015f, up = Figure.Legs[0].Upper, low = Figure.Legs[0].Lower; for (int i = 0; i < 34; i++)      // the lowest place that is free: up in steps, then the last step halved
            {
                float need = -9f; for (int q = 0; q < 2; q++)
                {
                    Vector3 f = sat_ ? sits[q] : footAt[q]; float dx = side * f.x - x, dy = f.y - y, l = Mathf.Min(Mathf.Sqrt(dx * dx + dy * dy), (up + low) * 0.999f), c = (up * up + l * l - low * low) / (2f * up * l), a = Mathf.Atan2(dy, dx) + Mathf.Acos(Mathf.Max(-1f, Mathf.Min(1f, c))), cx = Mathf.Cos(a), cy = Mathf.Sin(a);
                    for (int k = 0; k <= 20; k++) { float r = k % 2 == 0 ? under[k / 2] : 0.5f * (under[k / 2] + under[k / 2 + 1]), w = 0.02f * k, dr = Mathf.Max(0f, Mathf.Abs(x + cx * w - 1.083f) - 0.012f); if (dr < r) need = Mathf.Max(need, 0.649f + Mathf.Sqrt(r * r - dr * dr) - y - cy * w); }
                }
                if (step == 0.015f && need > 0f && y < 0.90f) { y += step; continue; } step *= 0.5f; if (step < 0.00005f) break; y += need > 0f ? step : -step;
            }
            const float floor = 0.644f, soft = 0.04f; float h = Mathf.Max(0f, soft - Mathf.Abs(y - floor)); return Mathf.Max(y, floor) + h * h / (4f * soft);
        }

        /// <summary>From the order until his boots have him.</summary>
        private void Out()
        {
            Vector3 moved_ = at - placed; placed = at; if (moved_ != Turn.O) { Shifts(moved_); final_ += moved_; corner_ += moved_; clear_ += moved_; doorAt_ += moved_; if (Now == Phase.Reach) down_ += moved_; } trail.Step(dt);
            float s = Mathf.Max(0f, t), off = cabin != null ? OffRail : OffSill; bool sill = cabin == null;
            if (Now == Phase.Reach && s >= off && !drops) { Now = Phase.Swing; frameAt = at; frameTurn = turn; frameV = dt > 0f ? moved_ * (1f / dt) : Turn.O; if (frameV.magnitude > 30f) frameV = Turn.O; } else if (Now == Phase.Swing) frameAt += frameV * dt;
            Vector3 A = Now == Phase.Swing ? frameAt : at; Quaternion R = Now == Phase.Swing ? frameTurn : turn;
            if (sill) { Sit(0f); Keep(1f - Turn.Ease(s, 0f, 0.4f), 1f - Turn.Ease(s, 0f, 0.4f), 1f - Turn.Ease(s, 0f, 0.4f), 1f - Turn.Ease(s, 0f, 0.3f)); } else { cabin.Step(Now == Phase.Reach ? dt : 0f, turn, 0, true); cabin.Show(at, turn, seat); Keep(0f, 0f, 0f, 0f); }
            float w = Turn.Ease(s, 0f, sill ? 0.30f : Comes); Vector3 from = Turn.Back(turn) * (seat.Hip - at);
            // The trunk as the run has it (Go_), so that nothing is left to be mended there.
            bearing = home + Turns * (tight ? Turn.Ease(s, sill ? 0.2f : 0.14f, 0.48f) : Turn.Ease(s, sill ? 0.3f : 0.38f, Free));      // tight: turned before his rifle gets as far as the weapons
             lean = sill ? Turn.Mix(-18f - 2f * varies, -14f, Turn.Ease(s, 0.45f, 0.86f)) * Turn.Ease(s, 0.05f, 0.50f) : Turn.Mix(-42f, -12f, Turn.Ease(s, 0.02f + 0.28f * Ducks, 0.42f + 0.15f * Ducks)); curl = sill ? Turn.Mix(20f, 14f, Turn.Ease(s, 0.4f, 0.7f)) : 11f; head = sill ? 9f : Turn.Mix(9f, 4f, Turn.Ease(s, 0.2f, 0.6f)); aside = 0f; leanV = curlV = headV = asideV = 0f; Quaternion F = Turn.Round(bearing);
            if (sill) Treads(s, A, R); Vector3 way_ = Way_(s, from); other.Hip = A + R * way_; other.HipTurn = F * Turn.Nod(-lean); other.Spine = Turn.Nod(curl * 0.5f); other.Chest = Turn.Nod(curl * 0.5f); Look(other, F, aside, head); other.Rifle = seat.Rifle; other.RifleTurn = seat.RifleTurn;
            for (int q = 0; q < 2; q++) { float e = q == 0 ? 1f : -1f; other.Hand[q] = seat.Hand[q]; other.HandTurn[q] = seat.HandTurn[q]; other.Swivel[q] = seat.Swivel[q]; other.Bend[q] = seat.Bend[q]; other.Tip[q] = seat.Tip[q]; other.Shrug[q] = seat.Shrug[q]; other.Foot[q] = seat.Foot[q]; other.FootTurn[q] = seat.FootTurn[q]; other.Knee[q] = new Vector3(e * 0.10f, 0.3f, 1f); }
            pose.Mix(seat, other, w, 0f, 0f, w, w, 0f);
            if (s <= w * 0f + 1e-6f) { hipV = Turn.O; return; }
            if (sill) pose.Hip = other.Hip;
            // --- boots
            float ground0 = down_.y; Vector3 up1 = Turn.Y; float z0 = lane;
            for (int q = 0; q < 2; q++)
            {
                float e = q == 0 ? 1f : -1f; Vector3 f0 = Turn.Back(turn) * (seat.Foot[q] - at), joint = pose.Hip + pose.HipTurn * (Figure.Rest[Figure.Thigh[q]] - Figure.Rest[0]); float zq = (!sill && q != lead ? rail : z0) - side * e * 0.105f; heel[q] = 0f; Vector3 p; float pitch_;
                if (!sill && q != lead)
                {
                    // Up onto the rail, on its ball; it stays there until the other one is down, and rolls over the toes.
                    float k = Turn.Ease(s, 0.05f, 0.29f); pitch_ = Turn.Mix(6f, 46f, Turn.Ease(s, 0.26f, Free)); Quaternion f = F * Turn.Round(e * 5f); Vector3 b = A + R * new Vector3(side * RailX, Rail, zq); flat[q] = f; Vector3 a = b - f * Turn.Nod(pitch_) * toBall; float l = (a - joint).magnitude; if (l > 0.775f) { float lo = pitch_, hi = 72f; for (int i = 0; i < 8; i++) { float m = (lo + hi) * 0.5f; if ((b - f * Turn.Nod(m) * toBall - joint).magnitude > 0.775f) lo = m; else hi = m; } pitch_ = hi; a = b - f * Turn.Nod(pitch_) * toBall; }
                    p = Turn.Mix(seat.Foot[q], a, k); p.y += 0.05f * Mathf.Sin(Mathf.PI * k);
                    // Then he draws it after him, bent, over the rail's outer edge.
                    float l1 = Turn.Ease(s, 0.42f, Free + 0.04f); if (l1 > 0f) { Vector3 o = R * new Vector3(side, 0f, 0f), free = joint - o * 0.35f - Turn.Y * 0.265f; free += (Vector3.Dot(p - joint, F * Turn.X) - Vector3.Dot(free - joint, F * Turn.X)) * (F * Turn.X); p = Turn.Mix(p, free, l1); float x = side * (Turn.Back(R) * (p - A)).x, clear = (A + R * new Vector3(side * 1.1f, Rail + 0.18f, zq)).y; p.y += Mathf.Max(0f, clear - p.y) * (1f - Turn.Ease(x, 1.16f, 1.30f)) * Turn.Ease(s, 0.42f, 0.54f); pitch_ = Turn.Mix(pitch_, 64f, l1); }
                    pose.Foot[q] = p; pose.FootTurn[q] = Turn.Mix(seat.FootTurn[q], f * Turn.Nod(pitch_), k); heel[q] = pitch_; ball[q] = p + pose.FootTurn[q] * toBall; if (l1 > 0f) ball[q].y = Turn.Mix(ball[q].y, down_.y, l1); continue;
                }
                if (sill)
                {
                    // A boot cannot be further down than the leg is long; softly, so that it does not stop at once.
                    p = goes[q]; Vector3 d1 = p - joint; float o = 0.05f - d1.y - Mathf.Sqrt(Mathf.Max(0.18f, 0.6006f - d1.x * d1.x - d1.z * d1.z)); if (o > 0f) p.y += o < 0.10f ? o * o * 5f : o - 0.05f;
                    pose.Foot[q] = p; pose.FootTurn[q] = goesT[q]; heel[q] = rolls[q]; if (q == lead) gapped = p.y - goes[q].y; continue;
                }
                float x1 = spotX; Vector3 g = A + R * new Vector3(side * x1, 0f, zq), n = Turn.Y; if (world.Ground(new Vector3(g.x, down_.y + 0.6f, g.z), 1.4f, out Vector3 h, out n)) g.y = h.y; else { g.y = A.y - 9f; n = Turn.Y; } g.y = Mathf.Max(g.y, A.y - 0.75f);      // he sits back while it climbs: his boots do not stay below
                Quaternion lies = Flat(n, bearing + e * 6f); Vector3 stands = g + n * Figure.Sole; float a0 = 0.16f, a1 = Free + 0.10f, u = Turn.Ease(s, a0, a1); Vector3 start = seat.Foot[q]; p = Turn.Mix(start, stands, u);
                { float over = Turn.Ease(s, a0, 0.36f) * (1f - Turn.Ease(s, 0.42f, a1)), x = side * (Turn.Back(R) * (p - A)).x; p.y = Mathf.Max(p.y, Turn.Mix(p.y, (A + R * new Vector3(side * 1.1f, Rail + Figure.Sole + 0.10f, zq)).y, over)); }
                pitch_ = Turn.Mix(20f, 0f, Turn.Ease(s, 0.45f, a1)) * Turn.Ease(s, a0, 0.35f); pose.FootTurn[q] = Turn.Mix(seat.FootTurn[q], lies, u) * Turn.Nod(pitch_);
                // It cannot be further down than the leg is long: then he has to come down first.
                Vector3 d = p - joint; float reach_ = 0.76f; if (s > 0.40f && d.magnitude > reach_) { float hx = d.x * d.x + d.z * d.z; if (hx > 0.40f) { float c = Mathf.Sqrt(0.40f / hx); d.x *= c; d.z *= c; hx = 0.40f; } p = joint + new Vector3(d.x, -Mathf.Sqrt(Mathf.Max(0.01f, reach_ * reach_ - hx)), d.z); }
                pose.Foot[q] = p; ball[q] = stands + lies * toBall; ball[q].y = Mathf.Max(ball[q].y, g.y - 0.2f); flat[q] = lies; if (q == lead) gapped = p.y - stands.y;
            }
            // --- hands: they keep what they have of the rifle, and that keeps its place before his chest until he is out
            if (sill ? Now == Phase.Reach : s < Comes) Notes(); early = sill ? 0.7f * Turn.Ease(s, 0.30f, 0.94f) : 0.7f * Turn.Ease(s, Comes, Free + 0.12f); Carries(early);
            Load = Weight = BootsAt = 0f; if (Now == Phase.Swing && s >= Free * 0.92f && gapped < 0.012f) Lands_();
        }
        private void Notes()
        {
            gunAt = seat.Rifle; gunTurn = seat.RifleTurn; Quaternion r = Turn.Back(seat.ChestTurn * seat.RifleTurn); Vector3 g = seat.ChestAt + seat.ChestTurn * seat.Rifle; for (int q = 0; q < 2; q++) { onGun[q] = r * (seat.Hand[q] - g); onGunT[q] = r * seat.HandTurn[q]; Vector3 sh = Shoulder(seat, q); swivels[q] = seat.Out[q] == Turn.O ? seat.Swivel[q] : Cabin.Toward(q, seat.ChestTurn, seat.Hand[q] - sh, seat.ChestTurn * seat.Out[q]); Vector3 c = onGun[q]; c.y = 0f; holdsIt[q] = c.magnitude < 0.19f; if (holdsIt[q]) roll0[q] = Cabin.RollOf(q, Turn.Back(Cabin.Fore(seat, q, sh, seat.Hand[q], swivels[q])) * seat.HandTurn[q]); }
        }
        /// <summary>k: 0 the rifle as he had it in the helicopter, 1 as in the run. His hands go with it.</summary>
        private void Carries(float k)
        {
            Quaternion c = pose.ChestTurn; Vector3 chest = pose.ChestAt; float[] h = round_[Carry]; bool runs = Now == Phase.Move; Vector3 will = runs ? pose.Rifle : new Vector3(h[0], h[1], h[2]); Quaternion will1 = runs ? pose.RifleTurn : Barrel(h[3], h[4], h[5]); float er = runs ? elbowR : 6f, el = runs ? elbowL : h[6]; pose.Rifle = Turn.Mix(gunAt, will, k) + new Vector3(0f, 0f, 0.02f * Mathf.Sin(Mathf.PI * k)); pose.RifleTurn = Turn.Mix(gunTurn, will1, k);      // out of the helicopter with the muzzle down before him, then across his chest as he runs
            Quaternion r = c * pose.RifleTurn; Vector3 g = chest + c * pose.Rifle; elbowR = Turn.Mix(swivels[0], er, k); elbowL = Turn.Mix(swivels[1], el, k); float s = Mathf.Max(0f, t);
            for (int q = 0; q < 2; q++)
            {
                if (runs) other.MixArm(pose, pose, q, 0f); float mine = holdsIt[q] ? Turn.Ease(k, 0f, 0.80f) : 1f; pose.Hand[q] = g + r * onGun[q]; pose.HandTurn[q] = r * onGunT[q]; pose.Swivel[q] = q == 0 ? elbowR : elbowL; pose.Out[q] = Turn.O; pose.Shrug[q] = seat.Shrug[q] * (1f - k); pose.Bend[q] = seat.Bend[q]; pose.Tip[q] = seat.Tip[q];
                if (mine > 0f) { Rifled(q, chest, c); if (!holdsIt[q] && Now <= Phase.Swing) { if (cabin == null) mine = Pushes(q, s); else { mine = Turn.Ease(s, 0.05f, 0.55f); pose.Hand[q] = seat.Hand[q]; pose.HandTurn[q] = seat.HandTurn[q]; } } Blend(q, mine); }
            }
        }

        /// <summary>A hand that is free goes to the sill beside him and pushes him off it, then to the rifle: how far it is there.</summary>
        private float Pushes(int q, float s)
        {
            float e = q == 0 ? 1f : -1f, k = Turn.Ease(s, 0f, 0.20f); Vector3 to = at + turn * new Vector3(side * PushX, PushY, sat.Hip.z - side * e * 0.25f), out_ = turn * new Vector3(-side * 0.6f, 0.2f, -side * e * 0.8f);
            pose.Hand[q] = Turn.Mix(seat.Hand[q], to, k) + turn * new Vector3(0f, 0.05f, -side * e * 0.07f) * Mathf.Sin(Mathf.PI * k); Vector3 sh = Shoulder(pose, q); pose.Swivel[q] = Turn.Mix(seat.Swivel[q], Cabin.Toward(q, pose.ChestTurn, pose.Hand[q] - sh, out_), k);
            // The palm flat, the fingers out over the edge and a little aside, no further back on the wrist than it goes.
            Vector3 h = seat.HandTurn[q] * Figure.Along[q], f = turn * new Vector3(side * 0.8f, 0f, -side * e * 0.6f); pose.HandTurn[q] = Turn.Round(k * Mathf.DeltaAngle(Mathf.Atan2(h.x, h.z) * Mathf.Rad2Deg, Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg)) * seat.HandTurn[q];
            h = pose.HandTurn[q] * Figure.Along[q]; f = Cabin.Fore(pose, q, sh, pose.Hand[q], pose.Swivel[q]) * Figure.Arms[q].LowerAlong; float c = Vector3.Dot(h, f); if (c < 0.34f) pose.HandTurn[q] = Turn.FromTo(h, f * 0.34f + Pose.Unit(h - f * c) * 0.94f) * pose.HandTurn[q];
            return Turn.Ease(s, 0.36f, 0.68f);
        }
        private const float PushX = 1.03f, PushY = Rail + 0.085f;

        /// <summary>From how the arm lies to how the other posture has it; the hand turns with its forearm, never the short way through the room, for from upright to across the chest that would take it right round.</summary>
        private void Blend(int q, float k)
        {
            Vector3 sh = Shoulder(pose, q); Quaternion a = Turn.Back(Cabin.Fore(pose, q, sh, pose.Hand[q], pose.Swivel[q])) * pose.HandTurn[q], b = Turn.Back(Cabin.Fore(pose, q, sh, other.Hand[q], other.Swivel[q])) * other.HandTurn[q]; pose.MixArm(pose, other, q, k); if (k >= 1f) return;
            pose.HandTurn[q] = Cabin.Fore(pose, q, sh, pose.Hand[q], pose.Swivel[q]) * Rolled(q, a, b, k);
        }
        /// <summary>As Cabin.Between, but the first one's roll is counted on from how he sat: where it goes past half a turn the forearm would swing round from one picture to the next.</summary>
        private Quaternion Rolled(int q, Quaternion a, Quaternion b, float k)
        {
            Vector3 l = Figure.Arms[q].LowerAlong; float o = q * 90f, ra = Cabin.RollOf(q, a), rb = Cabin.RollOf(q, b); if (holdsIt[q] || k > 0f) ra += 360f * Mathf.Floor((roll0[q] - ra + 180f) / 360f); if (!holdsIt[q]) roll0[q] = ra;
            return Turn.By(l, Turn.Mix(ra, rb, k) + o) * Turn.Mix(Turn.By(l, -ra - o) * a, Turn.By(l, -rb - o) * b, k);
        }
        private readonly float[] roll0 = new float[2];

        /// <summary>His boot has the ground: from here on he runs (Go_).</summary>
        private void Lands_()
        {
            moved = true; Now = Phase.Move; t = 0f; still = false; OnRope = false; Clear = true; hip = pose.Hip; Vector3 v = outward * Leaps; height = hip.y; heightV = cabin != null ? Mathf.Max(-2.2f, hipV.y) : 0f; hipV = v; roundV = 0f; lowT = aimT = calm = spun = twisted = tilts = stride = twist = nods = 0f; spunV = twistedV = tiltsV = 0f; rises = 0; ends = 0; climbs = 0.30f; gait = 1f; footing = 0f; ground = Mathf.Min(ball[0].y, ball[1].y);
            march.Begin(new Vector3(hip.x, height, hip.z), new Vector3(v.x, heightV, v.z), bearing, 0f, ball, flat, heel, 1 - lead, cabin != null ? -0.01f : 0.18f, gait);
            for (int q = 0; q < 2; q++) march.Begin(q, pose.Foot[q], pose.Hip + pose.HipTurn * (Figure.Rest[Figure.Thigh[q]] - Figure.Rest[0])); while (march.Wants) Next(); march.Aim(); dt = 0f;      // this picture's way is already done
        }

        /// <summary>After each picture of the run, until he kneels.</summary>
        private void Runs_()
        {
            brought += dt; float k = early + (1f - early) * Turn.Ease(brought, 0f, 0.32f); if (brought < 0.32f) Carries(k);
            if (via && Now == Phase.Move) { Vector3 d = march.Last.P - doorAt_; d.y = 0f; if (Vector3.Dot(d, outward) > 2.3f || d.magnitude > 3f || Goes != Going.Moving) { via = false; if (Goes == Going.Moving) { target = final_; near_ = 0.8f; Seek(); trail.Step(0f); } } }
            if (Now == Phase.Guard && t > 0.3f || Now >= Phase.Fall || brought > 25f) exits = false;
        }
    }
}
