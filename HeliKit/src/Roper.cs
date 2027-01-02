using UnityEngine;

namespace HeliKit
{
    /// <summary>What a man on the rope needs to know of the world around him; world places, metres.</summary>
    internal interface IRoperWorld
    {
        /// <summary>The point s metres down the rope from its eye, as drawn.</summary>
        Vector3 Rope(float s);
        /// <summary>From the eye to where the rope first lies on the ground, or its whole length when it hangs free.</summary>
        float RopeFree { get; }
        bool Ground(Vector3 from, float down, out Vector3 at, out Vector3 normal);
        /// <summary>Whether a man can run from one place on the ground to another: nothing in his way, no water.</summary>
        bool Open(Vector3 from, Vector3 to);
        /// <summary>The model frame in the world now.</summary>
        void Place(out Vector3 at, out Quaternion turn);
        /// <summary>Slow and level enough for a new man to go, or for one on the rope to go on.</summary>
        bool Steady { get; }
        /// <summary>For a man out of the cabin: how many of his side who go before him are neither off the sill nor about to be (Leaves); 0: the door is his.</summary>
        int Ahead { get; }
    }

    /// <summary>
    /// One soldier from the door sill down the rope to his place on the ground. Every picture he works out a few numbers of posture (Stance), mostly pulled softly towards what the phase asks for, so that nothing jumps when a phase ends;
    /// hands, boots and the bones between come last, from the rope and the ground as they are now. Numbers after the photos and videos in fastrope\research2. No engine calls, nothing made anew in Step.
    /// </summary>
    internal sealed partial class Roper
    {
        internal enum Phase { Seated, Rise, File, Door, Reach, Swing, Slide, Land, Clear, Guard, Move, Fall, Lying }
        internal const float Man = 90f;
        private const float G = 9.81f, Swinging = 0.5f, LandSpeed = 2f, Under = 0.63f;      // m/s2; s; m/s; m the ankles are under the hips when he touches down

        internal Phase Now { get; private set; }
        internal float Hands { get; private set; }          // s of the upper hand on the rope, from Swing to Land
        internal float Load { get; private set; }           // kg on the rope
        internal float Weight { get; private set; }         // the share of g he pulls with
        internal bool OnRope { get; private set; }
        internal bool Clear { get; private set; }           // true .5 s after he has let go
        internal const int Riders = 3;      // men on one rope at once, as the army's training has it
        private const float Little = 2.2f;      // m under the boots of a man at the top: from lower than this there is no room for him over one who still stands under the rope; more while the helicopter comes down with them
        private bool Close => Now == Phase.Slide && planned && rem + Hands - s0 < Little + 2.4f * sinks;
        private const float Spacing = 1.95f, Parts = 1.6f;      // m from hands to hands on the rope: the boots of the upper man hang 1.65 m under his hands, the helmet of the lower one is .1 m over his; s from step to step off the sill until the one before is so far down that this one's boots come to the rope over his helmet
        /// <summary>The next man may reach for the rope: when he has it in his hands this one will be far enough down. Several are on it at once, so what counts is the way between them, not whether he is down. Ask it of all who went before him, in their order: so he learns of them.</summary>
        internal bool Lets(Roper next)
        {
            if (next.prior == null || next.prior.nth < nth) next.prior = this; if (Clear || Now > Phase.Slide) return true; if (Now < Phase.Swing || Close) return false;
            float takes = next.reaching + next.Waits; return next.nth - nth >= Riders ? planned && rem < speed * takes : since * tempo + takes * next.tempo >= Parts + 1.6f * next.second;
        }
        /// <summary>He is about to leave the sill: the next one comes into the door on the other side of the rope.</summary>
        internal bool Leaves => Now > Phase.Reach || Now == Phase.Reach && !drops && t > (exits ? Early1 : reaching - Early);
        private float Early => Inside ? 0.8f : 0.5f;      // s before he swings; the first of the cabin comes in close by the head of the last one on the sill
        /// <summary>There is room on the rope under him.</summary>
        private bool Room() { int on = 0; for (Roper m = prior; m != null; m = m.prior) if (m.Now == Phase.Swing || m.Now == Phase.Slide) { on++; if (m.Hands < s0 + 1.3f || m.Close) return false; } return on < Riders; }
        /// <summary>How fast he may slide for those under him: as fast as the next one below when that one is near, and not into a man who still stands or lies under the rope. Who is about to run off is reckoned with as gone in that time.</summary>
        private float Behind(float want)
        {
            for (Roper m = prior; m != null; m = m.prior)
            {
                if (m.Now == Phase.Slide || m.Now == Phase.Swing) { float d = m.Hands - Hands - Spacing - 0.8f * sinks; want = Mathf.Min(want, d <= 0f ? m.speed * 0.8f : Mathf.Sqrt(m.speed * m.speed + 7f * d)); continue; }
                Vector3 a = m.Bones[0].At - Rope(Hands); a.y = 0f; float far = a.magnitude, off = m.Now == Phase.Land ? m.lets + 0.06f - m.t + Away : m.Now == Phase.Clear ? Mathf.Max(0.02f, Away - m.t) : 9f; if (far > (off > 1f ? 0.65f : 1.15f)) continue;
                bool stays = off > 1f; if (stays && speed < 0.15f && since > 1f) hung_ += dt;      // whoever lies or stands there for good: a moment's look, then down beside him slowly, for he cannot hang there for ever
                float high = rem - (m.Now == Phase.Lying ? 0.5f : 1.62f) + (stays ? 0.7f * Mathf.Max(0f, hung_ - 1.5f) : 0f); want = Mathf.Min(want, high <= 0f ? 0f : Mathf.Max(high / off, Mathf.Sqrt(7f * high)) - sinks);
            }
            return want;
        }
        private const float Away = .45f;      // s from setting off until he is out from under the rope
        private float hung_;      // s he has hung over one who does not go away
        private float sinks;      // m/s the helicopter comes down, and the rope with it
        private bool followed;      // the next one is on the rope over him: he makes room at once
        private readonly int nth; private Roper prior;      // the one before him on his rope, and so on to the first
        /// <summary>How much too near that place is to one where a man of his rope kneels, m: the helicopter drifts and turns while they come down, and the places with it; or his way there to one who kneels or lies beside it.</summary>
        private float Crowded(Vector3 from, Vector3 place)
        {
            float near = 0f; Vector3 way = place - from; way.y = 0f; float all = Mathf.Max(0.01f, Vector3.Dot(way, way));
            for (Roper m = prior; m != null; m = m.prior) { Vector3 d = (m.Now >= Phase.Fall ? m.hip : m.goal) - from; d.y = 0f; near = Mathf.Max(near, Mathf.Max(2.5f - (way - d).magnitude, 0.95f - (way * Mathf.Max(0f, Mathf.Min(1f, Vector3.Dot(d, way) / all)) - d).magnitude)); } return near;
        }
        internal Vector3 Boots { get; private set; }        // where his boots hold the rope, and s there; 0 = they do not
        internal float BootsAt { get; private set; }
        internal bool Fisted { get; private set; }          // standing he also takes it along with his fists: Fist is where the upper one has it
        internal Vector3 Fist => fist;
        internal float Drawn { get; private set; }          // 1: it runs straight from under his fists to his boots, for they stand on it
        internal float Taut { get; private set; }           // 1: it runs straight from his fists to where his boots or knees have it
        internal readonly Pose.Joint[] Bones = new Pose.Joint[Figure.Bones];

        private readonly IRoperWorld world; private readonly int side, near, far; private readonly bool bagged; private readonly float way, scoot; private float reaching;      // way: 1 he goes round the rope behind it and looks ahead, -1 before it and looks back
        private readonly Stance sat = new Stance(), seat = new Stance(), pose = new Stance(), other = new Stance(), was = new Stance(); private readonly Habit habit; private readonly float[] keep = new float[5];
        private readonly Run run = new Run(); 
        // What makes him differ from the others, drawn once: s he sits on after the order; how long his moves in the door take, 1 the usual; degrees round the rope at the top and at the end; legs drawn up, knees apart; boots crossed, 1 or 0; s the slide takes, 1 the usual; m his fists sit higher, are apart; s his second hand, his boots come later; m he brakes over; when he lets go; ...
        private float lets; private readonly float wait, tempo, a1, a2, tuck, spread, cross, quick, high, apart, second, grab, settles, brakes, stoops, away, arms, deep, rhythm, twists, nod, looks, lifts, seed;
        private Vector3 at, ahead, outward; private Quaternion turn; private float home, dt;              // the helicopter now; home: the heading straight out of his door

        private float t, age, sense = 1f, stir, since, s0, speed, pull, full, round, roundV, lean = 3f, leanV, curl = 6f, curlV, back, backV, down, downV, rem, letGo; private float belt; private bool planned, drops;
        private Vector3 up = Turn.Y, upV, hip, hipV; private float head, headV, aside, asideV, strideV; private readonly float[] grip = new float[2];
        // on the ground
        private readonly Vector3[] ball = new Vector3[2], to = new Vector3[2]; private readonly Quaternion[] flat = { Turn.None, Turn.None }, flatTo = { Turn.None, Turn.None }; private readonly float[] heel = new float[2], heelV = new float[2]; private readonly bool[] planted = new bool[2];
        private readonly Vector3[] fists = new Vector3[2], aim = new Vector3[3], kept = new Vector3[3]; private Vector3 goal, going, fist, fistV, before; private float stood, far1, free, height, heightV, ground, bearing, stride, twist, twistV, nods; private Vector3 slope = Turn.Y;

