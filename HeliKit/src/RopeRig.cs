using System;

namespace HeliKit
{
    /// <summary>Numbers for the fast ropes, set before Registry.Register; those marked live also reach ropes already out.</summary>
    internal static class RopeSettings
    {
        /// <summary>m, to the millimetre; for the next ropes. The settings file keeps short numbers (18.3 comes back as 18.29999924), and the loops beside the door fit one length only.</summary>
        internal static double Length { get => length; set => length = Math.Round(value, 3); } private static double length = 18.3;
        internal static double Stiff = 2.6, Rub = 0.12;                     // live
        internal static double Memory = 0.55, Throw = 1.9;                  // how much of the coils it keeps; m/s off the hands
        internal static double Wash = 1;                                    // times the rotor's air; live
        internal static double EyeX = 1.52, EyeY = 1.74, EyeZ, Apart, HeapX = 0.70, Floor = 0.60;      // where the rope hangs and where it lies ready (model space, for the right side); Apart: how far the right rope is ahead of EyeZ, the left one as far behind
        internal static double Hub = 3.31, Radius = 8.18;                   // the rotor's
        internal static double Headwind = 30;                               // m/s: a rope at the helicopter feels no more wind of flight than this; faster, the real one would be jammed against the door's rear edge
        /// <summary>The cabin as a box for x above 0 (half width at the doors, floor, ceiling, rear wall, front): the air in it flies along with the helicopter.</summary>
        internal static double[] Cabin = { 1.05, 0.45, 1.95, -1.45, 1.45 };
        /// <summary>The hull as boxes for x above 0, used on both sides: x0, x1, y0, y1, z0, z1.</summary>
        internal static double[][] Boxes = Array.Empty<double[]>();
        internal static double[][] Full = Array.Empty<double[]>();          // and the men in a full cabin, only for ropes out of bags
        internal static RopeBag Bag;                                        // what the ropes hang in outside the door when the cabin is full; null: they always lie on the floor
        internal static RopeHang Hang;                                      // or hung up in loops on a strap beside the door; goes before the bag
    }

    /// <summary>A bag hanging outside the right door, open at the top: a square with one side turned Turn from straight ahead to outboard, its middle moving from X, Z at the mouth by Dx, Dz to the bottom. Model space, metres.</summary>
    internal sealed class RopeBag
    {
        internal double Top, Bottom, X, Z, Dx, Dz, SideTop, SideBottom, Turn, Wall = 0.003, Fill = 0.02, Lift = 0.50, Push = 0.25, Tip = 0.3, Sink = 3.5;      // Wall: the thickness of the cloth; Fill: the lowest rope over the bottom; Lift: s two hands take to lift the whole coil out; Push: s they then heave it away from the door; Tip, Sink: how much faster out, as a part, and how much slower up, m/s, its top goes than its middle
        internal double[][] Lip = Array.Empty<double[]>();                  // the way from the eye down to the topmost loop goes through these
        private const int Ways = 36; private const double High = 0.02; private double[,] room;
        /// <summary>How far out the cloth is, per height and direction, from the bag's own mesh (right side, corners x y z, three to a triangle). Where it caves in the loops lie further in, else they would show through it.</summary>
        internal void Fit(double[] at, int[] corners)
        {
            int levels = (int)((Top - Bottom) / High) + 1; var near = new double[levels, Ways]; for (int l = 0; l < levels; l++) for (int w = 0; w < Ways; w++) near[l, w] = 9;
            for (int t = 0; t + 2 < corners.Length; t += 3) if (Stands(at, corners, t)) for (int l = 0; l < levels; l++)
            {
                double y = Bottom + l * High; var cut = new System.Collections.Generic.List<double[]>();
                for (int e = 0; e < 3; e++)
                {
                    int i = corners[t + e] * 3, j = corners[t + (e + 1) % 3] * 3; double p = at[i + 1] - y, q = at[j + 1] - y; if (p > 0 == q > 0) continue;
                    double u = p / (p - q); In(at[i] + (at[j] - at[i]) * u, y, at[i + 2] + (at[j + 2] - at[i + 2]) * u, out double a, out double b); cut.Add(new[] { a, b });
                }
                if (cut.Count == 2) for (int k = 0; k <= 8; k++)
                {
                    double a = cut[0][0] + (cut[1][0] - cut[0][0]) * k / 8, b = cut[0][1] + (cut[1][1] - cut[0][1]) * k / 8, far = Math.Sqrt(a * a + b * b); if (far < 0.10) continue; int w = (int)Math.Floor((Math.Atan2(b, a) / (2 * Math.PI) + 1) * Ways) % Ways;
                    near[l, w] = Math.Min(near[l, w], far); w = (w + 1) % Ways; near[l, w] = Math.Min(near[l, w], far);
                }
            }
            // A rope is as thick as two of the heights.
            room = new double[levels, Ways]; for (int l = 0; l < levels; l++) for (int w = 0; w < Ways; w++) room[l, w] = Math.Min(near[l, w], Math.Min(near[Math.Max(0, l - 1), w], near[Math.Min(levels - 1, l + 1), w]));
        }
        /// <summary>A wall of it, not the painted lid that lies across inside it; what is steep of that is within 0.1 m of the middle.</summary>
        private static bool Stands(double[] p, int[] c, int t)
        {
            int i = c[t] * 3, j = c[t + 1] * 3, k = c[t + 2] * 3; double ax = p[j] - p[i], ay = p[j + 1] - p[i + 1], az = p[j + 2] - p[i + 2], bx = p[k] - p[i], by = p[k + 1] - p[i + 1], bz = p[k + 2] - p[i + 2];
            double x = ay * bz - az * by, y = az * bx - ax * bz, z = ax * by - ay * bx; return y * y < 0.5 * (x * x + y * y + z * z);
        }
        /// <summary>From the middle out to the cloth in that direction.</summary>
        internal double Room(double a, double y)
        {
            if (room == null) return 9; double w = (a / (2 * Math.PI) - Math.Floor(a / (2 * Math.PI))) * Ways, l = Math.Min(room.GetLength(0) - 1.001, Math.Max(0, (y - Bottom) / High)); int i = (int)w % Ways, j = (i + 1) % Ways, k = (int)l; double f = w - (int)w, g = l - k;
            return (room[k, i] * (1 - f) + room[k, j] * f) * (1 - g) + (room[k + 1, i] * (1 - f) + room[k + 1, j] * f) * g;
        }
        /// <summary>From its bottom to its mouth, and which way that is.</summary>
        internal double Long => Math.Sqrt(Dx * Dx + Dz * Dz + (Top - Bottom) * (Top - Bottom));
        internal void Along(out double x, out double y, out double z) { double l = Long; x = -Dx / l; y = (Top - Bottom) / l; z = -Dz / l; }
        internal double Half(double y) => 0.5 * (SideTop + (SideBottom - SideTop) * Down(y));
        private double Down(double y) => Math.Min(1, Math.Max(0, (Top - y) / (Top - Bottom)));
        internal void Middle(double y, out double x, out double z) { double q = Down(y); x = X + Dx * q; z = Z + Dz * q; }
        /// <summary>Along the side that looks ahead and across it, from the bag's middle at that height; and back.</summary>
        internal void In(double x, double y, double z, out double a, out double b) { Middle(y, out double mx, out double mz); x -= mx; z -= mz; double s = Math.Sin(Turn), c = Math.Cos(Turn); a = x * s + z * c; b = x * c - z * s; }
        internal void From(double a, double b, double y, out double x, out double z) { Middle(y, out x, out z); double s = Math.Sin(Turn), c = Math.Cos(Turn); x += a * s + b * c; z += a * c - b * s; }
    }

