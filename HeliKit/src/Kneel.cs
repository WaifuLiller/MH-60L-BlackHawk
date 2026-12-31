using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// One way to be on the knee, for a man who keeps watch and does not shoot. After photographs of men at a short halt and the army's rifle manual (TC 3-22.9: low ready, butt in the shoulder, muzzle 30 to 45 degrees down): the hips stand over the rear knee, the front shin upright,
    /// the trunk leans a little, the head looks out over the rifle. Lengths in m, angles in degrees; ahead is where he faces. Sources: squad\holds\kneel_refs.md.
    /// </summary>
    internal sealed class Kneel
    {
        internal float Back, Ahead, WideR, WideL;      // the balls of the feet from under his hips as the last steps lay them: rear one behind, front one before him, each to its side
        internal float High, On;                       // the hips over the balls of the feet; further ahead than between those steps
        internal float Trunk, Spun, Twist;             // trunk leaning ahead; pelvis turned to the right, and the chest against it
        internal float KneeR, KneeL, KneeUp = 0.3f, Heel;      // how far the knees point outward, and the rear one up (below 0: down to the ground when he sits on his heel); the rear foot standing on its toes
        internal float Down, Left, Roll;               // the muzzle below level and to his left, the rifle rolled
        internal Vector3 Butt; internal float ElbowR, ElbowL;      // in the chest's frame; how far the elbows stand out
        internal float Looks, To;                      // his head goes this far to either side, about this place
        internal bool Aims;

        internal static readonly Kneel Main = new Kneel { Back = 0.33f, Ahead = 0.47f, WideR = 0.10f, WideL = 0.13f, High = 0.408f, Trunk = 6f, Spun = 16f, Twist = -4f, KneeR = -0.16f, KneeL = 0.30f, Heel = 66f, Down = 35f, Left = 8f, Roll = 0f, Butt = new Vector3(0.155f, 0.200f, 0.155f), ElbowR = 14f, ElbowL = -6f, Looks = 46f };
        /// <summary>Weight over the front foot, ready to go on.</summary>
        internal static readonly Kneel Forward = new Kneel { Back = 0.36f, Ahead = 0.46f, WideR = 0.10f, WideL = 0.13f, High = 0.408f, On = 0.05f, Trunk = 17f, Spun = 10f, Twist = -3f, KneeR = -0.14f, KneeL = 0.30f, Heel = 72f, Down = 25f, Left = 5f, Roll = 0f, Butt = new Vector3(0.155f, 0.200f, 0.155f), ElbowR = 14f, ElbowL = -6f, Looks = 40f };
        /// <summary>Sunk down on his heel, the rear knee turned out; rests.</summary>
        internal static readonly Kneel Sunk = new Kneel { Back = 0.33f, Ahead = 0.28f, WideR = -0.07f, WideL = 0.13f, High = 0.350f, On = -0.21f, Trunk = 15f, Spun = 30f, Twist = -10f, KneeR = 0.65f, KneeUp = -0.35f, KneeL = 0.75f, Heel = 62f, Down = 18f, Left = 14f, Roll = 0f, Butt = new Vector3(0.160f, 0.170f, 0.150f), ElbowR = 10f, ElbowL = -4f, Looks = 50f };
        /// <summary>Upright, the rifle well down, watches to the side.</summary>
        internal static readonly Kneel Aside = new Kneel { Back = 0.32f, Ahead = 0.46f, WideR = 0.08f, WideL = 0.14f, High = 0.412f, Trunk = 3f, Spun = 14f, Twist = -2f, KneeR = -0.10f, KneeL = 0.30f, Heel = 60f, Down = 52f, Left = 18f, Roll = 0f, Butt = new Vector3(0.150f, 0.210f, 0.155f), ElbowR = 8f, ElbowL = -8f, Looks = 28f, To = 42f };
        /// <summary>The rifle at his eye.</summary>
        internal static readonly Kneel Aiming = new Kneel { Back = 0.36f, Ahead = 0.46f, WideR = 0.10f, WideL = 0.13f, High = 0.408f, On = 0.03f, Trunk = 13f, Spun = 22f, Twist = 2f, KneeR = -0.18f, KneeL = 0.30f, Heel = 68f, Down = 25f, Left = 5f, Roll = 0f, Butt = new Vector3(0.155f, 0.200f, 0.155f), ElbowR = 14f, ElbowL = -6f, Looks = 14f, Aims = true };
        /// <summary>u: 0 to 1, his own number. Of fourteen men about six, three, three, one and one.</summary>
        internal static Kneel For(float u) => u < 0.44f ? Main : u < 0.65f ? Forward : u < 0.85f ? Sunk : u < 0.93f ? Aside : Aiming;
    }
}
