using System;

namespace HeliKit
{
    /// <summary>
    /// One fast rope: a string of points, all lengths solved together, bending and its rubbing solved together, air, ground, hull and rope on rope. The same sums as rope.js of the test page
    /// (E:\UH60\fastrope\bench), which the author flew and judged "feels right": change both, E:\UH60\fastrope\check compares them. Nothing of the game in it, so it can run beside the game's own thread.
    /// Metres, seconds, kilograms; x right, y up, z ahead. Double numbers: a rope this stiff along and this light across needs them.
    /// </summary>
    internal sealed class Rope
    {
        internal const double G = 9.81;
        internal const double Weight = 1.2, Thick = 0.044, EA = 3.6e5, Zeta = 0.004, Cn = 1.2, Ct = 0.02, Friction = 0.6, RopeFriction = 0.45, Fastest = 80, Forget = 14;      // kg/m, m, N, s; drag across and along; grip; s until the coils have hung out
        private const int Sub = 6, SubLaden = 12, Again = 3; internal int Small = Sub;      // small steps in one, and with somebody on it: the taut light rope above him trembles faster than the bare one's steps can follow. Again: how often all lengths are gone through then
        internal readonly double Length, Link; internal readonly int N;      // N links, N + 1 points
        internal double Stiff, Rub, Memory;                                 // N m2; s, how dead it bends; how much of the coil it keeps
        internal bool Pinned = true;
        internal readonly double[] X, Y, Z, Vx, Vy, Vz, Px, Py, Pz, Ox, Oy, Oz, W, K0, Ux, Uy, Uz;      // place, speed, place at the last small step and at the last step, 1/mass, curve at rest, air
        internal readonly bool[] Touch; internal double Tension, MostStretch;
        /// <summary>Up to two flat faces for each point, n.p = At, moving with V: what lies under it and a wall beside it. Filled before each step; Has false: nothing there.</summary>
        internal sealed class Face { internal readonly bool[] Has; internal readonly double[] Nx, Ny, Nz, At, Mx, My, Mz; internal Face(int n) { Has = new bool[n]; Nx = new double[n]; Ny = new double[n]; Nz = new double[n]; At = new double[n]; Mx = new double[n]; My = new double[n]; Mz = new double[n]; } }
        internal readonly Face Floor, Wall;

        /// <summary>What is round the rope while it steps. f: how far into the step, 0 to 1.</summary>
        internal interface IWorld { void Eye(double f, out double x, out double y, out double z); void Air(int i, double x, double y, double z, out double ux, out double uy, out double uz); bool Hull(Rope r, double f, double h); void Hands(Rope r, double h); }

        private readonly double[] m, bare, hung, borne, down, bx, by, bz, A, O, r, nx, ny, nz, lam, D, E, F, sum; private double b0, c0, forDt = -1, forStiff, forRub; private bool forPinned, heavier, laden;      // mass with who hangs on it, without, and what they add; what of that pulls with g; N down on each point
        private int[] pairs = new int[4096]; private int np;
        private const int Table = 1024; private readonly int[] key = new int[Table], head = new int[Table], tail = new int[Table], next; private readonly bool[] used = new bool[Table];

        internal Rope(double length, double stiff, double rub, double memory)
        {
            Length = length; Stiff = stiff; Rub = rub; Memory = memory; N = Math.Max(8, (int)Math.Floor(length / 0.15 + 0.5)); Link = length / N; int k = N + 1; double[] a() => new double[k];
            X = a(); Y = a(); Z = a(); Vx = a(); Vy = a(); Vz = a(); Px = a(); Py = a(); Pz = a(); Ox = a(); Oy = a(); Oz = a(); W = a(); K0 = a(); Ux = a(); Uy = a(); Uz = a();
            m = a(); bx = a(); by = a(); bz = a(); A = a(); O = a(); r = a(); nx = a(); ny = a(); nz = a(); lam = a(); D = a(); E = a(); F = a(); sum = a(); Touch = new bool[k]; next = new int[k]; Floor = new Face(k); Wall = new Face(k);
            bare = a(); hung = a(); borne = a(); down = a(); for (int i = 0; i < k; i++) { bare[i] = m[i] = Weight * Link * (i == 0 || i == N ? 0.5 : 1); W[i] = 1 / m[i]; down[i] = m[i] * G; }
        }

