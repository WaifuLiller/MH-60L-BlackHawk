using System;
using UnityEngine;

namespace HeliKit
{
    /// <summary>Numbers of the rope hover. Chosen by flying it in MH60\tools\hoversim (the game's flight code offline).</summary>
    internal static class HoverSettings
    {
        internal static bool Works = true;      // false where our hook into the game's hover failed: then the game's own would run in our place, and nothing would throw the ropes or let go
        internal static bool On = true;
        internal static float Slow = 1.9f;          // m/s2 it brakes with
        internal static float Ease = 0.9f;          // 1/s: how gently the speed it means to have comes to its end
        internal static float Soft = 2.5f;          // 1/s: how gently it begins to brake or to go
        internal static float Forget = 0.5f;        // 1/s: on the way, how fast it lets go of ground it lost
        internal static float Come = 0.35f;         // 1/s: how hard the spot pulls back; soft, so that it sways instead of standing nailed down
        internal static float Back = 1f;            // m/s at most on the way back
        internal static float Hold = 1.2f;          // 1/s: from a wrong speed to a lean against it
        internal static float Learn = 0.2f;         // 1/s2: how fast it learns the lean that wind and load ask for
        internal static float Lean = 2.6f;          // m/s2 of push by leaning, on top of the learnt one
        internal static float Turn = 3f;            // 1/s: how fast it takes up a lean
        internal static float Nudge = 1.5f;         // m/s at full stick
        internal static float Dead = 0.12f;         // share of the stick that does nothing: a mouse stick never quite stands in the middle
        internal static float Pedal = 0.35f;        // rad/s at full pedal
        internal static float Lever = 14f;          // m of height for the whole lever
        internal static float Near = 0.5f;          // 1/s: from a wrong height to a climb
        internal static float Grip = 0.12f;         // lever for each m/s of wrong climb
        internal static float Trim = 0.06f;         // the same for each second that it stays wrong
        internal static float Follow = 0.25f;       // Trim while leaving: levelling out or picking up speed the rotor needs another lever, and that is the one it hands back
        internal static float Climb = 1f;           // m/s
        internal static float Low = 5f, High = 13f; // m over the ground, as the game counts it
        internal static float Still = 0.5f;         // m/s: slow enough for the ropes
        internal static float Let = 1.2f;           // s in which it hands back
        internal static float Break = 3f;           // s of full stick one way that switch it off
        internal static float Away = 3.2f;          // m/s2: how hard a stick still held after that may lean it, about 18 degrees
        internal static float Yield = 0.018f;       // rad for each kNm by which men pull it over: the hands on the stick give way a little and bring it back, else nobody would see it
        internal static float Slide = 0.4f;         // of the pull of that lean to the side that is left, so that it also slides a little that way before it is fetched back
        internal static float Bob = 1f;             // how much it comes up when a man lets go: his weight is gone and the lever follows late
        internal static float Late = 1.1f;          // s: how late
        internal static float Drift = 1f;           // how much it wanders about its spot, see HoverDrift; 0: stands nailed down
        internal static float Beat = 2.4f;          // rad/s: how fast it goes over and rocks back
        internal static float Damp = 0.38f;         // of what would stop it at once
        internal static float Rescue = 3f;          // m/s it climbs at when the ground comes too near
    }

    /// <summary>
    /// Holds a helicopter over a spot. Knows nothing of the game, so that the same code flies in the simulation: a step takes speeds and directions and gives stick, pedals and lever for the game's fly-by-wire.
    /// The spot is kept as the way from here to there, less what was flown since. So it does not matter when the game moves its world, nor that a ship's deck moves.
    /// </summary>
    internal sealed class HoverHold
    {
        internal struct Air { public Vector3 Speed, Turning, Right, Up, Ahead, Rates; public float Height; }      // speed over what is below, m/s; turning in the helicopter's own axes, rad/s; its axes; the fly-by-wire's rad/s at full stick; m over the ground
        internal struct Hands { public float Pitch, Roll, Yaw, Lever; }                                           // forwards, right, right: positive

        internal bool Settled { get; private set; }      // it has a spot
        internal float Off => new Vector2(way.x, way.z).magnitude;
        internal float Moving { get; private set; }
        internal bool Calm => gain.sqrMagnitude < 0.12f; // neither braking nor setting off, so the nose is about where it stays
        /// <summary>Good for the ropes: standing, or sliding no faster than the stick may ask for, with the braking over. Not at full stick, which is about to leave.</summary>
        internal bool Steady => Calm && Forced <= 0f && Moving < (sliding ? Mathf.Max(HoverSettings.Still, HoverSettings.Nudge + 0.4f) : HoverSettings.Still);
        internal float Lever => learnt;                  // what holds the height, without what it is just putting right
        internal float Forced { get; private set; }      // s of full stick one way
        /// <summary>Leaving: the stick no longer moves the spot but leans the helicopter, until it is let go. Held, it would else become a turning rate and roll it over.</summary>
        internal bool Going;
        /// <summary>The hands' lever is put somewhere else for them: no wish for another height.</summary>
        internal void Regrip() => wasLever = float.NaN;

