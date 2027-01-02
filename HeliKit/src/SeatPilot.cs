using UnityEngine;

namespace HeliKit
{
    /// <summary>Numbers of the hands that fly while the player sits at a window gun. Chosen by flying them in MH60\tools\seatsim (the game's flight code offline).</summary>
    internal static class SeatPilotSettings
    {
        internal static float Slow = 8f;            // m/s: any slower when he sits down, and it stops and hovers
        internal static float Gain = 2.5f;          // m/s2: how fast the stick changes the speed
        internal static float Fastest = 54f, Aside = 5f;      // m/s ahead (level it reaches 58, and needs some power left to climb), and to the side or back in a hover
        internal static float Turning = 4f, Rate = 0.16f;     // m/s2 sideways and rad/s in a turn at full stick
        internal static float Lever = 40f;          // m of height for the whole lever
        internal static float Up = 7f, Down = 3f;   // m/s
        internal static float Catch = 2.5f;         // m/s2: how it ends a climb or a sink it is given
        internal static float Room = 14f;           // m kept over the ground on the way; it never comes down to that by itself when it began lower
        internal static float Tilt = 5.5f;          // m/s2 of lean at most, 29 degrees
        internal static float Slack = 0.88f, Least = 0.78f, Low = 0.1f;     // share of the rotor's proper speed below which the lever comes down, and at which only Low is left of it. With both engines and all of the lever it stays above the first
    }

    /// <summary>
    /// Keeps a helicopter doing what it did: hovering over its spot, or going on with its course, speed and height. The stick changes the speed and turns, the lever moves the height, so held to the side it circles.
    /// Knows nothing of the game, like HoverHold, whose numbers and way of leaning it shares.
    /// </summary>
    internal sealed class SeatPilot
    {
        internal float Speed { get; private set; }      // m/s ahead it means to have
        internal float Lever => Mathf.Min(learnt, most);      // no more than the rotor bears, or he would be handed a lever that stops it
        internal bool Weak => most < 1f;                // the rotor is losing its speed
        internal bool Failing => most < 0.9f;           // and by more than a hard climb with all it carries takes from it
        internal bool Hovers => Speed < 1f;
        private readonly HoverDrift drift = new HoverDrift(); private Vector3 way, wish, gain, lean, nose; private float learnt, wasLever = float.NaN, floor, most = 1f, going, ease; private bool stands;      // going: m/s up or down it had when he let go; that is caught at ease m/s2, not all at once with the lever

        internal SeatPilot(HoverHold.Air a, float lever)
        {
            nose = Flat(a.Ahead).normalized; Speed = Vector3.Dot(a.Speed, nose); if (Speed < SeatPilotSettings.Slow) Speed = 0f; Speed = Mathf.Min(Speed, SeatPilotSettings.Fastest);
            wish = Flat(a.Speed); lean = Vector3.ClampMagnitude(Flat(a.Up) / Mathf.Max(a.Up.y, 0.5f) * 9.81f, Speed > 0f ? 2.5f : 1f); learnt = Mathf.Clamp(lever, 0.3f, 0.9f); floor = Mathf.Clamp(a.Height, 3f, SeatPilotSettings.Room);
            going = Mathf.Clamp(a.Speed.y, -12f, 12f); ease = going < 0f ? Mathf.Max(SeatPilotSettings.Catch, going * going / (2f * Mathf.Max(a.Height - 8f, 1f))) : SeatPilotSettings.Catch;      // sinking near the ground: as hard as it takes
        }

        /// <summary>To a stop, and there it hovers.</summary>
        internal void Halt() => Speed = 0f;

