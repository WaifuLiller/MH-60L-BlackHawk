using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// Finds a man's way over the ground to a goal, piece by piece ahead of him, with few questions to the world (each is a ray in the game): Rate a second and no more. Straight on where nothing is in the way. At an obstacle two feelers go round it, one each
    /// way, always along its edge; the first one that has a free piece towards the goal and is nearer to it than where the obstacle began has the way. Each obstacle so begins nearer than the one before, and there is no going round in circles. When the feelers
    /// meet, the goal is shut in, and the way leads to the nearest place either of them has seen. What is behind him or has a long bend is drawn straight while there is time. No engine calls, nothing made anew in Step.
    /// </summary>
    internal sealed class Trail
    {
        internal enum State { None, Seeking, Whole, Short }      // Whole: laid to the goal, or as near to it as asked; Short: it cannot be reached, laid to the nearest place
        internal const float Steep = 0.72f;                      // 36 degrees up or down: the steepest a man walks upright
        private const float Piece = 1.5f, Ahead = 26f, Rate = 17f, Purse = 6f, Upright = 0.80f, Wall = 0.45f;      // m; m; questions a second; at once; the ground's normal; m he keeps from what he goes round, over the width of a man
        private const int Most = 1024, Longest = 340;            // points of the way; of a feeler: 510 m
        private struct Spot { internal Vector3 At, Up; }
        private readonly Spot[] way = new Spot[Most]; private int first, count; private float length;      // a ring; length: from its first to its last point
        private readonly IRoperWorld world; private Vector3 goal, behind; private float near, purse; private Spot head;
        internal State Now { get; private set; }
        internal bool Ends => Now == State.Whole || Now == State.Short;      // its last point is where he stops
        internal float Length => length;
        internal Vector3 Goal => goal;
        internal Vector3 Finish => count > 0 ? Way(count - 1).At : goal;
        internal Trail(IRoperWorld world) { this.world = world; }

        private ref Spot Way(int i) => ref way[(first + i) & (Most - 1)];
        private static float Flat(Vector3 a, Vector3 b) { float x = a.x - b.x, z = a.z - b.z; return Mathf.Sqrt(x * x + z * z); }
        private static Vector3 Towards(Vector3 a, Vector3 b, out float far) { Vector3 d = new Vector3(b.x - a.x, 0f, b.z - a.z); far = d.magnitude; return far > 1e-4f ? d * (1f / far) : Turn.Z; }
        private static Vector3 Heading(float degrees) { float a = degrees * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)); }

        /// <summary>From here to there; near: so close to it will do.</summary>
        internal void To(Vector3 from, Vector3 up, Vector3 goal, float near)
        {
            this.goal = goal; this.near = near; first = count = 0; length = 0f; head = new Spot { At = from, Up = up }; behind = from; Now = State.Seeking; feels = false; hits = 0; cuts = false; straight = 0; gone = 0; led = -1; hitFar = gained = 1e9f; Add(head);
        }
        /// <summary>The way begins like this, whatever the world says: up to here it is known.</summary>
        internal void Lead(Vector3 by) { if (Now != State.Seeking || feels) return; by.y = head.At.y; head.At = by; Add(head); straight = led = gone + count - 1; }
        private int led = -1;      // the last point of that beginning, counted as straight is: he goes to each of them
        internal void Stop() { Now = State.None; count = 0; length = 0f; feels = cuts = false; }
        internal void Shift(Vector3 by)
        {
            goal += by; behind += by; head.At += by; hit.At += by; cut.At += by; for (int i = 0; i < count; i++) Way(i).At += by; if (feels) for (int s = 0; s < 2; s++) { at[s].At += by; for (int i = 0; i < n[s]; i++) walk[s][i].At += by; }
        }

        internal void Step(float dt)
        {
            if (Now == State.None) return; purse = Mathf.Min(Purse, purse + Rate * dt); while (purse >= 1f && Work()) { }
        }
        private bool Work()
        {
            if (Now == State.Seeking)
            {
                if (feels) { if (side < 0 && length < 4f && len[0] + len[1] > 30f) Choose(); if (side < 0 || length < 1.5f * Ahead) { Feel(); return true; } }
                else if (length < Ahead) { Straight(); return true; }
            }
            return Cut();
        }

        /// <summary>Whether a man can go this piece: not too steep, no ledge, nothing in the way.</summary>
        private bool Good(in Spot a, Vector3 d, float l, out Spot b)
        {
            b = default; purse--; if (!world.Ground(new Vector3(a.At.x + d.x * l, a.At.y + 1.3f, a.At.z + d.z * l), 2.7f, out b.At, out b.Up)) return false;
            float rise = b.At.y - a.At.y; if (Mathf.Abs(rise) > Mathf.Max(0.5f, Steep * l) || b.Up.y < Upright && b.Up.y < a.Up.y - 0.01f) return false;      // whoever stands on something too steep may leave it
            // Higher or lower than the ground's lie at both ends says: there is an edge between. Up to half a metre he steps.
            if (Mathf.Abs(rise - (Climb(a.Up, d) + Climb(b.Up, d)) * 0.5f * l) > 0.3f)
            {
                purse--; if (!world.Ground(new Vector3(a.At.x + d.x * l * 0.5f, a.At.y + 1.3f, a.At.z + d.z * l * 0.5f), 2.7f, out Vector3 m, out Vector3 up)) return false; float c = Climb(up, d);
                if (Mathf.Abs(m.y - a.At.y - (Climb(a.Up, d) + c) * 0.25f * l) > 0.5f || Mathf.Abs(b.At.y - m.y - (Climb(b.Up, d) + c) * 0.25f * l) > 0.5f) return false;
            }
            purse--; return world.Open(a.At, b.At);
        }
        internal static float Climb(Vector3 up, Vector3 d) => -(up.x * d.x + up.z * d.z) / Mathf.Max(0.3f, up.y);

        private void Add(in Spot s) { if (count == Most) return; if (count > 0) length += Flat(Way(count - 1).At, s.At); count++; Way(count - 1) = s; }
        private void Shorten(int to) { while (count > to && count > 0) { if (count > 1) length -= Flat(Way(count - 1).At, Way(count - 2).At); count--; } if (count < 2) length = 0f; }

        private void Straight()
        {
            Vector3 d = Towards(head.At, goal, out float far); if (far < 0.05f) { Now = State.Whole; return; } float l = Mathf.Min(Piece, far);
            if (Good(head, d, l, out Spot b)) { head = b; Add(b); if (far <= Piece) Now = State.Whole; return; }
            if (far <= near) { Now = State.Whole; return; }
            // Round it, from here.
            // On a long way there may be any number of houses; only so many without getting nearer.
            if (far < gained - 25f) { gained = far; hits = 0; }
            hit = head; hitFar = far; feels = true; side = -1; turn = 0; bestSide = -1; best = far; hits++; reach = Wet() ? Mathf.Min(40f, far) : Mathf.Min(Longest * Piece, 5f * far + 70f); float a = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; for (int s = 0; s < 2; s++) { at[s] = head; n[s] = 0; dir[s] = a; tries[s] = 4; len[s] = 0f; shut[s] = false; }
        }

        /// <summary>The goal lies in water: there is no use in going all round it.</summary>
        private bool Wet() { purse--; if (!world.Ground(goal + Turn.Y * 30f, 80f, out Vector3 g, out _)) return false; purse--; return !world.Open(g + Turn.Y * 0.3f, g); }

        // --- the feelers: 0 keeps the obstacle on its left, 1 on its right
        private readonly Spot[][] walk = { new Spot[Longest], new Spot[Longest] }; private readonly Spot[] at = new Spot[2]; private readonly int[] n = new int[2], tries = new int[2]; private readonly float[] dir = new float[2], len = new float[2], began = new float[2]; private readonly bool[] shut = new bool[2];
        private Spot hit; private float hitFar, gained, best, reach; private bool feels; private int side, turn, bestSide, bestAt, hits;      // side: the one he already follows, for he has come to the obstacle; the other one then waits
        private void Feel()
        {
            int s = side >= 0 && !shut[side] ? side : shut[turn] ? 1 - turn : turn; turn = 1 - s; if (shut[0] && shut[1] || hits > 80) { End(); return; }
            float e = s == 0 ? 1f : -1f; Vector3 to = Towards(at[s].At, goal, out float far);
            if (tries[s] == 0) { tries[s] = 1; if (far < hitFar - 1f && Good(at[s], to, Mathf.Min(Piece, far), out Spot free)) { Leave(s, free); return; } if (purse < 1f) { turn = s; return; } }
            // First back towards the obstacle, then away from it until there is room.
            float a = dir[s] + e * (30f * tries[s] - 90f); if (++tries[s] > 11) { shut[s] = true; return; } if (!Good(at[s], Heading(a), Piece, out Spot b)) { turn = s; return; }
            if (n[s] == 0) began[s] = a; at[s] = b; dir[s] = a; tries[s] = 0; len[s] += Piece; Spot p = b; p.At += Heading(a + e * 90f) * Wall; purse--; if (!world.Open(b.At, p.At)) p = b; walk[s][n[s]++] = p; if (side == s) Add(p);
            far = Flat(p.At, goal); if (far < best) { best = far; bestSide = s; bestAt = n[s] - 1; } if (len[s] >= reach || n[s] == Longest) shut[s] = true;
            if (Meets(s)) End();
        }
        /// <summary>It has come upon the way of the other one, against its direction, or once round to where it began.</summary>
        private bool Meets(int s)
        {
            Vector3 p = walk[s][n[s] - 1].At, d = Heading(dir[s]); int o = 1 - s; if (n[s] < 4) return false; if (len[s] > 8f && Flat(at[s].At, hit.At) < 1.4f && Mathf.Abs(Mathf.DeltaAngle(dir[s], began[s])) < 75f) return true;
            for (int i = 2; i < n[o]; i++) { Vector3 q = walk[o][i].At; if (Flat(p, q) < 1.3f && Mathf.Abs(p.y - q.y) < 1.5f && Vector3.Dot(Towards(walk[o][i - 1].At, q, out _), d) < -0.3f) return true; } return false;
        }
        /// <summary>He is at the obstacle and they are still at it: he follows the better one.</summary>
        private void Choose()
        {
            float least = 1e9f; int s = -1; for (int i = 0; i < 2; i++) { float c = len[i] + Flat(at[i].At, goal); if (!shut[i] && n[i] > 1 && c < least) { least = c; s = i; } } if (s < 0) return; side = s; for (int i = 0; i < n[s]; i++) Add(walk[s][i]);
        }
        private void Leave(int s, in Spot free) { Route(s, n[s] - 1); feels = false; head = free; Add(free); }
        private void End()
        {
            Route(bestSide, bestAt); feels = false; Now = best <= near ? State.Whole : State.Short;
        }
        /// <summary>The way from where he is now to this point of this feeler; side -1: to where the obstacle began.</summary>
        private void Route(int s, int i)
        {
            cuts = false; straight = 0; int own = side < 0 ? 0 : n[side];
            if (count > own) { Shorten(count - own); if (s >= 0) for (int k = 0; k <= i; k++) Add(walk[s][k]); return; }
            // He is already on his way round. m: the point he goes to next.
            int m = own - count; if (s == side && i >= m - 1) { Shorten(Mathf.Max(1, i - m + 1)); return; }
            first = count = 0; length = 0f; for (int k = m - 1; k >= (s == side ? i : 0); k--) Add(walk[side][k]); if (s == side) return; Add(hit); if (s >= 0) for (int k = 0; k <= i; k++) Add(walk[s][k]);
        }

        // --- drawing it straight
        private bool cuts; private int cutA, cutB, straight, gone; private Spot cut; private Vector3 cutTo; private float cutFar;      // points counted from the start of the way (gone: those behind him); straight: up to here nothing is to be gained
        private readonly Spot[] line = new Spot[40]; private int lines;
        private bool Cut()
        {
            if (cuts && cutA < gone) cuts = false;
            if (!cuts)
            {
                cutA = Mathf.Max(gone + 1, straight); int most = Mathf.Min(gone + count - 1, cutA + 24); cutB = most; if (cutB - cutA < 2) return false; float along = 0f; for (int i = cutA; i < cutB; i++) along += Flat(Way(i - gone).At, Way(i + 1 - gone).At);
                if (along - Flat(Way(cutA - gone).At, Way(cutB - gone).At) < 0.25f) { if (cutB - cutA < 24) return false; straight = cutB - 2; return true; } Aim();
            }
            float l = Mathf.Min(Piece, cutFar);
            if (Good(cut, cutTo, l, out Spot b) && Broad(b.At) && lines < line.Length && (cutFar > Piece || Mathf.Abs(b.At.y - Way(cutB - gone).At.y) < 0.4f))
            {
                cut = b; cutFar -= l; if (cutFar > 0.05f) { line[lines++] = b; return true; }
                int a = cutA - gone + 1, old = cutB - gone - a, less = old - lines; if (less >= 0) { for (int i = 0; i < lines; i++) Way(a + i) = line[i]; for (int i = a + lines; i + less < count; i++) Way(i) = Way(i + less); count -= less; length = 0f; for (int i = 1; i < count; i++) length += Flat(Way(i - 1).At, Way(i).At); }
                straight = cutA + lines + 1; cuts = false; return true;
            }
            cutB = cutA + (int)((cutB - cutA) * 0.65f); if (cutB - cutA < 2) { straight = cutA + 1; cuts = false; } else Aim(); return true;
        }
        /// <summary>Room to both sides, so that he does not brush past the corner he now cuts.</summary>
        private bool Broad(Vector3 p) { Vector3 s = new Vector3(cutTo.z, 0f, -cutTo.x) * 0.4f; purse--; return world.Open(p + s, p - s); }
        private void Aim() { cuts = true; cut = Way(cutA - gone); cutTo = Towards(cut.At, Way(cutB - gone).At, out cutFar); lines = 0; }

        /// <summary>The point of the way this far before him, and how much of it is left. Points he has passed are dropped.</summary>
        internal Vector3 Next(Vector3 from, float look, out float left)
        {
            if (count == 0) { left = 0f; return goal; }
            while (count > 1 && (Flat(from, Way(0).At) < look || gone > led && Vector3.Dot(Way(0).At - from, Way(1).At - Way(0).At) < 0f && Flat(from, Way(1).At) < Flat(Way(0).At, Way(1).At) + look)) { behind = Way(0).At; length -= Flat(behind, Way(1).At); first = (first + 1) & (Most - 1); count--; gone++; }
            Vector3 to = Way(0).At, d = to - behind; left = Flat(from, to) + (count > 1 ? length : 0f); d.y = 0f; float f = Flat(from, to); if (f <= look) return to;
            // Between the last point and this one, as far off as he looks: so it moves on without a jump.
            Vector3 c = behind - from; c.y = 0f; float aa = Vector3.Dot(d, d), bb = Vector3.Dot(c, d), cc = Vector3.Dot(c, c) - look * look, q = bb * bb - aa * cc; if (aa < 1e-4f || q < 0f || cc > 0f) return to; return behind + (to - behind) * Mathf.Max(0f, Mathf.Min(1f, (-bb + Mathf.Sqrt(q)) / aa));
        }
    }
}
