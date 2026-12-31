using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// After the first kneel: he gets up, goes to any place he is given (Move), kneels there and waits for the next. Trail finds the way, March makes the steps, Squad keeps the men off one another; here are the speed, the turns, the end and how he holds himself.
    /// </summary>
    internal sealed partial class Roper
    {
        /// <summary>None: he has not been sent. Moving: also while he still gets up. Arrived: he kneels, as near as asked. Cannot: he kneels at the nearest place he could get to. Halted: stopped by Halt.</summary>
        internal enum Going { None, Moving, Arrived, Cannot, Halted }
        internal Going Goes { get; private set; }
        /// <summary>Metres of way still before him, as far as he knows it: beyond what is found it is counted straight to the goal.</summary>
        internal float Left => Goes != Going.Moving || trail == null ? 0f : left + (trail.Ends ? 0f : Mathf.Sqrt(Sq(trail.Goal - spot)));
        /// <summary>Where he is on the ground, and how he moves, m/s; as the next step has it.</summary>
        internal Vector3 Spot => Now == Phase.Move && march != null ? march.Last.P + Turn.Y * march.Last.To.y : new Vector3(hip.x, ground, hip.z);
        internal Vector3 Speed => Now == Phase.Move && march != null ? march.Last.V : Turn.O;
        internal bool Settles => Now == Phase.Guard && Goes != Going.Moving || Now == Phase.Move && ends > 0 && downs;
        internal bool OnFoot => Now == Phase.Clear || Now == Phase.Guard || Now == Phase.Move;
        /// <summary>This foot stands on the ground (for the test).</summary>
        internal bool Stands(int q) => Now == Phase.Move && !still ? !march.Air[q] : Now == Phase.Guard ? q == 1 || tucks >= 1f : Now != Phase.Clear || !run.Air[q];
        internal Squad Band;      // the men he keeps clear of

        private Trail trail; private March march; private bool moved, called, resent, halts, still, faces, downs, shy;      // shy: his goal cannot be reached, though he has got to a place beside whoever is as near to it as one gets
        private int spots, asides; private float lastV, fits; private float near_, face, calls, left, went, spun, spunV, twisted, twistedV, lowT, aimT, calm, slow, gait, footing, again, climbs; private int rises, ends, brakes_, blocked; private Vector3 spot, target, blockedAt; private March.Kind close0, close1;
        private static float Sq(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.z * v.z);

        /// <summary>Go there; near: metres from it that will do. Any time after he has come down, also on his way: before the first kneel it waits until then. look: degrees he looks to when he kneels, or nothing: the way he came.</summary>
        internal void Move(Vector3 goal, float near = 1f, float? look = null)
        {
            if (Now >= Phase.Fall) return; if (trail == null) { trail = new Trail(world); march = new March { Rests = kneel }; } target = goal; near_ = Mathf.Max(0.6f, near); faces = look.HasValue; if (faces) face = look.Value; resent = Now == Phase.Move; called = !resent; halts = false; Goes = Going.Moving; calls = 0.05f + 0.5f * Mathf.Abs(Hash(seed * 0.1f + nth, 21)); blocked = asides = 0; shy = false; went = 0f; if (moved || Now == Phase.Guard) Seek();
        }
        /// <summary>He stops within a few steps and kneels.</summary>
        internal void Halt() { if (Goes != Going.Moving) return; Goes = Going.Halted; if (Now == Phase.Move) halts = true; called = resent = false; }

        private void Seek() { bool on = Now == Phase.Move; Vector3 from = on ? march.Last.To : (ball[0] + ball[1]) * 0.5f, up = on ? march.Last.Up : Turn.Y; Vector3 p = on ? march.Last.P : hip; p.y = from.y; spot = p; trail.To(p, up, target, near_); if (files) Files(p); left = 0f; }
        private void Shifts(Vector3 by) { target += by; spot += by; blockedAt += by; tuckFrom += by; tuckTo += by; trail?.Shift(by); march?.Shift(by); }

        private void Order()
        {
            if (!called || Goes != Going.Moving) return;
            // The first time only once he kneels as he should, with the rifle where it belongs.
            if (!moved) { if (Now != Phase.Guard || t < Mathf.Max(0f, letGo + 0.78f + late - stood - run.Down[run.Steps - 1]) + 2f) return; moved = true; lowT = 1f; aimT = aims ? 1f : 0f; calm = 1f; spun = kneel.Spun; twisted = twist; twistedV = twistV; spunV = 0f; stride = twist = 0f; Seek(); }
            trail.Step(dt); calls -= dt; if (calls <= 0f && tucks >= 1f && (trail.Ends || trail.Length > 3f)) { called = false; Now = Phase.Move; t = 0f; Off(0, 0.40f, 2); }
        }
        /// <summary>He sets off with this foot. up: 2 from the kneel, 1 from standing.</summary>
        private void Off(int foot, float leaves, int up)
        {
            still = false; rises = up; ends = 0; climbs = up == 2 ? 1f : 0f; gait = trail.Ends && trail.Length < 2.5f ? 0f : 1f; march.Begin(new Vector3(hip.x, height, hip.z), new Vector3(0f, heightV, 0f), bearing, roundV, ball, flat, heel, foot, leaves, gait);
            for (int q = 0; q < 2; q++) march.Begin(q, pose.Foot[q], pose.Hip + pose.HipTurn * (Figure.Rest[Figure.Thigh[q]] - Figure.Rest[0])); while (march.Wants) Next(); march.Aim();
        }

        // --- the next step

        private void Next()
        {
            ref March.Mark a = ref march.Last; float v = a.V.magnitude; Vector3 P = new Vector3(a.P.x, a.To.y, a.P.z); spot = P; if (ends > 0) { Closes(v); return; } resent = false;
            Vector3 to = trail.Next(P, files ? (tight ? 0.25f + 0.15f * v : 0.4f + 0.25f * v) : 0.6f + 0.5f * v, out left); bool end = trail.Ends;
            // Between hull and weapons he keeps to the middle of the lane, which is known to be free; behind the weapons he goes straight out.
            bool lane = files && tight && Alley(P, out to, to); if (files && tight) end = false; Vector3 d = to - P; d.y = 0f; float far = d.magnitude, want = far > 0.15f ? Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg : a.Head, S = Cruise(end ? left : left + Sq(target - P)), free = want;
            // Up or down, and what he stands on.
            float c = Trail.Climb(a.Up, March.Dir(a.Head)); footing = Turn.Mix(footing, c, 0.5f); S *= footing > 0f ? 1f / (1f + 3.5f * footing) : 1f / (1f + 1.6f * Mathf.Max(0f, -footing - 0.12f)); if (!end) S = Mathf.Min(S, Mathf.Sqrt(3.6f * Mathf.Max(0f, left - 1f))); else S = Mathf.Min(S, 0.5f + Mathf.Sqrt(3.6f * left));
            // Along the hull behind one another: nobody steps aside there.
            if (files && Vector3.Dot(P - clear_, outward) > -0.7f) files = false; if (files) { if (Filed(P) < (lane ? 0.35f : 0f)) S = Mathf.Min(S, lane ? Mathf.Min(1.5f, 0.8f + 1.1f * Mathf.Max(0f, Vector3.Dot(P - corner_, inward_) - alley - 0.25f)) : 1.9f); if (Band != null) S = Band.Room(this, P, want, S); } else Band?.Clear(this, P, v, ref want, ref S);
            float dv = Mathf.DeltaAngle(a.Head, want), off = Mathf.Abs(dv); if (off > 75f) S = Mathf.Min(S, v < 0.5f ? 0.15f : 0.4f); else if (off > 30f) S = Mathf.Min(S, 1.7f);
            gait += Mathf.Max(-0.5f, Mathf.Min(0.5f, Turn.Ease(Mathf.Max(S, v), 1.5f, 2.0f) - gait)); float T = Time(v, S) * (1f - 0.4f * Mathf.Min(0.5f, Mathf.Abs(footing))), low = 9f; if (rises == 2) { T = 0.85f; low = 0.70f; S = Mathf.Min(S, 0.9f); } else if (rises == 1) { T = Mathf.Max(T, 0.42f); low = 0.77f; }
            // Somebody already has the place at the end of his way: he looks for one beside it.
            if (end && left < 4f && asides < 6 && Band != null && rises == 0 && Band.Taken(this, trail.Finish, out Vector3 beside)) { asides++; shy |= trail.Now == Trail.State.Short; trail.To(P, a.Up, beside, 1f); to = trail.Next(P, 0.6f, out left); end = false; }
            float reach = halts ? 0f : left; if (halts || end && reach < v * v / 5.2f + v * T + 0.2f) { if (rises == 0 || halts) { Ending(true, reach, v, T); Next(); return; } }
            if (S < 0.3f && v < 0.9f && rises == 0 && off < 60f) { Ending(false, 0f, v, T); Next(); return; }
            float v1 = v + Mathf.Max(-3f * T, Mathf.Min(2.9f * T, S - v)), most = Mathf.Min(rises == 2 ? 32f : 58f, 172f / Mathf.Max(1f, (v + v1) * 0.5f) * T); if (rises == 2) v1 = Mathf.Min(v1, 0.9f); float turn = Mathf.Max(-most, Mathf.Min(most, dv)), h = a.Head + turn; Vector3 dir = March.Dir(h);
            if (Band != null && off > 5f) v1 = Mathf.Max(Mathf.Max(0f, v - 4f * T), Mathf.Min(v1, Band.Room(this, P, h, Mathf.Max(v1, 0.7f))));      // he is not turned yet: nobody in front of him now
            // Nothing may stand where the next step takes him, nor where he would come to a stop, whatever the way says: it may have come meanwhile, or he was pushed aside.
            if (!(files && tight) && !Room(a, P, dir, v1, T))      // the way round the weapons is laid by them already
            {
                bool good = false; if (Mathf.Abs(Mathf.DeltaAngle(want, free)) > 1f && Band.Room(this, P, free, 1f) > 0.6f) { h = a.Head + Mathf.Max(-most, Mathf.Min(most, Mathf.DeltaAngle(a.Head, free))); dir = March.Dir(h); v1 = Mathf.Min(v1, v); good = Room(a, P, dir, v1, T); }
                // Too near to something to move at all: a small step to whichever side leads away from it.
                for (int i = 0; i < 7 && !good && blocked >= 2 && v < 0.3f; i++) { float w = want + (i + 1) / 2 * 45f * ((i & 1) == 0 ? 1f : -1f); Vector3 u = March.Dir(w); Vector3 near = P + u * 0.12f, far1_ = P + u * 0.7f; near.y += 0.12f * Trail.Climb(a.Up, u); far1_.y += 0.7f * Trail.Climb(a.Up, u); if (world.Open(near, far1_)) { good = true; v1 = 0.45f; dir = u; h = a.Head + Mathf.Max(-most, Mathf.Min(most, Mathf.DeltaAngle(a.Head, w))); } }
                if (!good) { v1 = Mathf.Max(0f, Mathf.Min(v1, v - 4.5f * T)); if (v1 < 0.4f) { Again(P); if (v < 1.2f && rises == 0) { Ending(false, 0f, v, T); Next(); return; } } }
            }
            went += (v + v1) * 0.5f * T; march.Add(world, dir * v1, h, T, gait, low, March.Kind.Step); if (rises > 0) rises--; if (march.Odd) { march.Odd = false; Seek(); }
        }
        private bool Room(in March.Mark a, Vector3 P, Vector3 dir, float v1, float T)
        {
            Vector3 d = (a.V + dir * v1) * (0.5f * T) + dir * (0.2f + v1 * v1 / 8f); d.y = Mathf.Max(-0.5f, Mathf.Min(0.5f, Trail.Climb(a.Up, d))); return Sq(d) < 0.3f || world.Open(P, P + d);
        }
        private void Again(Vector3 P) { if (Sq(P - blockedAt) < 2.5f) blocked++; else blocked = 1; blockedAt = P; if (blocked % 3 == 0) Seek(); }
        /// <summary>s from touch to touch: in quick time, or in double time as in Run.</summary>
        private float Time(float v, float S) { float w = v * 0.5f + S * 0.5f; return Turn.Mix(0.60f - 0.07f * Mathf.Min(2f, w), 0.365f - 0.0085f * w, gait) / brisk; }
        /// <summary>A short way he runs. On a long one he falls into double time, 180 steps a minute of 30 in, with some quick time between (ATP 3-21.18).</summary>
        private float Cruise(float still)
        {
            float all = went + still; if (all < 70f) return 3.35f * fast; float x = went + 45f * Mathf.Abs(Hash(seed * 0.13f, 22)), jog = Turn.Mix(3.35f, 2.4f, Turn.Ease(went, 20f, 55f)); if (all > 260f && x > 150f && x % 230f < 50f) jog = 1.65f; return jog * fast * (Band != null ? Band.Pace(this) : 1f);
        }
        /// <summary>He comes to a stand: lays down how many steps that takes, the last one with the left foot for the kneel, and turns to where he is to look on the slow ones.</summary>
        private void Ending(bool kneels, float far, float v, float T)
        {
            int least = kneels ? 2 + march.Last.Foot : 2, by = kneels ? 2 : 1, best = 0; float miss = 1e9f; downs = kneels; lastV = kneels ? Mathf.Max(0.6f, Mathf.Min(1.25f, v)) : 0f; gait = Mathf.Min(gait, v > 1.9f ? 1f : v > 1f ? 0.5f : 0f); T = Time((v + lastV) * 0.5f, (v + lastV) * 0.5f); int turns = kneels && faces && !halts ? (int)(Mathf.Abs(Mathf.DeltaAngle(march.Last.Head, face)) / 48f + 0.99f) + 1 : 0; if (march.Last.Foot == 1 && kneels) least = 2; else if (kneels) least = 3;
            for (int n = least; n < 12; n += by) { float s = (n - (kneels ? 1 : 0)) * T; if (v - lastV > 3.6f * s) continue; float m = Mathf.Abs((v + lastV) * 0.5f * s + lastV * 0.5f * March.Sinks - far); if (m < miss) { miss = m; best = n; } }
            // These steps a little quicker or slower, and he is there to the hand's breadth.
            fits = kneels && !halts ? Mathf.Max(0.8f, Mathf.Min(1.25f, (far - lastV * 0.5f * March.Sinks) / ((v + lastV) * 0.5f * (best - 1) * T))) : 1f; if ((v - lastV) / ((best - (kneels ? 1 : 0)) * T * fits) > 4.2f) fits = 1f;
            // He turns while he is slow: some steps more, on the spot, where the way to turn is long.
            brakes_ = best - (kneels ? 1 : 0); slow = (v - lastV) / brakes_; ends = best; while (ends < turns + (v > 1.5f ? 2 : 0)) ends += by; spots = ends - best; close0 = kneels ? March.Kind.Kneels : March.Kind.Stands; close1 = kneels ? March.Kind.Knelt : March.Kind.Stood;
        }
        private void Closes(float v)
        {
            // Sent on meanwhile, or free to go again.
            if (ends > 2 && resent) { ends = 0; Next(); return; }
            ref March.Mark a = ref march.Last; bool last = ends == 1; float v1; if (last) v1 = 0f; else if (spots > 0) { v1 = Mathf.Max(0.12f, v - 1.4f); spots--; if (spots == 0) slow = (v1 - lastV) / brakes_; } else { v1 = v - slow; brakes_--; } if (v1 < 0.02f) v1 = 0f; float T = last && downs ? March.Sinks : v1 < 0.3f && v < 0.3f ? 0.46f / brisk : Time((v + v1) * 0.5f, (v + v1) * 0.5f) * fits, turn = downs && faces && !halts ? Mathf.DeltaAngle(a.Head, face) : 0f;
            turn = v1 > 1.6f ? 0f : Mathf.Max(-55f, Mathf.Min(55f, ends > 1 ? turn / Mathf.Max(1, ends - 1) * (ends > 2 ? 1.15f : 1f) : turn)); float h = a.Head + turn, along = v > 0.05f && v < 0.6f && !downs ? Mathf.Atan2(a.V.x, a.V.z) * Mathf.Rad2Deg : h; Vector3 P = new Vector3(a.P.x, a.To.y, a.P.z);
            // Straight to his place, also when he is turning already; and not on into anything.
            if (downs && !halts && trail.Ends && !last) { Vector3 d = trail.Next(P, 0.3f, out float far) - P; if (far > 0.4f) { along = a.Head + Mathf.Max(-40f, Mathf.Min(40f, Mathf.DeltaAngle(a.Head, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg))); if (!faces || v1 > 1.6f) h = along; } } if (v1 > 0.3f && !Room(a, P, March.Dir(along), v1, T)) v1 = lastV = Mathf.Max(0f, Mathf.Min(0.25f, v - 5f * T)); Vector3 dir = March.Dir(along) * v1; ends--;
            march.Add(world, dir, h, T, gait, ends == 0 ? downs ? 0.70f : 0.80f : ends == 1 && downs ? 0.755f : 0.80f, ends == 1 ? close0 : ends == 0 ? close1 : March.Kind.Step); march.Odd = false;
        }

        // --- each picture

        private void Go_()
        {
            float g = 0f, pace = 0f, tilt = 0f; bool kneels = Now == Phase.Guard;
            if (Now == Phase.Move && !still)
            {
                trail.Step(dt); march.Step(dt); while (march.Lands()) { while (march.Wants) Next(); march.Aim(); }
                if (march.Done)
                {
                    march.Feet(ball, flat, heel); heelV[0] = heelV[1] = 0f; hip = march.Hip(); height = march.Height(out heightV); bearing = march.Heading(); roundV = 0f; t = 0f;
                    if (downs) { Now = Phase.Guard; kneels = true; height -= dropped; Tuck(); if (Goes == Going.Moving && !resent) Goes = trail.Now == Trail.State.Whole && !shy ? Going.Arrived : Going.Cannot; halts = false; if (resent) { resent = false; called = true; calls = 0.05f; } } else { still = true; again = 0.3f; if (blocked > 11) { Goes = Going.Cannot; } }
                }
            }
            else if (still) Waits_();
            bool on = Now == Phase.Move && !still; if (kneels) { g = Mathf.Max(0f, t); Tucks(); }
            calm += ((kneels ? Turn.Ease(g, 0.8f, 1.8f) : 0f) - calm) * (1f - Mathf.Exp(-dt * (kneels ? 60f : 5f))); float breath = Mathf.Sin(age * 2.1f + seed) * calm, bend = 0f;
            if (on)
            {
                Vector3 s = march.Speed(), acc = march.Gain(); pace = s.magnitude; float run = march.Gait(), full = Turn.Ease(pace, 0.4f, 2.6f), step = Turn.Ease(pace, 0.2f, 1.2f); if (exits) { float y = Turn.Ease(brought, 0f, 0.3f); full *= y; step *= y; } hip = march.Hip(); height = hip.y; bearing = march.Heading(); climbs *= Mathf.Exp(-dt * 2.2f); Vector3 f = March.Dir(bearing); float more = Mathf.Max(-2.5f, Mathf.Min(2.5f, Vector3.Dot(acc, f))), side_ = Vector3.Dot(acc, new Vector3(f.z, 0f, -f.x));
                float trunk = Turn.Mix(4f, Turn.Mix(6f, 12f + leans, run), Turn.Ease(pace, 0.5f, 2.4f)) + 24f * climbs + (exits ? 0.9f : 2.2f) * more + 14f * footing * step, c = 9f + 8f * climbs; nods = Mathf.Max(0.4f, run) * 1.5f * full * march.Beat(0.1f);
                Turn.Pull(ref lean, ref leanV, c * 0.59f - trunk, 7f, dt); Turn.Pull(ref curl, ref curlV, c, 7f, dt); stride = 8f * Mathf.Max(full, 0.7f * step) * march.Stride(0f); twist = 10f * Mathf.Max(full, 0.6f * step) * march.Stride(0.44f); bend = Mathf.Max(-7f, Mathf.Min(7f, -side_ * 2.2f)); Turn.Pull(ref tilts, ref tiltsV, bend, 7f, dt); tilt = -4.5f * full * march.Stand() + tilts; hip += new Vector3(f.z, 0f, -f.x) * (-0.022f * Mathf.Max(full, step) * march.Stand()); ground = Mathf.Min(march.Last.To.y, height - 0.5f);
                Turn.Pull(ref spun, ref spunV, 0f, 6f, dt); Turn.Pull(ref twisted, ref twistedV, 0f, 6f, dt); lowT = Mathf.Max(0f, lowT - dt / 0.7f); aimT = Mathf.Max(0f, aimT - dt / 0.7f);
            }
            else
            {
                ground = (ball[0].y + ball[1].y) * 0.5f; tilts *= Mathf.Exp(-dt * 7f); tilt = tilts; nods *= Mathf.Exp(-dt * 8f); stride *= Mathf.Exp(-dt * 8f); twist *= Mathf.Exp(-dt * 8f); Turn.Pull(ref curl, ref curlV, 10f, 7f, dt);
                if (kneels)
                {
                    Turn.Pull(ref bearing, ref roundV, faces && Goes == Going.Arrived ? bearing + Mathf.Max(-12f, Mathf.Min(12f, Mathf.DeltaAngle(bearing, face))) : bearing, 5f, dt); Turn.Pull(ref height, ref heightV, ground + High() + 0.015f - 0.015f * Turn.Ease(g, 0.4f, 0.7f) + 0.25f * (1f - Turn.Ease(g, 0f, 0.22f)), 9.5f, dt); Turn.Pull(ref lean, ref leanV, -15f + (15f + Leans()) * Turn.Ease(g, 0.25f, 0.7f), 9f, dt); Turn.Pull(ref twisted, ref twistedV, kneel.Twist * Turn.Ease(g, 0f, 0.8f), 7f, dt); Turn.Pull(ref spun, ref spunV, kneel.Spun, 6f, dt);
                    lowT = Mathf.Min(1f, lowT + dt / 0.6f); if (aims && g > 0.35f) aimT = Mathf.Min(1f, aimT + dt / 0.8f); for (int q = 0; q < 2; q++) Turn.Pull(ref heel[q], ref heelV[q], q == 0 ? kneel.Heel : 0f, 11f, dt);
                }
                else { Turn.Pull(ref height, ref heightV, ground + 0.80f, 7f, dt); Turn.Pull(ref lean, ref leanV, 0f, 6f, dt); Turn.Pull(ref twisted, ref twistedV, 0f, 6f, dt); Turn.Pull(ref spun, ref spunV, 0f, 6f, dt); for (int q = 0; q < 2; q++) Turn.Pull(ref heel[q], ref heelV[q], 0f, 11f, dt); }
                hip.y = height;
            }
            Shifts(kneels, Turn.Ease(g, 0f, 0.5f)); Quaternion F = Turn.Round(bearing); pose.Hip = hip + shift; pose.HipTurn = F * Turn.Round(stride + spun) * Turn.Nod(-lean) * Turn.Tilt(tilt); pose.Spine = Turn.Nod(curl * 0.5f) * Turn.Tilt(-0.6f * tilt) * Turn.Round((twist + twisted - stride) * 0.5f); pose.Chest = Turn.Nod(curl * 0.5f + nods + 0.9f * breath) * Turn.Tilt(-0.5f * tilt) * Turn.Round((twist + twisted - stride) * 0.5f + calm * 9f * Glance(age * 0.3f, 9));
            Turn.Pull(ref head, ref headV, on ? 4f + 3f * Glance(age * 0.31f, 10) - 8f * footing : 2f + calm * 7f * Glance(age * 0.37f, 10), 8f, dt); Turn.Pull(ref aside, ref asideV, on ? 16f * Glance(age * 0.33f, 11) + Mathf.Max(-25f, Mathf.Min(25f, 0.35f * Turning())) : kneels ? calm * (kneel.To + kneel.Looks * Glance(age * 0.37f, 11)) : 46f * Mathf.Max(calm, still ? 0.6f : 0f) * Glance(age * 0.37f, 11), 8f, dt); Look(pose, F, aside, head);
            for (int q = 0; q < 2; q++) { float e = q == 0 ? 1f : -1f; pose.Knee[q] = new Vector3(e * Turn.Mix(0.10f, q == 0 ? kneel.KneeR : kneel.KneeL, Mathf.Max(0f, Mathf.Min(1f, spun / kneel.Spun))), q == 0 ? Turn.Mix(0.3f, kneel.KneeUp, Mathf.Max(0f, Mathf.Min(1f, spun / kneel.Spun))) : 0.3f, 1f); keep[1 + q] = keep[3 + q] = 0f; } keep[0] = 0f;
            if (on)
            {
                Vector3 plain = march.Hip(); float drop = 0f; for (int q = 0; q < 2; q++) { Vector3 joint = pose.Hip + pose.HipTurn * (Figure.Rest[Figure.Thigh[q]] - Figure.Rest[0]); pose.Foot[q] = march.Leg(q, dt, joint, plain, out pose.FootTurn[q]); } march.Told(); for (int q = 0; q < 2; q++) if (!march.Air[q]) drop = Mathf.Max(drop, Short(q)); if (exits) { float d = 0.35f * dt; drop = Mathf.Max(dropped - d, Mathf.Min(dropped + d, drop)); } pose.Hip.y -= drop; dropped = drop;      // a boot about to leave the ground must not pull him down for one picture
            }
            else
            {
                for (int q = 0; q < 2; q++) { Quaternion foot = flat[q] * Turn.Nod(heel[q]); pose.FootTurn[q] = foot; pose.Foot[q] = ball[q] - foot * toBall; if (heel[q] < 0f) pose.Foot[q] = ball[q] + flat[q] * new Vector3(0f, 0f, -Figure.Ball - Run.Heel) + foot * new Vector3(0f, Figure.Sole, Run.Heel); } pose.Hip.y -= Mathf.Max(Short(0), Short(1));
            }
            Hold_(F, pace, breath);
        }
        private float tilts, tiltsV;
        private float Turning() => Mathf.DeltaAngle(bearing, march.Last.Head) * 2f;

        /// <summary>He stands: his way is not found yet, or somebody goes first.</summary>
        private void Waits_()
        {
            trail.Step(dt); hip.y = 0f; again -= dt; if (halts || Goes == Going.Cannot) { Off(march.Last.Foot == 1 ? 0 : 1, 0.12f, 1); return; } if (again > 0f || !trail.Ends && trail.Length < 3f) return; again = 0.25f; Vector3 to = trail.Next(spot, 0.8f, out left), d = to - spot; float want = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, S = 2f; Band?.Clear(this, spot, 0f, ref want, ref S); if (S < 0.7f) return;
            Off(Mathf.DeltaAngle(bearing, want) > 0f ? 0 : 1, 0.12f, 1);
        }

        /// <summary>Both hands on the rifle: across his front as in the run, low ready or at the eye on the knee.</summary>
        private void Hold_(Quaternion F, float pace, float breath)
        {
            Quaternion c = pose.ChestTurn; Vector3 chest = pose.ChestAt; float[] h = round_[Carry]; float full = Turn.Ease(pace, 0.8f, 3f), dip = full > 0f ? -0.011f * full * (1f + march.Beat(0.2f)) : 0f, sway = full > 0f ? 3f * full * march.Beat(0.35f) : 0f, k2 = Turn.Ease(lowT, 0f, 1f), k3 = Turn.Ease(aimT, 0f, 1f);
            pose.Rifle = Turn.Mix(new Vector3(h[0], h[1] + dip, h[2]), kneel.Butt, k2); pose.RifleTurn = Turn.Mix(Barrel(h[3] + sway, h[4], h[5]), Low(c, F, calm), k2) * Turn.Nod(-14f * Mathf.Sin(Mathf.PI * k2)); elbowL = Turn.Mix(h[6], kneel.ElbowL, k2); elbowR = Turn.Mix(6f, kneel.ElbowR, k2);
            if (k3 > 0f) { pose.Rifle = Turn.Mix(pose.Rifle, handsAt, k3); pose.RifleTurn = Turn.Mix(pose.RifleTurn, Turn.Back(c) * F * Turn.Round(calm * 9f * Glance(age * 0.3f, 9)) * ready, k3); elbowL = Turn.Mix(elbowL, -5f, k3); elbowR = Turn.Mix(elbowR, 30f, k3); } pose.Rifle += new Vector3(0f, 0.004f * breath, 0f);
            for (int q = 0; q < 2; q++) { Rifled(q, chest, c); pose.Hand[q] = other.Hand[q]; pose.HandTurn[q] = other.HandTurn[q]; pose.Swivel[q] = other.Swivel[q]; pose.Bend[q] = other.Bend[q]; pose.Tip[q] = other.Tip[q]; pose.Shrug[q] = other.Shrug[q]; pose.Out[q] = Turn.O; Grips[q] = true; }
        }
    }
}