        /// <summary>
        /// Who hangs on it now, before a step: metres down from the eye, kg, and the share of g he pulls with (one speeding up on his way down pulls with less). He is mass, shared by the two nearest points; as a mere pull the rope
        /// would swing with him far too fast. With nobody on it every sum is the bare rope's to the last bit.
        /// </summary>
        internal void Bear(int men, double[] at, double[] kg, double[] share)
        {
            if (men == 0 && !laden) return; double[] mass = A, pull = O; Array.Clear(mass, 0, N + 1); Array.Clear(pull, 0, N + 1); laden = false;      // A and O are anew in every step
            for (int k = 0; k < men; k++)
            {
                if (!(kg[k] > 0)) continue; laden = true; double s = Math.Min(N, Math.Max(0, at[k] / Link)); int i = Math.Min((int)s, N - 1); double f = s - i;
                mass[i] += kg[k] * (1 - f); mass[i + 1] += kg[k] * f; pull[i] += kg[k] * share[k] * (1 - f); pull[i + 1] += kg[k] * share[k] * f;
            }
            // On his way down he takes his speed along: what leaves one point comes to the next with it. Were he given each new point's own speed, the rope would gain swing out of nothing and fly apart.
            double loose = 0, px = 0, py = 0, pz = 0;
            for (int i = 0; i <= N; i++)
            {
                double more = mass[i] - hung[i];
                if (more < 0) { loose -= more; px -= more * Vx[i]; py -= more * Vy[i]; pz -= more * Vz[i]; }
                else if (more > 0 && loose > 0)
                {
                    double take = Math.Min(more, loose), q = take / loose, all = 1 / (m[i] + take); Vx[i] = (m[i] * Vx[i] + px * q) * all; Vy[i] = (m[i] * Vy[i] + py * q) * all; Vz[i] = (m[i] * Vz[i] + pz * q) * all; px -= px * q; py -= py * q; pz -= pz * q; loose -= take;
                }
                if (more != 0) { hung[i] = mass[i]; m[i] = bare[i] + mass[i]; if (W[i] > 0) W[i] = 1 / m[i]; heavier = true; } else if (pull[i] == borne[i]) continue;
                borne[i] = pull[i]; down[i] = (bare[i] + pull[i]) * G;
            }
        }
        /// <summary>Set free again by what held it.</summary>
        internal void Loose(int i) { if (W[i] == 0) W[i] = 1 / m[i]; }

        internal void Save() { Array.Copy(X, Ox, N + 1); Array.Copy(Y, Oy, N + 1); Array.Copy(Z, Oz, N + 1); }
        /// <summary>The game moved its whole world.</summary>
        internal void Shift(double x, double y, double z) { for (int i = 0; i <= N; i++) { X[i] += x; Y[i] += y; Z[i] += z; Ox[i] += x; Oy[i] += y; Oz[i] += z; Px[i] += x; Py[i] += y; Pz[i] += z; } }

        /// <summary>The shape it lies in now becomes, in part, its shape at rest.</summary>
        internal void Remember()
        {
            for (int i = 1; i < N; i++) { double a = X[i - 1] - 2 * X[i] + X[i + 1], b = Y[i - 1] - 2 * Y[i] + Y[i + 1], c = Z[i - 1] - 2 * Z[i] + Z[i + 1]; K0[i] = Math.Min(Memory * Math.Sqrt(a * a + b * b + c * c) / (Link * Link), 3); }
        }