        /// <summary>seat: L1 L2 LM R1 R2 RM, three a side LA LB LC RA RB RC (from the rear; on the rope B, A, C), in the cabin CR1 to CF4; side: 1 right, -1 left; order: 0 the first on his rope. Who goes which way on the ground comes from the seat: the one behind the rope runs aft, the one before it ahead. seed: his own number, all that is by chance about him comes from it; the even ones are quick, the odd ones take their time, so give the two at opposite doors one of each and they never move in step. team: how many men of the door go before those of the cabin.</summary>
        internal Roper(string seat, int side, int order, int seed, IRoperWorld world, int team = 0)
        {
            this.world = world; this.side = side; nth = order; bool inside = seat[0] == 'C'; Pose.Joint[] b = Figure.Seats[seat]; sat.Take(b); var got = new Pose.Joint[Figure.Bones]; sat.Bones(got, null, keep); habit = new Habit(b, got);
            // Those who sit behind the rope swing out behind it and look ahead, as on the photos; those before it keep clear of the bag and of the first man's place by going the other way round.
            float eye = -0.040f - 0.085f * side; way = Aft(seat, side) ? 1f : -1f; near = side * way > 0f ? 1 : 0; far = 1 - near; float want = eye - way * 0.19f; bagged = inside ? way > 0f : seat[1] == '1' || seat[1] == 'A'; if (!inside && Mathf.Abs(want - b[0].At.z) > 0.08f && Mathf.Abs(b[0].At.z - eye) > 0.1f) scoot = want - b[0].At.z;
            if (seat == "LB") bow = new Vector3(-0.04f, 0.02f, 0f);
            if (seat == "R1" || seat == "RA" || inside && side > 0 && seat[1] == 'R') { lapAt = new Vector3(0.197f, 0.257f, 0.275f); lapTurn = Down(-13f, 40f, 12f); } else if (seat == "LA") { lapAt = new Vector3(0.245f, 0.263f, 0.235f); lapTurn = Down(9f, 34f, 17f); } else if (seat == "LB") { lapAt = new Vector3(0.240f, 0.262f, 0.267f); lapTurn = Down(-12f, 50f, 10f); } else if (seat == "RB") { lapAt = new Vector3(0.242f, 0.225f, 0.254f); lapTurn = Down(4f, 41f, 15f); } else if (seat == "LC") lapTurn = Down(-25f, 45f, 10f); else if (seat == "L1") lapTurn = Down(10f, 50f, 60f); else if (seat == "RM") lapTurn = Down(5f, 45f, 40f);
            gives0 = seat == "LA" ? side * 24f : 0f; reaching = inside ? Cabin.Reaching : 0.6f + 0.9f * Mathf.Abs(scoot) + First; back = 0.22f; down = 0.88f;
            uint r = (uint)seed * 2654435761u ^ 0x9E3779B9u; float U() { r ^= r << 13; r ^= r >> 17; r ^= r << 5; return (r >> 8) / 16777216f; } float Most(float x, float m) => Mathf.Max(-m, Mathf.Min(m, x)); float Bell() => Most((U() + U() + U() - 1.5f) * 0.85f, 1f); if (r == 0u) r = 1u; U(); U();
            // Whoever is quick is so from the order to the kneel: so the two apart at the start only draw further apart.
            bool slow = (seed & 1) != 0; float q = 0.2f + 0.8f * Mathf.Abs(Bell()); if (slow) q = -q; this.seed = 40f + 160f * U();
            wait = slow ? 0.24f + 0.10f * U() : 0.04f * U(); tempo = 1f + Most(-0.11f * q + 0.04f * Bell(), 0.15f); quick = 1f + Most(-0.08f * q + 0.03f * Bell(), 0.10f); lets = Mathf.Max(0.55f, 0.61f - 0.06f * q + 0.03f * Bell()); late = 0.03f + Most(-0.06f * q + 0.04f * Bell(), 0.09f); fast = 1f + 0.03f * q + 0.01f * Bell(); brisk = 1f + 0.02f * Bell();
            a1 = 118f + 10f * Bell(); a2 = 78f + 18f * Bell(); tuck = 0.5f + 0.5f * Bell(); spread = 0.5f + 0.5f * Bell(); cross = U() < 0.35f ? 1f : 0f; high = 0.03f * Bell(); apart = 0.135f + 0.015f * Bell(); second = 0.07f * Bell(); grab = Bell(); settles = 1f + 0.25f * Bell(); brakes = 2f + 0.35f * Bell();
            stoops = 3f * Bell(); away = 0.015f * Bell(); arms = 0.015f * Bell(); deep = Bell(); rhythm = 1f + 0.25f * Bell(); twists = 7f + 3f * Bell(); nod = 7f * Bell(); looks = 9f * Bell(); lifts = U() < 0.6f ? 0.9f + 1.0f * U() : 99f;
            fan = way > 0f ? 28f + 6f * Bell() : 38f + 7f * Bell(); hG0 = 8f * Bell(); far0 = 10.1f + 0.2f * Bell(); leans = 2f * Bell(); U(); reaches = U() < 0.6f ? 0.70f + 0.30f * U() : 0.10f + 0.30f * U();
            float mine = this.seed * 7.13f; kneel = Kneel.For(mine - Mathf.Floor(mine)); mine *= 5.7f; own = 2f * (mine - Mathf.Floor(mine)) - 1f;
            // Three in a door: the middle one is the second forward man on the right, the second aft man on the left. The squad's men come after whoever sat on their sill.
            if (!inside) { if (seat[1] == 'A' || seat[1] == 'C') Rows(seat[1] == 'C' == side > 0 ? 1 : 0); else if (seat[1] == 'B') Rows(0); return; } cabin = new Cabin(seat, side, order - team, way, tempo, seed, sat) { LapAt = lapAt, LapTurn = lapTurn }; Rows((team == 3 ? side * way < 0f ? 2 : 1 : team == 2 || team == 1 && way > 0f ? 1 : 0) + cabin.Rank / 2);
        }
        private float Waits => prior != null ? 0.3f * wait : wait;      // the next in a row has been waiting for his turn
        private readonly Cabin cabin;
        /// <summary>He comes to the rope from behind it.</summary>
        internal static bool Aft(string seat, int side) => Figure.Seats[seat][0].At.z < 0.060f - 0.085f * side;
        /// <summary>Up to ten men come down one rope: each gets a place of his own on the ground, the first ones furthest out, so that nobody runs through one who kneels.</summary>
        private static readonly float[] outs = { 10.1f, 9.7f, 9.0f, 7.4f, 6.4f, 5.0f }, rears = { 28f, 44f, 12f, 35f, 19f, 48f }, fronts = { 38f, 56f, 20f, 47f, 29f, 62f };
        private bool rowed;
        private void Rows(int k) { rowed = true; far0 += outs[k] - 10.1f; fan = fan * 0.4f + 0.6f * (way > 0f ? 28f : 38f) + (way > 0f ? rears[k] - 28f : fronts[k] - 38f); }
        private float fan, far0; private readonly float hG0, fast, brisk, leans, late; private readonly Kneel kneel; private readonly float own; private bool aims => kneel.Aims; private Vector3 shift, shiftV; private readonly float reaches;      // reaches: 1 he sits with his legs stretched out ahead on the rope, 0 they hang down along it; late: s his hands come to the rifle later; kneel, own: his way to be on the knee, and what is his own in it, -1 to 1; shift: his hips away from where the steps leave them

        /// <summary>He has a seat in the cabin, not on the sill: first Up, and Go only once he is AtDoor.</summary>
        internal bool Inside => cabin != null;
        /// <summary>He crouches in the door, ready to take the rope.</summary>
        internal bool AtDoor => cabin != null && Now == Phase.Door && cabin.Wanted && cabin.Settled && world.Ahead == 0;
        /// <summary>Exactly the seated man, without any order: the still one may take his place.</summary>
        internal bool Home => cabin != null && Now == Phase.Seated && cabin.Home;
        /// <summary>Stop: he stays where he is and holds on, until it is false again.</summary>
        internal bool Hold { get => cabin != null && cabin.Hangs; set { if (cabin != null) cabin.Hangs = value; } }
        /// <summary>For the test's pictures: the cabin's part of him.</summary>
        internal Cabin Within => cabin; internal float Rolls(int q) => cabin.Rolled(q, pose);
        /// <summary>Belt off, up and into the queue for his door (world.Ahead says how far he may move up).</summary>
        internal void Up() { if (cabin == null || Now > Phase.Reach) return; cabin.Up(); }
        /// <summary>From wherever he is in the cabin back to his seat; ends Seated. After it Up may come again at any time.</summary>
        internal void SitBack() { if (cabin == null || Now > Phase.Reach) return; cabin.Back(); if (Now == Phase.Reach) drops = true; }

        /// <summary>The order. Below 0 s he has it but has not stirred yet; called back then, he is simply seated.</summary>
        internal void Go() { if (cabin != null) { if (Now == Phase.Reach) { if (cabin.Wanted) drops = false; return; } if (!AtDoor) return; cabin.Start(); Now = Phase.Reach; t = -Waits / tempo; sense = 1f; drops = false; return; } if (Now == Phase.Seated) { Now = Phase.Reach; t = -Waits / tempo; sense = 1f; } if (Now == Phase.Reach) drops = false; }

        /// <summary>The rope was let go or the helicopter is lost: whoever hangs on it falls, whoever only reaches for it sits back.</summary>
        internal void Drop()
        {
            if (Now == Phase.Reach) { drops = true; return; } if (exits) return;      // out on foot there is nothing to fall from
            if (Now == Phase.Land) { letGo = Mathf.Min(letGo, t); return; }
            if (Now != Phase.Swing && Now != Phase.Slide) return;
            was.Copy(pose); for (int q = 0; q < 2; q++) { was.Hand[q] -= pose.Hip; was.Foot[q] -= pose.Hip; } was.Hip = Turn.O; hip = pose.Hip; Now = Phase.Fall; t = 0f; OnRope = false; Load = Weight = BootsAt = 0f;
            // Several fall together: each gets clear of the rope to his own side, that they do not come down on one another.
            int under = 0; for (Roper m = prior; m != null; m = m.prior) if (m.Now >= Phase.Fall) under++; if ((under > 0 || followed) && world.Ground(hip, 60f, out Vector3 g, out _)) hipV += Pose.Unit(under < 2 ? ahead * -way + outward * 0.2f : outward - ahead * (0.2f * way)) * (1.6f / Mathf.Max(0.55f, Mathf.Sqrt(2f * Mathf.Max(0f, hip.y - g.y - 0.3f) / G)));
        }

        /// <summary>The game moved its world.</summary>
        internal void Shift(Vector3 by)
        {
            for (int i = 0; i < Bones.Length; i++) Bones[i].At += by; for (int q = 0; q < 2; q++) { ball[q] += by; to[q] += by; pose.Hand[q] += by; pose.Foot[q] += by; }
            pose.Hip += by; hip += by; run.Shift(by); goal += by; fist += by; fists[0] += by; fists[1] += by; Boots += by; at += by; height += by.y; ground += by.y; Shifts(by); ExitShifts(by);
        }