    /// <summary>The rope hung up in long loops on a strap at the door's rear post, as rescue and 160th crews do. Its shape is worked out beforehand by the rope's own sums (coil.py): for the right and the left side N + 1 points in model space for the right side, Apart already in, so the flight starts from exactly what was seen.</summary>
    internal sealed class RopeHang
    {
        internal double Length;                                              // of the rope they were worked out for, m; with another there are no loops
        internal double[][] Right, Left; internal double Undo = 0.50, Push = 0.35, Ease = 0.12, Tip = 0.25, Keeps = 0.85;      // three rows each: x, y, z; s until the strap is open; s the hands shove the loops away from the door, and until they are up to speed; how much faster the top goes; how much of its bends it has taken on while it hung
        internal int First = 12;                                            // from this point on it hangs on the strap; before that it is the bow from the bar
        internal double[][] For(int side) => side > 0 ? Right : Left;
        /// <summary>A table as text: x,y,z of each point in tenths of a millimetre.</summary>
        internal static double[][] Read(string points) { string[] p = points.Split(' '); var r = new[] { new double[p.Length], new double[p.Length], new double[p.Length] }; for (int i = 0; i < p.Length; i++) { string[] q = p[i].Split(','); for (int k = 0; k < 3; k++) r[k][i] = int.Parse(q[k]) * 1e-4; } return r; }
    }

    /// <summary>Where the helicopter's model space is: its origin and its three axes.</summary>
    internal struct RopePose
    {
        internal double Px, Py, Pz, Xx, Xy, Xz, Yx, Yy, Yz, Zx, Zy, Zz;
        internal void Out(double x, double y, double z, out double a, out double b, out double c) { a = Px + Xx * x + Yx * y + Zx * z; b = Py + Xy * x + Yy * y + Zy * z; c = Pz + Xz * x + Yz * y + Zz * z; }
        internal static RopePose Between(in RopePose a, in RopePose b, double f) => new RopePose
        {
            Px = a.Px + (b.Px - a.Px) * f, Py = a.Py + (b.Py - a.Py) * f, Pz = a.Pz + (b.Pz - a.Pz) * f, Xx = a.Xx + (b.Xx - a.Xx) * f, Xy = a.Xy + (b.Xy - a.Xy) * f, Xz = a.Xz + (b.Xz - a.Xz) * f,
            Yx = a.Yx + (b.Yx - a.Yx) * f, Yy = a.Yy + (b.Yy - a.Yy) * f, Yz = a.Yz + (b.Yz - a.Yz) * f, Zx = a.Zx + (b.Zx - a.Zx) * f, Zy = a.Zy + (b.Zy - a.Zy) * f, Zz = a.Zz + (b.Zz - a.Zz) * f
        };
    }

    /// <summary>The rope as it lies ready on the cabin floor, in model space for the right side. N: the neat stack it is drawn as until it is thrown; X: how it lies when the hands take it up, which its flight starts from.</summary>
    internal sealed class RopeHeap { internal double[] X, Y, Z, K0, Nx, Ny, Nz; internal double Length, Stiff, Rub, Memory; internal RopeBag Bag; internal RopeHang Hang; internal int Loops; internal bool Fits => Length == RopeSettings.Length && Stiff == RopeSettings.Stiff && Rub == RopeSettings.Rub && Memory == RopeSettings.Memory; }

    /// <summary>Who throws a rope: no two do it alike, or together. As made he is the one the numbers in RopeSettings and RopeBag stand for.</summary>
    internal sealed class RopeHands
    {
        internal double Wait, Slow = 1, Heave = 1, Tip = 1, Aside; internal int Kind;      // Wait: s until he begins; Slow: how much longer he takes; Heave, Tip: how much harder he throws and tips it; Aside: m/s ahead or aft; Kind: the small unevenness of it

        /// <summary>For the right and the left rope. One begins first, the other so much later that one sees it.</summary>
        internal static RopeHands[] Two(Random r)
        {
            double Some() => r.NextDouble() + r.NextDouble() - 1;      // -1 to 1, mostly near 0
            var two = new RopeHands[2]; for (int i = 0; i < 2; i++) two[i] = new RopeHands { Slow = 1 + 0.20 * Some(), Heave = 1 + 0.14 * Some(), Tip = 1 + 0.30 * Some(), Aside = 0.30 * Some(), Kind = 1 + r.Next(1000) };
            int late = r.Next(2); RopeHands l = two[late], e = two[1 - late]; l.Wait = 0.15 + 0.35 * r.NextDouble(); if (l.Slow < e.Slow) (l.Slow, e.Slow) = (e.Slow, l.Slow); return two;      // the later one is not the quicker one too: he would catch up
        }
    }

    /// <summary>
    /// One rope at the helicopter: the eye it hangs from, the hull it may touch, the air under the rotor, the hands that throw it. scene.js of the test page without its flying; nothing of the game in it.
    /// Before each step: Old and New pose, Speed, the wind, the faces of the ground. Then Step, on any thread.
    /// </summary>
    internal sealed class RopeLine : Rope.IWorld
    {
        internal readonly Rope Rope; internal readonly double Side; private double apart; internal double Since;      // s since it was thrown or let go
        private double[][] men; private double lowest, highest;      // of them all: most of the rope is far under them
        /// <summary>Who sits in its way, only for ropes out of bags. A box with a seventh number counts on that side alone.</summary>
        /// <summary>The stub wing that is on (StubWings.Boxes), whether or not there is a bag.</summary>
        internal double[][] Wings { set { wings = Array.FindAll(value, b => b[6] == Side); } }
        private double[][] wings = Array.Empty<double[]>();
        internal double[][] Men { set { men = Array.FindAll(value, b => b.Length < 7 || b[6] == Side); lowest = 9; highest = -9; foreach (double[] b in men) { lowest = Math.Min(lowest, b[2] - Rope.Thick); highest = Math.Max(highest, b[3] + Rope.Thick); } } }
        internal bool Dropped { get; private set; }
        internal RopePose Old, New; internal double Sx, Sy, Sz;                                  // the helicopter and its speed
        internal double Induced, Time, GroundY, OffX, OffY, OffZ;                                // m/s through the rotor; s; height of the ground below; the game's origin, for what must not jump when that moves
        internal double Wx, Wy, Wz; internal readonly double[] Ax, Ay, Az;                       // wind at the helicopter; and at each point
        internal double Dt;
        private readonly RopeBag bag; private readonly RopeHang hang; private readonly double[] bent; private bool shut;       // how it is bent in the bag; nothing left in it
        private readonly RopeHeap lies; private int from, held; private RopeHands hands = new RopeHands(); private double lifted;       // the first and the last point that the bag still has; s since the hands began to lift them
        internal void Let() { if (bag != null || hang != null) for (int i = 1; i <= Rope.N; i++) Rope.Loose(i); from = Rope.N + 1; held = 0; }
        /// <summary>The bag, if there was one, hangs empty.</summary>
        internal bool Empty => bag == null && hang == null || shut;