        private Vector3 way, wish, gain, lean, nose, forced, push; private float learnt, wasLever, target; private bool follows, sliding;

        internal HoverHold(Air a, float lever)
        {
            // Of the lean it flies with, a little is the first guess at what wind and load ask for; more may be a turn. The speed it has is where the braking starts, and a lever out of place is not taken over.
            wish = Flat(a.Speed); lean = Flat(a.Up) / Mathf.Max(a.Up.y, 0.5f) * 9.81f; lean = Vector3.ClampMagnitude(lean, 1f); nose = Flat(a.Ahead).normalized; learnt = Mathf.Clamp(lever, 0.5f, 0.8f); wasLever = float.NaN;
            way.y = Mathf.Clamp(a.Height, HoverSettings.Low, HoverSettings.High) - a.Height;
        }

        /// <summary>kNm to the right (x) and forwards (y) by which the men on the ropes and in the doors pull it over.</summary>
        internal Vector2 Pull;
        /// <summary>kg the rotor has to carry, without a man from when he lets go. 0: not known.</summary>
        internal float Carried;
        private float known, bob, bobbing; private Vector2 sway, swaying; private readonly HoverDrift drift = new HoverDrift();
        /// <summary>m/s2 that belong to it. In a real one the rotor's disc stays level and the body hangs tilted below it; here the rotor is fixed to the body and would drag it off its spot.</summary>
        internal Vector3 Level { get; private set; }