        /// <summary>Bending: (M + (h c + h2 k) B) v = right side, B the five-band matrix of second differences. The same for x, y and z, so it is taken apart once, and again only when a number changed.</summary>
        private void Factor(double h)
        {
            if (h == forDt && Stiff == forStiff && Rub == forRub && Pinned == forPinned && !heavier) return; heavier = false; forDt = h; forStiff = Stiff; forRub = Rub; forPinned = Pinned;
            double s = (h * Stiff * Rub + h * h * Stiff) / (Link * Link * Link); int n = N; double[] a = nx, b = ny, c = nz; Array.Copy(m, a, n + 1); Array.Clear(b, 0, n + 1); Array.Clear(c, 0, n + 1);
            for (int i = 1; i < n; i++) { a[i - 1] += s; a[i] += 4 * s; a[i + 1] += s; b[i - 1] -= 2 * s; b[i] -= 2 * s; c[i - 1] += s; }
            b0 = b[0]; c0 = c[0]; if (Pinned) { a[0] = 1; b[0] = 0; c[0] = 0; }
            for (int i = 0; i <= n; i++) { double d = a[i]; if (i > 0) d -= E[i - 1] * E[i - 1] * D[i - 1]; if (i > 1) d -= F[i - 2] * F[i - 2] * D[i - 2]; D[i] = d; double e = b[i]; if (i > 0) e -= F[i - 1] * E[i - 1] * D[i - 1]; E[i] = e / d; F[i] = c[i] / d; }
        }
        private void Back(double[] v, double[] q, double v0)
        {
            int n = N; double[] D = this.D, E = this.E, F = this.F; if (Pinned) { q[1] -= b0 * v0; q[2] -= c0 * v0; q[0] = v0; }
            q[1] -= E[0] * q[0]; for (int i = 2; i <= n; i++) q[i] = q[i] - E[i - 1] * q[i - 1] - F[i - 2] * q[i - 2];
            for (int i = 0; i <= n; i++) q[i] /= D[i];
            q[n - 1] -= E[n - 1] * q[n]; for (int i = n - 2; i >= 0; i--) q[i] = q[i] - E[i] * q[i + 1] - F[i] * q[i + 2];
            Array.Copy(q, v, n + 1);
        }

        private static int Cell(double a, double cell) => (int)Math.Floor(a / cell);
        private int Slot(int h) { int s = (int)((uint)(h * -1640531527) >> 22); while (used[s] && key[s] != h) s = (s + 1) & (Table - 1); return s; }
        /// <summary>Links that may touch in this step; once per step.</summary>
        private void Near()
        {
            double R = Link + Thick + 0.06, far = 4 * R * R; int n = N, k = 0; Array.Clear(used, 0, Table);
            unchecked
            {
                for (int i = 0; i < n; i++)
                {
                    int cx = Cell((X[i] + X[i + 1]) * 0.5, R), cy = Cell((Y[i] + Y[i + 1]) * 0.5, R), cz = Cell((Z[i] + Z[i + 1]) * 0.5, R); double mx = X[i] + X[i + 1], my = Y[i] + Y[i + 1], mz = Z[i] + Z[i + 1];
                    for (int a = -1; a < 2; a++) for (int b = -1; b < 2; b++) for (int c = -1; c < 2; c++)
                    {
                        int s = Slot((cx + a) * 73856093 ^ (cy + b) * 19349663 ^ (cz + c) * 83492791); if (!used[s]) continue;
                        for (int j = head[s]; j >= 0; j = next[j])
                        {
                            if (i - j <= 3) continue; double dx = mx - X[j] - X[j + 1], dy = my - Y[j] - Y[j + 1], dz = mz - Z[j] - Z[j + 1]; if (dx * dx + dy * dy + dz * dz >= far) continue;
                            if (k + 2 > pairs.Length) Array.Resize(ref pairs, pairs.Length * 2); pairs[k++] = j; pairs[k++] = i;
                        }
                    }
                    int h = cx * 73856093 ^ cy * 19349663 ^ cz * 83492791, t = Slot(h); next[i] = -1; if (!used[t]) { used[t] = true; key[t] = h; head[t] = i; } else next[tail[t]] = i; tail[t] = i;
                }
            }
            np = k;
        }