        internal RopeLine(RopeHeap heap, int side)
        {
            bag = heap.Bag; hang = heap.Hang; lies = heap;
            Rope = new Rope(heap.Length, heap.Stiff, heap.Rub, heap.Memory); Side = side; Men = RopeSettings.Full; apart = RopeSettings.Apart * side; Array.Copy(heap.K0, Rope.K0, Rope.N + 1); int k = Rope.N + 1; Ax = new double[k]; Ay = new double[k]; Az = new double[k]; bent = heap.K0;
        }

        /// <summary>From the heap on the floor into the hands.</summary>
        internal void Start(RopeHeap heap, in RopePose at, double vx, double vy, double vz, RopeHands by = null)
        {
            hands = by ?? new RopeHands();
            Old = New = at; Rope r = Rope; for (int i = 0; i <= r.N; i++) { at.Out(heap.X[i] * Side, heap.Y[i], heap.Z[i] + apart, out r.X[i], out r.Y[i], out r.Z[i]); r.Vx[i] = vx; r.Vy[i] = vy; r.Vz[i] = vz; }
            r.Save(); Since = 0; Dropped = false; shut = false; lifted = 0;
            from = r.N + 1; held = 0; if (bag != null || hang != null) { from = heap.Loops; held = r.N; }
        }
        internal void Drop() { if (Dropped) return; Dropped = true; Rope.Pinned = false; Since = 0; }

        internal void Step(double dt) { Since += dt; Dt = dt; Rope.Stiff = RopeSettings.Stiff; Rope.Rub = RopeSettings.Rub; Rope.Step(dt, this); }

        /// <summary>Back-coiled by the door, settled under its own weight. Takes a good part of a second.</summary>
        internal static RopeHeap Coil()
        {
            var S = new RopeHeap { Length = RopeSettings.Length, Stiff = RopeSettings.Stiff, Rub = RopeSettings.Rub, Memory = RopeSettings.Memory }; int n0 = new Rope(S.Length, S.Stiff, S.Rub, S.Memory).N; S.K0 = new double[n0 + 1];
            var line = new RopeLine(S, 1) { New = new RopePose { Xx = 1, Yy = 1, Zz = 1 }, Since = 1e9, Induced = 0, apart = 0 }; line.Old = line.New; Rope r = line.Rope;
            double bx = RopeSettings.EyeX, by = RopeSettings.EyeY, bz = RopeSettings.EyeZ, tx = RopeSettings.HeapX + 0.14, ty = RopeSettings.Floor + 0.42, tz = bz - 0.12, up = Math.Sqrt((bx - tx) * (bx - tx) + (by - ty) * (by - ty) + (bz - tz) * (bz - tz)) * 1.12;
            for (int i = 0; i <= r.N; i++)
            {
                double s = i * r.Link;
                if (s < up) { double q = s / up; r.X[i] = bx + (tx - bx) * q; r.Y[i] = by + (ty - by) * q - 0.25 * Math.Sin(Math.PI * q); r.Z[i] = bz + (tz - bz) * q; }
                else
                {
                    double q = (s - up) / (r.Length - up), turns = (r.Length - up) / 1.62, a = q * turns * 2 * Math.PI, rad = 0.235 + 0.045 * Math.Sin(a * 0.37 + 1);
                    r.X[i] = RopeSettings.HeapX + 0.03 * Math.Sin(a * 0.61) + rad * Math.Cos(a); r.Y[i] = RopeSettings.Floor + (1 - q) * (turns * 0.030) + 0.02; r.Z[i] = bz + 0.07 * Math.Cos(a * 0.43) + rad * 1.12 * Math.Sin(a);
                }
            }
            for (int k = 0; k < 240; k++) { line.Dt = 1 / 60.0; r.Step(1 / 60.0, line); for (int i = 1; i <= r.N; i++) { r.Vx[i] *= 0.97; r.Vy[i] *= 0.97; r.Vz[i] *= 0.97; } }
            r.Remember(); S.X = r.X; S.Y = r.Y; S.Z = r.Z; S.K0 = r.K0; Stack(S, r.Link); return S;
        }

        /// <summary>As crews lay it: flat rings on each other just inside the sill, 0.6 m across, the top end up to the bar in one easy bow.</summary>
        private static void Stack(RopeHeap s, double link)
        {
            const double outer = 0.272, step = 0.052, high = 0.049; int n = s.X.Length; var way = new System.Collections.Generic.List<double[]>(); double cx = RopeSettings.HeapX, cz = RopeSettings.EyeZ, fl = RopeSettings.Floor;
            // From the bottom up: each layer two and a bit rings, going in on one and out on the next.
            double Lap(double a) { double lap = a / (2 * Math.PI) / 2.3, k = Math.Floor(lap), f = lap - k; f = Math.Min(1, f * 1.15); return ((int)k & 1) == 0 ? f : 1 - f; }
            double[] Ring(double a) { double lay = a / (2 * Math.PI) / 2.3, k = Math.Floor(lay), rise = Math.Min(1, Math.Max(0, (lay - k - 0.86) / 0.14)), r = outer - Lap(a) * 2.0 * step + 0.007 * Math.Sin(a * 0.83 + 2) + 0.004 * Math.Sin(a * 2.17), c = Math.Cos(a), q = Math.Sin(a); return new[] { cx + r * c + 0.010 * Math.Sin(k * 2.4), fl + 0.024 + high * (k + rise * rise * (3 - 2 * rise)), cz + r * 1.03 * q + 0.010 * Math.Cos(k * 3.1) }; }
            // The bow from the gate to the ring it lies down on, and then as many rings as there is rope.
            double turns = 10.9;
            for (int go = 0; go < 6; go++)
            {
                way.Clear(); double a1 = turns * 2 * Math.PI; double[] p = Ring(a1), b = Ring(a1 - 0.02); double tx = b[0] - p[0], tz = b[2] - p[2], tl = Math.Sqrt(tx * tx + tz * tz), ex = RopeSettings.EyeX, ey = RopeSettings.EyeY, ez = RopeSettings.EyeZ;
                double[] q0 = { ex, ey, ez }, m0 = { -0.55, -1.15, 0 }, m1 = { tx / tl * 1.0, -0.12, tz / tl * 1.0 };
                for (int k = 0; k < 200; k++) { double u = k / 200.0, u2 = u * u, u3 = u2 * u, h0 = 2 * u3 - 3 * u2 + 1, h1 = u3 - 2 * u2 + u, h2 = 3 * u2 - 2 * u3, h3 = u3 - u2; way.Add(new[] { q0[0] * h0 + m0[0] * h1 + p[0] * h2 + m1[0] * h3, q0[1] * h0 + m0[1] * h1 + p[1] * h2 + m1[1] * h3, q0[2] * h0 + m0[2] * h1 + p[2] * h2 + m1[2] * h3 }); }
                for (double a = a1; a > -0.3; a -= 0.03) way.Add(Ring(Math.Max(a, 0)));
                double all = 0; for (int k = 1; k < way.Count; k++) all += Far(way[k - 1], way[k]); double off = (n - 1) * link - all; if (Math.Abs(off) < 0.01) break; turns += off / 1.40;
            }
            s.Nx = new double[n]; s.Ny = new double[n]; s.Nz = new double[n]; int at = 0; double gone = 0;
            for (int i = 0; i < n; i++)
            {
                double want = i * link; while (at < way.Count - 2 && gone + Far(way[at], way[at + 1]) < want) { gone += Far(way[at], way[at + 1]); at++; }
                double l = Far(way[at], way[at + 1]), f = l > 1e-9 ? Math.Min(1, (want - gone) / l) : 0; s.Nx[i] = way[at][0] + (way[at + 1][0] - way[at][0]) * f; s.Ny[i] = way[at][1] + (way[at + 1][1] - way[at][1]) * f; s.Nz[i] = way[at][2] + (way[at + 1][2] - way[at][2]) * f;
            }
        }