        /// <summary>Once a picture, after the rope's points are known.</summary>
        internal void Step(float dt)
        {
            // A long picture in short parts, so that he comes down on the ground and not half a metre under it.
            int parts = Mathf.Max(1, (int)(dt * 25f + 0.99f)); for (int i = 0; i < parts; i++) Part(dt / parts); pose.Bones(Bones, habit, keep);
        }
        /// <summary>He kneels with nothing to do and has settled: only his breath and his glances move him.</summary>
        internal bool Idle => Now == Phase.Guard && Goes != Going.Moving && !called && !Fisted && t > 6f && tucks >= 1f;
        /// <summary>He was not worked out for so long, Idle all the time: his clocks go on, and the last second is made up for, so that he is where he would be.</summary>
        internal void Missed(float s, float dt) { float over = Mathf.Max(0f, s - 0.8f); age += over; t += over; s -= over; int n = Mathf.Max(1, (int)(s * 5f + 0.99f)); for (int i = 0; i < n; i++) Part(s / n); Step(dt); }      // in few parts, for a whole crowd may come into view at once
        private void Part(float dt)
        {
            Vector3 was_ = at; bool first = age == 0f; this.dt = dt; age += dt; sense = Now == Phase.Reach ? Mathf.Max(-1f, Mathf.Min(1f, sense + (drops ? -dt : dt) / 0.1f)) : 1f; t += (Now == Phase.Reach || Now == Phase.Swing ? dt / tempo : dt) * sense; world.Place(out at, out turn); if (dt > 0f) sinks += ((first ? 0f : Mathf.Max(0f, Mathf.Min(3f, (was_.y - at.y) / dt))) - sinks) * (1f - Mathf.Exp(-dt / 0.15f)); outward = turn * new Vector3(side, 0f, 0f); outward.y = 0f; outward = Pose.Unit(outward); ahead = new Vector3(-outward.z * side, 0f, outward.x * side); home = Mathf.Atan2(outward.x, outward.z) * Mathf.Rad2Deg;
            if (Now == Phase.Reach && t < 0f && drops) { Now = cabin != null ? Phase.Door : Phase.Seated; t = age; drops = exits = false; }
            if (Now == Phase.Reach && t >= reaching && !exits) { if (world.Steady && !drops && Room()) { Now = Phase.Swing; t -= reaching; since = 0f; OnRope = true; if (prior != null) prior.followed = true; } else t = reaching; }
            if (Now == Phase.Swing && t >= Swinging && !exits) { Now = Phase.Slide; t -= Swinging; }
            Vector3 before = pose.Hip;
            switch (Now)
            {
                case Phase.Seated when cabin != null: case Phase.Rise: case Phase.File: case Phase.Door: Inboard(); break;
                case Phase.Seated: Sit(0f); pose.Copy(seat); Keep(1f, 1f, 1f, 1f); break;
                case Phase.Reach when exits: case Phase.Swing when exits: Out(); break;
                case Phase.Reach: Reach(); break;
                case Phase.Swing: case Phase.Slide: Hang(); break;
                case Phase.Fall: Fall(); break;
                case Phase.Lying: Lie(); break;
            }
            if (Now == Phase.Guard || Now == Phase.Move) Order();
            if (moved) { Go_(); if (exits) Runs_(); } else if (Now == Phase.Land || Now == Phase.Clear || Now == Phase.Guard) Stand();
            else if (dt > 0f && Now != Phase.Fall && Now != Phase.Lying) { hipV = (pose.Hip - before) * (1f / dt); hip = pose.Hip; }
        }

        private void Inboard()
        {
            int ahead = world.Ahead; cabin.Step(dt, turn, ahead, world.Steady); cabin.Show(at, turn, seat); pose.Copy(seat); for (int i = 0; i < 5; i++) keep[i] = cabin.Keep[i];
            Now = !cabin.Open ? Phase.Seated : !cabin.Risen ? Phase.Rise : ahead == 0 && cabin.Near ? Phase.Door : Phase.File;
        }

        private void Keep(float trunk, float hands, float armNear, float legs) { if (cabin != null) { keep[0] = keep[1] = keep[2] = keep[3] = keep[4] = 0f; return; } keep[0] = trunk; keep[1 + near] = armNear; keep[1 + far] = hands; keep[3] = keep[4] = legs; }
        private float Noise(float x, int k) => (float)RopeLine.Noise(x + seed, 60 + k);
        /// <summary>Looks at something for a while, then at something else: -1 to 1, still for two thirds of the time.</summary>
        private float Glance(float x, int k) { x += seed; float i = Mathf.Floor(x); return Turn.Mix(Hash(i, k), Hash(i + 1f, k), Turn.Ease(x - i, 0.62f, 0.95f)); }
        private static float Hash(float i, int k) => (float)RopeLine.Noise(i, 70 + k);

        // --- in the door

        /// <summary>This hand is on the rifle as he sits, and not on his thigh: no farther from its middle line, from the butt to the fore end, than a hand is long.</summary>
        private bool Holds(int q) { Quaternion w = sat.ChestTurn * sat.RifleTurn; Vector3 along = w * new Vector3(0f, 1f, 0f), d = sat.Hand[q] - sat.ChestAt - sat.ChestTurn * sat.Rifle; float s = Mathf.Max(0f, Mathf.Min(0.7f, Vector3.Dot(d, along))); return (d - along * s).sqrMagnitude < 0.0441f; }
        /// <summary>As the seat's file has him, in the world. out: 0 to 1, how far he has moved to the edge of the sill and to the rope.</summary>
        private float gives, givesV; private readonly float gives0;      // degrees he turns away on his seat while the man before him goes to the rope close by his knees and his rifle
        private void Sit(float out_)
        {
            if (cabin != null) { if (Now == Phase.Reach) cabin.Reach(dt, turn, out_); cabin.Show(at, turn, seat); return; }
            stir += ((Now == Phase.Seated ? Turn.Ease(age, 0.3f, 2.5f) : 0f) - stir) * (1f - Mathf.Exp(-dt / 0.12f)); float idle = stir; Vector3 go = new Vector3(side * (scoot != 0f ? 0.20f : 0.17f) * out_ * out_, 0.012f * out_, scoot * out_), m; Quaternion h = sat.HipTurn, a = Turn.None; if (gives0 != 0f) { Turn.Pull(ref gives, ref givesV, world.Ahead <= 1 ? 1f : 0f, 9f, dt); if (gives > 0.0005f) { a = Turn.Round(gives0 * gives * (1f - out_)); h = a * h; } }
            m = sat.Hip + go; seat.Hip = at + turn * m; seat.HipTurn = turn * h; seat.Spine = sat.Spine * Turn.Nod(9f * out_); seat.Chest = sat.Chest * Turn.Nod(8f * out_ + idle * 0.8f * Mathf.Sin(age * 1.6f + seed)); seat.Head = sat.Head * Turn.Round(way * side * -14f * out_ + idle * 24f * Glance(age * 0.35f, 1)) * Turn.Nod(idle * 9f * Glance(age * 0.35f, 2) - 10f * out_);
            Vector3 By(Vector3 v) => gives > 0.0005f ? sat.Hip + a * (v - sat.Hip) : v; Quaternion By_(Quaternion v) => gives > 0.0005f ? a * v : v;
            for (int q = 0; q < 2; q++)
            {
                seat.Hand[q] = at + turn * (By(sat.Hand[q]) + go); seat.HandTurn[q] = turn * By_(sat.HandTurn[q]); seat.Swivel[q] = sat.Swivel[q]; seat.Shrug[q] = sat.Shrug[q]; seat.Bend[q] = sat.Bend[q]; seat.Tip[q] = sat.Tip[q];
                seat.Foot[q] = at + turn * (By(sat.Foot[q]) + new Vector3(0f, 0f, scoot * out_)); seat.FootTurn[q] = turn * By_(sat.FootTurn[q]); seat.Knee[q] = sat.Knee[q];
            }
            seat.Rifle = sat.Rifle; seat.RifleTurn = sat.RifleTurn; if (out_ <= 0f) return;
            // The rifle down on its sling, his hands with it as long as they have not gone for the rope.
            float k = Turn.Ease(t, 0f, Lowers); Quaternion c = seat.ChestTurn, c0 = sat.ChestTurn; Vector3 b = seat.ChestAt; seat.Rifle = Turn.Mix(sat.Rifle, lapAt, k) + bow * Mathf.Sin(Mathf.PI * k); seat.RifleTurn = Turn.Mix(sat.RifleTurn, lapTurn, k);
            for (int q = 0; q < 2; q++) { if (!Holds(q)) continue; Quaternion w = c * seat.RifleTurn * Turn.Back(c0 * sat.RifleTurn); seat.HandTurn[q] = w * sat.HandTurn[q]; seat.Hand[q] = b + c * seat.Rifle + w * (sat.Hand[q] - sat.ChestAt - c0 * sat.Rifle); }
        }

        // the rifle in the chest's frame, from its butt: hanging before him on its sling in the door, with the muzzle down over his right thigh; on the rope, the muzzle past his right hip, so that the rope has the middle for itself; at the shoulder. Searched with his own body, the rope and his neighbours (work\hang)
        internal static readonly Vector3 doorAt = new Vector3(0.24f, 0.24f, 0.24f), hangAt = new Vector3(0.215f, 0.21f, 0.20f), handsAt = new Vector3(0.195f, 0.215f, 0.155f);
        internal static readonly Quaternion doorTurn = Down(20f, 30f, 60f), hangTurn = Down(28f, 5f, 60f), ready = Rifle(new Vector3(0f, -0.22f, 1f), new Vector3(0f, -1f, 0f));      // ready: as he looks, the muzzle a little down
        internal static Quaternion Rifle(Vector3 muzzle, Vector3 magazine) { muzzle = Pose.Unit(muzzle); return Pose.Look(magazine - muzzle * Vector3.Dot(magazine, muzzle), muzzle); }
        /// <summary>Muzzle down, this far out to the right and ahead; the magazine ahead, turned this far to the right.</summary>
        internal static Quaternion Down(float right, float ahead, float turned) { float a = right * Mathf.Deg2Rad, f = ahead * Mathf.Deg2Rad, t = turned * Mathf.Deg2Rad; return Rifle(new Vector3(Mathf.Sin(a), -Mathf.Cos(a) * Mathf.Cos(f), Mathf.Cos(a) * Mathf.Sin(f)), new Vector3(Mathf.Sin(t), 0f, Mathf.Cos(t))); }
        /// <summary>The same with the muzzle up.</summary>
        internal static Quaternion Up(float right, float ahead, float turned) { float a = right * Mathf.Deg2Rad, f = ahead * Mathf.Deg2Rad, t = turned * Mathf.Deg2Rad; return Rifle(new Vector3(Mathf.Sin(a), Mathf.Cos(a) * Mathf.Cos(f), Mathf.Cos(a) * Mathf.Sin(f)), new Vector3(Mathf.Sin(t), 0f, Mathf.Cos(t))); }
        internal readonly Vector3 lapAt = doorAt; internal readonly Quaternion lapTurn = doorTurn;      // on the right the rear men have the rope bag beside them, and three of the men in threes a neighbour's legs or the rope, where the others let it hang
        private readonly Vector3 bow = new Vector3(0f, 0.02f, 0.07f);      // on its way down it goes round by this; the middle man on the left has the rope right before the barrel and takes it back to himself
        private const float Lowers = 0.45f, First = 0.25f;      // s for the rifle down onto its sling; one hand does it, the other one is on its way to the rope after First

        private Vector2 swing, swingV; private Vector3 pushed;      // degrees the muzzle has swung out and ahead
        /// <summary>It hangs on his chest, the muzzle swings a little as he is pulled about, and lies on his body when he leans back. rope: 0 as in the door, 1 as on the rope.</summary>
        private void Slung(float rope)
        {
            if (dt > 0f)
            {
                Vector3 a = (hipV - pushed) * (1f / dt); pushed = hipV; if (a.magnitude > 14f) a *= 14f / a.magnitude; Vector3 g = Turn.Back(pose.ChestTurn) * Pose.Unit(Turn.Y * -G - a);
                float w = dt * 9f; swingV.x += w * (9f * (rope * Mathf.Max(0f, Mathf.Min(7f, g.x * 25f)) - swing.x) - 0.9f * swingV.x); swingV.y += w * (9f * (rope * Mathf.Max(0f, Mathf.Min(14f, g.z * 40f)) - swing.y) - 0.9f * swingV.y); swing += swingV * dt;
                if (swing.y < 0f) { swing.y = 0f; swingV.y = Mathf.Max(0f, swingV.y * -0.2f); }      // against his body
                swing.x = Mathf.Max(-1f, Mathf.Min(9f, swing.x));
            }
            pose.Rifle = Turn.Mix(lapAt, hangAt, rope); pose.RifleTurn = Turn.Tilt(swing.x) * Turn.Nod(-swing.y) * Turn.Mix(lapTurn, hangTurn, rope);
        }