        internal void Step(double dt, IWorld world)
        {
            Save(); Small = laden ? SubLaden : Sub; int n = N; double l = Link, h = dt / Small, ih = 1 / h, d = Thick; double px0 = 0, py0 = 0, pz0 = 0; MostStretch = 0;
            double[] X = this.X, Y = this.Y, Z = this.Z, Vx = this.Vx, Vy = this.Vy, Vz = this.Vz, Px = this.Px, Py = this.Py, Pz = this.Pz, W = this.W, m = this.m, down = this.down, bx = this.bx, by = this.by, bz = this.bz, A = this.A, O = this.O, r = this.r, nx = this.nx, ny = this.ny, nz = this.nz, lam = this.lam, sum = this.sum;
            Near(); double qn = 0.6125 * Cn * d * l, qt = 0.6125 * Ct * Math.PI * d * l, ks = Stiff / (l * l * l), fade = Math.Exp(-dt / Forget);
            for (int i = 0; i <= n; i++) world.Air(i, X[i], Y[i], Z[i], out Ux[i], out Uy[i], out Uz[i]);      // the air once per step is enough
            for (int i = 1; i < n; i++) K0[i] *= fade;
            for (int s = 0; s < Small; s++)
            {
                double f = (s + 1) / (double)Small; world.Eye(f, out double ex, out double ey, out double ez); Factor(h); world.Hands(this, h);
                for (int i = 0; i <= n; i++)
                {
                    int a = i > 0 ? i - 1 : 0, b = i < n ? i + 1 : n; double tx = X[b] - X[a], ty = Y[b] - Y[a], tz = Z[b] - Z[a], q = 1 / (Math.Sqrt(tx * tx + ty * ty + tz * tz) + 1e-9); tx *= q; ty *= q; tz *= q;
                    double ax = Ux[i] - Vx[i], ay = Uy[i] - Vy[i], az = Uz[i] - Vz[i], al = ax * tx + ay * ty + az * tz, cx = ax - al * tx, cy = ay - al * ty, cz = az - al * tz, half = i == 0 || i == n ? 0.5 : 1;
                    double kn = qn * half * Math.Sqrt(cx * cx + cy * cy + cz * cz), kt = qt * half * Math.Abs(al); kn /= 1 + h * kn / m[i]; kt = kt / (1 + h * kt / m[i]) * al;
                    bx[i] = m[i] * Vx[i] + h * (kn * cx + kt * tx); by[i] = m[i] * Vy[i] + h * (kn * cy + kt * ty - down[i]); bz[i] = m[i] * Vz[i] + h * (kn * cz + kt * tz);
                }
                for (int i = 1; i < n; i++)
                {
                    // Bending towards its remembered curve; which way it curves is free.
                    double a = X[i - 1] - 2 * X[i] + X[i + 1], b = Y[i - 1] - 2 * Y[i] + Y[i + 1], c = Z[i - 1] - 2 * Z[i] + Z[i + 1], q = h * ks * (1 - K0[i] * l * l / (Math.Sqrt(a * a + b * b + c * c) + 0.002)); a *= q; b *= q; c *= q;
                    bx[i - 1] -= a; by[i - 1] -= b; bz[i - 1] -= c; bx[i] += 2 * a; by[i] += 2 * b; bz[i] += 2 * c; bx[i + 1] -= a; by[i + 1] -= b; bz[i + 1] -= c;
                }
                Back(Vx, bx, (ex - X[0]) * ih); Back(Vy, by, (ey - Y[0]) * ih); Back(Vz, bz, (ez - Z[0]) * ih);
                for (int i = 0; i <= n; i++) { Px[i] = X[i]; Py[i] = Y[i]; Pz[i] = Z[i]; X[i] += h * Vx[i]; Y[i] += h * Vy[i]; Z[i] += h * Vz[i]; }
                W[0] = Pinned ? 0 : 1 / m[0]; if (Pinned) { X[0] = ex; Y[0] = ey; Z[0] = ez; }
                // All lengths together: one sweep down, one up. Where it touches the hull, lengths and touching are gone through again.
                double soft = l / EA * ih * ih; bool hit = false; r[n] = 0; Array.Clear(sum, 0, n + 1);
                for (int pass = 0; pass < (laden ? Again : hit ? 3 : 1); pass++)
                {
                    double gam = pass > 0 ? 0 : Zeta * ih;
                    for (int i = 0; i < n; i++)
                    {
                        double a = X[i + 1] - X[i], b = Y[i + 1] - Y[i], c = Z[i + 1] - Z[i], g = Math.Sqrt(a * a + b * b + c * c) + 1e-12; a /= g; b /= g; c /= g; nx[i] = a; ny[i] = b; nz[i] = c;
                        double dv = a * ((X[i + 1] - Px[i + 1]) - (X[i] - Px[i])) + b * ((Y[i + 1] - Py[i + 1]) - (Y[i] - Py[i])) + c * ((Z[i + 1] - Pz[i + 1]) - (Z[i] - Pz[i])); A[i] = (1 + gam) * (W[i] + W[i + 1]) + soft; r[i] = -(g - l) - gam * dv - soft * sum[i];
                    }
                    for (int i = 0; i < n - 1; i++) O[i] = -(1 + gam) * W[i + 1] * (nx[i] * nx[i + 1] + ny[i] * ny[i + 1] + nz[i] * nz[i + 1]);
                    for (int i = 1; i < n; i++) { double q = O[i - 1] / A[i - 1]; A[i] -= q * O[i - 1]; r[i] -= q * r[i - 1]; }
                    lam[n - 1] = r[n - 1] / A[n - 1]; for (int i = n - 2; i >= 0; i--) lam[i] = (r[i] - O[i] * lam[i + 1]) / A[i];
                    for (int i = 0; i < n; i++) { double g = lam[i], p = W[i] * g, q = W[i + 1] * g; sum[i] += g; X[i] -= p * nx[i]; Y[i] -= p * ny[i]; Z[i] -= p * nz[i]; X[i + 1] += q * nx[i]; Y[i + 1] += q * ny[i]; Z[i + 1] += q * nz[i]; }
                    if (Pinned) { double g = -lam[0] * ih * ih; px0 += g * nx[0]; py0 += g * ny[0]; pz0 += g * nz[0]; }
                    if (pass == 0) { SelfTouch(); Array.Clear(Touch, 0, n + 1); } if (world.Hull(this, f, h)) hit = true;
                    Meet(Floor, f * dt, h); if (Meet(Wall, f * dt, h)) hit = true;
                }
                for (int i = 0; i <= n; i++) { double a = (X[i] - Px[i]) * ih, b = (Y[i] - Py[i]) * ih, c = (Z[i] - Pz[i]) * ih, q = Math.Sqrt(a * a + b * b + c * c); if (q > Fastest) { q = Fastest / q; a *= q; b *= q; c *= q; } Vx[i] = a; Vy[i] = b; Vz[i] = c; }
            }
            px0 /= Small; py0 /= Small; pz0 /= Small; Tension = Math.Sqrt(px0 * px0 + py0 * py0 + pz0 * pz0);
            for (int i = 0; i < n; i++) { double a = X[i + 1] - X[i], b = Y[i + 1] - Y[i], c = Z[i + 1] - Z[i], g = Math.Sqrt(a * a + b * b + c * c) / l - 1; if (g > MostStretch && W[i] + W[i + 1] > 0) MostStretch = g; }
        }

