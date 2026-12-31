using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace HeliKit
{
    /// <summary>The soldier's bones: names, places at rest and how he sits in each seat (interior files soldier.rig and soldier_seats.txt). No engine calls in here or in Roper.cs.</summary>
    internal static class Figure
    {
        internal const int Bones = 21;
        internal static readonly string[] Names = { "pelvis", "spine", "chest", "head", "thighR", "shinR", "footR", "thighL", "shinL", "footL", "uarmR", "farmR", "handR", "uarmL", "farmL", "handL", "rifle", "fingR", "tipR", "fingL", "tipL" };
        internal const int Pelvis = 0, Spine = 1, Chest = 2, Head = 3, Rifle = 16;
        internal static readonly int[] Thigh = { 4, 7 }, Arm = { 10, 13 }, Finger = { 17, 19 };      // right, left
        internal static Vector3[] Rest;
        internal static readonly Dictionary<string, Pose.Joint[]> Seats = new Dictionary<string, Pose.Joint[]>();
        internal const float Sole = 0.097f, Ball = 0.13f;                                             // m: the sole under the ankle, the ball of the foot ahead of it

        /// <summary>Two bones from joint i on: how long they are and, from the figure at rest, along which way each of them lies and to which side they are bent.</summary>
        internal struct Limb { internal int At; internal float Upper, Lower; internal Quaternion UpperBack, LowerBack; internal Vector3 LowerAlong; }
        internal static readonly Limb[] Arms = new Limb[2], Legs = new Limb[2];
        /// <summary>The hand at rest: from the wrist to the finger tips, where the palm looks, and the line the fingers bend about.</summary>
        internal static readonly Vector3[] Along = { Pose.Unit(new Vector3(-0.025f, -0.045f, 0.12f)), Pose.Unit(new Vector3(0.025f, -0.065f, 0.13f)) }, Palm = { Pose.Unit(new Vector3(-1f, 0f, -0.2f)), Pose.Unit(new Vector3(0f, -0.9f, -0.43f)) }, Curl = new Vector3[2];
        private static readonly Quaternion[] handBack = new Quaternion[2], gripBack = new Quaternion[2];
        /// <summary>A bar in the fist, in the hand's frame (E:\UH60\soldier\grip.py, the glove closed round the 44 mm rope): the place of its middle, which way it runs out at the thumb, and what the fingers bend about.</summary>
        private static readonly Vector3[] bar = { new Vector3(-0.0338f, -0.0087f, 0.0227f), new Vector3(0.0141f, -0.0454f, 0.0039f) }, thumb = { new Vector3(0.4952f, 0.8604f, 0.12f), new Vector3(0.8633f, 0.3182f, -0.3918f) }, hinge = { new Vector3(-0.5752f, -0.6431f, -0.5055f), new Vector3(0.9751f, 0.2195f, 0.0325f) };
        internal const float Fist = 60.9f, FistTip = 56.9f;      // degrees of the two finger joints then

        /// <summary>Lines "seat bone px py pz qx qy qz qw", model frame; rest: the bones' places at rest in Names' order.</summary>
        internal static void Read(string[] seatsTxt, Vector3[] rest)
        {
            Rest = rest; Seats.Clear();
            foreach (string line in seatsTxt)
            {
                string[] w = line.Split((char[])null, System.StringSplitOptions.RemoveEmptyEntries);
                if (w.Length != 9 || w[0][0] == '#') continue;
                if (!Seats.TryGetValue(w[0], out Pose.Joint[] seat)) Seats[w[0]] = seat = new Pose.Joint[Bones];
                float F(int i) => float.Parse(w[i], CultureInfo.InvariantCulture);
                seat[System.Array.IndexOf(Names, w[1])] = new Pose.Joint(new Vector3(F(2), F(3), F(4)), new Quaternion(F(5), F(6), F(7), F(8)));
            }
            for (int q = 0; q < 2; q++)
            {
                Arms[q] = Read(Arm[q]); Legs[q] = Read(Thigh[q]);
                Vector3 d = Along[q], n = Pose.Unit(Palm[q] - d * Vector3.Dot(Palm[q], d)); Palm[q] = n; Curl[q] = Pose.Unit(hinge[q]); gripBack[q] = Turn.Back(Pose.Look(d - thumb[q] * Vector3.Dot(d, thumb[q]), thumb[q])); handBack[q] = Turn.Back(Pose.Look(d, n));
            }
        }
        private static Limb Read(int i)
        {
            Vector3 a = Rest[i], b = Rest[i + 1], c = Rest[i + 2], u = Pose.Unit(c - a), side = Pose.Unit(b - a - u * Vector3.Dot(b - a, u)), hinge = Vector3.Cross(side, u);
            return new Limb { At = i, Upper = (b - a).magnitude, Lower = (c - b).magnitude, UpperBack = Turn.Back(Pose.Look(b - a, Vector3.Cross(b - a, hinge))), LowerBack = Turn.Back(Pose.Look(c - b, Vector3.Cross(c - b, hinge))), LowerAlong = Pose.Unit(c - b) };
        }
        /// <summary>The turn of a hand whose fingers point along d and whose palm looks along n.</summary>
        internal static Quaternion Hand(int q, Vector3 d, Vector3 n) => Pose.Look(d, n) * handBack[q];
        /// <summary>The hand closed round a bar at this place that runs along (towards the thumb), the hand pointing ahead as far as the bar lets it. wrist: where the hand's joint then is.</summary>
        internal static Quaternion Grip(int q, Vector3 at, Vector3 along, Vector3 ahead, out Vector3 wrist) { along = Pose.Unit(along); Quaternion t = Pose.Look(ahead - along * Vector3.Dot(ahead, along), along) * gripBack[q]; wrist = at - t * bar[q]; return t; }
        internal static Vector3 Held(int q) => bar[q];
    }

    /// <summary>Turns without the engine.</summary>
    internal static class Turn
    {
        internal static readonly Vector3 X = new Vector3(1f, 0f, 0f), Y = new Vector3(0f, 1f, 0f), Z = new Vector3(0f, 0f, 1f), O = new Vector3(0f, 0f, 0f);
        internal static readonly Quaternion None = new Quaternion(0f, 0f, 0f, 1f);
        internal static Quaternion Back(Quaternion q) => new Quaternion(-q.x, -q.y, -q.z, q.w);
        internal static Quaternion By(Vector3 axis, float degrees) { float h = degrees * Mathf.Deg2Rad * 0.5f, s = Mathf.Sin(h); return new Quaternion(axis.x * s, axis.y * s, axis.z * s, Mathf.Cos(h)); }
        internal static Quaternion Nod(float d) => By(X, d);      // forward and down
        internal static Quaternion Round(float d) => By(Y, d);    // to his right
        internal static Quaternion Tilt(float d) => By(Z, d);     // to his left
        internal static Quaternion Mix(Quaternion a, Quaternion b, float t)
        {
            float d = a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w, u = 1f - t, v = t; if (d < 0f) { d = -d; v = -t; }
            if (d < 0.9995f) { float w = Mathf.Acos(d), s = 1f / Mathf.Sin(w); u = Mathf.Sin(u * w) * s; v = Mathf.Sin(t * w) * s * (v < 0f ? -1f : 1f); }
            var q = new Quaternion(a.x * u + b.x * v, a.y * u + b.y * v, a.z * u + b.z * v, a.w * u + b.w * v); float l = 1f / Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w); return new Quaternion(q.x * l, q.y * l, q.z * l, q.w * l);
        }
        /// <summary>How far it turns, degrees.</summary>
        internal static float Size(Quaternion q) => 2f * Mathf.Acos(Mathf.Min(1f, Mathf.Abs(q.w))) * Mathf.Rad2Deg;
        internal static Quaternion AtMost(Quaternion q, float degrees) { float s = Size(q); return s > degrees ? Mix(None, q, degrees / s) : q; }
        /// <summary>From one direction to another by the shortest way.</summary>
        internal static Quaternion FromTo(Vector3 a, Vector3 b) { a = Pose.Unit(a); b = Pose.Unit(b); Vector3 c = Vector3.Cross(a, b); float w = 1f + Vector3.Dot(a, b), l = 1f / Mathf.Sqrt(c.x * c.x + c.y * c.y + c.z * c.z + w * w + 1e-12f); return new Quaternion(c.x * l, c.y * l, c.z * l, w * l); }
        internal static Vector3 Mix(Vector3 a, Vector3 b, float t) => a + (b - a) * t;
        internal static float Mix(float a, float b, float t) => a + (b - a) * t;
        /// <summary>0 to 1 between a and b, starting and ending gently.</summary>
        internal static float Ease(float v, float a, float b) { float t = Mathf.Max(0f, Mathf.Min(1f, (v - a) / (b - a))); return t * t * (3f - 2f * t); }
        /// <summary>Pulled to a mark without swinging past it; exact for any step, w: 1/s.</summary>
        internal static void Pull(ref float x, ref float v, float to, float w, float dt) { float e = x - to, c = v + w * e, k = Mathf.Exp(-w * dt); x = to + (e + c * dt) * k; v = (v - w * c * dt) * k; }
        internal static void Pull(ref Vector3 x, ref Vector3 v, Vector3 to, float w, float dt) { Vector3 e = x - to, c = v + e * w; float k = Mathf.Exp(-w * dt); x = to + (e + c * dt) * k; v = (v - c * (w * dt)) * k; }
    }

    /// <summary>
    /// One posture as a small set of numbers: hips, turns of the trunk, and for each limb only where its end is and to which side it bends. These are what gets mixed; the bones come out of them at the very end (Bones), so that hands stay on
    /// the rope and boots on the ground however the rest is mixed. Index 0 is his right, 1 his left.
    /// </summary>
    internal sealed class Stance
    {
        internal Vector3 Hip; internal Quaternion HipTurn = Turn.None, Spine = Turn.None, Chest = Turn.None, Head = Turn.None;      // world; each on top of the one before
        internal readonly Vector3[] Hand = new Vector3[2], Foot = new Vector3[2], Knee = new Vector3[2], Shrug = new Vector3[2];      // wrist and ankle, world; where the knee points, in the hips' frame; how far the shoulder follows the arm, chest's frame
        internal readonly Quaternion[] HandTurn = { Turn.None, Turn.None }, FootTurn = { Turn.None, Turn.None };
        internal readonly float[] Swivel = new float[2], Bend = new float[2], Tip = new float[2];            // degrees: the elbow outwards from where it hangs by itself (Elbow); fingers
        internal readonly Vector3[] Out = new Vector3[2];                                                  // where the elbow points, chest's frame, for a hand that passes where the swivel is no good; zero: by the swivel
        internal Vector3 Rifle; internal Quaternion RifleTurn = Turn.None;                                   // in the chest's frame, from its joint

        internal Quaternion ChestTurn => HipTurn * Spine * Chest;
        internal Vector3 ChestAt { get { Vector3[] r = Figure.Rest; Quaternion s = HipTurn * Spine; return Hip + HipTurn * (r[1] - r[0]) + s * (r[2] - r[1]); } }

        internal void Copy(Stance s) => Mix(s, s, 0f, 0f, 0f, 0f, 0f, 0f);
        internal void Mix(Stance a, Stance b, float trunk, float armR, float armL, float legR, float legL, float rifle)
        {
            Hip = Turn.Mix(a.Hip, b.Hip, trunk); HipTurn = Turn.Mix(a.HipTurn, b.HipTurn, trunk); Spine = Turn.Mix(a.Spine, b.Spine, trunk); Chest = Turn.Mix(a.Chest, b.Chest, trunk); Head = Turn.Mix(a.Head, b.Head, trunk);
            MixArm(a, b, 0, armR); MixArm(a, b, 1, armL); MixLeg(a, b, 0, legR); MixLeg(a, b, 1, legL); Rifle = Turn.Mix(a.Rifle, b.Rifle, rifle); RifleTurn = Turn.Mix(a.RifleTurn, b.RifleTurn, rifle);
        }
        internal void MixArm(Stance a, Stance b, int q, float t)
        {
            Hand[q] = Turn.Mix(a.Hand[q], b.Hand[q], t); HandTurn[q] = Turn.Mix(a.HandTurn[q], b.HandTurn[q], t); Swivel[q] = Turn.Mix(a.Swivel[q], b.Swivel[q], t); Shrug[q] = Turn.Mix(a.Shrug[q], b.Shrug[q], t); Bend[q] = Turn.Mix(a.Bend[q], b.Bend[q], t); Tip[q] = Turn.Mix(a.Tip[q], b.Tip[q], t); Out[q] = t <= 0f ? a.Out[q] : t >= 1f ? b.Out[q] : Turn.O;
        }
        internal void MixLeg(Stance a, Stance b, int q, float t) { Foot[q] = Turn.Mix(a.Foot[q], b.Foot[q], t); FootTurn[q] = Turn.Mix(a.FootTurn[q], b.FootTurn[q], t); Knee[q] = Turn.Mix(a.Knee[q], b.Knee[q], t); }

        private static readonly Vector3[] easy = { Pose.Unit(new Vector3(-0.25f, -0.75f, 0.6f)), Pose.Unit(new Vector3(0.25f, -0.75f, 0.6f)) }, hangs = { new Vector3(0.62f, -0.40f, -0.68f), new Vector3(-0.62f, -0.40f, -0.68f) };
        /// <summary>Where the elbow points when the hand is out this way from the shoulder. It follows the arm round from its easy place, low in front of the body, by the shortest way; the one direction where that breaks is up and behind him, where no hand goes.</summary>
        internal static Vector3 Elbow(int q, Quaternion chest, Vector3 arm, float swivel)
        {
            Vector3 u = Pose.Unit(Turn.Back(chest) * arm), p = Turn.FromTo(easy[q], u) * hangs[q]; return chest * (Turn.By(u, q == 0 ? swivel : -swivel) * Pose.Unit(p - u * Vector3.Dot(p, u)));
        }

        /// <summary>The bones. habit: what the seat's own bones had beyond these numbers (Habit), kept for the trunk, each arm and each leg by keep[0..4], 0 to 1.</summary>
        internal void Bones(Pose.Joint[] to, Habit habit, float[] keep)
        {
            Vector3[] r = Figure.Rest; Quaternion t = HipTurn; Vector3 at = Hip; to[0] = new Pose.Joint(at, t);
            at += t * (r[1] - r[0]); t = t * Spine; to[1] = new Pose.Joint(at, t); at += t * (r[2] - r[1]); t = t * Chest; to[2] = new Pose.Joint(at, t); to[3] = new Pose.Joint(at + t * (r[3] - r[2]), t * Head); to[16] = new Pose.Joint(at + t * Rifle, t * RifleTurn);
            for (int q = 0; q < 2; q++)
            {
                Vector3 sh = at + t * (r[Figure.Arm[q]] - r[2] + Shrug[q]); Two(Figure.Arms[q], sh, Hand[q], Out[q] == Turn.O ? Elbow(q, t, Hand[q] - sh, Swivel[q]) : t * Out[q], HandTurn[q], 0.6f, q * 90f, to); int h = Figure.Arm[q] + 2, f = Figure.Finger[q]; Quaternion a = HandTurn[q] * Turn.By(Figure.Curl[q], Bend[q]), b = HandTurn[q] * Turn.By(Figure.Curl[q], Bend[q] + Tip[q]);
                to[f] = new Pose.Joint(to[h].At + HandTurn[q] * (r[f] - r[h]), a); to[f + 1] = new Pose.Joint(to[f].At + a * (r[f + 1] - r[f]), b);
                Two(Figure.Legs[q], Hip + HipTurn * (r[Figure.Thigh[q]] - r[0]), Foot[q], HipTurn * Knee[q], FootTurn[q], 0f, 0f, to);
            }
            if (habit != null) habit.Add(to, keep);
        }

        /// <summary>A limb of two bones from a to c, its middle joint towards pole. twist: how much of the hand's turning about the forearm the forearm does itself, as the real one's two bones do;
        /// middle: that turning with the thumb up, from which a hand turns 90 degrees either way (at rest the right palm looks inwards, the left one down).</summary>
        private static void Two(in Figure.Limb l, Vector3 a, Vector3 c, Vector3 pole, Quaternion end, float twist, float middle, Pose.Joint[] to)
        {
            Vector3 b = Joint(l, a, ref c, pole, out Vector3 side), hinge = Vector3.Cross(side, Pose.Unit(c - a));
            Quaternion lower = Pose.Look(c - b, Vector3.Cross(c - b, hinge)) * l.LowerBack; to[l.At] = new Pose.Joint(a, Pose.Look(b - a, Vector3.Cross(b - a, hinge)) * l.UpperBack);
            if (twist > 0f)
            {
                Quaternion x = Turn.Back(lower) * end; float p = x.x * l.LowerAlong.x + x.y * l.LowerAlong.y + x.z * l.LowerAlong.z, by = 2f * Mathf.Atan2(p, x.w) * Mathf.Rad2Deg; by -= 360f * Mathf.Floor((by - middle + 180f) / 360f);
                lower = lower * Turn.By(l.LowerAlong, by * twist);
            }
            to[l.At + 1] = new Pose.Joint(b, lower); to[l.At + 2] = new Pose.Joint(c, end);
        }

        /// <summary>The middle joint of a limb from a to c, bent towards pole; c comes back where the end really gets to.</summary>
        internal static Vector3 Joint(in Figure.Limb l, Vector3 a, ref Vector3 c, Vector3 pole, out Vector3 side)
        {
            Vector3 d = c - a; float n = d.magnitude; Vector3 u = d * (1f / Mathf.Max(n, 1e-5f)); float m = Mathf.Max(Mathf.Abs(l.Upper - l.Lower) + 0.02f, Mathf.Min(n, (l.Upper + l.Lower) * 0.9995f)); if (m != n) c = a + u * m;
            float k = (l.Upper * l.Upper - l.Lower * l.Lower + m * m) / (2f * m); side = Pose.Unit(pole - u * Vector3.Dot(pole, u)); return a + u * k + side * Mathf.Sqrt(Mathf.Max(l.Upper * l.Upper - k * k, 0f));
        }

        /// <summary>Reads the numbers out of finished bones.</summary>
        internal void Take(Pose.Joint[] b)
        {
            Hip = b[0].At; HipTurn = b[0].Turn; Spine = Turn.Back(b[0].Turn) * b[1].Turn; Chest = Turn.Back(b[1].Turn) * b[2].Turn; Head = Turn.Back(b[2].Turn) * b[3].Turn; Quaternion c = Turn.Back(b[2].Turn); Rifle = c * (b[16].At - b[2].At); RifleTurn = c * b[16].Turn;
            for (int q = 0; q < 2; q++)
            {
                int a = Figure.Arm[q], l = Figure.Thigh[q], f = Figure.Finger[q]; Hand[q] = b[a + 2].At; HandTurn[q] = b[a + 2].Turn; Foot[q] = b[l + 2].At; FootTurn[q] = b[l + 2].Turn; Vector3 u = b[a + 2].At - b[a].At, e = Elbow(q, b[2].Turn, u, 0f), side = Side(b, a); Swivel[q] = Mathf.Atan2(Vector3.Dot(Vector3.Cross(e, side), Pose.Unit(u)), Vector3.Dot(e, side)) * (q == 0 ? Mathf.Rad2Deg : -Mathf.Rad2Deg); Knee[q] = Turn.Back(HipTurn) * Side(b, l);
                Shrug[q] = c * (b[a].At - b[2].At) - (Figure.Rest[a] - Figure.Rest[2]); Bend[q] = About(b[a + 2].Turn, b[f].Turn, q); Tip[q] = About(b[f].Turn, b[f + 1].Turn, q);
            }
        }
        private static Vector3 Side(Pose.Joint[] b, int i) { Vector3 u = Pose.Unit(b[i + 2].At - b[i].At), m = b[i + 1].At - b[i].At; return Pose.Unit(m - u * Vector3.Dot(m, u)); }
        private static float About(Quaternion from, Quaternion to, int q) { Quaternion x = Turn.Back(from) * to; Vector3 c = Figure.Curl[q]; float p = x.x * c.x + x.y * c.y + x.z * c.z, w = x.w; if (w < 0f) { p = -p; w = -w; } return 2f * Mathf.Atan2(p, w) * Mathf.Rad2Deg; }
    }

    /// <summary>What a seat's bones have beyond a Stance's numbers: how each limb is turned about itself and where a joint sits a few millimetres off. With all of it kept the bones come out exactly as they were read.</summary>
    internal sealed class Habit
    {
        private readonly Vector3[] off = new Vector3[Figure.Bones]; private readonly Quaternion[] twist = new Quaternion[Figure.Bones];
        private static readonly int[] part = { 0, 0, 0, 0, 3, 3, 3, 4, 4, 4, 1, 1, 1, 2, 2, 2, 0, 1, 1, 2, 2 };      // which of keep's five each bone goes with
        internal Habit(Pose.Joint[] want, Pose.Joint[] got) { for (int i = 0; i < off.Length; i++) { Quaternion b = Turn.Back(got[i].Turn); off[i] = b * (want[i].At - got[i].At); twist[i] = b * want[i].Turn; } }
        internal void Add(Pose.Joint[] to, float[] keep)
        {
            for (int i = 0; i < off.Length; i++) { float k = keep[part[i]]; if (k <= 0f) continue; Pose.Joint j = to[i]; to[i] = new Pose.Joint(j.At + j.Turn * off[i] * k, j.Turn * (k >= 1f ? twist[i] : Turn.Mix(Turn.None, twist[i], k))); }
        }
    }
}