        private void Reach()
        {
            float o = Turn.Ease(t, 0f, reaching); if (cabin != null) { cabin.Roping[near] = grip[near] > 0f; cabin.Roping[far] = grip[far] > 0f; cabin.Lower = Turn.Ease(t, Cabin.Lowers0, Cabin.Lowers1); } Sit(o); pose.Copy(seat); s0 = 0.37f + high; Hands = s0; speed = 0f; round = roundV = 0f; Vector3 T = Pose.Unit(Rope(0.05f) - Rope(s0 + 0.2f));
            // Stopped, he does not reach after a rope that swings or falls away: his hands go home from where it was; sent again, they find it again.
            for (int i = 0; i < 3; i++) { Vector3 live = i == 2 ? T : Rope(i == near ? s0 : s0 + apart) - at; if (drops) aim[i] = turn * kept[i] - live; else aim[i] *= Mathf.Exp(-dt / 0.08f); kept[i] = Turn.Back(turn) * (live + aim[i]); }
            T = Pose.Unit(T + aim[2]); up = Pose.Unit(Turn.Y + T); upV = Turn.O;
            float late = reaching - 0.6f, at0 = cabin != null ? 0f : First; late -= at0; grip[near] = cabin != null ? Soft(t, 0.02f + late * 0.25f, 0.34f + late * 0.7f) : Soft(t, at0 + 0.02f + late * 0.6f, at0 + 0.34f + late); grip[far] = Soft(t, at0 + 0.27f + late + second, reaching); swing = swingV = Vector2.zero; pushed = hipV; Take(home, T); Keep(1f - o, 1f - grip[far], 1f - grip[near], 1f);
        }
        private Vector3 Rope(float s) => world.Rope(s);

        /// <summary>Both hands from where they are in pose to the rope, each as far as its grip says.</summary>
        private void Take(float heading, Vector3 T)
        {
            // Sideways to the rope as he still is, a man of the cabin takes it as it stands to him, not as he will hang.
            if (cabin != null) { float hangs = Now == Phase.Reach ? 0f : Turn.Ease(since, 0.1f, 1.1f); if (hangs < 1f) { Vector3 to = Rope(Hands) - (Shoulder(pose, 0) + Shoulder(pose, 1)) * 0.5f; float d = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg - heading; heading += (d - 360f * Mathf.Floor((d + 180f) / 360f)) * (1f - hangs); } }
            for (int q = 0; q < 2; q++)
            {
                float g = grip[q]; if (g <= 0f) continue; Grasp(other, q, Rope(q == near ? Hands : Hands + apart) + (Now == Phase.Reach ? aim[q] : Turn.O), Shoulder(pose, q), pose.ChestTurn, heading, T, cabin != null ? Eased(q, heading, T) : 60f); float open = pose.Bend[q], tip = pose.Tip[q], way = Mathf.Sin(Mathf.PI * g); Quaternion mine = Turn.None, its = Turn.None; Vector3 sh = Shoulder(pose, q); bool turns = cabin != null && g < 1f; Vector3 e0 = Turn.O, e1 = Turn.O, a0 = pose.Hand[q] - sh, a1 = other.Hand[q] - sh; if (turns) { e0 = pose.Out[q] == Turn.O ? Stance.Elbow(q, pose.ChestTurn, pose.Hand[q] - sh, pose.Swivel[q]) : pose.ChestTurn * pose.Out[q]; e1 = Stance.Elbow(q, pose.ChestTurn, other.Hand[q] - sh, other.Swivel[q]); mine = Turn.Back(Cabin.Fore(pose, q, sh, pose.Hand[q], pose.Swivel[q])) * pose.HandTurn[q]; its = Turn.Back(Cabin.Fore(pose, q, sh, other.Hand[q], other.Swivel[q])) * other.HandTurn[q]; } pose.MixArm(pose, other, q, g);
                // Not straight there, and with an open hand that closes at the end.
                if (g < 1f) { pose.Hand[q] += (Turn.Y * 0.05f + outward * 0.03f) * way; float c = Turn.Ease(g, 0.4f, 1f); pose.Bend[q] = Turn.Mix(Turn.Mix(open, 14f, Mathf.Min(1f, g * 2f)), other.Bend[q], c); pose.Tip[q] = Turn.Mix(Turn.Mix(tip, 14f, Mathf.Min(1f, g * 2f)), other.Tip[q], c); if (turns) { Quaternion c0 = Turn.Back(pose.ChestTurn); pose.Out[q] = Cabin.Round(ref carry[q], c0 * a0, c0 * e0, c0 * a1, c0 * e1, c0 * (pose.Hand[q] - sh), g); pose.Swivel[q] = Cabin.Toward(q, pose.ChestTurn, pose.Hand[q] - sh, pose.ChestTurn * pose.Out[q]); } if (turns) pose.HandTurn[q] = Cabin.Fore(pose, q, sh, pose.Hand[q], pose.Swivel[q]) * Cabin.Between(q, mine, its, g); }
            }
        }

        private readonly float[] elbows = { 60f, 60f }; private readonly bool[] eased = new bool[2]; private readonly Cabin.Carry[] carry = new Cabin.Carry[2];
        /// <summary>A man of the cabin comes to the rope from further aside than the door team, so his elbow goes where wrist and forearm are easiest; once he hangs it is where everybody's is.</summary>
        private float Eased(int q, float heading, Vector3 T)
        {
            float hangs = Now == Phase.Reach ? 0f : Turn.Ease(since, 0.35f, 1.1f); if (hangs >= 1f) return 60f; if (Now == Phase.Reach && grip[q] <= 0.02f) { eased[q] = false; carry[q].On = false; }
            float Bad(float x) { Grasp(other, q, Rope(q == near ? Hands : Hands + apart) + (Now == Phase.Reach ? aim[q] : Turn.O), Shoulder(pose, q), pose.ChestTurn, heading, T, x); return Cabin.Uneasy(other, q, Shoulder(pose, q), pose.ChestTurn, x, 45f); }
            float best = 1e9f, to = 60f; Vector3 sh = Shoulder(pose, q), now = Stance.Elbow(q, pose.ChestTurn, pose.Hand[q] - sh, pose.Swivel[q]); for (float x = -150f; x <= 150f; x += 15f) { float d = Bad(x) + (eased[q] ? 0.02f * (x - elbows[q]) * (x - elbows[q]) : Cabin.Apart(Turn.FromTo(pose.Hand[q] - sh, other.Hand[q] - sh) * now, Stance.Elbow(q, pose.ChestTurn, other.Hand[q] - sh, x))); if (d < best) { best = d; to = x; } }
            if (!eased[q]) { eased[q] = true; elbows[q] = to; } else { float e = to - elbows[q]; elbows[q] += Mathf.Max(-220f * dt, Mathf.Min(220f * dt, e * (1f - Mathf.Exp(-dt * 8f)))); }
            return Turn.Mix(elbows[q], 60f, hangs);
        }

        internal static Vector3 Shoulder(Stance s, int q) => s.ChestAt + s.ChestTurn * (Figure.Rest[Figure.Arm[q]] - Figure.Rest[2]);

        /// <summary>A fist round the rope at this point: thumb up, the palm to the middle, in line with the forearm as far as the rope allows; that may lie a little askew in the fist, as it does.</summary>
        private static void Grasp(Stance s, int q, Vector3 rope, Vector3 shoulder, Quaternion chest, float heading, Vector3 T, float swivel = 60f)
        {
            float e = q == 0 ? 1f : -1f; T = Pose.Unit(T); s.Swivel[q] = swivel; Vector3 fore = Turn.Round(heading) * new Vector3(-0.25f * e, 0f, 1f), c = rope - fore * 0.045f, u = Pose.Unit(rope - Stance.Joint(Figure.Arms[q], shoulder, ref c, Stance.Elbow(q, chest, c - shoulder, s.Swivel[q]), out _));
            Vector3 d = u * 0.65f + fore * 0.35f; d = Pose.Unit(d - T * Vector3.Dot(d, T)); float steep = Mathf.Max(-0.15f, Mathf.Min(0.36f, Vector3.Dot(u, T) * 0.6f));
            s.HandTurn[q] = Figure.Grip(q, rope, T - d * steep, d, out s.Hand[q]); s.Bend[q] = Figure.Fist; s.Tip[q] = Figure.FistTip; s.Shrug[q] = new Vector3(-0.012f * e, 0.012f, 0.02f);
            // Where the arm is just too short the shoulder follows it.
            Vector3 r = s.Hand[q] - shoulder - chest * s.Shrug[q]; float n = r.magnitude, more = n - (Figure.Arms[q].Upper + Figure.Arms[q].Lower) * 0.985f; more = Mathf.Min(0.05f, 0.5f * (more + Mathf.Sqrt(more * more + 0.00004f))); s.Shrug[q] += Turn.Back(chest) * r * (more / n);
        }

        /// <summary>A free hand in line with its forearm, the palm as asked.</summary>
        private static void Loose(Stance s, int q, Vector3 shoulder, Quaternion chest, Vector3 palm)
        {
            Vector3 c = s.Hand[q], u = Pose.Unit(c - Stance.Joint(Figure.Arms[q], shoulder, ref c, Stance.Elbow(q, chest, c - shoulder, s.Swivel[q]), out _)); s.HandTurn[q] = Figure.Hand(q, u, Pose.Unit(palm - u * Vector3.Dot(palm, u)));
        }

        // --- on the rope

        /// <summary>0 to 1 from a to b, without any jolt at the ends.</summary>
        private static float Soft(float x, float a, float b) { float u = Mathf.Max(0f, Mathf.Min(1f, (x - a) / (b - a))); return u * u * u * (u * (6f * u - 15f) + 10f); }
        private Vector3 hung, hungV; private bool hangs;      // the place he hangs from, in the helicopter
        private float Heading => home - side * way * round;