        /// <summary>Out of the ground or wall, with grip. One that was already behind the face comes out slowly: the game's ground can turn up above a point, and throwing it up at once would fling the rope away.</summary>
        private bool Meet(Face c, double t, double h)
        {
            bool any = false;
            for (int i = Pinned ? 1 : 0; i <= N; i++)
            {
                if (!c.Has[i]) continue; double a = c.Nx[i], b = c.Ny[i], e = c.Nz[i], go = a * c.Mx[i] + b * c.My[i] + e * c.Mz[i], at = c.At[i] + Thick * 0.5, s = a * X[i] + b * Y[i] + e * Z[i] - at - go * t; if (s >= 0) continue; Touch[i] = any = true;
                double was = a * Px[i] + b * Py[i] + e * Pz[i] - at - go * (t - h), pen = Math.Min(-s, Math.Max(0, Math.Min(0, was + 0.01) - s)); X[i] += a * pen; Y[i] += b * pen; Z[i] += e * pen;
                double x = X[i] - Px[i] - c.Mx[i] * h, y = Y[i] - Py[i] - c.My[i] * h, z = Z[i] - Pz[i] - c.Mz[i] * h, q = a * x + b * y + e * z; x -= q * a; y -= q * b; z -= q * e; q = Math.Sqrt(x * x + y * y + z * z); if (q <= 1e-12) continue;
                q = Math.Min(1, Friction * (pen + G * h * h * 0.5 * Math.Max(b, 0)) / q); X[i] -= x * q; Y[i] -= y * q; Z[i] -= z * q;
            }
            return any;
        }