        /// <summary>
        /// Packed into the bag outside the door: loops on each other from the bottom up, the top end over the mouth's edge and up to the eye. It is laid without overlaps and to the rope's own length, so its flight can start from
        /// this very shape, and it takes no time to speak of. One for each side: the bags are mirrored, the eyes are not quite.
        /// </summary>
        internal static RopeHeap Pack(int side)
        {
            // As close as it takes to end a hand's breadth under the mouth. In the bag nothing is worked out for it, so turns may press into each other in there.
            double high = 0.024; for (int go = 0; ; go++) { RopeHeap S = Pack(side, high); double top = S.Ny[S.Ny.Length - 1], most = S.Bag.Top - 0.07, low = S.Bag.Bottom + S.Bag.Fill; if (top <= most || high < 0.008 || go > 5) return S; high *= (most - low) / (top - low) * 0.99; }
        }
        private static RopeHeap Pack(int side, double high)
        {
            RopeBag g = RopeSettings.Bag; var S = new RopeHeap { Length = RopeSettings.Length, Stiff = RopeSettings.Stiff, Rub = RopeSettings.Rub, Memory = RopeSettings.Memory, Bag = g }; var r = new Rope(S.Length, S.Stiff, S.Rub, S.Memory); int n = r.N;
            const double inwards = 0.038, spare = 0.006, step = 0.04; double shift = RopeSettings.Apart * side, low = g.Bottom + g.Fill + Rope.Thick / 2;
            // From the bar over the edge, down along the side to the bottom, and up from there in turns: the free end lies on top and leaves first, and no turn goes round what hangs on the bar.
            double[] mouth = g.Lip[g.Lip.Length - 1]; g.In(mouth[0], mouth[1], mouth[2], out double ma, out double mb); double side0 = Math.Atan2(mb, ma);
            double Edge(double a, double y) { double c = Math.Cos(a), s = Math.Sin(a), q = 1 + (1 / Math.Pow(c * c * c * c + s * s * s * s, 0.25) - 1) * 0.8; return Math.Min(q * (Math.Min(g.Half(y), 0.5 * g.SideTop + 0.007) - g.Wall - Rope.Thick / 2 - 0.004), g.Room(a, y) - Rope.Thick / 2 - spare); }      // nearly a square
            var way = new System.Collections.Generic.List<double[]>(); var polar = new System.Collections.Generic.List<double[]>();      // x, y, z; angle, how far out, height for what may be drawn in
            void Free(double[] p) { way.Add(p); polar.Add(null); }
            void Laid(double a, double o, double y) { way.Add(null); polar.Add(new[] { a, o, y }); }
            void Bow(double[] a, double[] b, double[] m0, double[] m1) { for (int k = 0; k < 40; k++) { double u = k / 40.0, u2 = u * u, u3 = u2 * u; var w = new double[3]; for (int d = 0; d < 3; d++) w[d] = a[d] * (2 * u3 - 3 * u2 + 1) + m0[d] * (u3 - 2 * u2 + u) + b[d] * (3 * u2 - 2 * u3) + m1[d] * (u3 - u2); Free(w); } }
            double[] At(double a, double o, double y) { g.From(o * Math.Cos(a), o * Math.Sin(a), y, out double x, out double z); return new[] { x, y, z }; }
            var eye = new[] { RopeSettings.EyeX, RopeSettings.EyeY, RopeSettings.EyeZ + shift }; double[] near = eye; double down = g.Top - 0.09; double[] inside = At(side0, Edge(side0, down), down);
            for (int i = 0; i < g.Lip.Length; i++) { double[] p = g.Lip[i], q = i + 1 < g.Lip.Length ? g.Lip[i + 1] : inside; var m1 = new[] { (q[0] - near[0]) / 2, (q[1] - near[1]) / 2, (q[2] - near[2]) / 2 }; Bow(near, p, i == 0 ? new[] { 0, -0.75, -0.10 } : m1, m1); near = p; }
            { double k = Far(near, inside); double[] b = i0(); double[] i0() => new[] { (inside[0] - eye[0]) / 2, (inside[1] - eye[1]) / 2, (inside[2] - eye[2]) / 2 }; double l = Math.Sqrt(b[0] * b[0] + b[1] * b[1] + b[2] * b[2]); Bow(near, inside, new[] { b[0] / l * k, b[1] / l * k, b[2] / l * k }, new[] { 0, -k, 0 }); }
            int under = way.Count; for (double y = down; y > low + 0.07; y -= 0.005) Laid(side0, Edge(side0, y), y);
            double first = 0.55; { double e0 = Edge(side0, low + 0.07); for (double q = 0; q < 1; q += 0.02) { double y = low + 0.07 * (1 - q) * (1 - q), a = side0 + first * q * q; Laid(a, e0 + (Edge(a, y) - inwards - e0) * q * q * (3 - 2 * q), y); } }
            for (double t = first; t < 120 * 2 * Math.PI; t += step)
            {
                // Every second turn a little further in, so that they lie in each other's grooves; it changes over within a quarter of a turn. And past the rope that goes down.
                double lap = (t - first) / (2 * Math.PI), y = low + high * lap, a = side0 + t, part = Math.Min(1, (lap - Math.Floor(lap)) * 4), slip = part * part * (3 - 2 * part), further = inwards * ((long)Math.Floor(lap) % 2 == 0 ? 1 - slip : slip), off = Math.Abs(t - 2 * Math.PI * Math.Round(t / (2 * Math.PI))), past = off < 1.0 ? 0.5 + 0.5 * Math.Cos(Math.PI * off) : 0;
                Laid(a, Edge(a, y) - further - (Rope.Thick + 0.002) * past, y); if (t * 0.05 > S.Length) break;
            }
            var pull = new double[way.Count]; var at = new double[n + 1];
            for (int go = 0; go < 12; go++)
            {
                for (int k = 0; k < way.Count; k++) if (polar[k] != null) way[k] = At(polar[k][0], Math.Max(0.02, polar[k][1] - pull[k]), polar[k][2]);
                // Each point one link from the one before, straight across, so that no length is wrong at the start.
                int c = 0; double t = 0; S.Loops = 0; r.X[0] = way[0][0]; r.Y[0] = way[0][1]; r.Z[0] = way[0][2];
                for (int i = 1; i <= n; i++)
                {
                    var o = new[] { r.X[i - 1], r.Y[i - 1], r.Z[i - 1] }; while (c < way.Count - 2 && Far(o, way[c + 1]) < r.Link) { c++; t = 0; }
                    double[] p = way[c], q = way[c + 1]; double lo = t, hi = 1; for (int k = 0; k < 30; k++) { double m = (lo + hi) / 2; if (Far(o, new[] { p[0] + (q[0] - p[0]) * m, p[1] + (q[1] - p[1]) * m, p[2] + (q[2] - p[2]) * m }) < r.Link) lo = m; else hi = m; }
                    t = hi; at[i] = c + t; r.X[i] = p[0] + (q[0] - p[0]) * t; r.Y[i] = p[1] + (q[1] - p[1]) * t; r.Z[i] = p[2] + (q[2] - p[2]) * t; if (S.Loops == 0 && c >= under) S.Loops = i;
                }
                // It is drawn as a smooth curve through its points (RopeTube), and that bulges between them: where it would come through the cloth the way there is drawn further in.
                bool good = true; var more = new double[way.Count];
                for (int i = Math.Max(1, S.Loops - 1); i < n; i++) for (int k = 0; k < 8; k++)
                {
                    double f = k / 8.0, x = Curve(r.X, i, n, f), y = Curve(r.Y, i, n, f), z = Curve(r.Z, i, n, f); if (y > g.Top - 0.02) continue; g.In(x, y, z, out double a, out double b);
                    double over = Math.Sqrt(a * a + b * b) + Rope.Thick / 2 + 0.004 - g.Room(Math.Atan2(b, a), y); if (over <= 0) continue; good = false; double mid = at[i] + (at[i + 1] - at[i]) * f, wide = at[i + 1] - at[i];
                    for (int w = Math.Max(0, (int)(mid - wide)); w <= Math.Min(way.Count - 1, mid + wide); w++) more[w] = Math.Max(more[w], (over + 0.001) * (0.5 + 0.5 * Math.Cos(Math.PI * (w - mid) / (wide + 1))) * 1.2);
                }
                if (good) break; for (int w = 0; w < pull.Length; w++) pull[w] += more[w];
            }
            S.K0 = new double[n + 1]; S.Nx = (double[])r.X.Clone(); S.Ny = (double[])r.Y.Clone(); S.Nz = (double[])r.Z.Clone(); for (int i = 0; i <= n; i++) S.Nz[i] -= shift; S.X = S.Nx; S.Y = S.Ny; S.Z = S.Nz; Bends(r, S.K0); return S;
        }
        /// <summary>Hung up on the strap: only to be read.</summary>
        internal static RopeHeap Hung(int side)
        {
            RopeHang g = RopeSettings.Hang; double[][] at = g.For(side); double shift = RopeSettings.Apart * side; var S = new RopeHeap { Length = RopeSettings.Length, Stiff = RopeSettings.Stiff, Rub = RopeSettings.Rub, Memory = RopeSettings.Memory, Hang = g, Loops = g.First };
            var r = new Rope(S.Length, S.Stiff, S.Rub, S.Memory); int n = r.N; if (at[0].Length != n + 1) throw new InvalidOperationException("the hung rope has another length"); Array.Copy(at[0], r.X, n + 1); Array.Copy(at[1], r.Y, n + 1); Array.Copy(at[2], r.Z, n + 1);
            S.K0 = new double[n + 1]; Bends(r, S.K0); for (int i = 0; i <= n; i++) S.K0[i] *= g.Keeps; S.X = S.Nx = r.X; S.Y = S.Ny = r.Y; S.Z = S.Nz = r.Z; for (int i = 0; i <= n; i++) S.Z[i] -= shift; return S;
        }
        private static double Curve(double[] p, int i, int n, double f) { double b = p[i], c = p[i + 1], a = i > 0 ? p[i - 1] : 2 * b - c, d = i < n - 1 ? p[i + 2] : 2 * c - b; return b + 0.5 * f * (c - a + f * (2 * a - 5 * b + 4 * c - d + f * (3 * (b - c) + d - a))); }
        /// <summary>How much it is bent at each point, 1/m.</summary>
        private static void Bends(Rope r, double[] k) { for (int i = 1; i < r.N; i++) { double a = r.X[i - 1] - 2 * r.X[i] + r.X[i + 1], b = r.Y[i - 1] - 2 * r.Y[i] + r.Y[i + 1], c = r.Z[i - 1] - 2 * r.Z[i] + r.Z[i + 1]; k[i] = Math.Sqrt(a * a + b * b + c * c) / (r.Link * r.Link); } }
        private static double Far(double[] a, double[] b) => Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]) + (a[2] - b[2]) * (a[2] - b[2]));

        void Rope.IWorld.Eye(double f, out double x, out double y, out double z)
        {
            Old.Out(RopeSettings.EyeX * Side, RopeSettings.EyeY, RopeSettings.EyeZ + apart, out double a, out double b, out double c); New.Out(RopeSettings.EyeX * Side, RopeSettings.EyeY, RopeSettings.EyeZ + apart, out x, out y, out z); x = a + (x - a) * f; y = b + (y - b) * f; z = c + (z - c) * f;
        }

        // --- the hands

        void Rope.IWorld.Hands(Rope q, double h)
        {
            double s = RopeSettings.Throw * hands.Heave, t = (Since - hands.Wait) / hands.Slow; if (hang != null) { Undo(q, h, s); return; } if (bag != null) { Unpack(q, h, s); return; }
            if (Dropped || t < 0 || t >= 0.24 + 0.95 / s) return;
            // Two hands heave the heap up over the sill and out.
            const int first = 10; double lift = t < 0.22 ? 1.7 : Math.Max(0.1, 1.7 - (t - 0.22) * 6), go = Math.Min(1, Math.Max(0, (t - 0.10) / 0.22)), g = 1 - Math.Exp(-h / 0.05);
            for (int i = first; i <= q.N; i++)
            {
                double w = g * Math.Min(1, (i - first) / 6.0), jx = go * s * (1 + 0.10 * Noise(i * 0.21 + hands.Kind * 7.3, 31)) * Side, jz = hands.Aside + 0.35 * Noise(i * 0.13 + hands.Kind * 3.7, 32);
                q.Vx[i] += (Sx + New.Xx * jx + New.Yx * lift + New.Zx * jz - q.Vx[i]) * w; q.Vy[i] += (Sy + New.Xy * jx + New.Yy * lift + New.Zy * jz - q.Vy[i]) * w; q.Vz[i] += (Sz + New.Xz * jx + New.Yz * lift + New.Zz * jz - q.Vz[i]) * w;
            }
        }

        /// <summary>
        /// Two hands lift the whole coil out of the bag at once, as it lies, and heave it out over the edge. From there on it falls as one heap and is drawn out by what hangs on the bar; what is still pressed together opens on the way (Open).
        /// </summary>
        private void Unpack(Rope q, double h, double s)
        {
            if (!shut)
            {
                if (Since > hands.Wait) lifted += h; Raised(out double up, out double fast); bag.Along(out double ax, out double ay, out double az); double vx = ax * fast * Side, vy = ay * fast, vz = az * fast;
                for (int i = from; i <= held; i++) { q.W[i] = 0; q.Vx[i] = Sx + New.Xx * vx + New.Yx * vy + New.Zx * vz; q.Vy[i] = Sy + New.Xy * vx + New.Yy * vy + New.Zy * vz; q.Vz[i] = Sz + New.Xz * vx + New.Yz * vy + New.Zz * vz; }
                if (lifted < Lift) return; for (int i = from; i <= held; i++) q.Loose(i); shut = true; from = q.N + 1; held = 0; return;
            }
            if (Dropped || lifted >= Lift + Push) return; lifted += h; double g = 1 - Math.Exp(-h / 0.05), lift = 1.0 * (1 - (lifted - Lift) / Push);
            for (int i = lies.Loops; i <= q.N; i++)
            {
                // They tip it over as they do: its top goes out first and down on the rest. Pushed out upright, the turns would spring up to the roof.
                double top = ((q.X[i] - New.Px) * New.Yx + (q.Y[i] - New.Py) * New.Yy + (q.Z[i] - New.Pz) * New.Yz - bag.Top - 0.35) / 0.35; top = Math.Max(-1, Math.Min(1.5, top));
                double w = g * Math.Min(1, (i - lies.Loops) / 6.0), jx = s * (1 + bag.Tip * hands.Tip * top + 0.10 * Noise(i * 0.21 + hands.Kind * 7.3, 31)) * Side, jz = hands.Aside + 0.35 * Noise(i * 0.13 + hands.Kind * 3.7, 32), rise = lift - bag.Sink * hands.Tip * top;
                q.Vx[i] += (Sx + New.Xx * jx + New.Yx * rise + New.Zx * jz - q.Vx[i]) * w; q.Vy[i] += (Sy + New.Xy * jx + New.Yy * rise + New.Zy * jz - q.Vy[i]) * w; q.Vz[i] += (Sz + New.Xz * jx + New.Yz * rise + New.Zz * jz - q.Vz[i]) * w;
            }
        }
        /// <summary>One hand opens the strap, and until then all loops hang still; then they fall as one bundle while both hands shove it away from the door. Down it goes by its weight alone, and the bow from the bar draws loop after loop out of it.</summary>
        private void Undo(Rope q, double h, double s)
        {
            if (!shut)
            {
                if (Since > hands.Wait) lifted += h; for (int i = from; i <= held; i++) { q.W[i] = 0; q.Vx[i] = Sx; q.Vy[i] = Sy; q.Vz[i] = Sz; }
                if (lifted < hang.Undo * hands.Slow) return; for (int i = from; i <= held; i++) q.Loose(i); shut = true; from = q.N + 1; held = 0; lifted = 0; return;
            }
            double push = hang.Push * hands.Slow; if (Dropped || lifted >= push) return; lifted += h; double u = Math.Min(1, lifted / hang.Ease), g = (1 - Math.Exp(-h / 0.05)) * u * u * (3 - 2 * u), top = lies.Y[lies.Loops];
            for (int i = lies.Loops; i <= q.N; i++)
            {
                double high = Math.Max(-1, Math.Min(1, 1 + 2 * (lies.Y[i] - top))), w = g * Math.Min(1, (i - lies.Loops) / 6.0), jx = s * (1 + hang.Tip * hands.Tip * high + 0.10 * Noise(i * 0.21 + hands.Kind * 7.3, 31)) * Side, jz = hands.Aside + 0.35 * Noise(i * 0.13 + hands.Kind * 3.7, 32);
                double vx = q.Vx[i] - Sx, vy = q.Vy[i] - Sy, vz = q.Vz[i] - Sz, dx = (jx - (vx * New.Xx + vy * New.Xy + vz * New.Xz)) * w, dz = (jz - (vx * New.Zx + vy * New.Zy + vz * New.Zz)) * w; q.Vx[i] += New.Xx * dx + New.Zx * dz; q.Vy[i] += New.Xy * dx + New.Zy * dz; q.Vz[i] += New.Xz * dx + New.Zz * dz;
            }
        }
        private double Lift => bag.Lift * hands.Slow; private double Push => bag.Push * hands.Slow;
        /// <summary>How far along the bag the coil has been lifted, m, and how fast it goes: from rest until its lowest turn is over the edge, still rising a little then.</summary>
        private void Raised(out double up, out double fast)
        {
            const double end = 1.4; double all = (bag.Top - bag.Bottom - bag.Fill + 0.04) / Math.Abs(bag.Top - bag.Bottom) * bag.Long, T = Lift, u = Math.Min(1, lifted / T), b = end * T - 2 * all, a = all - b; up = u * u * (a + b * u); fast = u * (2 * a + 3 * b * u) / T;
        }
        /// <summary>Puts what the bag still has where it lies, or as far up as it has been lifted: all of it alike, only kept off the cloth.</summary>
        private void Stay(Rope r, in RopePose P)
        {
            if (hang != null) { for (int i = from; i <= held; i++) P.Out(lies.X[i] * Side, lies.Y[i], lies.Z[i] + apart, out r.X[i], out r.Y[i], out r.Z[i]); return; }
            Raised(out double up, out _); bag.Along(out double ax, out double ay, out double az);
            for (int i = from; i <= held; i++)
            {
                double x = lies.X[i] + ax * up, y = lies.Y[i] + ay * up, z = lies.Z[i] + apart + az * up;
                if (y < bag.Top) { bag.In(x, y, z, out double a, out double b); double far = Math.Sqrt(a * a + b * b), room = bag.Room(Math.Atan2(b, a), y) - Rope.Thick / 2; if (far > room && far > 1e-6) { bag.From(a * room / far, b * room / far, y, out x, out z); } }
                P.Out(x * Side, y, z, out r.X[i], out r.Y[i], out r.Z[i]);
            }
        }

        // --- the air: rotor theory for the size of it, the rest is judgement

        private static double Hash(double n) { double s = Math.Sin(n * 127.1) * 43758.5453; return s - Math.Floor(s); }
        internal static double Noise(double t, int k) { double i = Math.Floor(t), f = t - i, u = f * f * (3 - 2 * f); return (Hash(i + k * 57) * (1 - u) + Hash(i + 1 + k * 57) * u) * 2 - 1; }

        void Rope.IWorld.Air(int i, double x, double y, double z, out double ux, out double uy, out double uz)
        {
            // Wind of flight and rotor stay outside the walls. Through the open doors the change takes a hand's breadth or two.
            Outside(i, x, y, z, out ux, out uy, out uz); double k = Indoors(x - New.Px, y - New.Py, z - New.Pz); if (k <= 0) return; ux += (Sx - ux) * k; uy += (Sy - uy) * k; uz += (Sz - uz) * k;
        }

        /// <summary>1 in the cabin, 0 from 0.25 m outside its box on.</summary>
        private double Indoors(double dx, double dy, double dz)
        {
            double[] c = RopeSettings.Cabin; double x = Math.Abs(dx * New.Xx + dy * New.Xy + dz * New.Xz), y = dx * New.Yx + dy * New.Yy + dz * New.Yz, z = dx * New.Zx + dy * New.Zy + dz * New.Zz;
            double off = Math.Max(x - c[0], Math.Max(Math.Max(c[1] - y, y - c[2]), Math.Max(c[3] - z, z - c[4]))), k = Math.Min(1, Math.Max(0, 1 - off / 0.25)); return k * k * (3 - 2 * k);
        }

        private void Outside(int i, double x, double y, double z, out double ux, out double uy, out double uz)
        {
            ux = Ax[i]; uy = Ay[i]; uz = Az[i]; if (!Dropped) { double ax = ux - Sx, ay = uy - Sy, az = uz - Sz, al = Math.Sqrt(ax * ax + ay * ay + az * az); if (al > RopeSettings.Headwind) { al = RopeSettings.Headwind / al; ux = Sx + ax * al; uy = Sy + ay * al; uz = Sz + az * al; } }
            double vi = Induced * RopeSettings.Wash; if (vi < 0.05) return; const double tau = 0.30; double R = RopeSettings.Radius, H = RopeSettings.Hub;
            double hx = New.Px + New.Yx * H, hy = New.Py + New.Yy * H, hz = New.Pz + New.Yz * H, dep = hy - y; if (dep <= 0) return;
            double w = vi * (1 + dep / Math.Sqrt(dep * dep + R * R)), lag = dep / (vi * 1.5), cx = hx - New.Yx * dep + (Wx - Sx) * lag, cz = hz - New.Yz * dep + (Wz - Sz) * lag, dx = x - cx, dz = z - cz, q = Math.Sqrt(dx * dx + dz * dz), s = q / (R * (1 - 0.22 * dep / (dep + 4)));
            if (s > 12) return;      // far outside: nothing is left of it
            // Calm under the body, strongest at four fifths out; along the ground it runs outwards.
            double gr = Math.Max(y - GroundY, 0), near = 1 - Math.Exp(-gr / (tau * R)), f = s < 1 ? 0.22 + 1.35 * Math.Pow(s, 1.6) * (1 - Math.Pow(s, 8)) : 0, edge = s > 1 ? Math.Exp(-(s - 1) * 6) : 1;
            uy -= w * f * near * edge; double low = gr / (0.22 * R), flow = w * 0.95 * Math.Min(s, 1.1) * Math.Exp(-low * low) * (s > 1.1 ? 1 / (1 + 0.8 * (s - 1.1)) : 1); if (q > 1e-6) { ux += dx / q * flow; uz += dz / q * flow; }
            double k = w * 0.17 * Math.Exp(-Math.Max(0, s - 1) * 1.5), a = (x - OffX) * 0.9 + (z - OffZ) * 1.1, b = (y - OffY) * 0.55, t = Time * 5.5; double M(int n, double c) => Noise((a + b + t) * c, n);
            ux += k * (M(5, 0.5) + 0.5 * M(6, 1.3)); uy += k * 0.6 * M(7, 0.7); uz += k * (M(8, 0.5) + 0.5 * M(9, 1.3));
        }

        // --- the hull

        /// <summary>How far the place (x above 0) is inside the boxes; it comes back moved out, and which way. steep: the rope runs more up than along there; an edge can then only push it sideways, and it slides off outwards instead of standing on the sill like a peg.</summary>
        private double Out(ref double x, ref double y, ref double z, bool steep, out int axis)
        {
            const double rad = Rope.Thick * 0.5 + 0.004; double hit = 0; axis = 0; double[][] hull = RopeSettings.Boxes, full = (bag != null || hang != null) && y > lowest && y < highest ? men : Array.Empty<double[]>();
            for (int n = 0; n < hull.Length + wings.Length + full.Length; n++)
            {
                double[] b = n < hull.Length ? hull[n] : n < hull.Length + wings.Length ? wings[n - hull.Length] : full[n - hull.Length - wings.Length];
                double a0 = x - b[0] + rad, a1 = b[1] - x + rad; if (a0 <= 0 || a1 <= 0) continue; double b0 = y - b[2] + rad, b1 = b[3] - y + rad; if (b0 <= 0 || b1 <= 0) continue; double c0 = z - b[4] + rad, c1 = b[5] - z + rad; if (c0 <= 0 || c1 <= 0) continue;
                double m = a1; int k = 0; if (b[0] > 0 && a0 < m) { m = a0; k = 1; } if (b0 < m) { m = b0; k = 2; } if (b1 < m) { m = b1; k = 3; } if (c0 < m) { m = c0; k = 4; } if (c1 < m) { m = c1; k = 5; } if (k == 3 && steep && a1 < 0.10) { m = a1; k = 0; } m = Math.Min(m, 0.02); hit = Math.Max(hit, m); axis = k;
                switch (k) { case 0: x += m; break; case 1: x -= m; break; case 2: y -= m; break; case 3: y += m; break; case 4: z -= m; break; default: z += m; break; }
            }
            return hit;
        }

        /// <summary>The same for the bag, which is a closed thing to all that is out of it.</summary>
        private double Cloth(ref double x, ref double y, ref double z, bool steep, out int axis)
        {
            const double rad = Rope.Thick * 0.5 + 0.004, most = 0.02; axis = 0; if (y > bag.Top + rad || y < bag.Bottom - rad) return 0; bag.In(x, y, z, out double a, out double b); double half = bag.Half(y), wide = Math.Max(Math.Abs(a), Math.Abs(b)); if (wide > half + bag.Wall + rad) return 0;
            double sa = half + bag.Wall + rad - Math.Abs(a), sb = half + bag.Wall + rad - Math.Abs(b), lid = bag.Top + rad - y, under = y - bag.Bottom + rad, m = Math.Min(sa, sb); axis = sa < sb ? 6 : 7; if (lid < m && !(steep && m < 0.10)) { m = lid; axis = 3; } if (under < m) { m = under; axis = 2; } m = Math.Min(m, most);
            switch (axis) { case 3: y += m; break; case 2: y -= m; break; case 6: Turned(ref x, ref z, a + (a < 0 ? -m : m), b, y); break; default: Turned(ref x, ref z, a, b + (b < 0 ? -m : m), y); break; }
            return m;
        }
        private void Turned(ref double x, ref double z, double a, double b, double y) => bag.From(a, b, y, out x, out z);

        /// <summary>In the bag it lies pressed into bends far tighter than it would keep by itself; outside they open to what it remembers of any coil (Rope.Remember).</summary>
        private void Open(Rope r, double h)
        {
            double opens = Math.Exp(-h / 0.20);
            for (int i = 1; i < r.N; i++)
            {
                double keeps = Math.Min(r.Memory * bent[i], 3); if (r.K0[i] <= keeps || i >= from && i <= held) continue;
                // Once pulled straighter it does not curl up again.
                double a = r.X[i - 1] - 2 * r.X[i] + r.X[i + 1], b = r.Y[i - 1] - 2 * r.Y[i] + r.Y[i + 1], c = r.Z[i - 1] - 2 * r.Z[i] + r.Z[i + 1]; r.K0[i] = Math.Max(keeps, Math.Min(keeps + (r.K0[i] - keeps) * opens, Math.Sqrt(a * a + b * b + c * c) / (r.Link * r.Link)));
            }
        }

        /// <summary>The whole length may touch, three places to a link: with the points alone it hooks on to edges between them.</summary>
        bool Rope.IWorld.Hull(Rope r, double f, double h)
        {
            RopePose P = RopePose.Between(Old, New, f); double vx = (New.Px - Old.Px) / r.Small, vy = (New.Py - Old.Py) / r.Small, vz = (New.Pz - Old.Pz) / r.Small; bool any = false; double[] w = r.W; bool cloth = bag != null && P.Py < 5e4; if (bag != null || hang != null) { Stay(r, P); Open(r, h); }
            for (int i = 0; i <= r.N; i++)
            {
                double X0 = r.X[i] - P.Px, Y0 = r.Y[i] - P.Py, Z0 = r.Z[i] - P.Pz; if (Y0 < -0.7 || Y0 > 4 || X0 * X0 + Z0 * Z0 > 100) continue;
                for (int g = 0; g < 3; g++)
                {
                    if (i == r.N && g > 0) break; int j = g > 0 ? i + 1 : i; double t = g / 3.0, u = 1 - t, dx = r.X[i] * u + r.X[j] * t - P.Px, dy = r.Y[i] * u + r.Y[j] * t - P.Py, dz = r.Z[i] * u + r.Z[j] * t - P.Pz;
                    double x = dx * P.Xx + dy * P.Xy + dz * P.Xz, y = dx * P.Yx + dy * P.Yy + dz * P.Yz, z = dx * P.Zx + dy * P.Zy + dz * P.Zz, sd = x < 0 ? -1 : 1, ox = x * sd, oy = y, oz = z; int e = i < r.N ? i : i - 1; double ux = r.X[e + 1] - r.X[e], uy = r.Y[e + 1] - r.Y[e], uz = r.Z[e + 1] - r.Z[e], high = ux * P.Yx + uy * P.Yy + uz * P.Yz; double hit = Out(ref ox, ref oy, ref oz, 2 * high * high > ux * ux + uy * uy + uz * uz, out int k); bool soft = false;
                    if (cloth && w[i] > 0 && w[j] > 0 && sd == (Side < 0 ? -1 : 1)) { double c1 = Cloth(ref ox, ref oy, ref oz, high * high > 0.5 * (ux * ux + uy * uy + uz * uz), out int k1); if (c1 > hit) { hit = c1; k = k1; soft = true; } }
                    if (hit <= 0) continue; any = true;
                    double all = u * u * w[i] + (g > 0 ? t * t * w[j] : 0); if (all <= 0) continue; double qx = (ox - x * sd) * sd, qy = oy - y, qz = oz - z, mx = P.Xx * qx + P.Yx * qy + P.Zx * qz, my = P.Xy * qx + P.Yy * qy + P.Zy * qz, mz = P.Xz * qx + P.Yz * qy + P.Zz * qz;
                    double Nx = k < 2 ? P.Xx : k < 4 ? P.Yx : P.Zx, Ny = k < 2 ? P.Xy : k < 4 ? P.Yy : P.Zy, Nz = k < 2 ? P.Xz : k < 4 ? P.Yz : P.Zz; if (k > 5) { double sn = Math.Sin(bag.Turn), cs = Math.Cos(bag.Turn), nx = (k == 6 ? sn : cs) * sd, nz = k == 6 ? cs : -sn; Nx = P.Xx * nx + P.Zx * nz; Ny = P.Xy * nx + P.Zy * nz; Nz = P.Xz * nx + P.Zz * nz; }
                    double a = dx + P.Px + mx - (r.Px[i] * u + r.Px[j] * t) - vx, b = dy + P.Py + my - (r.Py[i] * u + r.Py[j] * t) - vy, c = dz + P.Pz + mz - (r.Pz[i] * u + r.Pz[j] * t) - vz, q = a * Nx + b * Ny + c * Nz;
                    // The cloth only stops it. A link that swings over the edge is suddenly deep in it: being put right must not throw it.
                    double free = soft ? Math.Min(Math.Max(q, 0), hit) : 0; a -= q * Nx; b -= q * Ny; c -= q * Nz;
                    double l = Math.Sqrt(a * a + b * b + c * c), fr = l > 1e-12 ? Math.Min(1, (soft ? 0.1 : 0.3) * (hit - free + Rope.G * h * h * 0.5) / l) : 0; mx -= a * fr; my -= b * fr; mz -= c * fr;
                    q = u * w[i] / all; r.X[i] += mx * q; r.Y[i] += my * q; r.Z[i] += mz * q; if (g > 0) { q = t * w[j] / all; r.X[j] += mx * q; r.Y[j] += my * q; r.Z[j] += mz * q; }
                    if (free > 0) { q = u * w[i] / all * free; r.Px[i] += Nx * q; r.Py[i] += Ny * q; r.Pz[i] += Nz * q; if (g > 0) { q = t * w[j] / all * free; r.Px[j] += Nx * q; r.Py[j] += Ny * q; r.Pz[j] += Nz * q; } }
                }
            }
            return any;
        }
    }
}