        private void Hang()
        {
            since += dt / tempo; float rest = Soft(since, 0f, 0.64f), legs = Turn.Ease(since, 0.05f, 0.74f + 0.08f * grab), w = 1f / tempo; bool hold = Now == Phase.Slide && !world.Steady;
            // How far is the ground from his soles, and does the rope reach it?
            Vector3 feet = (pose.Foot[0] + pose.Foot[1]) * 0.5f; bool floor = world.Ground(new Vector3(feet.x, Mathf.Max(feet.y, pose.Hip.y), feet.z), 80f, out Vector3 g, out slope); if (!floor) slope = Turn.Y;
            if (floor) ground = g.y; rem = floor ? Rope(Hands).y - down - Under - Figure.Sole - g.y : 80f;
            if (!planned && since > 0.25f) { planned = true; full = Pace(rem); }
            float want = since < 0.46f ? 0f : Mathf.Min(full, Mathf.Sqrt(LandSpeed * LandSpeed + Mathf.Max(0f, rem) * (full * full - LandSpeed * LandSpeed) / brakes)); if (hold) want = 0f; if (prior != null) want = Behind(want);
            float end = world.RopeFree; if (!floor || Rope(end).y - g.y > 0.6f) want = Mathf.Min(want, Mathf.Sqrt(7f * Mathf.Max(0f, end - Hands - 1.7f)));
            float had = speed; speed += Mathf.Max(-9f * dt, Mathf.Min(7.5f * dt, want - speed)); Hands += (had + speed) * 0.5f * dt; if (dt > 0f) pull += (Mathf.Max(0f, 1f - (speed - had) / (dt * G)) - pull) * (1f - Mathf.Exp(-dt / 0.06f));
            Load = Man * Turn.Ease(since, 0.05f, 0.5f); Weight = pull * Load / Man;

            Vector3 ropeAt = Rope(Hands), T = Rope(Mathf.Max(0f, Hands - 0.5f)) - Rope(Hands + 0.1f); if (floor) rem = ropeAt.y - down - Under - Figure.Sole - ground;
            // The rope trembles and stretches, and he is heavy: his fists go with it, his body hangs from his arms and follows more slowly. hung.y: without what he slides.
            Vector3 line = Turn.Back(turn) * (ropeAt - at); if (!hangs) { hangs = true; hung = line + Turn.Y * Hands; hungV = Turn.O; } Turn.Pull(ref hung.x, ref hungV.x, line.x, 12f, dt); Turn.Pull(ref hung.z, ref hungV.z, line.z, 12f, dt); Turn.Pull(ref hung.y, ref hungV.y, line.y + Hands, 14f, dt); Vector3 mast = at + turn * (hung - Turn.Y * Hands);
            // Nearly upright under the sill, then he sits back and stretches the legs ahead; for the ground they come down again.
            float round1 = bagged ? 1f - Soft(since, 1.0f, 1.75f) : 0f, slid = Hands - s0, sits = Turn.Ease(slid, 0.5f * settles, 2.3f * settles), lands = 1f - Turn.Ease(rem, 0.1f, 1.3f), sway = Turn.Ease(slid, 0.2f, 1.2f) * (1f - lands); if (!floor) lands = 0f;
            Turn.Pull(ref up, ref upV, Pose.Unit(Turn.Mix(Pose.Unit(T), Turn.Y, 0.4f)), 7f * w, dt);
            Turn.Pull(ref round, ref roundV, Turn.Mix(a1, a2, Turn.Ease(slid, 0.6f, Mathf.Max(2f, slid + rem - 0.5f))) + sway * twists * Mathf.Sin(age * 2f * rhythm + seed), (since < 0.6f ? 6.5f : 3.5f) * w, dt);
            Turn.Pull(ref lean, ref leanV, Turn.Mix(Turn.Mix(5f, Turn.Mix(8f, 19f, reaches) + stoops, sits), 2f, lands) + sway * 3f * Noise(age * 0.9f * rhythm, 1), 7f * w, dt); Turn.Pull(ref curl, ref curlV, Turn.Mix(Turn.Mix(8f, 9f + 5f * tuck, sits), 16f, lands) + sway * 3f * Noise(age * 0.8f, 2), 7f * w, dt);
            Turn.Pull(ref down, ref downV, Turn.Mix(Turn.Mix(0.90f, (hold ? 0.66f : 0.74f) - 0.12f * round1 + arms, Turn.Ease(slid, 0.05f, 0.9f)), 0.58f, lands), 9f * w, dt); Turn.Pull(ref back, ref backV, Turn.Mix(0.22f, 0.26f + away, sits), 7f * w, dt);
            float heading = Heading; Quaternion F = Pose.Look(Turn.Round(heading) * Turn.Z, up); F = Turn.FromTo(F * Turn.Y, up) * F; Vector3 across = F * Turn.X, fore = F * Turn.Z, upright = F * Turn.Y;
            other.Hip = mast - fore * back - upright * down + across * (0.03f * sway * Noise(age * 0.7f * rhythm, 3)); other.HipTurn = F * Turn.Nod(-lean) * Turn.Tilt(sway * 4f * Noise(age * 0.8f, 4)); other.Spine = Turn.Nod(curl * 0.5f); other.Chest = Turn.Nod(curl * 0.5f) * Turn.Tilt(sway * 3f * Noise(age * 0.7f, 5)); 
            // He looks down past his fists, some of them up for a moment; when he has to wait, up at the door.
            float look = near == 0 ? -1f : 1f; Turn.Pull(ref head, ref headV, hold ? -22f : Turn.Mix(16f, 34f + nod, sits) - 8f * lands - 34f * (1f - lands) * Turn.Ease(since, lifts, lifts + 0.3f) * Turn.Ease(since, lifts + 0.9f, lifts + 0.6f), 6f, dt); Turn.Pull(ref aside, ref asideV, look * 9f + (looks + 10f * Glance(age * 0.8f, 6)) * sway, 7f, dt); Look(other, F, aside, head);

            Room(other, mast, 0.30f, new Vector3(0f, 0.2f, 0f)); Room(other, mast, 0.19f, Figure.Rest[3] - Figure.Rest[2] + new Vector3(0f, 0.10f, 0.02f)); other.Hip += outward * (0.19f * round1) + turn * Turn.Z * (0.070f * round1);      // round1: the first man passes the rope bag: further out, until his shoulders are under it
            // The boots hold the rope between them and push it ahead.
            float legOut = Turn.Mix(20f, 60f, reaches) * Mathf.Deg2Rad, legLong = 0.755f - 0.045f * tuck; Vector3 mid = ropeAt - upright * (0.90f + 0.70f) ; mid = Turn.Mix(Straight(1.60f - (0.90f - down)) - fore * 0.05f, other.Hip + F * new Vector3(0f, -legLong * Mathf.Cos(legOut), legLong * Mathf.Sin(legOut)), sits);
            mid += across * (sway * 0.05f * Noise(age * 0.9f, 7)) + fore * (sway * 0.03f * Noise(age * 1.1f, 8)); mid = Turn.Mix(mid, other.Hip + F * new Vector3(0f, -Under, 0.27f), lands);
            for (int q = 0; q < 2; q++)
            {
                float e = q == 0 ? 1f : -1f, over = cross * sits * (1f - lands), wide = Turn.Mix(Turn.Mix(q == 0 ? 0.090f : 0.109f, -0.03f, over), 0.15f, lands), front = q == near ? 1f : -1f; other.Foot[q] = mid + across * (e * wide) + fore * (e * 0.02f * (spread - 0.5f) * 2f + (q == near ? 0.05f : -0.03f) * lands + front * 0.055f * over) + upright * (e * 0.015f * (1f - lands) + (q == near ? -0.02f : 0.02f) * lands + front * 0.05f * over);
                other.FootTurn[q] = Turn.Mix(F * Turn.Round(e * 6f) * Turn.Nod(Turn.Mix(32f, Turn.Mix(24f, -30f, reaches), sits)) * Turn.Tilt(e * 7f), Turn.FromTo(Turn.Y, slope) * Turn.Round(heading + e * 10f) * Turn.Nod(8f), lands); other.Knee[q] = new Vector3(e * Turn.Mix(Turn.Mix(0.15f, Turn.Mix(0.25f, 0.6f, spread), sits), 0.38f, lands), 0.3f, 1f);
            }
            if (since < 0.92f)
            {
                // Off the edge, in one curve from the seat to where he hangs: along the door first, so that he comes round the rope and not against it, out over the sill, and down when his seat is past it.
                Sit(1f); pose.Mix(seat, other, rest, 0f, 0f, legs, legs, 1f); Vector3 way = Turn.Back(turn) * (other.Hip - seat.Hip); pose.Hip = seat.Hip + turn * new Vector3(way.x * Soft(since, 0f, 0.68f), way.y * Soft(since, 0.22f, 0.88f), way.z * Soft(since, 0f, 0.55f)); if (cabin != null) pose.Hip += turn * Turn.Y * (0.05f * Turn.Ease(since, 0f, 0.22f) * (1f - Turn.Ease(since, 0.3f, 0.8f))); if (cabin != null) Beside(mast, 1f - Turn.Ease(since, 0.6f, 0.9f)); for (int q = 0; q < 2; q++) pose.Foot[q].y += (pose.Hip.y - other.Hip.y) * legs;      // the boots come to the rope as he does, or his legs would be too short

            }
            else pose.Copy(other);
            Slung(cabin != null ? Soft(slid, 0f, 0.7f) : Soft(slid, 0.4f, 1.6f));
            grip[0] = grip[1] = 1f; Take(heading, T); Keep(0f, 0f, 0f, 1f - legs);
            // Near the ground his boots let it go, or it would make a sharp bend there; until he stands he keeps it off his belt.
            float holds = Turn.Ease(since, 0.55f + 0.14f * grab, 1.0f + 0.14f * grab), low = Turn.Ease(rem, 0.9f, 0.35f); if (holds > 0f) { Vector3 at = Turn.Mix(mid + fore * 0.05f, pose.Hip + fore * 0.33f - upright * 0.15f, low); belt = (at - ropeAt).magnitude * 1.01f; Taut = low * RopeBend.Tight; Drawn = sits * (1f - low); BootsAt = Hands + belt; Boots = Turn.Mix(Rope(BootsAt), at, holds); } else BootsAt = 0f;
            if (floor && since > 0.3f && Mathf.Min(pose.Foot[0].y, pose.Foot[1].y) - Figure.Sole < ground + 0.004f) Touch();
        }
        /// <summary>Moves him back where the rope would come nearer than this to a point of his chest, for the forearms want room, or to his head.</summary>
        private static void Room(Stance s, Vector3 rope, float least, Vector3 of)
        {
            Vector3 f = s.ChestTurn * Turn.Z; f.y = 0f; f = Pose.Unit(f); float d = least - Vector3.Dot(rope - s.ChestAt - s.ChestTurn * of, f); s.Hip -= f * (0.5f * (d + Mathf.Sqrt(d * d + 0.0025f)));
        }
        /// <summary>A man of the cabin comes to the rope lower and from further in: his head goes round it, not through.</summary>
        private void Beside(Vector3 rope, float much)
        {
            Vector3 d = pose.ChestAt + pose.ChestTurn * (Figure.Rest[3] - Figure.Rest[2] + new Vector3(0f, 0.10f, 0.02f)) - rope; d.y = 0f; float n = d.magnitude, more = 0.19f - n; pose.Hip += d * (much * 0.5f * (more + Mathf.Sqrt(more * more + 0.0009f)) / Mathf.Max(n, 0.01f));
        }
        /// <summary>The rope this far below his upper hand.</summary>
        private Vector3 Straight(float l) => Rope(Hands + l);

        /// <summary>The speed at which he is down in the time the videos show: 1.6 s from 6 m, 3.6 s from 12 m.</summary>
        private float Pace(float way)
        {
            float time = Mathf.Max(0.5f, 1.6f + (way - 5.5f) / 3f) * quick + 0.05f, lo = LandSpeed, hi = 6.5f;
            for (int i = 0; i < 12; i++)
            {
                float v = (lo + hi) * 0.5f, x = way, u = 0f, c = 0f; while (x > 0f && c < 20f) { float w = Mathf.Min(v, Mathf.Sqrt(LandSpeed * LandSpeed + x * (v * v - LandSpeed * LandSpeed) / brakes)); u += Mathf.Max(-0.18f, Mathf.Min(0.15f, w - u)); x -= u * 0.02f; c += 0.02f; }
                if (c > time) lo = v; else hi = v;
            }
            return hi;
        }