        /// <summary>Links pushed apart to one rope's thickness, with some grip.</summary>
        private void SelfTouch()
        {
            double[] x = X, y = Y, z = Z, px = Px, py = Py, pz = Pz, w = W; const double d = Thick, D2 = d * d; double least = 0.25 / (Weight * Link);      // right beside a point that is held there is no lever to turn the link with: without this its other end is flung away
            for (int k = 0; k < np; k += 2)
            {
                int i = pairs[k], j = pairs[k + 1], i1 = i + 1, j1 = j + 1; double ax = x[i1] - x[i], ay = y[i1] - y[i], az = z[i1] - z[i], bx = x[j1] - x[j], by = y[j1] - y[j], bz = z[j1] - z[j], cx = x[i] - x[j], cy = y[i] - y[j], cz = z[i] - z[j];
                double a = ax * ax + ay * ay + az * az, e = bx * bx + by * by + bz * bz, b = ax * bx + ay * by + az * bz, c = ax * cx + ay * cy + az * cz, f = bx * cx + by * cy + bz * cz, q = a * e - b * b, s = q > 1e-9 * a * e ? (b * f - c * e) / q : 0.5; s = s < 0 ? 0 : s > 1 ? 1 : s;
                double t = (b * s + f) / e; if (t < 0) { t = 0; s = -c / a; } else if (t > 1) { t = 1; s = (b - c) / a; } s = s < 0 ? 0 : s > 1 ? 1 : s;
                double gx = cx + ax * s - bx * t, gy = cy + ay * s - by * t, gz = cz + az * s - bz * t, g2 = gx * gx + gy * gy + gz * gz; if (g2 >= D2 || g2 < 1e-12) continue;
                double u = 1 - s, v = 1 - t, g = Math.Sqrt(g2), w0 = u * u * w[i] + s * s * w[i1] + v * v * w[j] + t * t * w[j1]; if (w0 <= 0) continue; w0 = Math.Max(w0, least); double pen = Math.Min(d - g, 0.004); gx /= g; gy /= g; gz /= g;
                // Grip: takes away what they slid along each other in this small step.
                double rx = (x[i] - px[i]) * u + (x[i1] - px[i1]) * s - (x[j] - px[j]) * v - (x[j1] - px[j1]) * t, ry = (y[i] - py[i]) * u + (y[i1] - py[i1]) * s - (y[j] - py[j]) * v - (y[j1] - py[j1]) * t, rz = (z[i] - pz[i]) * u + (z[i1] - pz[i1]) * s - (z[j] - pz[j]) * v - (z[j1] - pz[j1]) * t;
                double rn = rx * gx + ry * gy + rz * gz; rx -= rn * gx; ry -= rn * gy; rz -= rn * gz; double rl = Math.Sqrt(rx * rx + ry * ry + rz * rz), fr = rl > 1e-12 ? Math.Min(1, RopeFriction * pen / rl) : 0; gx = (gx * pen - rx * fr) / w0; gy = (gy * pen - ry * fr) / w0; gz = (gz * pen - rz * fr) / w0;
                q = w[i] * u; x[i] += q * gx; y[i] += q * gy; z[i] += q * gz; q = w[i1] * s; x[i1] += q * gx; y[i1] += q * gy; z[i1] += q * gz; q = w[j] * v; x[j] -= q * gx; y[j] -= q * gy; z[j] -= q * gz; q = w[j1] * t; x[j1] -= q * gx; y[j1] -= q * gy; z[j1] -= q * gz;
            }
        }
    }
}