        /// <summary>climb: m/s it takes to clear what lies ahead; below zero when nothing does. rotor: its speed, 1 as it should be.</summary>
        internal HoverHold.Hands Step(HoverHold.Air a, HoverHold.Hands hands, float climb, float rotor, float dt)
        {
            Vector3 v = Flat(a.Speed), ahead = Flat(a.Ahead).normalized; float fast = Mathf.InverseLerp(6f, 14f, Speed);

            // Ahead and back: the speed. Back at nothing it goes backwards as long as it is held. To the side: a turn, or a sidestep when it hovers. The pedals always turn it.
            float push = Dead(hands.Pitch), side = Dead(hands.Roll), pedal = Dead(hands.Yaw); Speed = Mathf.Clamp(Speed + push * SeatPilotSettings.Gain * dt, 0f, SeatPilotSettings.Fastest);
            float rate = fast * side * Mathf.Min(SeatPilotSettings.Rate, SeatPilotSettings.Turning / Mathf.Max(Speed, 1f)) + pedal * (1f - 0.7f * fast) * HoverSettings.Pedal, d = rate * dt;
            nose = Turn(nose, d).normalized; Vector3 right = new Vector3(nose.z, 0f, -nose.x); if (fast > 0f) { lean = Turn(lean, d); wish = Turn(wish, d * fast); }
            // Too steep to climb over: slower, until it can. Near its top speed no power is left to climb with.
            float can = Mathf.Lerp(SeatPilotSettings.Up, 2f, Mathf.InverseLerp(36f, SeatPilotSettings.Fastest, v.magnitude)); bool steep = climb > can; float may = steep ? Speed * Mathf.Pow(can / climb, 2f) : Speed;
            Vector3 want = nose * (may + (Speed <= 0f && push < 0f ? push * SeatPilotSettings.Aside : 0f)) + right * (side * (1f - fast) * SeatPilotSettings.Aside);

            gain += (Vector3.ClampMagnitude((want - wish) * HoverSettings.Ease, steep ? 4f : SeatPilotSettings.Gain) - gain) * Mathf.Min(HoverSettings.Soft * dt, 1f); wish += gain * dt;
            // Standing it keeps its spot; on the way the place does not matter, only the speed.
            bool still = want.sqrMagnitude < 0.01f && wish.sqrMagnitude < 0.01f; stands = still && (stands || v.sqrMagnitude < 0.25f); float keep = stands ? 1f : 1f - Mathf.Min(HoverSettings.Forget * dt, 1f);
            drift.Step(ahead, stands ? 0.5f : 0f, dt); Vector3 own = Flat(drift.Speed);      // less: he has to aim
            way.x = way.x * keep + (wish.x + own.x - v.x) * dt; way.z = way.z * keep + (wish.z + own.z - v.z) * dt; Vector3 wrong = wish + own + Vector3.ClampMagnitude(Flat(way) * HoverSettings.Come, HoverSettings.Back) - v;
            if (wrong.sqrMagnitude < 4f || Vector3.Dot(lean, wrong) < 0f) lean = Vector3.ClampMagnitude(lean + wrong * (HoverSettings.Learn * dt), 4f);
            Vector3 pull = Vector3.ClampMagnitude(lean + gain + Flat(drift.Gain) + right * (rate * fast * Vector3.Dot(wish, nose)) + Vector3.ClampMagnitude(wrong * HoverSettings.Hold, HoverSettings.Lean), SeatPilotSettings.Tilt);
            Vector3 lift = (Vector3.up * 9.81f + pull).normalized, tip = Vector3.Cross(a.Up, lift);
            HoverHold.Hands o; o.Pitch = Mathf.Clamp(Vector3.Dot(tip, a.Right) * HoverSettings.Turn / a.Rates.x, -1f, 1f); o.Roll = Mathf.Clamp(-Vector3.Dot(tip, a.Ahead) * HoverSettings.Turn / a.Rates.z, -1f, 1f);
            o.Yaw = Mathf.Clamp((Vector3.Cross(ahead, nose).y * 0.8f + rate) / a.Rates.y, -0.4f, 0.4f);

            // The height it had, over the sea and not over every hill, but never too near to what is below or ahead.
            float moved = float.IsNaN(wasLever) ? 0f : (hands.Lever - wasLever) * SeatPilotSettings.Lever; wasLever = hands.Lever; going = Mathf.MoveTowards(going, 0f, ease * dt); way.y += moved + (going + drift.Speed.y - a.Speed.y) * dt; if (moved != 0f && a.Height > 6f) floor = Mathf.Max(floor, 6f);
            way.y = Mathf.Max(way.y, floor - a.Height);
            float rise = Mathf.Clamp(way.y * HoverSettings.Near, -SeatPilotSettings.Down, SeatPilotSettings.Up); if (climb > rise) rise = Mathf.Min(climb, SeatPilotSettings.Up); rise += going + drift.Speed.y - a.Speed.y;
            // Without the power to hold the height, a lever pulled further only stops the rotor, and then nothing carries it at all: so it comes down with the rotor's speed. What is lost of the height is not fetched back.
            most = rotor < SeatPilotSettings.Slack ? Mathf.Lerp(SeatPilotSettings.Low, 1f, Mathf.InverseLerp(SeatPilotSettings.Least, SeatPilotSettings.Slack, rotor)) : 1f; if (Weak) { way.y = Mathf.Min(way.y, 0f); if (rise > 0f) dt = 0f; }
            learnt = Mathf.Clamp01(learnt + rise * HoverSettings.Trim * dt); o.Lever = Mathf.Min(Mathf.Clamp01(learnt / Mathf.Clamp(a.Up.y, 0.8f, 1f) + rise * HoverSettings.Grip + drift.Lever), most); return o;
        }

        private static float Dead(float x) => Mathf.Sign(x) * Mathf.InverseLerp(HoverSettings.Dead, 1f, Mathf.Abs(x));
        /// <summary>To the right, for small angles.</summary>
        private static Vector3 Turn(Vector3 v, float d) => new Vector3(v.x + v.z * d, v.y, v.z - v.x * d);
        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