        /// <summary>Turns the head to look this way, as far as a neck goes.</summary>
        private static void Look(Stance s, Quaternion frame, float right, float downwards) => s.Head = Turn.AtMost(Turn.Back(s.ChestTurn) * (frame * Turn.Round(right) * Turn.Nod(downwards)), 58f);

        // --- on the ground

        private static readonly Vector3 toBall = new Vector3(0f, -Figure.Sole, Figure.Ball);
        private void Touch()
        {
            Now = Phase.Land; t = dt = 0f; if (followed) lets *= .55f; letGo = lets; hip = pose.Hip; bearing = Heading; before = Turn.Round(bearing) * Turn.Z; fist = fists[near] = Rope(Hands); fists[far] = Rope(Hands + apart); fistV = new Vector3(hipV.x, 0f, hipV.z); roundV *= -side * way; height = hip.y; heightV = hipV.y;
            for (int q = 0; q < 2; q++) { flat[q] = pose.FootTurn[q]; heel[q] = heelV[q] = 0f; ball[q] = pose.Foot[q] + flat[q] * toBall; planted[q] = false; to[q] = ball[q]; if (world.Ground(ball[q] + Turn.Y * 0.8f, 3f, out Vector3 p, out Vector3 n)) { to[q].y = p.y; flatTo[q] = Flat(n, bearing + (q == 0 ? 14f : -14f)); } else flatTo[q] = Flat(Turn.Y, bearing); }
            Way();
        }
        internal static Quaternion Flat(Vector3 normal, float heading) { normal = Pose.Unit(Turn.Mix(normal, Turn.Y, 0.1f)); if (normal.y < 0.75f) normal = Pose.Unit(new Vector3(normal.x, 0f, normal.z) + Turn.Y * 0.9f); return Turn.FromTo(Turn.Y, normal) * Turn.Round(heading); }

        /// <summary>His place: out from his door, 9 to 11 m from the rope, the one from behind it aft, the other one ahead, never near the tail rotor. Where the way is not good that far he takes the direction that gets him furthest and kneels where it ends.</summary>
        private void Way()
        {
            float best = -9f; free = 0f; Vector3 h = new Vector3(hip.x, (to[0].y + to[1].y) * 0.5f, hip.z), rope = Rope(Hands);
            for (int i = 0; i < 9 && best < far0; i++)
            {
                float a = fan + ((i & 1) == 0 ? i / 2 : -(i + 1) / 2) * 14f; if (a < 6f || a > (way > 0f ? 50f : 76f)) continue; Vector3 d = Turn.Round(home + side * way * a) * Turn.Z, p = h; float good = 0f, x = 0f, all = far0 - (h.x - rope.x) * d.x - (h.z - rope.z) * d.z; const float each = 0.5f;
                // In a row the places are counted from the rope, or a man who swung wide would kneel in the next one's.
                if (rowed) { Vector3 mark = rope + d * far0; d = new Vector3(mark.x - h.x, 0f, mark.z - h.z); all = d.magnitude; d *= 1f / all; }
                for (x = each; x <= all + 2.3f; x += each) { if (!world.Ground(new Vector3(h.x + d.x * x, p.y + 1.3f, h.z + d.z * x), 2.2f, out Vector3 q, out Vector3 n) || Mathf.Abs(q.y - p.y) > 0.55f || n.y < 0.7f || !world.Open(p, q)) break; p = q; }
                // Room ahead of him for his knee and the rifle.
                good = x - each - 1.1f; float crowd = rowed ? Crowded(h, h + d * Mathf.Min(good, all)) : 0f, worth = Mathf.Min(good, all) - 0.015f * Mathf.Abs(a - fan) - 3f * crowd; if (worth > best) { best = good >= all && crowd == 0f ? far0 : worth; going = d; free = good; far1 = Mathf.Min(good, all); }
            }
            if (free < 0.7f) { going = Turn.Round(home) * Turn.Z; far1 = free = 0.7f; } goal = h + going * far1;
        }