        /// <summary>men: somebody hangs on a rope, so it moves at half the speed.</summary>
        internal Hands Step(Air a, Hands hands, bool men, float dt)
        {
            Vector3 v = Flat(a.Speed), ahead = Flat(a.Ahead).normalized, right = new Vector3(ahead.z, 0f, -ahead.x); Moving = v.magnitude;

            // The stick asks for a speed, gently near its middle.
            var stick = new Vector2(hands.Roll, hands.Pitch); float much = Mathf.Min(stick.magnitude, 1f); Vector3 to = (ahead * stick.y + right * stick.x).normalized;
            bool firm = much > 0.85f && (Moving < 2.5f || Vector3.Dot(to, v) > 0f);      // pulling back while it still brakes is helping, not leaving
            if (!firm || Vector3.Dot(to, forced) < 0.7f) Forced = 0f; if (firm) Forced += dt; forced = firm ? to : Vector3.zero;
            much = Mathf.InverseLerp(HoverSettings.Dead, 1f, much); bool nudged = sliding = much > 0f; Vector3 want = Vector3.zero;
            if (nudged) { stick = stick.normalized * (much * (0.4f + 0.6f * much) * HoverSettings.Nudge * (men ? 0.5f : 1f)); want = ahead * stick.y + right * stick.x; }

            // The speed it means to have goes softly over into the wanted one: no jolt at the start, and the nose is down again when it stands. The lean for that is given at once, so nothing has to be put right afterwards.
            gain += (Vector3.ClampMagnitude((want - wish) * HoverSettings.Ease, HoverSettings.Slow) - gain) * Mathf.Min(HoverSettings.Soft * dt, 1f); wish += gain * dt;
            // The spot goes along with that speed. On the way what is missing is forgotten bit by bit, so that it does not hurry after it.
            Settled = !nudged && wish.sqrMagnitude < 0.01f && (Settled || Moving < 0.5f); float keep = Going ? 0f : Settled ? 1f : 1f - Mathf.Min(HoverSettings.Forget * dt, 1f);
            drift.Step(ahead, Going || !Settled ? 0f : men ? 0.8f : 1f, dt); Vector3 own = Flat(drift.Speed);      // with men on the ropes his hands are quieter
            way.x = way.x * keep + (wish.x + own.x - v.x) * dt; way.z = way.z * keep + (wish.z + own.z - v.z) * dt; Vector3 wrong = wish + own + Vector3.ClampMagnitude(Flat(way) * HoverSettings.Come, HoverSettings.Back) - v;
            if (wrong.sqrMagnitude < 2.25f || Vector3.Dot(lean, wrong) < 0f) lean = Vector3.ClampMagnitude(lean + wrong * (HoverSettings.Learn * dt), 3f);
            if (Going)
            {
                Vector3 held = Vector3.ClampMagnitude(ahead * hands.Pitch + right * hands.Roll, 1f), way1 = held.normalized; float fast = Vector3.Dot(ahead, way1) > 0.7f ? 18f : 8f;
                push = Vector3.MoveTowards(push, held * (HoverSettings.Away * Mathf.Clamp01(1.3f - Vector3.Dot(v, way1) / fast)), 6f * dt); wish = v; gain = Vector3.zero;
            }
            else push = gain + Flat(drift.Gain) + Vector3.ClampMagnitude(wrong * HoverSettings.Hold, HoverSettings.Lean);
            // It gives way under them. The nose half as much: the body is long.
            Vector2 over = Vector2.ClampMagnitude(new Vector2(Pull.x, Pull.y * 0.5f) * HoverSettings.Yield, 0.06f); swaying += ((over - sway) * (HoverSettings.Beat * HoverSettings.Beat) - swaying * (2f * HoverSettings.Damp * HoverSettings.Beat)) * dt; sway += swaying * dt; Level = (right * sway.x + ahead * sway.y) * (-9.81f * (1f - HoverSettings.Slide));
            Vector3 lift = (Vector3.up * 9.81f + lean + push + (right * sway.x + ahead * sway.y) * 9.81f).normalized, tip = Vector3.Cross(a.Up, lift);
            Hands o; o.Pitch = Mathf.Clamp(Vector3.Dot(tip, a.Right) * HoverSettings.Turn / a.Rates.x, -1f, 1f); o.Roll = Mathf.Clamp(-Vector3.Dot(tip, a.Ahead) * HoverSettings.Turn / a.Rates.z, -1f, 1f);

            // The pedals turn the heading it keeps.
            float pedal = Mathf.Abs(hands.Yaw) > HoverSettings.Dead ? hands.Yaw * HoverSettings.Pedal : 0f; pedal += drift.Turn; float d = pedal * dt; nose = (nose + new Vector3(nose.z, 0f, -nose.x) * d).normalized;
            o.Yaw = Mathf.Clamp((Vector3.Cross(ahead, nose).y * 0.8f + pedal) / a.Rates.y, -0.4f, 0.4f);

            // What it is lighter by than his hand knows lifts it a little; it floats up and is brought back.
            if (Carried > 0f) { if (known <= 0f || Going) known = Carried; known += (Carried - known) * Mathf.Min(dt / HoverSettings.Late, 1f); } float more = known > 0f ? Mathf.Clamp((known / Carried - 1f) * 9.81f, -0.4f, 0.4f) * HoverSettings.Bob - 1.2f * 1.2f * bob - 1.7f * bobbing : 0f; bobbing += more * dt; bob += bobbing * dt; float rises = drift.Speed.y + bobbing;

            // Moving the lever moves the height, wherever it stood. On the way over uneven ground it keeps its height over that; standing it keeps the height itself.
            float moved = float.IsNaN(wasLever) ? 0f : (hands.Lever - wasLever) * HoverSettings.Lever; wasLever = hands.Lever; way.y += moved + (rises - a.Speed.y) * dt; target += moved;
            bool along = nudged || !Settled; if (along) { if (!follows) target = a.Height + way.y; way.y += Mathf.Clamp(target - a.Height - way.y, nudged ? -2f : 0f, 2f) * dt; } follows = along;
            // Only while it is being moved: next to the edge of a roof the ground below jumps by metres, and it must not go after it.
            if ((along || moved != 0f) && !Going) { way.y = Mathf.Clamp(way.y, HoverSettings.Low - a.Height, Mathf.Max(HoverSettings.High - a.Height, 0f)); target = Mathf.Clamp(target, HoverSettings.Low, HoverSettings.High); }
            way.y = Mathf.Max(way.y, HoverSettings.Low - 2f - a.Height);
            float up = Going ? 4f : Mathf.Lerp(HoverSettings.Rescue, HoverSettings.Climb, a.Height - HoverSettings.Low + 2f), rise = Mathf.Clamp(way.y * HoverSettings.Near, Going ? -2f : -HoverSettings.Climb, up) + rises - a.Speed.y; learnt = Mathf.Clamp01(learnt + rise * (Going ? HoverSettings.Follow : HoverSettings.Trim) * dt); o.Lever = Mathf.Clamp01(learnt + rise * HoverSettings.Grip + drift.Lever + HoverDrift.Needs(bobbing, more));
            return o;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
