using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// A man of the squads from his cabin seat to the sill. His way is a row of postures (stations) with a number u running along it, so that he can stop, wait and turn back anywhere; at 0 he is the seated man of the seats' file. Hips and trunk follow u;
    /// his boots stand where they were put down until a step takes them to where they ought to be; his hands hold something real of the cabin, his knees or his rifle and change from one to the next. All in the helicopter's own frame. No engine calls, nothing made anew in Step.
    /// Places from interior\seats\notes\room.md and the drawn cabin; how men come to the rope: squad\refs\REPORT.md.
    /// </summary>
    internal sealed class Cabin
    {
        internal const float Floor = 0.56f; private const float Lip = 0.09f;                       // the door's rail stands this high over the floor, x 1.067 to 1.10
        private enum Hold { Seat, Buckle, Grip, Knee, Bar, Air, Rope }      // Seat: as the file has it, on his thigh or on the rifle's butt; Grip: the right hand the pistol grip, the left one the post in front
        private const int X = 0, Y_ = 1, Z = 2, Head = 3, Lean = 4, Curl = 5, Twist = 6, Gaze = 7, Down = 8, Legs = 9, Leg = 6, All = Legs + 2 * Leg, Most = 9;      // a leg: x z height yaw pitch, its knee outwards

        internal readonly Stance S = new Stance(); internal readonly float[] Keep = { 1f, 1f, 1f, 1f, 1f };
        internal float U { get; private set; }
        internal bool Wanted { get; private set; }                    // he has the order
        private bool afoot; internal bool Afoot { get => afoot; set { if (afoot == value) return; afoot = value; if (U > 0f) return; at = 0; Plan(); Look(0f); } }      // he gets out on foot: then nobody kneels in the door
        internal int Behind => b;                                     // the boot on the rope's side
        internal bool Hangs;                                          // stop: he stays as he is
        internal const float Reaching = 1.3f;                // s from the squat in the door to the rope
        internal const float Lowers0 = 0.25f, Lowers1 = 0.96f;      // s, in which the free hand lets the rifle down before it goes to the rope too
        internal bool Home => !Wanted && U == 0f && stir < 0.0005f;
        internal bool Open => U >= 1f;
        internal bool Risen => U >= up - 0.1f;
        internal bool Near => U > door - 0.55f;
        internal bool Settled => Mathf.Abs(U - door) < 0.05f && Mathf.Abs(v) < 0.5f && !air[0] && !air[1] && Mathf.Max(Off(0), Off(1)) < 0.05f;

        private readonly Stance sat; private readonly char row; private readonly int side, rank, b; internal int Rank => rank; private readonly bool inner, cross; private readonly float way, seed, tempo, eye;      // cross: his seat is on the other side; b: his hand and boot on the rope's side when he looks out of the door
        private readonly float[,] c = new float[All, Most], m = new float[All, Most]; private readonly float[] time = new float[Most], now = new float[All]; private readonly Hold[,] holds = new Hold[2, Most]; private int n, door, up;
        private readonly float s1, s2, s3, s4, calm; private readonly bool kneels, low;
        private float v, stir, age, goal, waits, reach; private Vector2 lean, leanV, sway, swayV; private Vector3 upright = Turn.Y;
        // boots: where the ball is, flat, and how the foot lies; where the step goes
        private readonly Vector3[] ball = new Vector3[2], from = new Vector3[2], to = new Vector3[2]; private readonly float[] yaw = new float[2], pitch = new float[2], yaw0 = new float[2], yaw1 = new float[2], pitch0 = new float[2], shown = new float[2], step = new float[2], takes = new float[2], pitchV = new float[2]; private readonly bool[] air = new bool[2], high = new bool[2]; private readonly float[] rails = new float[2]; private float stood;      // rails: 1 this leg goes over the door's rail, its knee up
        // hands
        private readonly Hold[] has = new Hold[2]; private readonly float[] g = { 1f, 1f }, over = { 0.4f, 0.4f }; private readonly Stance snap = new Stance(), live = new Stance();
        private readonly Quaternion hip0, spine0, chest0; private readonly float head0;

        internal Cabin(string seat, int side, int rank, float way, float tempo, int seedNumber, Stance file)
        {
            row = seat[1]; int k = seat[2] - '0'; this.side = side; this.way = way; this.tempo = tempo; sat = file; eye = -0.040f - 0.085f * side; inner = k == 2 || k == 3; cross = sat.Hip.x * side < 0f; b = side * way > 0f ? 1 : 0;
            uint r = (uint)seedNumber * 1597334677u ^ 0x5bd1e995u; if (r == 0u) r = 1u; float U1() { r ^= r << 13; r ^= r >> 17; r ^= r << 5; return (r >> 8) / 16777216f; } float Bell() => (U1() + U1() + U1() - 1.5f) / 1.5f; U1(); U1();
            seed = 10f + 200f * U1(); s1 = Bell(); s2 = Bell(); s3 = Bell(); s4 = Bell(); calm = U1(); kneels = U1() < 0.45f; low = U1() < 0.35f;
            this.rank = rank;      // the how manieth of his squad on this side
            head0 = row == 'F' || row == 'Q' ? 180f * side : 0f; Quaternion h = Turn.Round(head0); hip0 = Turn.Back(h) * sat.HipTurn; spine0 = sat.Spine; chest0 = sat.Chest;
            for (int q = 0; q < 2; q++) { Quaternion t0 = Turn.Back(sat.ChestTurn * sat.RifleTurn); butt[q] = t0 * (sat.Hand[q] - sat.ChestAt - sat.ChestTurn * sat.Rifle); buttTurn[q] = t0 * sat.HandTurn[q]; Vector3 p = butt[q] + buttTurn[q] * Figure.Held(q); onButt[q] = Mathf.Abs(p.x) < 0.10f && p.y < 0.24f && Mathf.Abs(p.z) < 0.17f; }
            Plan();
            for (int q = 0; q < 2; q++) { Quaternion f = sat.FootTurn[q]; ball[q] = sat.Foot[q] + f * new Vector3(0f, -Figure.Sole, Figure.Ball); yaw[q] = c[Legs + q * Leg + 3, 0]; pitch[q] = c[Legs + q * Leg + 4, 0]; }
            Look(0f); Make(0f);
        }

        // --- the way

        private int at; private float T(float a) => a / tempo;
        /// <summary>One posture more. hip: over the floor; look: where he looks, degrees round and downwards.</summary>
        private void Put(float takes, float x, float y, float z, float head, float lean, float curl, float twist, float look, float down, Hold right, Hold left)
        {
            int i = at++; time[i] = takes; c[X, i] = x; c[Y_, i] = Floor + y; c[Z, i] = z; c[Head, i] = head; c[Lean, i] = lean; c[Curl, i] = curl; c[Twist, i] = twist; c[Gaze, i] = look; c[Down, i] = down; holds[0, i] = right; holds[1, i] = left;
        }
        /// <summary>The same for a man on his feet under a low roof: he bends at the hips and keeps his legs as long as the roof lets him, his head up. roof: what his helmet stays under there.</summary>
        private void Stoop(float takes, float x, float roof, float z, float head, float lean, float curl, float look, float down, Hold right, Hold left) => Put(takes, x, Under(roof, lean, curl, down) - Floor, z, head, lean, curl, 0f, look, down, right, left);
        /// <summary>How high his hips are when the top of his helmet is there.</summary>
        internal static float Under(float roof, float lean, float curl, float down)
        {
            Vector3[] r = Figure.Rest; Vector3 v = Turn.Nod(lean) * (r[1] - r[0]) + Turn.Nod(lean + curl * 0.5f) * (r[2] - r[1]) + Turn.Nod(lean + curl) * (r[3] - r[2]) + Turn.Nod(down) * new Vector3(0f, 0.14f, 0f); return roof - v.y - 0.135f;
        }
        private const float Bars = 1.745f, Tubes = 1.785f, Edge = 1.825f, Ropes = 1.695f;      // under the ropes' ends and lamps in the middle, the long tubes at the side, the door's upper edge, the bar the ropes hang from
        private const float Bent = 49f, Nods = 26f;      // degrees: how far he bends at the hips under it, and how far his face goes down with his back; only his eyes look out. Every degree there is height for his hips
        /// <summary>The boot of the last posture: its ankle's place, the sole's height over the floor.</summary>
        private void Boot(int q, float x, float z, float height, float yaw, float pitch, float kneeOut) { int i = at - 1, l = Legs + q * Leg; c[l, i] = x; c[l + 1, i] = z; c[l + 2, i] = height; c[l + 3, i] = yaw; c[l + 4, i] = pitch; c[l + 5, i] = kneeOut; }
        /// <summary>Both boots beside his hips: apart, ahead of them, the right one so much further.</summary>
        private void Boots(float apart, float ahead, float stride, float turned = 9f)
        {
            int i = at - 1; Quaternion h = Turn.Round(c[Head, i]); for (int q = 0; q < 2; q++) { float e = q == 0 ? 1f : -1f; Vector3 p = h * new Vector3(e * apart, 0f, ahead + e * stride); Boot(q, c[X, i] + p.x, c[Z, i] + p.z, 0f, c[Head, i] + e * turned, 0f, 0.30f); }
        }
        /// <summary>His knees no further apart than his boots: there are others' knees beside them.</summary>
        private void Slim() => c[Legs + 5, at - 1] = c[Legs + Leg + 5, at - 1] = 0.06f;
        /// <summary>The same with one knee nearly down; down: which.</summary>
        private void Kneel(int down, float ahead, float behind)
        {
            Boots(0.13f, ahead, 0f, 6f); int i = at - 1, l = Legs + down * Leg; Vector3 p = Turn.Round(c[Head, i]) * new Vector3(0f, 0f, ahead + behind); c[l, i] -= p.x; c[l + 1, i] -= p.z; c[l + 4, i] = 62f; c[l + 5, i] = 0.18f;
        }

        internal const float Beside = 0.42f;      // m from the rope's place to his way out on foot: there he comes upright, past the bar the ropes hang from
        private bool wide; private float lane;      // both squads aboard: the seats fill the doorway too; where he crosses it, in the gap between the rows
        /// <summary>Before he gets up: the middle rows leave two ways to each door, one behind them and one before them.</summary>
        internal void Between(float z) { if (U > 0f || wide && z == lane) return; wide = true; lane = z; at = 0; Plan(); Look(0f); }
        private float shift;      // m he stands further along in the door than for the rope
        /// <summary>Before he gets up: the way out on foot is not where the rope is (Roper.Lines).</summary>
        internal bool Single;      // the free part of the door has no room for a second man beside it: the next one gets up when the one before is out
        internal void Shift(float by) { if (U > 0f || by == shift) return; shift = by; at = 0; Plan(); Look(0f); }
        private void Plan()
        {
            float o = 90f * side, fz = row == 'R' || row == 'P' ? 1f : -1f, sx = sat.Hip.x, sz = sat.Hip.z, sy = sat.Hip.y - Floor, slot = eye - way * (afoot ? Beside : 0.34f) + shift, turned = side * (90f - 20f * way) + 5f * s1;
            int home = cross ? -side : side; Hold R(Hold a) => b == 0 ? a : Hold.Grip; int free = inner ? (calm < 0.5f ? 0 : 1) : (head0 == 0f ? 1 : -1) == home ? 1 : 0; 
            // One hand to the buckle, for an outer man the one away from the wall; the right hand to the pistol grip, meanwhile to the front edge of the seat, the trunk over the knees.
            float face = head0; bool middle = wide && (row == 'P' || row == 'Q'); void Seat(float t, float ahead, float rise, float l, float curl, float down, Hold r, Hold q, float back)
            {
                Put(t, inner ? sx : sx - home * 0.3f * ahead, sy + rise, sz + fz * ahead, face, l, curl, 0f, head0, down, r, q);
                for (int k = 0; k < 2; k++) { Quaternion f = sat.FootTurn[k]; Vector3 y = f * Turn.Z; Vector3 p = sat.Foot[k]; float a = Mathf.Atan2(y.x, y.z) * Mathf.Rad2Deg; a += 360f * Mathf.Floor((head0 - a) / 360f + 0.5f); Boot(k, p.x, p.z - fz * back, p.y - Figure.Sole - Floor, a, Mathf.Asin(Mathf.Max(-1f, Mathf.Min(1f, -y.y))) * Mathf.Rad2Deg, 0.18f); }
            }
            // Of the middle rows the knees touch those of the row across: they turn to the door while they get up, and never bend over that row.
            Seat(T(0.52f), 0f, 0f, 0f, 0f, 10f, Hold.Seat, Hold.Seat, 0f); Seat(T(0.92f), 0f, 0f, 4f, 10f, 34f, free == 0 ? Hold.Buckle : Hold.Seat, free == 1 ? Hold.Buckle : Hold.Seat, 0f); if (middle) face = head0 + (o - head0) * 0.35f; Seat(T(0.75f), 0.035f, 0.005f, (middle ? 21f : inner && afoot ? 31f : 26f) + 2f * s2, middle ? 9f : 11f, 18f, Hold.Grip, Hold.Knee, 0.10f);
            if (middle) { for (int k = 0; k < 2; k++) c[Legs + k * Leg + 3, 2] = head0 + (o - head0) * 0.85f; Slim(); }
            float d = side * (afoot ? 0.49f : 0.62f); up = 3;
            if (wide)
            {
                // Up between the two rows, out to the door along them, and there straight ahead out of it. The outer men of the middle rows only turn where they stand.
                bool turns = !inner && middle; float x1 = side * (inner ? middle ? 0.20f : 0.25f : turns ? 0.49f : 0.54f), z1 = sz + fz * 0.27f; Stoop(T(0.50f), x1, inner ? Bars : Tubes, z1, head0 + (o - head0) * (middle ? 0.95f : 0.25f), Bent + s2, 12f, middle ? o : head0 + (o - head0) * 0.6f, Nods, Hold.Grip, Hold.Grip); Boots(middle ? 0.10f : 0.12f, 0.02f, 0.10f + 0.02f * s4); Slim();
                if (!turns) { Stoop(T(0.5f), side * (inner ? 0.40f : 0.46f), Tubes, Turn.Mix(z1, lane, inner ? 0.75f : 0.5f), o + (head0 - o) * 0.15f, Bent + s2, 12f, o, Nods, Hold.Grip, Hold.Grip); Boots(0.105f, 0.00f, b == 0 ? 0.13f : -0.13f, 4f); Slim(); }
                door = at; for (int k = 0; k < 3; k++) { Stoop(T(0.5f), d, Edge, lane, o + 5f * s1, Bent + s2, 12f, o, 20f, Hold.Grip, Hold.Grip); Boots(0.11f, 0.00f, b == 0 ? 0.12f : -0.12f, 6f); Slim(); }      // he never sits down on the sill: twice more the same
                down = false; n = at; time[n - 1] = time[n - 2]; Slopes(); return;
            }
            float x3 = home * (inner ? 0.25f : 0.60f), z3 = sz + fz * (inner ? 0.27f : 0.21f); Stoop(T(0.52f), x3, inner ? Bars : Tubes, z3, head0 + (o - head0) * (inner ? 0.30f : 0.14f), Bent + s2, 12f, head0 + (o - head0) * 0.6f, Nods, Hold.Grip, Hold.Grip); Boots(0.13f, 0.02f, 0.11f + 0.02f * s4);
            if (inner || cross) { float z4 = (way > 0f ? -0.87f : 0.82f) + 0.04f * s4 - 0.04f * side, h4 = side * (90f - 24f * way); Stoop(T(!cross ? 0.65f : inner ? 0.85f : 1.15f), side * 0.16f, Bars, z4, h4, Bent + s2, 12f, o, Nods, Hold.Grip, Hold.Grip); Boots(0.15f, 0.01f, 0.14f); }
            // Beside the door, hands off the bar while the man before him has his there; then in it, the boots just inside the rail.
            Stoop(T(0.55f), side * (afoot ? 0.46f : 0.44f), afoot ? Tubes : 1.75f, slot - way * 0.21f, side * (90f - 17f * way), Bent + s2, 12f, o, Nods, Hold.Grip, Hold.Grip); Boots(0.125f, 0.01f, b == 0 ? 0.14f : -0.14f, 3f); c[Legs + 5, at - 1] = c[Legs + Leg + 5, at - 1] = 0.14f;
            door = at; down = kneels && !afoot; if (down) Put(T(0.6f), d, 0.44f, slot, turned, 31f, 17f, 0f, side * (90f - 42f * way), 12f, R(Hold.Bar), b == 1 ? Hold.Bar : Hold.Grip); else Stoop(T(0.6f), d, afoot ? Edge : Ropes, slot, turned, afoot ? Bent + s2 : 42f + 2f * s2, 12f, side * (90f - (afoot ? 12f : 42f) * way), afoot ? 20f : 8f, R(Hold.Bar), b == 1 ? Hold.Bar : Hold.Grip); if (down) Kneel(b, 0.20f, 0.22f); else Boots(0.14f, 0.02f, (b == 0 ? 1f : -1f) * (afoot ? 0.12f : 0.05f), 6f);
            // One leg after the other out over the rail, the hips down on the sill: there he sits as the men of the door team do when they take the rope.
            float z = eye - way * 0.19f; void Out(int q) { float e = q == 0 ? 1f : -1f; Boot(q, side * 1.275f, z - side * e * 0.135f, -0.205f, o + e * 9f, 12f, 0.2f); }
            int j = at - 1; Put(0.7f, side * 0.72f, 0.30f, eye - way * 0.27f, side * (90f - 12f * way), 17f, 14f, 0f, side * (90f - 40f * way), 14f, Hold.Grip, Hold.Grip); for (int k = 0; k < Leg * 2; k++) c[Legs + k, at - 1] = c[Legs + k, j]; Out(b); c[Legs + (1 - b) * Leg + 4, at - 1] = 0f;
            Put(0.7f, side * 0.97f, 0.170f, z, o, 12f, 15f, 0f, side * (90f - 28f * way), 8f, Hold.Grip, Hold.Grip); Out(0); Out(1);
            n = at; time[n - 1] = time[n - 2]; Slopes();
        }
        /// <summary>Come back in over the rail he squats: there is no room under him to get that leg behind him again.</summary>
        private void Squat() { down = false; int all = at; at = door + 1; Boots(0.145f, 0.19f, 0f, 6f); at = all; Slopes(); }
        private bool brisk;      // the first two behind a door team: they may rise only when its men no longer sit or reach before them, and the rope is free soon after
        private bool down;      // he waits in the door on one knee
        private void Slopes()
        {
            for (int k = 0; k < All; k++) for (int i = 0; i < n; i++)
            {
                float a = i > 0 ? c[k, i] - c[k, i - 1] : 0f, e = i < n - 1 ? c[k, i + 1] - c[k, i] : 0f; m[k, i] = a * e > 0f ? 2f * a * e / (a + e) : 0f;      // no swinging past a posture
            }
        }
        private void Look(float u)
        {
            u = Mathf.Max(0f, Mathf.Min(n - 1f, u)); int i = Mathf.Min((int)u, n - 2); float t = u - i, t2 = t * t, t3 = t2 * t, a = 2f * t3 - 3f * t2 + 1f, d = t3 - 2f * t2 + t, e = -2f * t3 + 3f * t2, f = t3 - t2;
            for (int k = 0; k < All; k++) now[k] = a * c[k, i] + d * m[k, i] + e * c[k, i + 1] + f * m[k, i + 1];
        }

        /// <summary>How far he may go while so many are before him.</summary>
        private float May(int ahead)
        {
            // They stand close: one in the door while the one before him sits on the sill beyond the rope, one beside the door, one up at his seat, one on its edge. Behind the door team the first two wait at their seats until its last man is alone: they fill the door.
            bool team = ahead > rank; if (wide) return ahead <= 0 ? door : 1f; if (Afoot) return ahead <= 0 ? door : Single ? 1f : team ? 1.5f : ahead == 1 ? door - 0.85f : 2f; return ahead <= 0 ? door : ahead == 1 ? door - 1 : ahead == 2 && !team ? 2f : 1f;
        }

        internal void Up() { if (Wanted) return; Wanted = true; waits = 0.06f + 0.3f * calm; }
        internal void Back() { if (!Wanted) return; Wanted = false; waits = 0.1f + 0.5f * (1f - calm); }

        // --- a picture

        internal void Step(float dt, Quaternion turn, int ahead, bool steady)
        {
            if (Home) { stir = 0f; age += dt; Look(0f); Make(0f); return; }
            waits -= dt; brisk |= rank < 2 && ahead > 0; float g1 = Wanted ? Mathf.Max(May(ahead), U >= 2f ? 2f : 0f) : 0f; if (g1 != goal && waits <= 0f) { if (goal > 0f || U > 0f) waits = 0.06f + (g1 == door ? 0.12f : 0.2f) * Mathf.Abs(s1); goal = g1; } if (waits > 0f && U == 0f) g1 = 0f; else g1 = goal;
            bool stay = Wanted && (Hangs || !steady) && U > 1f && U < door - 0.05f; if (stay) g1 = U + v * 0.12f;
            int i = Mathf.Min((int)U, n - 2); float part = U - i, pace = Turn.Mix(1f / time[i], 1f / time[Mathf.Max(0, Mathf.Min(n - 2, part < 0.5f ? i - 1 : i + 1))], Mathf.Abs(part - 0.5f)), late = Mathf.Max(Off(0), Off(1)); if (!Wanted) pace *= 0.72f; else if (Afoot) pace *= 1.4f; else if (brisk) pace *= 1.15f; pace *= 1f - 0.75f * Turn.Ease(late, 0.26f, 0.42f);
            if (U < door + 0.3f && (ball[0].y < Floor - 0.03f || ball[1].y < Floor - 0.03f)) g1 = door;      // not away from the sill with a leg still outside
            float want = Mathf.Max(-pace, Mathf.Min(pace, (g1 - U) * (g1 == door ? 7f : 4.5f))); v += (want - v) * (1f - Mathf.Exp(-dt * (stay || g1 == door ? 12f : 7f))); float was = U; U += v * dt; if (Mathf.Abs(goal - U) < 0.004f && Mathf.Abs(v) < 0.03f && !stay) { U = goal; v = 0f; }
            if (U < 0f) { U = 0f; v = Mathf.Max(0f, v); } Run(dt, turn);
        }
        /// <summary>The squat turns into the taking of the rope: o 0 to 1.</summary>
        internal void Reach(float dt, Quaternion turn, float o)
        {
            // The order may find him still settling: he goes on from where he is.
            if (o <= 0f) { goal = door; v += (Mathf.Max(-1.5f, Mathf.Min(1.5f, (goal - U) * 7f)) - v) * (1f - Mathf.Exp(-dt * 12f)); U += v * dt; begun = U; }
            else { float u = begun + (n - 1 - begun) * o; v = dt > 0f ? (u - U) / dt : v; U = u; goal = n - 1; }
            Run(dt, turn);
        }
        private float begun; internal void Start() => begun = U;
        /// <summary>Off the sill: he no longer moves of himself.</summary>
        internal void Rest() { Look(U); }

        private void Run(float dt, Quaternion turn)
        {
            age += dt; stir += ((Wanted && U < 0.02f || U > 0.02f ? 1f : 0f) - stir) * (1f - Mathf.Exp(-dt / 0.15f)); if (!Wanted && U == 0f && stir < 0.0006f) stir = 0f;
            Look(U); float free = Turn.Ease(U, 1.6f, 2.6f);
            // The deck tilts under him: he stays a little more upright than it does.
            Vector3 up_ = Turn.Back(turn) * Turn.Y; Turn.Pull(ref lean.x, ref leanV.x, Mathf.Max(-0.2f, Mathf.Min(0.2f, up_.x)) * free, 4f, dt); Turn.Pull(ref lean.y, ref leanV.y, Mathf.Max(-0.2f, Mathf.Min(0.2f, up_.z)) * free, 4f, dt); upright = Pose.Unit(new Vector3(lean.x * 0.6f, 1f, lean.y * 0.6f));
            // His weight goes over the boot that stands.
            Vector2 over = Vector2.zero; if (air[0] != air[1] && U < door + 0.2f) { int q = air[0] ? 1 : 0; over = new Vector2(ball[q].x - now[X], ball[q].z - now[Z]) * 0.20f; if (over.magnitude > 0.05f) over = over * (0.05f / over.magnitude); } Turn.Pull(ref sway.x, ref swayV.x, over.x, 9f, dt); Turn.Pull(ref sway.y, ref swayV.y, over.y, 9f, dt);
            Steps(dt); Make(dt);
        }

        // --- boots

        private Vector3 Ball(int q, float yaw) { int l = Legs + q * Leg; Vector3 a = Turn.Round(yaw) * new Vector3(0f, 0f, Figure.Ball); return new Vector3(now[l] + a.x, Floor + now[l + 2], now[l + 1] + a.z); }
        /// <summary>How far the boot stands from where it ought to be.</summary>
        private float Off(int q) { if (air[q]) return 0f; Vector3 d = Ball(q, now[Legs + q * Leg + 3]) - ball[q]; return d.magnitude + Mathf.Abs(now[Legs + q * Leg + 3] - yaw[q]) * 0.0022f; }

        internal string Why => $"U {U:0.000} goal {goal:0.00} v {v:0.000} air {air[0]} {air[1]} off {Off(0):0.0000} {Off(1):0.0000} waits {waits:0.00}";
        internal float Rolled(int q, Stance S) { Vector3 l = Figure.Arms[q].LowerAlong; Quaternion x = Turn.Back(Fore(S, q, Roper.Shoulder(S, q), S.Hand[q], S.Swivel[q])) * S.HandTurn[q]; float d = 2f * Mathf.Atan2(x.x * l.x + x.y * l.y + x.z * l.z, x.w) * Mathf.Rad2Deg, mid = q * 90f; return d - mid - 360f * Mathf.Floor((d - mid + 180f) / 360f); }
        internal bool Stands(int q) => !air[q] && ball[q].y > Floor - 0.03f;
        private bool Rail => U > door + 0.06f;      // on his way out over the rail
        private void Steps(float dt)
        {
            stood += dt; bool rail = Rail; for (int q = 0; q < 2; q++) { float to_ = rail && (air[q] || ball[q].y != Floor) ? 1f : 0f; rails[q] += Mathf.Max(-dt / 0.35f, Mathf.Min(dt / 0.25f, to_ - rails[q])); }
            for (int q = 0; q < 2; q++)
            {
                if (!air[q]) { Turn.Pull(ref pitch[q], ref pitchV[q], now[Legs + q * Leg + 4], 9f, dt); if (U == 0f && Off(q) < 1e-5f) { pitch[q] = now[Legs + q * Leg + 4]; pitchV[q] = 0f; } continue; }
                step[q] += dt / takes[q]; float t = Mathf.Min(1f, step[q]);
                if (t < 0.6f && !rail && !high[q]) { Vector3 to0 = to[q]; float yaw_ = yaw1[q], w = 1f - Mathf.Exp(-dt * 14f); Aim(q); to[q] = Turn.Mix(to0, to[q], w); yaw1[q] = Turn.Mix(yaw_, yaw1[q], w); }      // while it is high he may still think better of it, but not over the rail; his place moves on when the next one leaves, and the boot goes over to that softly
                Vector3 p; float d = (to[q] - from[q]).magnitude;
                if (high[q])
                {
                    // Over the rail: up first, across, down last.
                    bool in_ = from[q].y < Floor - 0.03f; float x = in_ ? Turn.Ease(t, 0.30f, 0.86f) : Turn.Ease(t, 0.16f, 0.80f), top = Floor + Lip + (in_ ? 0.13f : 0.075f); p = Turn.Mix(from[q], to[q], x); float a = Turn.Mix(from[q].y, top, Turn.Ease(t, 0f, 0.36f)); p.y = Turn.Mix(a, to[q].y, Turn.Ease(t, 0.70f, 1f));
                }
                else { p = Turn.Mix(from[q], to[q], Turn.Ease(t, 0.06f, 0.94f)); float s = Mathf.Sin(Mathf.PI * t); p.y += (0.025f + 0.07f * Mathf.Min(d, 0.45f)) * s * s; }
                ball[q] = p; yaw[q] = Turn.Mix(yaw0[q], yaw1[q], Turn.Ease(t, 0.05f, 0.95f)); pitch[q] = Turn.Mix(pitch0[q], now[Legs + q * Leg + 4], high[q] ? Turn.Ease(t, 0f, 0.4f) : Turn.Ease(t, 0.2f, 1f)) + 16f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, t * 1.5f)) * (1f - t);
                if (t >= 1f) { air[q] = false; ball[q] = to[q]; yaw[q] = yaw1[q]; pitch[q] = now[Legs + q * Leg + 4]; pitchV[q] = 0f; stood = 0f; if (down && rail && q == b) Squat(); }
            }
            // The boot that is further off goes first; the other one waits until it stands. On the sill the second follows sooner, for he sits.
            float still = Mathf.Abs(v) < 0.05f ? 1f : 0f; int f = rail ? ball[v >= 0f ? b : 1 - b].y == Floor == v >= 0f ? v >= 0f ? b : 1 - b : v >= 0f ? 1 - b : b : Off(0) >= Off(1) ? 0 : 1;      // over the rail the one on the rope's side first, on which he may be kneeling: there is room under him for it only as long as he is up
            for (int j = 0; j < 2; j++)
            {
                int q = j == 0 ? f : 1 - f, l = 1 - q; if (air[q] || air[l] && !(rail && step[l] > 0.55f)) continue; float off = Off(q); if (rail) { Look(v >= 0f ? n - 1 : door); off = Off(q); Look(U); } if (off < (still > 0f ? 0.012f : rail ? 0.10f : 0.13f) || !rail && stood < (still > 0f ? 0.12f : 0.03f)) continue;
                if (still > 0f && off < 0.0001f) continue; from[q] = ball[q]; yaw0[q] = yaw[q]; pitch0[q] = shown[q]; air[q] = true; step[q] = 0f; Aim(q); float d = (to[q] - from[q]).magnitude; high[q] = Mathf.Abs(to[q].y - from[q].y) > 0.03f; takes[q] = (high[q] ? 0.62f : 0.27f + 0.28f * Mathf.Min(d, 0.5f) + 0.32f * Turn.Ease(Mathf.Abs(pitch[q] - now[Legs + q * Leg + 4]), 25f, 60f)) / tempo * (0.96f + 0.08f * calm); break;
            }
        }
        /// <summary>Where the step goes: where the boot ought to be a moment after it has come down.</summary>
        private void Aim(int q)
        {
            float left = air[q] ? (1f - step[q]) * (takes[q] > 0f ? takes[q] : 0.35f) : 0.35f, u = U + v * (left + (afoot ? 0.08f : 0.16f)); u = v > 0f ? Mathf.Min(u, Mathf.Max(U, goal)) : Mathf.Max(u, Mathf.Min(U, goal)); if (Hangs) u = U + v * 0.1f; if (Rail) u = v >= 0f ? n - 1 : door;
            else if (u > door) u = door; Look(u); yaw1[q] = now[Legs + q * Leg + 3]; to[q] = Ball(q, yaw1[q]); Look(U);
        }

        // --- the posture

        private void Make(float dt)
        {
            float u = U, free = Turn.Ease(u, 1.6f, 2.6f), idle = stir * (1f - Turn.Ease(Mathf.Abs(v), 0.05f, 0.4f)), file = 1f - Turn.Ease(u, 0.6f, 2.4f), breath = Mathf.Sin(age * 1.9f + seed);
            Vector3 hip = new Vector3(now[X], now[Y_], now[Z]); hip.x += sway.x + free * idle * 0.012f * Noise(age * 0.35f, 1) + lean.x * 0.12f; hip.z += sway.y + free * idle * 0.012f * Noise(age * 0.33f, 2) + lean.y * 0.12f; hip.y += free * (idle * 0.006f * Noise(age * 0.4f, 3) - 0.3f * (Mathf.Abs(sway.x) + Mathf.Abs(sway.y)));
            Quaternion h = Turn.Round(now[Head]), tilt = Turn.FromTo(Turn.Y, upright); S.Hip = hip; S.HipTurn = tilt * h * Turn.Nod(now[Lean] + free * idle * 1.2f * Noise(age * 0.4f, 4)) * Turn.Mix(Turn.None, hip0, file);
            S.Spine = Turn.Nod(now[Curl] * 0.5f) * Turn.Round(now[Twist] * 0.5f) * Turn.Mix(Turn.None, spine0, file); S.Chest = Turn.Nod(now[Curl] * 0.5f + stir * 0.7f * breath * Turn.Ease(u, 0.2f, 1.2f)) * Turn.Round(now[Twist] * 0.5f + free * idle * 3f * Noise(age * 0.3f, 5)) * Turn.Mix(Turn.None, chest0, file);
            float around = now[Gaze] + stir * (6f + 16f * idle) * Glance(age * 0.35f, 6) * (u < door + 0.01f ? 1f : 0.3f); Quaternion head = Turn.AtMost(Turn.Back(S.ChestTurn) * (tilt * Turn.Round(around) * Turn.Nod(now[Down] + stir * 7f * Glance(age * 0.35f, 7))), 60f); S.Head = Turn.Mix(sat.Head * Turn.Round(stir * 18f * Glance(age * 0.35f, 6)), head, Turn.Ease(u, 0f, 1f));
            for (int q = 0; q < 2; q++)
            {
                int l = Legs + q * Leg; float e = q == 0 ? 1f : -1f, p = pitch[q]; Quaternion f = Turn.Round(yaw[q]); float tip = 0.068f * Mathf.Sin(Mathf.Max(0f, p - 6f) * Mathf.Deg2Rad) * Turn.Ease(u, 0.1f, 1.5f); Vector3 toe = ball[q] + Turn.Y * tip; Vector3 joint = S.Hip + S.HipTurn * (Figure.Rest[Figure.Thigh[q]] - Figure.Rest[0]), a = toe - f * Turn.Nod(p) * toBall;
                // Too long a leg lifts its heel, the ball stays where it is.
                const float longest = 0.785f; if ((a - joint).magnitude > longest && (ball[q].y < Floor - 0.03f || air[q])) a = joint + (a - joint) * (longest / (a - joint).magnitude);      // hanging outside it comes along
                else if ((a - joint).magnitude > longest && p < 65f) { float lo = p, hi = 65f; for (int i = 0; i < 9; i++) { p = (lo + hi) * 0.5f; if ((toe - f * Turn.Nod(p) * toBall - joint).magnitude > longest) lo = p; else hi = p; } p = hi; a = toe - f * Turn.Nod(p) * toBall; }
                if (air[q])
                {
                    // Out of a kneel or over the rail the boot comes by close under him: no nearer to the hip than a leg folds, and a little round the outside.
                    Vector3 way_ = a - joint + h * Turn.X * (e * 0.15f) - Turn.Y * 0.08f; float near = (a - joint).magnitude, short_ = near - 0.35f, far = 0.35f + 0.5f * (short_ + Mathf.Sqrt(short_ * short_ + 0.0016f)); a = Turn.Mix(a, joint + Pose.Unit(way_) * far, Turn.Ease(step[q], 0f, 0.3f) * (1f - Turn.Ease(step[q], 0.7f, 1f))); a.y = Mathf.Max(a.y, Floor + tip - (f * Turn.Nod(p) * toBall).y - (high[q] ? 0.8f * Turn.Ease(Mathf.Abs(a.x), 0.98f, 1.14f) : 0f));
                }
                S.Foot[q] = a; S.FootTurn[q] = f * Turn.Nod(p); shown[q] = p; float lifts = rails[q], bows = 4f * lifts * (1f - lifts); // The knee points ahead from a leg straight down and goes round with the leg: down behind him when he kneels, up when the boot is before him.
                Quaternion h1 = Turn.Round(Turn.Mix(now[Head], yaw[q], 0.5f)); S.Knee[q] = Turn.Mix(sat.Knee[q], Turn.Back(S.HipTurn) * (h1 * (Turn.FromTo(Turn.Y * -1f, Pose.Unit(Turn.Back(h1) * (a - joint))) * new Vector3(e * (now[l + 5] + 1.2f * bows), 0f, 1f))), Turn.Ease(u, 1.2f, 2.6f));
            }
            Sling(u); for (int q = 0; q < 2; q++) { Arm(q, dt); slim[q] = u > 0f && u < 3f ? new Vector3(q == 0 ? -0.05f : 0.05f, 0f, 0.03f) * (Turn.Ease(u, 0f, 0.4f) * (1f - Turn.Ease(u, 2f, 3f))) : Turn.O; S.Shrug[q] += slim[q]; }      // narrow in the shoulders between his neighbours
            Keep[0] = file; for (int q = 0; q < 2; q++) { Keep[1 + q] = 1f - Turn.Ease(u, 0f, 0.8f); Keep[3 + q] = 1f - Turn.Ease(u, 1.2f, 2.4f); }
        }
        private static readonly Vector3 toBall = new Vector3(0f, -Figure.Sole, Figure.Ball);
        private float Noise(float x, int k) => (float)RopeLine.Noise(x + seed, 80 + k);
        private float Glance(float x, int k) { x += seed; float i = Mathf.Floor(x); return Turn.Mix((float)RopeLine.Noise(i, 90 + k), (float)RopeLine.Noise(i + 1f, 90 + k), Turn.Ease(x - i, 0.60f, 0.95f)); }

        // --- the rifle

        // Muzzle down from the seat to the rope, for everybody: a stray shot goes into the floor, never into a man, the engines or the rotor. The butt goes from where it stands before his chest into his right shoulder, and he carries it steeply down before his boots,
        // the muzzle a little to the left. No steeper than there is room over the floor and the door's rail, however low he crouches. Numbers after the photos in squad\holds\seat_refs.md, searched against his own body and his neighbours.
        private static readonly Vector3 butted = new Vector3(0.08f, 0.10f, 0.13f);      // the butt, in the chest's frame
        private const float Barrel = 0.753f, Steep = 74f, Aside = -7f, Freely = 36f, Rolled_ = 14f;      // m; degrees below level at most; to his right; in the door that much more to the side where no man hangs; the magazine from him to his right
        private readonly Vector3[] butt = new Vector3[2]; private readonly Quaternion[] buttTurn = new Quaternion[2]; private readonly bool[] onButt = new bool[2];      // the hand that lies on the butt while he sits, in the rifle's frame
        private void Sling(float u)
        {
            Quaternion chest = S.ChestTurn, back = Turn.Back(chest); Vector3 at0 = S.ChestAt, p0 = sat.ChestAt + sat.ChestTurn * sat.Rifle; Quaternion r0 = sat.ChestTurn * sat.RifleTurn;
            if (u <= 0.6f) { S.Rifle = back * (p0 - at0); S.RifleTurn = back * r0; if (u <= 0f) { S.Rifle = sat.Rifle; S.RifleTurn = sat.RifleTurn; } return; }
            Vector3 right = chest * Turn.X; right.y = 0f; right = Pose.Unit(right); Vector3 fore = Vector3.Cross(right, Turn.Y), p = at0 + chest * butted; float a = (Aside + (b == 1 ? Freely : -Freely) * Turn.Ease(u, door - 0.8f, door)) * Mathf.Deg2Rad; Vector3 level = fore * Mathf.Cos(a) + right * Mathf.Sin(a);
            // How steep: the muzzle over the floor, and over the door's rail as soon as it reaches that far.
            float high = p.y - Floor - 0.06f, far = level.x * side > 0.05f ? (1.04f - p.x * side) / (level.x * side) : 9f; float Down(float h) => Least(Steep, Mathf.Asin(Mathf.Max(0f, Mathf.Min(1f, h / Barrel))) * Mathf.Rad2Deg); float d = Down(high); d = Down(high - Lip * Turn.Ease(Barrel * Mathf.Cos(d * Mathf.Deg2Rad) - far, -0.15f, 0.02f)); d *= Mathf.Deg2Rad;
            Vector3 muzzle = level * Mathf.Cos(d) - Turn.Y * Mathf.Sin(d), over = level * Mathf.Sin(d) + Turn.Y * Mathf.Cos(d), side_ = Vector3.Cross(Turn.Y, level); float g_ = Rolled_ * Mathf.Deg2Rad; Quaternion r = Roper.Rifle(muzzle, side_ * Mathf.Sin(g_) - over * Mathf.Cos(g_));
            float k = Turn.Ease(u, 0.6f, 1.9f); if (k < 1f) { p = Turn.Mix(p0, p, k); r = Turn.Mix(r0, r, k); } p = back * (p - at0); r = back * r;
            if (Lower > 0f) { float e = Lower; p = Turn.Mix(p, LapAt, e) + new Vector3(0f, 0.02f, 0.05f) * (4f * e * (1f - e)); r = Turn.Mix(r, LapTurn, e); }
            S.Rifle = p; S.RifleTurn = r;
        }
        /// <summary>The smaller of two, going over from one to the other softly.</summary>
        private static float Least(float a, float b) { float d = a - b; return 0.5f * (a + b - Mathf.Sqrt(d * d + 36f)); }

        // --- hands

        /// <summary>What the hand of this side has now: for the pictures of the test. Its place comes in the helicopter's frame.</summary>
        internal string Holding(int q, out Vector3 place) { place = S.Hand[q] + S.HandTurn[q] * Figure.Held(q); if (g[q] < 1f) return null; switch (has[q]) { case Hold.Bar: place = bars[q]; return "bar"; case Hold.Grip: return "rifle"; case Hold.Knee: return "knee"; case Hold.Buckle: return "belt"; default: return null; } }
        internal float Slip(int q) => g[q] < 1f ? 0f : has[q] == Hold.Bar ? (S.Hand[q] + S.HandTurn[q] * (Figure.Held(q) + thick[q]) - bars[q]).magnitude : 0f;
        private readonly float[] palm = { 100f, -100f }; private float rolled;      // how the forearm is rolled with that palm on its knee: it goes on the way it was, for the other way round is as far
        private readonly Carry[] carry = new Carry[2]; private readonly float[] reaches = new float[2];      // reaches: how far before him a hand goes from one hold to the next, never close by the shoulder: there the elbow would fly round
        internal readonly bool[] Roping = new bool[2];      // this hand is on its way to the rope, or has it
        internal Vector3 LapAt; internal Quaternion LapTurn;      // how it hangs then
        internal float Lower;      // 1: the rifle hangs on its sling, his hands are for the rope
        private Vector3 bar_; private readonly Vector3[] bars = new Vector3[2];

        private readonly Vector3[] slim = new Vector3[2]; private readonly bool[] drops = new bool[2]; private readonly Vector3[] on = new Vector3[2];      // the hand lets go of the rifle while that sinks: it goes along with it at first. Where it was on it
        private void Arm(int q, float dt)
        {
            Vector3 sh = Roper.Shoulder(S, q); if (has[q] != Hold.Bar) bars[q] = new Vector3(side * (U < door - 0.4f ? 0.80f : 0.93f), 1.773f, eye); bar_ = bars[q]; int i = Mathf.Max(0, Mathf.Min(n - 1, v < -0.02f ? (int)Mathf.Floor(U + 0.30f) : (int)Mathf.Ceil(U - 0.30f))); if (U < 0.02f && v <= 0.02f) i = 0; Hold want = holds[q, i]; if (U > door + 0.001f) want = q != b && Lower >= (q == 1 ? 0.5f : 1f) ? Hold.Air : holds[q, door];
            if (Afoot && U > 2.5f && want == Hold.Bar) want = Hold.Grip;
            if (want == Hold.Bar && (bar_ - sh).magnitude > (has[q] != want ? 0.575f : 0.61f)) want = Hold.Grip;
            if (want == Hold.Knee && U > 2f && (ball[q].y < Floor - 0.03f || air[q] && high[q])) want = Hold.Air;      // not on a knee that comes in over the rail
            if (Roping[q])
            {
                // On its way to the rope: from here on where it was as he lies to it, that the one way there does not start from a hand that is itself going elsewhere.
                if (has[q] != Hold.Rope) { has[q] = Hold.Rope; g[q] = 1f; snap.Hand[q] = Turn.Back(S.ChestTurn) * (S.Hand[q] - S.ChestAt); snap.HandTurn[q] = Turn.Back(Fore(S, q, sh, S.Hand[q], S.Swivel[q])) * S.HandTurn[q]; left[q] = Turn.Back(S.ChestTurn) * Stance.Elbow(q, S.ChestTurn, S.Hand[q] - sh, S.Swivel[q]); arm0[q] = Turn.Back(S.ChestTurn) * (S.Hand[q] - sh); }
                S.Hand[q] = S.ChestAt + S.ChestTurn * snap.Hand[q]; S.Swivel[q] = Toward(q, S.ChestTurn, S.Hand[q] - sh, S.ChestTurn * left[q]); S.Out[q] = left[q]; S.HandTurn[q] = Fore(S, q, sh, S.Hand[q], S.Swivel[q]) * snap.HandTurn[q]; return;
            }
            if (want != has[q] && (g[q] >= 1f || U < 0.02f || has[q] == Hold.Rope)) { drops[q] = has[q] == Hold.Grip && want == Hold.Air; snap.Hand[q] = Turn.Back(S.ChestTurn) * (S.Hand[q] - S.ChestAt); snap.HandTurn[q] = Turn.Back(Fore(S, q, sh, S.Hand[q], S.Swivel[q])) * S.HandTurn[q]; left[q] = Turn.Back(S.ChestTurn) * Stance.Elbow(q, S.ChestTurn, S.Hand[q] - sh, S.Swivel[q]); arm0[q] = Turn.Back(S.ChestTurn) * (S.Hand[q] - sh); snap.Bend[q] = S.Bend[q]; snap.Tip[q] = S.Tip[q]; snap.Shrug[q] = S.Shrug[q] - slim[q]; over[q] = (want == Hold.Buckle ? 0.40f : want == Hold.Seat ? 0.5f : want == Hold.Bar || has[q] == Hold.Bar ? 0.55f : 0.42f + 0.1f * calm) / tempo; reaches[q] = 0.05f; g[q] = 0f; has[q] = want; carry[q].On = false; lay[q] = Turn.O; palm[q] = q == 0 ? 100f : -100f; float best = 1e9f, at1 = 20f, way1 = 1f; if (want != Hold.Seat) for (int j = 0; j < (want == Hold.Bar ? 2 : 1); j++) for (float x = -100f; x <= 100f; x += 10f) { thumb[q] = j == 0 ? 1f : -1f; float d = Strain(q, sh, x) + Apart(S.ChestTurn * (Turn.FromTo(arm0[q], Turn.Back(S.ChestTurn) * (live.Hand[q] - sh)) * left[q]), Stance.Elbow(q, S.ChestTurn, live.Hand[q] - sh, x)); if (d < best) { best = d; at1 = x; way1 = thumb[q]; } } thumb[q] = way1; elbow[q] = at1; points[q] = Vector3.zero; }
            Settle(q, sh, dt); g[q] = Mathf.Min(1f, g[q] + dt / over[q]);
            if (g[q] >= 1f) { S.MixArm(live, live, q, 0f); on[q] = Turn.Back(S.RifleTurn) * (Turn.Back(S.ChestTurn) * (S.Hand[q] - S.ChestAt) - S.Rifle); return; }
            Quaternion t = S.ChestTurn; Vector3 at0 = S.ChestAt; float k = Turn.Ease(g[q], 0f, 1f); S.Hand[q] = Turn.Mix(at0 + t * (drops[q] ? S.Rifle + S.RifleTurn * on[q] : snap.Hand[q]), live.Hand[q], k) + Pose.Unit(new Vector3((t * Turn.Z).x, 0f, (t * Turn.Z).z)) * (reaches[q] * 4f * k * (1f - k)); S.Out[q] = Round(ref carry[q], arm0[q], left[q], Turn.Back(t) * (live.Hand[q] - sh), points[q], Turn.Back(t) * (S.Hand[q] - sh), k); S.Swivel[q] = Toward(q, t, S.Hand[q] - sh, t * S.Out[q]); S.Shrug[q] = Turn.Mix(snap.Shrug[q], live.Shrug[q], k); S.HandTurn[q] = Fore(S, q, sh, S.Hand[q], S.Swivel[q]) * Between(q, snap.HandTurn[q], Turn.Back(Fore(S, q, sh, live.Hand[q], live.Swivel[q])) * live.HandTurn[q], k);
            float open = Mathf.Min(1f, g[q] * 2.5f), shut = Turn.Ease(g[q], 0.55f, 1f); S.Bend[q] = Turn.Mix(Turn.Mix(snap.Bend[q], 18f, open), live.Bend[q], shut); S.Tip[q] = Turn.Mix(Turn.Mix(snap.Tip[q], 22f, open), live.Tip[q], shut);
        }

        /// <summary>How the forearm lies with the hand there. On the way from one hold to the next a hand turns as against this, never against the room, or it would come to point back along its own arm.</summary>
        internal static Quaternion Fore(Stance s, int q, Vector3 sh, Vector3 hand, float swivel) => Fore(s.ChestTurn, q, sh, hand, swivel);
        private static Quaternion Fore(Quaternion chest, int q, Vector3 sh, Vector3 hand, float swivel) { Vector3 c1 = hand, j = Stance.Joint(Figure.Arms[q], sh, ref c1, Stance.Elbow(q, chest, hand - sh, swivel), out Vector3 out_), hinge = Vector3.Cross(out_, Pose.Unit(c1 - sh)); return Pose.Look(c1 - j, Vector3.Cross(c1 - j, hinge)) * Figure.Arms[q].LowerBack; }
        /// <summary>Between two such turns: the roll of the forearm the way its two bones can go, never the short way round through the elbow, and the bend of the wrist by itself.</summary>
        internal static Quaternion Between(int q, Quaternion a, Quaternion b, float k)
        {
            Vector3 l = Figure.Arms[q].LowerAlong; float Roll(Quaternion x) { float d = 2f * Mathf.Atan2(x.x * l.x + x.y * l.y + x.z * l.z, x.w) * Mathf.Rad2Deg, mid = q * 90f; return d - 360f * Mathf.Floor((d - mid + 180f) / 360f); }
            float ra = Roll(a), rb = Roll(b); return Turn.By(l, Turn.Mix(ra, rb, k)) * Turn.Mix(Turn.By(l, -ra) * a, Turn.By(l, -rb) * b, k);
        }
        internal static float RollOf(int q, Quaternion x) { Vector3 l = Figure.Arms[q].LowerAlong; float d = 2f * Mathf.Atan2(x.x * l.x + x.y * l.y + x.z * l.z, x.w) * Mathf.Rad2Deg - q * 90f; return d - 360f * Mathf.Floor((d + 180f) / 360f); }
        private readonly Vector3[] left = new Vector3[2], arm0 = new Vector3[2], points = new Vector3[2];      // where the elbow pointed when the hand let go, how the arm lay then, and where it points with the hold he has: in the chest's frame
        /// <summary>The swivel that makes the elbow point this way. The swivel's own zero runs round when a hand passes up and behind, over a bar with the trunk bent; the elbow itself must not.</summary>
        internal static float Toward(int q, Quaternion chest, Vector3 arm, Vector3 pole)
        {
            Vector3 u = Pose.Unit(arm), a = Stance.Elbow(q, chest, arm, 0f), p = pole - u * Vector3.Dot(pole, u); float d = Mathf.Atan2(Vector3.Dot(Vector3.Cross(a, p), u), Vector3.Dot(a, p)) * Mathf.Rad2Deg; return q == 0 ? d : -d;
        }
        /// <summary>An elbow on its way from one hold to the next, in the chest's frame: P where it points, U the arm it belongs to, K how far he is.</summary>
        internal struct Carry { internal Vector3 P, U; internal float K, Turned; internal bool On; }
        /// <summary>From the arm a with its elbow at p to the arm b with r, the hand now at u and k of the way done. The elbow goes along with the arm picture by picture and meanwhile round to where it has to be; worked out from the two ends alone it would jump, for from the knee up to the bar an arm turns right over.</summary>
        internal static Vector3 Round(ref Carry c, Vector3 a, Vector3 p, Vector3 b, Vector3 r, Vector3 u, float k)
        {
            if (!c.On) { c.On = true; c.P = p; c.U = a; c.K = 0f; c.Turned = 0f; }
            Vector3 n = Pose.Unit(u), was = Turn.FromTo(c.U, u) * c.P, to = k >= c.K ? Turn.FromTo(b, u) * r : Turn.FromTo(a, u) * p; was = Pose.Unit(was - n * Vector3.Dot(was, n)); float f = k > c.K ? (k - c.K) / (1f - c.K) : k < c.K ? (c.K - k) / c.K : 0f, d = Mathf.Atan2(Vector3.Dot(Vector3.Cross(was, to), n), Vector3.Dot(was, to)) * Mathf.Rad2Deg; d -= 360f * Mathf.Floor((d - c.Turned + 180f) / 360f);
            c.P = Turn.By(n, d * f) * was; c.U = u; c.K = k; c.Turned = d * (1f - f); return c.P;
        }
        /// <summary>What it costs to bring the elbow round from there to here: it does not go right over to the other side of the arm.</summary>
        internal static float Apart(Vector3 a, Vector3 b) { float d = Mathf.Acos(Mathf.Max(-1f, Mathf.Min(1f, Vector3.Dot(Pose.Unit(a), Pose.Unit(b))))) * Mathf.Rad2Deg; return 0.12f * d * d; }
        private readonly float[] elbow = { 20f, 20f }, thumb = { 1f, 1f };
        /// <summary>How uneasy the arm is with its elbow swung out this far: a forearm rolled far from thumb up, a bent wrist.</summary>
        private float Strain(int q, Vector3 sh, float swivel)
        {
            elbow[q] = swivel; Take(has[q], q, sh); float over = has[q] == Hold.Knee ? Mathf.Max(0f, Mathf.Abs(rolled) - 95f) : 0f; return over * over + Uneasy(live, q, sh, S.ChestTurn, swivel, U < 2.4f ? -45f : 5f);
        }
        internal static float Uneasy(Stance s, int q, Vector3 sh, Quaternion chest, float swivel, float easy)
        {
            Vector3 l = Figure.Arms[q].LowerAlong; Quaternion f = Fore(chest, q, sh, s.Hand[q], swivel), x = Turn.Back(f) * s.HandTurn[q]; float d = 2f * Mathf.Atan2(x.x * l.x + x.y * l.y + x.z * l.z, x.w) * Mathf.Rad2Deg - q * 90f; d -= 360f * Mathf.Floor((d + 180f) / 360f);
            float roll = Mathf.Max(0f, Mathf.Abs(d) - 60f), bend = Mathf.Max(0f, Mathf.Acos(Mathf.Max(-1f, Mathf.Min(1f, Vector3.Dot(f * l, s.HandTurn[q] * Figure.Along[q])))) * Mathf.Rad2Deg - 25f), out_ = swivel - easy; return roll * roll + 1.5f * bend * bend + 0.2f * out_ * out_;
        }
        /// <summary>The elbow goes where the arm is easiest, slowly.</summary>
        private void Settle(int q, Vector3 sh, float dt)
        {
            float e = elbow[q]; if (has[q] != Hold.Seat && dt > 0f) { if (points[q] != Vector3.zero) e = Toward(q, S.ChestTurn, live.Hand[q] - sh, S.ChestTurn * points[q]); float a = Strain(q, sh, e - 3f), b1 = Strain(q, sh, e + 3f), c1 = Strain(q, sh, e), k = a + b1 - 2f * c1, most = has[q] == Hold.Grip ? 30f : 12f, to_ = k > 1e-3f ? Mathf.Max(-most, Mathf.Min(most, 1.5f * (a - b1) / k)) : a < b1 ? -most : most; elbow[q] = e + to_ * (1f - Mathf.Exp(-dt * 5f)); } Take(has[q], q, sh); if (has[q] == Hold.Grip) lay[q] = laid; if (has[q] == Hold.Knee) palm[q] = Mathf.Max(-95f, Mathf.Min(95f, rolled)); points[q] = Turn.Back(S.ChestTurn) * Stance.Elbow(q, S.ChestTurn, live.Hand[q] - sh, live.Swivel[q]); live.Out[q] = has[q] == Hold.Seat ? Turn.O : points[q];
        }
        /// <summary>The arm that holds this, as he stands now.</summary>
        private void Take(Hold what, int q, Vector3 sh)
        {
            float e = q == 0 ? 1f : -1f; Quaternion chest = S.ChestTurn; Vector3 o = Vector3.zero; live.Shrug[q] = o;
            switch (what)
            {
                case Hold.Seat: live.Hand[q] = sat.Hand[q]; live.HandTurn[q] = sat.HandTurn[q]; live.Swivel[q] = sat.Swivel[q] - 40f * Turn.Ease(U, 0f, 0.8f); live.Shrug[q] = sat.Shrug[q]; live.Bend[q] = sat.Bend[q]; live.Tip[q] = sat.Tip[q];
                    if (onButt[q] && U > 0.6f) { Quaternion t = chest * S.RifleTurn; live.Hand[q] = S.ChestAt + chest * S.Rifle + t * butt[q]; live.HandTurn[q] = t * buttTurn[q]; }      // it goes along with the rifle
                    return;
                case Hold.Buckle:
                {
                    // It turns the round buckle.
                    float turn = Turn.Ease(U, 0.70f, 0.98f); live.Swivel[q] = elbow[q]; live.Hand[q] = S.Hip + S.HipTurn * (new Vector3(e * 0.075f, 0.205f + 0.02f * turn, 0.205f)); Vector3 d = S.HipTurn * Pose.Unit(new Vector3(-e, -0.55f, 0.15f)), p = S.HipTurn * new Vector3(0f, -0.2f, -1f); live.HandTurn[q] = Figure.Hand(q, d, Pose.Unit(p - d * Vector3.Dot(p, d))); live.HandTurn[q] = Turn.By(S.HipTurn * Turn.Z, -28f * e * turn) * live.HandTurn[q]; live.Bend[q] = 34f; live.Tip[q] = 38f; Reachable(q, sh, chest); return;
                }
                case Hold.Grip: { Vector3 r = S.ChestAt + chest * S.Rifle; Quaternion t = chest * S.RifleTurn; Loop(q, out Vector3 at1, out Vector3 along); Fist(q, r + t * at1, t * along, sh, chest); return; }
                case Hold.Air:
                {
                    // Open and before him, on its way to the rope.
                    live.Swivel[q] = elbow[q]; live.Hand[q] = S.ChestAt + chest * new Vector3(e * 0.15f, -0.03f, 0.34f); live.Bend[q] = 16f; live.Tip[q] = 22f; Vector3 c1 = live.Hand[q], d = Pose.Unit(c1 - Stance.Joint(Figure.Arms[q], sh, ref c1, Stance.Elbow(q, chest, c1 - sh, elbow[q]), out _)), p = chest * new Vector3(-e, -0.7f, 0f); live.HandTurn[q] = Figure.Hand(q, d, Pose.Unit(p - d * Vector3.Dot(p, d))); return;
                }
                case Hold.Bar: Fist(q, bar_, new Vector3(-side * thumb[q], 0f, 0f), sh, chest); return;
                default:
                {
                    // On his own knee, or further up the thigh as far as the arm is long.
                    Vector3 j = S.Hip + S.HipTurn * (Figure.Rest[Figure.Thigh[q]] - Figure.Rest[0]), f = S.Foot[q], k = Stance.Joint(Figure.Legs[q], j, ref f, S.HipTurn * S.Knee[q], out Vector3 bent), u = Pose.Unit(k - j), top = Pose.Unit(bent * 0.55f + Turn.Y * 0.8f); top = Pose.Unit(top - u * Vector3.Dot(top, u)); Vector3 w = k + top * 0.088f - u * 0.075f + S.HipTurn * Turn.X * (e * 0.012f);
                    float all = (Figure.Arms[q].Upper + Figure.Arms[q].Lower) * 0.94f; if ((w - sh).magnitude > all) { float lo = 0f, hi = 0.42f; for (int i = 0; i < 9; i++) { float s = (lo + hi) * 0.5f; if ((w - u * s - sh).magnitude > all) lo = s; else hi = s; } w -= u * hi; }
                    live.Swivel[q] = elbow[q]; live.Hand[q] = w; live.Bend[q] = 26f; live.Tip[q] = 30f; Vector3 c1 = w, fore = Pose.Unit(w - Stance.Joint(Figure.Arms[q], sh, ref c1, Stance.Elbow(q, chest, w - sh, live.Swivel[q]), out _)), d = Pose.Unit(fore * 0.75f + u * 0.45f - top * 0.25f - S.HipTurn * Turn.X * (e * 0.22f)), p = top * -1f; live.HandTurn[q] = Figure.Hand(q, d, Pose.Unit(p - d * Vector3.Dot(p, d)));
                    // Palm down as far as a forearm rolls.
                    Vector3 l = Figure.Arms[q].LowerAlong; Quaternion f0 = Fore(S, q, sh, w, live.Swivel[q]), x = Turn.Back(f0) * live.HandTurn[q]; float r = 2f * Mathf.Atan2(x.x * l.x + x.y * l.y + x.z * l.z, x.w) * Mathf.Rad2Deg - q * 90f; r -= 360f * Mathf.Floor((r - palm[q] + 180f) / 360f); rolled = r; if (Mathf.Abs(r) > 95f) live.HandTurn[q] = f0 * Turn.By(l, (r > 0f ? 95f : -95f) - r) * x; return;
                }
            }
        }
        /// <summary>Where his hands have the rifle in the cabin. Its fore end hangs further down before a bent man than his arm is long: the left hand has it by the magazine, which is thicker than a grip: the fingers lie flatter round it.</summary>
        private static void Loop(int q, out Vector3 at, out Vector3 along) { if (q == 0) Roper.Bar(0, out at, out along); else { at = new Vector3(0.001f, 0.253f, 0.147f); along = new Vector3(0f, -0.26f, -0.97f); } }
        private readonly Vector3[] lay = new Vector3[2]; private Vector3 laid;      // how the hand lies round the rifle, in its frame: when the barrel swings into line with the forearm the arm no longer says it, and a closed hand does not jump round what it holds
        /// <summary>A fist round a bar, in line with the forearm as far as the bar allows.</summary>
        private void Fist(int q, Vector3 at0, Vector3 thumb, Vector3 sh, Quaternion chest)
        {
            bool gun = has[q] == Hold.Grip; float swivel = elbow[q]; live.Swivel[q] = swivel; live.Bend[q] = 0.72f * Figure.Fist; live.Tip[q] = 0.78f * Figure.FistTip; if (gun) { live.Bend[q] = q == 0 ? Figure.Fist : 77f; live.Tip[q] = q == 0 ? Figure.FistTip : 28f; } Vector3 w = at0; for (int i = 0; i < 3; i++) { Vector3 c1 = w, u = Pose.Unit(at0 - Stance.Joint(Figure.Arms[q], sh, ref c1, Stance.Elbow(q, chest, w - sh, swivel), out _)), d = u - thumb * Vector3.Dot(u, thumb); if (gun) { Quaternion rifle = chest * S.RifleTurn; d += rifle * lay[q] * 1.5f; laid = Turn.Back(rifle) * Pose.Unit(d); } live.HandTurn[q] = Figure.Grip(q, at0, thumb - Pose.Unit(d) * (0.35f * Vector3.Dot(u, thumb)), d, out w); } live.Hand[q] = gun ? w : w - live.HandTurn[q] * thick[q]; Reachable(q, sh, chest);
        }
        /// <summary>The bar in the cabin is thicker (64 and 74 mm) than what the closed fist is made for: its middle lies this much further out of the palm.</summary>
        private static readonly Vector3[] thick = { Thick(0), Thick(1) };
        private static Vector3 Thick(int q) { Vector3 h = Figure.Held(q), l = Figure.Along[q]; return Pose.Unit(h - l * Vector3.Dot(h, l)) * 0.013f; }
        /// <summary>Where the arm is just too short the shoulder follows it.</summary>
        private void Reachable(int q, Vector3 sh, Quaternion chest)
        {
            Vector3 r = live.Hand[q] - sh; float l = r.magnitude, more = l - (Figure.Arms[q].Upper + Figure.Arms[q].Lower) * 0.985f; more = Mathf.Min(0.07f, 0.5f * (more + Mathf.Sqrt(more * more + 0.00004f))); live.Shrug[q] = Turn.Back(chest) * r * (more / l);
        }

        /// <summary>His posture out in the world.</summary>
        internal void Show(Vector3 at0, Quaternion turn, Stance to_)
        {
            to_.Copy(S); to_.Hip = at0 + turn * S.Hip; to_.HipTurn = turn * S.HipTurn; for (int q = 0; q < 2; q++) { to_.Hand[q] = at0 + turn * S.Hand[q]; to_.HandTurn[q] = turn * S.HandTurn[q]; to_.Foot[q] = at0 + turn * S.Foot[q]; to_.FootTurn[q] = turn * S.FootTurn[q]; }
        }
    }
}