        private void Stand()
        {
            float lead = Mathf.Atan2(going.x, going.z) * Mathf.Rad2Deg, off = Mathf.DeltaAngle(bearing, lead), pace = 0f;
            if (Now == Phase.Land)
            {
                float w = 1f - Mathf.Exp(-dt * 20f), his = t * 0.6f / lets; Hands += speed * dt; fist.y -= speed * dt; speed *= Mathf.Exp(-dt / 0.09f);
                for (int q = 0; q < 2; q++) { if (!planted[q]) { ball[q].y -= 2.2f * dt; if (ball[q].y <= to[q].y) { ball[q].y = to[q].y; planted[q] = true; } } flat[q] = Turn.Mix(flat[q], flatTo[q], w); }
                // Deep into the knees, the hips behind the boots and the back upright, for the rope is still before his chest; then over to the side he will run to, bending forward.
                Vector3 mid = (ball[0] + ball[1]) * 0.5f; float over = Turn.Ease(his, 0.50f, 0.86f); Vector3 mark = mid - before * (0.42f - 0.06f * over) + going * (0.17f * over); ground = mid.y; float x = hip.x, vx = hipV.x, z = hip.z, vz = hipV.z;
                float soft = 4.6f + 3.4f * Turn.Ease(his, 0.25f, 0.5f); Turn.Pull(ref x, ref vx, mark.x, soft, dt); Turn.Pull(ref z, ref vz, mark.z, soft, dt); Turn.Pull(ref height, ref heightV, ground + Turn.Mix(0.55f + 0.05f * deep, 0.66f + 0.02f * deep, Turn.Ease(his, 0.38f, 0.75f)), soft, dt); hipV = new Vector3(vx, heightV, vz); hip = new Vector3(x, height, z);
                // With his weight off it the rope would swing into his chest: he keeps it before him, until he lets go.
                x = fist.x; z = fist.z; mark = hip + before * 0.46f; Turn.Pull(ref x, ref fistV.x, mark.x, 9f, dt); Turn.Pull(ref z, ref fistV.z, mark.z, 9f, dt); fist.x = x; fist.z = z; 
                // The drawn rope is held in two places (RopeBend.Hold): by his fists, and at his knees, where it would else swing in under him.
                Fisted = true; Drawn = 0f; Taut = RopeBend.Tight; float to2 = Turn.Ease(t, 0f, 0.25f), low = Mathf.Max(0.6f, fist.y - ground - 0.42f), own = t < letGo + 0.1f ? 1f : 0f; Vector3 knees = hip + before * (0.33f + 0.12f * over); knees.y = ground + 0.42f; BootsAt = own * (Hands + Turn.Mix(Mathf.Max(0.5f, belt), low, to2)); Boots = Turn.Mix(hip + before * 0.33f - Turn.Y * 0.15f, knees, to2);
                if (BootsAt > 0f) { Vector3 by = fist - Rope(Hands), by2 = Boots - Rope(BootsAt); for (int q = 0; q < 2; q++) { float s = q == near ? Hands : Hands + apart; fists[q] = Rope(s) + by * RopeBend.Share(s, Hands - RopeBend.Above, Hands, BootsAt, 0f, Taut) + by2 * RopeBend.Share(s, RopeBend.From(Hands, BootsAt), BootsAt, BootsAt + 1f, Taut); } }
                Turn.Pull(ref bearing, ref roundV, bearing + Mathf.Max(-42f, Mathf.Min(42f, off)) * Turn.Ease(his, 0.46f, 0.76f), 6f, dt); Turn.Pull(ref lean, ref leanV, Turn.Mix(1f, -24f, over), 9f, dt); Turn.Pull(ref curl, ref curlV, Turn.Mix(12f, 26f, over), 9f, dt);
                Load = Man * (1f - Turn.Ease(t, 0f, 0.22f)); Weight = Load / Man * Mathf.Max(0f, pull); if (t > lets + 0.06f && planted[0] && planted[1]) Set();
            }
            float clock = Now == Phase.Clear ? t : 0f; if (Now == Phase.Clear && run.Come(t)) { Now = Phase.Guard; t -= run.Down[run.Steps - 1]; for (int q = 0; q < 2; q++) { int k = run.Steps - 1 - (q == 1 ? 0 : 1); ball[q] = run.To[k]; flat[q] = run.Lies[k]; heel[q] = run.Pitch[q]; heelV[q] = 0f; } height -= dropped; Tuck(); }
            float g = Now == Phase.Guard ? Mathf.Max(0f, t - Mathf.Max(0f, letGo + 1.02f + late - stood - run.Down[run.Steps - 1])) : 0f, idle = Turn.Ease(g, 0.8f, 1.8f), breath = Mathf.Sin(age * 2.1f + seed) * idle, tilt = 0f; Quaternion F; if (Now == Phase.Guard) clock = run.Down[run.Steps - 1] + t;
            // In the picture in which he sets off the springs have had their time already, above.
            // Where there was no way to run he waits with the knee until the rifle is round: g counts from there.
            if (Now != Phase.Land)
            {
                float dt = Now == Phase.Clear && t == 0f ? 0f : this.dt; hip = run.Hip(clock); run.Along(clock, out pace); float wide = 42f + 140f * Turn.Ease(clock, 0f, 0.3f); Turn.Pull(ref bearing, ref roundV, bearing + Mathf.Max(-wide, Mathf.Min(wide, Mathf.DeltaAngle(bearing, lead + hG0 * (Now == Phase.Guard ? 1f : 0f)))), 6.5f, dt);
                if (Now == Phase.Clear)
                {
                    // Bent low out of the crouch, nearly upright after four steps, quite so when he brakes.
                    height = run.Height(t, out heightV); float full = Turn.Ease(pace, 0.4f, 2.6f) * Turn.Ease(t, 0f, 0.35f), left = run.Lasts - t, trunk = Turn.Mix(Turn.Mix(38f, 12f + leans, Turn.Ease(t, -0.1f, 1.25f)), 4f, Turn.Ease(left, 1.05f, 0.5f)), c = Turn.Mix(24f, 9f, Turn.Ease(t, 0f, 1.2f)); nods = 1.5f * full * run.Beat(t, 0.1f);
                    Turn.Pull(ref lean, ref leanV, c * 0.59f - trunk, 9f, dt); Turn.Pull(ref curl, ref curlV, c, 9f, dt); stride = 8f * full * run.Stride(t, 0f); twist = 10f * full * run.Stride(t, 0.44f); twistV = 0f; tilt = -4.5f * full * run.Stand(t); hip += new Vector3(going.z, 0f, -going.x) * (-0.022f * full * run.Stand(t));
                }
                else
                {
                    Tucks(); ground = (ball[0].y + ball[1].y) * 0.5f; Turn.Pull(ref height, ref heightV, ground + (g > 0f ? High() + 0.015f : 0.70f) - 0.015f * Turn.Ease(g, 0.4f, 0.7f), 9.5f, dt); Turn.Pull(ref lean, ref leanV, -15f + (15f + Leans()) * Turn.Ease(g, 0.25f, 0.7f), 9f, dt); Turn.Pull(ref curl, ref curlV, 10f, 7f, dt); nods *= Mathf.Exp(-dt * 8f); stride *= Mathf.Exp(-dt * 8f);
                    Turn.Pull(ref twist, ref twistV, kneel.Twist * Turn.Ease(g, 0f, 0.8f), 7f, dt); for (int q = 0; q < 2; q++) Turn.Pull(ref heel[q], ref heelV[q], q == 0 && g > 0f ? kneel.Heel : 0f, 11f, dt);
                }
                hip.y = height;
            }
            F = Turn.Round(bearing); float turned = kneel.Spun * Turn.Ease(g, 0f, 0.8f); Shifts(Now == Phase.Guard, Turn.Ease(g, 0f, 0.5f));
            pose.Hip = hip + shift; pose.HipTurn = Turn.Mix(Turn.FromTo(Turn.Y, up), Turn.None, Now == Phase.Land ? Turn.Ease(t, 0f, 0.3f) : 1f) * F * Turn.Round(stride + turned) * Turn.Nod(-lean) * Turn.Tilt(tilt); pose.Spine = Turn.Nod(curl * 0.5f) * Turn.Tilt(-0.6f * tilt) * Turn.Round((twist - stride) * 0.5f); pose.Chest = Turn.Nod(curl * 0.5f + nods + 0.9f * breath) * Turn.Tilt(-0.5f * tilt) * Turn.Round((twist - stride) * 0.5f + idle * 9f * Glance(age * 0.3f, 9));
            float after = Now == Phase.Land ? t : stood + clock;
            Turn.Pull(ref head, ref headV, Now == Phase.Land ? 24f : Now == Phase.Clear ? 5f + 16f * Turn.Ease(after, 1.25f + late, 1.4f + late) * Turn.Ease(after, 1.75f + late, 1.55f + late) : 2f + idle * 7f * Glance(age * 0.37f, 10), 8f, dt); Turn.Pull(ref aside, ref asideV, Now == Phase.Land ? Mathf.Max(-40f, Mathf.Min(40f, off)) * Turn.Ease(t, 0.15f, 0.5f) : idle * (kneel.To + kneel.Looks * Glance(age * 0.37f, 11)), 8f, dt); Look(pose, F, aside, head);
            if (Now == Phase.Clear)
            {
                Vector3 planned = run.Hip(t); for (int q = 0; q < 2; q++) { Vector3 joint = pose.Hip + pose.HipTurn * (Figure.Rest[Figure.Thigh[q]] - Figure.Rest[0]); pose.Foot[q] = run.Leg(q, t, dt, joint, joint - planned, out pose.FootTurn[q]); } run.Told(t); float drop = 0f;
                // No planted leg is ever quite straight: the hips give way instead of the foot.
                for (int q = 0; q < 2; q++) if (!run.Air[q]) drop = Mathf.Max(drop, Short(q)); pose.Hip.y -= drop; dropped = drop;
            }
            else
            {
                for (int q = 0; q < 2; q++) { Quaternion foot = flat[q] * Turn.Nod(heel[q]); pose.FootTurn[q] = foot; pose.Foot[q] = ball[q] - foot * toBall; if (heel[q] < 0f) pose.Foot[q] = ball[q] + flat[q] * new Vector3(0f, 0f, -Figure.Ball - Run.Heel) + foot * new Vector3(0f, Figure.Sole, Run.Heel); }
                if (Now == Phase.Guard) pose.Hip.y -= Mathf.Max(Short(0), Short(1));
            }
            for (int q = 0; q < 2; q++) { float e = q == 0 ? 1f : -1f; pose.Knee[q] = new Vector3(e * (Now == Phase.Land ? 0.38f : Turn.Mix(Turn.Mix(0.38f, 0.10f, Turn.Ease(clock, 0f, 0.5f)), q == 0 ? kneel.KneeR : kneel.KneeL, Turn.Ease(g, 0f, 0.5f))), q == 0 ? Turn.Mix(0.3f, kneel.KneeUp, Turn.Ease(g, 0f, 0.5f)) : 0.3f, 1f); }
            Arms(F, after, pace, breath, idle);
        }
        // The rear foot when he turned on his last step: it still stands as he looked before, so he draws it in behind him as he goes down.
        private float tucks = 1f, dropped; private Vector3 tuckFrom, tuckTo; private Quaternion tuckLies, tuckLies2;
        private void Tuck()
        {
            Vector3 z = flat[1] * Turn.Z; float head = Mathf.Atan2(z.x, z.z) * Mathf.Rad2Deg + 5f; Vector3 d = Turn.Round(head) * Turn.Z, to = ball[1] - d * (kneel.Ahead + kneel.Back) + new Vector3(d.z, 0f, -d.x) * (kneel.WideR + kneel.WideL), way = to - ball[0]; way.y = 0f; tucks = 1f;
            if (way.magnitude < 0.05f || !world.Ground(to + Turn.Y * 0.8f, 1.6f, out Vector3 g, out Vector3 up) || Mathf.Abs(g.y - ball[0].y) > 0.3f) return;
            tucks = 0f; tuckFrom = ball[0]; tuckTo = new Vector3(to.x, g.y, to.z); tuckLies = flat[0]; tuckLies2 = Flat(up, head + 5f);
        }
        private void Tucks()
        {
            if (tucks >= 1f) return; tucks = Mathf.Min(1f, tucks + dt / 0.42f); ball[0] = Turn.Mix(tuckFrom, tuckTo, Turn.Ease(tucks, 0f, 1f)) + Turn.Y * (0.05f * Mathf.Sin(Mathf.PI * tucks)); flat[0] = Turn.Mix(tuckLies, tuckLies2, Turn.Ease(tucks, 0f, 1f));
        }
        private float High() => kneel.High + 0.012f * own;
        private float Leans() => 5.9f - kneel.Trunk - 3f * own;
        /// <summary>His hips go to where he kneels at rest, and back when he sets off.</summary>
        private void Shifts(bool kneels, float much)
        {
            Vector3 to = kneels ? Turn.Round(bearing) * new Vector3(0f, 0f, (kneel.On + 0.01f * own) * much) : Turn.O; Turn.Pull(ref shift.x, ref shiftV.x, to.x, 8f, dt); Turn.Pull(ref shift.z, ref shiftV.z, to.z, 8f, dt);
        }
        /// <summary>The rifle low before him: butt in the shoulder, the muzzle down and out where he looks, so held to the ground and not to his chest.</summary>
        private Quaternion Low(Quaternion c, Quaternion F, float calm) => Turn.Back(c) * F * Turn.Round(calm * 9f * Glance(age * 0.3f, 9)) * Barrel(kneel.Down + 6f * own, kneel.Left, kneel.Roll);
        /// <summary>By how much the hip is too high for this planted foot.</summary>
        private float Short(int q)
        {
            float l = (Figure.Legs[q].Upper + Figure.Legs[q].Lower) * 0.99f; Vector3 d = pose.Hip + pose.HipTurn * (Figure.Rest[Figure.Thigh[q]] - Figure.Rest[0]) - pose.Foot[q]; float h = Mathf.Sqrt(Mathf.Max(0.04f, l * l - d.x * d.x - d.z * d.z)); return Mathf.Max(0f, d.y - h);
        }
        /// <summary>Lays out the run from where he stands to his place.</summary>
        private void Set()
        {
            Now = Phase.Clear; stood = t; t = BootsAt = 0f; Fisted = false; int first = Vector3.Dot(Turn.Round(bearing) * Turn.X, going) > 0f ? 0 : 1; float on = Mathf.Max(0.6f, Vector3.Dot(goal - hip, going)); run.Rests = kneel; run.Plan(world, hip, hipV, going, on, Mathf.Max(on, free - far1 + on), first, ball, flat, bearing, fast, brisk); height = hip.y; twist = stride = 0f; for (int q = 0; q < 2; q++) run.Begin(q, pose.Foot[q], pose.Hip + pose.HipTurn * (Figure.Rest[Figure.Thigh[q]] - Figure.Rest[0]));
        }

        // the rifle in his hands, in the chest's frame: place of its butt, degrees below level and to the left, roll; the left elbow's swivel. Searched with his own arms and body (work\hold): across his front, butt by the right armpit, muzzle before the left hip; and low ready on the knee.
        private static readonly float[][] round_ = { new[] { 0.281f, 0.287f, 0.197f, 39.5f, 70.7f, 38.7f, -3.6f } };
        private const int Carry = 0;

        private static Quaternion Barrel(float below, float left, float roll)
        {
            float e = below * Mathf.Deg2Rad, a = left * Mathf.Deg2Rad, c = Mathf.Cos(e), s = Mathf.Sin(e); var m = new Vector3(-Mathf.Sin(a) * c, -s, Mathf.Cos(a) * c); return Pose.Look(Turn.By(m, roll) * new Vector3(Mathf.Sin(a) * s, -c, -Mathf.Cos(a) * s), m);
        }
        private float elbowL, elbowR;
        /// <summary>From the rope to the rifle: the right hand goes straight down to the grip, the left one to the post in front, and both bring it up across his front. after: s since his boots came down.</summary>
        private void Arms(Quaternion F, float after, float pace, float breath, float idle)
        {
            Quaternion c = pose.ChestTurn; Vector3 chest = pose.ChestAt, T = Now == Phase.Land ? Rope(Hands - 0.2f) - Rope(Hands + 0.15f) : lastT; lastT = T; float first = letGo + 0.06f + late, u = Turn.Ease(after, first + 0.16f, first + 0.72f);
            float[] h = round_[Carry]; elbowR = 6f; elbowL = h[6]; Slung(1f);
            if (u > 0f)
            {
                // Round before his belly, the muzzle always down.
                float sway = 0f, dip = 0f, off = Mathf.Sin(Mathf.PI * u); if (Now == Phase.Clear) { float full = Turn.Ease(pace, 0.8f, 3f) * u; dip = -0.011f * full * (1f + run.Beat(t, 0.2f)); sway = 3f * full * run.Beat(t, 0.35f); }
                pose.Rifle = Turn.Mix(pose.Rifle, new Vector3(h[0], h[1] + dip, h[2]), u) + new Vector3(0f, 0f, 0.10f * off); pose.RifleTurn = Turn.Nod(-12f * off) * Turn.Mix(pose.RifleTurn, Barrel(h[3] + sway, h[4], h[5]), u);
                // The knee is on the ground: low ready, or up to the eye; the muzzle over the thigh that comes up meanwhile.
                float up2 = Now == Phase.Guard ? Mathf.Max(stood + run.Down[run.Steps - 1], first + 0.72f) : 99f, k2 = Turn.Ease(after, up2, up2 + 0.6f), k3 = aims ? Turn.Ease(after, up2 + 0.35f, up2 + 1.15f) : 0f; 
                if (k2 > 0f) { pose.Rifle = Turn.Mix(pose.Rifle, kneel.Butt, k2); pose.RifleTurn = Turn.Mix(pose.RifleTurn, Low(c, F, idle), k2) * Turn.Nod(-14f * Mathf.Sin(Mathf.PI * k2)); elbowL = Turn.Mix(elbowL, kneel.ElbowL, k2); elbowR = Turn.Mix(elbowR, kneel.ElbowR, k2); }
                if (k3 > 0f) { pose.Rifle = Turn.Mix(pose.Rifle, handsAt, k3); pose.RifleTurn = Turn.Mix(pose.RifleTurn, Turn.Back(c) * F * Turn.Round(idle * 9f * Glance(age * 0.3f, 9)) * ready, k3); elbowL = Turn.Mix(elbowL, -5f, k3); elbowR = Turn.Mix(elbowR, 30f, k3); }
                pose.Rifle += new Vector3(0f, 0.004f * breath * u, 0f);
            }
            for (int q = 0; q < 2; q++)
            {
                float e = q == 0 ? 1f : -1f, st = Now == Phase.Clear ? e * stride / 8f : 0f; Vector3 shoulder = chest + c * (Figure.Rest[Figure.Arm[q]] - Figure.Rest[2]);
                pose.Hand[q] = shoulder + F * new Vector3(0.09f * e, -0.31f + 0.08f * st * st, 0.12f + 0.16f * st); pose.Swivel[q] = 10f; Loose(pose, q, shoulder, c, F * new Vector3(-e, 0f, 0f)); pose.Bend[q] = 42f; pose.Tip[q] = 38f; pose.Shrug[q] = Turn.O;
                keep[1 + q] = 0f; keep[3 + q] = 0f; float lets = letGo - (q == far ? 0.16f : 0f), hold = 1f - Turn.Ease(after, lets, lets + 0.32f);
                if (hold > 0f) { float open = pose.Bend[q], tip = pose.Tip[q]; Grasp(other, q, fists[q], Shoulder(pose, q), c, bearing, T); if (hold < 1f) other.HandTurn[q] = held[q]; else held[q] = other.HandTurn[q]; pose.MixArm(pose, other, q, hold); if (hold < 1f) { Ahead(q, shoulder, c, hold); float k = Turn.Ease(hold, 0.55f, 1f); pose.Bend[q] = Turn.Mix(Turn.Mix(open, 10f, Mathf.Sin(Mathf.PI * hold)), other.Bend[q], k); pose.Tip[q] = Turn.Mix(Turn.Mix(tip, 10f, Mathf.Sin(Mathf.PI * hold)), other.Tip[q], k); } }
                float take = q == 0 ? Turn.Ease(after, first, first + 0.30f) : Turn.Ease(after, first + 0.26f, first + 0.74f); Grips[q] = take >= 1f; if (take <= 0f) continue;
                float bend = pose.Bend[q], end = pose.Tip[q]; Rifled(q, chest, c); pose.MixArm(pose, other, q, take); if (take < 1f) { float k = Turn.Ease(take, 0.6f, 1f), o = Turn.Ease(take, 0f, 0.6f); pose.Bend[q] = Turn.Mix(Turn.Mix(bend, 12f, o), other.Bend[q], k); pose.Tip[q] = Turn.Mix(Turn.Mix(end, 12f, o), other.Tip[q], k); }
            }
            keep[0] = 0f; if (after >= letGo) OnRope = false; if (!Clear && (Now == Phase.Guard || after >= letGo + 0.5f)) Clear = true;
        }
        internal readonly bool[] Grips = new bool[2];      // right, left: the hand is closed on the rifle
        private Vector3 lastT = Turn.Y; private readonly Quaternion[] held = { Turn.None, Turn.None };      // how the hand was turned when it let go
        /// <summary>A hand on its way from the rope goes round before the chest, not through the shoulder.</summary>
        private void Ahead(int q, Vector3 shoulder, Quaternion c, float much)
        {
            Vector3 f = c * Turn.Z; float d = 0.22f - Vector3.Dot(pose.Hand[q] - shoulder, f); pose.Hand[q] += f * (0.5f * (d + Mathf.Sqrt(d * d + 0.0036f)) * Turn.Ease(1f - much, 0f, 0.3f) * Turn.Ease(much, 0f, 0.5f));
        }

        /// <summary>What each hand has of the rifle, in its frame: the right one the pistol grip, the left one the upright post in front, 22 cm ahead of it and as thick as a fist closes on; along: towards the thumb, up to the barrel.</summary>
        internal static void Bar(int q, out Vector3 at, out Vector3 along) { at = q == 0 ? new Vector3(0f, 0.378f, 0.043f) : new Vector3(0.003f, 0.597f, 0.085f); along = q == 0 ? new Vector3(0f, 0.174f, -0.985f) : new Vector3(0f, 0.05f, -1f); }
        private void Rifled(int q, Vector3 chest, Quaternion c)
        {
            Bar(q, out Vector3 at, out Vector3 along); Quaternion r = c * pose.RifleTurn; Vector3 b = chest + c * pose.Rifle + r * at, s = chest + c * (Figure.Rest[Figure.Arm[q]] - Figure.Rest[2]), d = b - s; along = r * along; float n = d.magnitude; d *= 0.05f * Mathf.Max(0f, Mathf.Min(1f, (n - 0.35f) / 0.15f)) / n; s += d; other.Shrug[q] = Turn.Back(c) * d; other.Swivel[q] = q == 0 ? elbowR : elbowL;
            Vector3 w = b; for (int i = 0; i < 3; i++) { Vector3 end = w, u = Pose.Unit(b - Stance.Joint(Figure.Arms[q], s, ref end, Stance.Elbow(q, c, w - s, other.Swivel[q]), out _)); other.HandTurn[q] = Figure.Grip(q, b, along, u, out w); } other.Hand[q] = w; other.Bend[q] = Figure.Fist; other.Tip[q] = Figure.FistTip;
        }

        // --- the rope is gone

        private void Fall()
        {
            hipV.y -= G * dt; hip += hipV * dt; float w = Turn.Ease(t, 0f, 0.4f); Quaternion T = was.HipTurn * Turn.Nod(-55f * t * t / (t + 0.3f)); Spread(T, w, 1f);
            if (world.Ground(hip + Turn.Y * 0.5f, 60f, out Vector3 g, out Vector3 n)) { Above(g.y); if (hip.y - g.y < 0.5f) { was.Copy(pose); for (int q = 0; q < 2; q++) { was.Hand[q] -= pose.Hip; was.Foot[q] -= pose.Hip; } was.Hip = Turn.O; Now = Phase.Lying; t = 0f; ground = g.y; slope = n; height = hip.y; heightV = Mathf.Max(hipV.y, -14f * (hip.y - g.y - 0.13f)); } }
        }
        private void Spread(Quaternion T, float w, float wild)
        {
            other.Hip = hip; other.HipTurn = T; other.Spine = Turn.Nod(8f + 10f * wild * Noise(age * 2f, 12)); other.Chest = Turn.Nod(6f) * Turn.Round(14f * wild * Noise(age * 2f, 13)); other.Head = Turn.Nod(14f); other.Rifle = was.Rifle; other.RifleTurn = was.RifleTurn; Quaternion c = other.ChestTurn; Vector3 chest = other.ChestAt;
            for (int q = 0; q < 2; q++)
            {
                float e = q == 0 ? 1f : -1f; Vector3 s = chest + c * (Figure.Rest[Figure.Arm[q]] - Figure.Rest[2]); other.Hand[q] = s + c * new Vector3(e * (0.30f + 0.08f * Noise(age * 3f, 14 + q)), 0.12f + 0.2f * Noise(age * 2.7f, 16 + q), 0.24f + 0.1f * Noise(age * 3f, 18 + q)); other.HandTurn[q] = Figure.Hand(q, c * new Vector3(e * 0.6f, 0.3f, 0.7f), c * new Vector3(-0.3f * e, -0.8f, 0.4f)); other.Swivel[q] = 15f; other.Bend[q] = 20f; other.Tip[q] = 16f; other.Shrug[q] = Turn.O;
                other.Foot[q] = hip + T * new Vector3(e * 0.16f, -0.60f + 0.08f * Noise(age * 2.5f, 20 + q), 0.18f + 0.22f * Noise(age * 2.2f, 22 + q)); other.FootTurn[q] = T * Turn.Nod(24f); other.Knee[q] = new Vector3(e * 0.35f, 0.2f, 1f);
            }
            Since(w);
        }
        private void Since(float w)
        {
            was.Hip = hip; for (int q = 0; q < 2; q++) { was.Hand[q] += hip; was.Foot[q] += hip; } pose.Mix(was, other, w, w, w, w, w, w); pose.Hip = hip; for (int q = 0; q < 2; q++) { was.Hand[q] -= hip; was.Foot[q] -= hip; } Keep(0f, 0f, 0f, 0f);
        }
        private void Above(float y) { for (int q = 0; q < 2; q++) { if (pose.Foot[q].y < y + 0.10f) pose.Foot[q].y = y + 0.10f; if (pose.Hand[q].y < y + 0.06f) pose.Hand[q].y = y + 0.06f; } }

        private void Lie()
        {
            Turn.Pull(ref height, ref heightV, ground + 0.135f, 14f, dt); hipV *= Mathf.Exp(-dt * 7f); hip.x += hipV.x * dt; hip.z += hipV.z * dt; hip.y = height; float w = Turn.Ease(t, 0f, 0.6f); Vector3 f = was.HipTurn * Turn.Z; f.y = 0f; f = Pose.Unit(f); f = Pose.Unit(f - slope * Vector3.Dot(f, slope)); Quaternion T = Pose.Look(slope, f * -1f) * Turn.Round(12f);
            Vector3 x = T * Turn.X; other.Hip = hip; other.HipTurn = T; other.Spine = Turn.Nod(3f); other.Chest = Turn.Round(-5f); other.Head = Turn.Nod(4f) * Turn.Round(28f); other.Rifle = was.Rifle; other.RifleTurn = was.RifleTurn; Quaternion c = other.ChestTurn; Vector3 chest = other.ChestAt;
            for (int q = 0; q < 2; q++)
            {
                float e = q == 0 ? 1f : -1f; Vector3 s = chest + c * (Figure.Rest[Figure.Arm[q]] - Figure.Rest[2]); other.Hand[q] = s + x * (e * (q == 0 ? 0.38f : 0.28f)) + f * (q == 0 ? -0.16f : 0.30f) - slope * 0.05f; other.HandTurn[q] = Figure.Hand(q, x * e + f * (q == 0 ? -0.5f : 0.9f), slope); other.Swivel[q] = 40f; other.Bend[q] = 32f; other.Tip[q] = 26f; other.Shrug[q] = Turn.O;
                other.Foot[q] = hip + f * (q == 0 ? 0.75f : 0.56f) + x * (e * (q == 0 ? 0.20f : 0.26f)) - slope * 0.035f; other.FootTurn[q] = T * Turn.Round(e * 38f) * Turn.Nod(24f); other.Knee[q] = new Vector3(e * 0.8f, 0f, 0.7f);
            }
            Since(w); Above(ground);
        }
    }
}
