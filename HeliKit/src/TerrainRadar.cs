using System;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// The nose radar: a profile of the ground ahead once a second (terrain following) and a sector seen from above every three (terrain avoidance), and what they say about climbing. Knows nothing of the game: it asks for
    /// the ground through two functions (tests: radartest). Metres, seconds, degrees; X east, Y above the sea, Z north, from the middle of the map.
    /// Sources and what is real, borrowed or our own: notes\terrain_radar.md.
    /// </summary>
    internal sealed class TerrainRadar
    {
        // --- the crew's settings
        internal static readonly float[] Clears = { 100f, 150f, 200f, 300f, 500f, 1000f };      // ft, as published for the AN/APQ-174
        internal static readonly float[] Ranges = { 2.5f, 5f, 10f };                             // nautical miles, those of the MH-53's AN/APQ-158: ours are not published
        internal static float ClearFeet = 300f, RangeMiles = 5f;
        internal const float Mile = 1852f, Foot = 0.3048f;
        internal static float Clear => ClearFeet * Foot;

        // --- the world. Hit: how far a ray gets, or less than 0. Ground: height of what lies at a place, never under the sea.
        internal Func<Vector3, Vector3, float, float> Hit; internal Func<float, float, float> Ground;

        // --- terrain following
        internal const float Low = -15f, High = 10f, Far = 10f * Mile;       // degrees looked down and up
        private const float Step = 0.5f, Fine = 0.02f, Every = 1f; private const int Most = 240;
        /// <summary>One return: how far along the ground track from where the scan was made, how high, and whether the ground between it and the one before was seen.</summary>
        internal struct Return { internal float Along, Height, Angle; internal bool Joined; }
        internal sealed class Profile { internal readonly Return[] At = new Return[Most]; internal int Count; internal Vector3 From; internal Vector2 Way; internal float Time = -100f, Lead; }
        internal Profile Shown = new Profile(); private Profile next = new Profile();
        private float up = High + 1f, wait, lastFar; private bool lastHit;

        // --- terrain avoidance
        internal const int Beams = 91, Cells = 64; internal const float Half = 45f, Round = 3f;
        /// <summary>0: nothing seen; 1: ground less than the clearance below us; 2: as high as we are, or higher.</summary>
        internal sealed class Beam { internal float X, Z, Angle, Range, Time = -100f, High = -1f; internal readonly byte[] Level = new byte[Cells]; }
        internal readonly Beam[] Sector = new Beam[Beams]; internal int Sweep = -1; private int sweepWay = 1; private float owed;

        // --- what comes of it
        internal bool Running, Failed, Cue, TooLow, Climb, Obstacle, TurnRate, LeftBlocked, RightBlocked; internal float Command, Path, Lead; private float clock, obstacleFor, obstacleTill = -1f; private bool armed;
        internal float Clock => clock;

        internal TerrainRadar() { for (int i = 0; i < Beams; i++) Sector[i] = new Beam(); }

        internal void Stop() { if (!Running) return; Running = Cue = TooLow = Climb = Obstacle = TurnRate = LeftBlocked = RightBlocked = armed = false; Shown.Count = 0; Shown.Time = -100f; foreach (Beam b in Sector) b.Time = -100f; up = High + 1f; wait = 0f; }

        /// <summary>
        /// The line the ground must not touch, in degrees: Fs - 1.02 x clearance / range (US patent 4,198,762, for radars of the F-111's kind). Fs is by how much the climb may wait; there it comes from aircraft, speed and path.
        /// Ours: 0 for what is reached within 8 seconds, from 36 seconds on half of what the helicopter can climb, 5 degrees at most, where the line of an MH-47G's display levels in a photo. Tried out by radartest.
        /// </summary>
        internal float Line(float range) => Mathf.SmoothStep(0f, 1f, (range / near - 0.7f) / 2.3f) * wait5 - 1.02f * Clear / range * Mathf.Rad2Deg;
        private float near = 0.35f * Mile, wait5 = 5f;

        /// <summary>turn: degrees a second, right positive. canClimb: m/s it could climb at this speed. track: where it goes; heading when it stands.</summary>
        internal void Update(float dt, Vector3 at, float speed, float climb, float track, float turn, float height, float canClimb, bool failed)
        {
            Running = true; Failed = failed; clock += dt; Path = speed > 1f ? Mathf.Atan2(climb, speed) * Mathf.Rad2Deg : 0f;
            if (failed) { Cue = TooLow = Climb = Obstacle = TurnRate = LeftBlocked = RightBlocked = false; Shown.Count = 0; foreach (Beam b in Sector) b.Time = -100f; return; }
            dt = Mathf.Min(dt, 0.1f); Follow(dt, at, track, turn); Avoid(dt, at, track); Judge(dt, at, track, speed, height, canClimb, turn);
        }

        // --- the profile: from below upwards, a few rays a picture

        private void Follow(float dt, Vector3 at, float track, float turn)
        {
            wait -= dt;
            if (up > High)
            {
                if (wait > 0f) return; wait = Every; Lead = Mathf.Abs(turn) < 1f ? 0f : Mathf.Clamp(turn * 2f, -6f, 6f); float a = (track + Lead) * Mathf.Deg2Rad;      // into the turn
                next.Count = 0; next.From = at; next.Way = new Vector2(Mathf.Sin(a), Mathf.Cos(a)); next.Time = clock; next.Lead = Lead; up = Low; lastHit = false; lastFar = -1f;
            }
            int steps = Mathf.Max(1, Mathf.CeilToInt((High - Low) / Step * dt / (Every * 0.8f)));
            for (int i = 0; i < steps && up <= High; i++, up += Step) { float far = Cast(up); if (up > Low) Between(up - Step, lastFar, up, far, 0); if (far > 0f) Put(up, far, up > Low ? lastFar : -1f); lastFar = far; }
            if (up > High) { Profile p = Shown; Shown = next; next = p; }
        }

        /// <summary>The nearest of three rays side by side, about as a beam some degrees wide sees it.</summary>
        private float Cast(float angle)
        {
            float best = -1f, c = Mathf.Cos(angle * Mathf.Deg2Rad), s = Mathf.Sin(angle * Mathf.Deg2Rad);
            for (int i = -1; i <= 1; i++) { float x = next.Way.x + next.Way.y * i * 0.03f, z = next.Way.y - next.Way.x * i * 0.03f, d = Hit(next.From, new Vector3(x * c, s, z * c), Far); if (d > 0f && (best < 0f || d < best)) best = d; }
            return best;
        }

        /// <summary>Looks closer where two neighbouring rays end far apart, until the crest is found.</summary>
        private void Between(float a, float fa, float b, float fb, int deep)
        {
            if (fa <= 0f || fb > 0f && fb < fa * 1.12f || b - a < Fine || deep > 6 || next.Count > Most - 40) return;
            float m = (a + b) * 0.5f, f = Cast(m); Between(a, fa, m, f, deep + 1); if (f > 0f) Put(m, f, fa); Between(m, f, b, fb, deep + 1);
        }
        private void Put(float angle, float far, float before)
        {
            if (next.Count >= Most) return; float along = far * Mathf.Cos(angle * Mathf.Deg2Rad), prior = next.Count > 0 ? next.At[next.Count - 1].Along : 0f;
            next.At[next.Count++] = new Return { Along = along, Height = next.From.y + far * Mathf.Sin(angle * Mathf.Deg2Rad), Angle = angle, Joined = next.Count > 1 && along < prior * 1.3f };
        }

        // --- the sector: beam by beam to and fro

        private void Avoid(float dt, Vector3 at, float track)
        {
            owed = Mathf.Min(owed + Beams * dt / Round, 6f);
            for (; owed >= 1f; owed -= 1f)
            {
                if (Sweep + sweepWay < 0 || Sweep + sweepWay >= Beams) sweepWay = -sweepWay; Sweep += sweepWay; Beam b = Sector[Sweep]; b.X = at.x; b.Z = at.z; b.Angle = track + Sweep - Half; b.Time = clock; b.Range = RangeMiles * Mile; b.High = -1f;
                float s = Mathf.Sin(b.Angle * Mathf.Deg2Rad), c = Mathf.Cos(b.Angle * Mathf.Deg2Rad), top = -1000f, cell = b.Range / Cells;
                for (int i = 0; i < Cells; i++)
                {
                    float r = (i + 0.5f) * cell, h = Ground(at.x + s * r, at.z + c * r) - at.y, slope = h / r; bool seen = slope >= top; if (seen) top = slope;      // what lies behind a ridge stays dark
                    b.Level[i] = (byte)(!seen ? 0 : h >= 0f ? 2 : h >= -Clear ? 1 : 0); if (b.High < 0f && b.Level[i] == 2) b.High = r;
                }
            }
        }

        // --- the cue and the warnings

        private void Judge(float dt, Vector3 at, float track, float speed, float height, float canClimb, float turn)
        {
            const float knot = 0.514444f; TurnRate = Mathf.Abs(turn) > 5.5f && speed > 40f * knot; Cue = speed > 5f * knot && clock - Shown.Time < 3f && Shown.Count > 0;      // 5.5 degrees a second and 5 knots: published
            float best = speed > 1f ? Mathf.Atan2(canClimb, speed) * Mathf.Rad2Deg : 30f; near = Mathf.Max(0.2f * Mile, speed * 12f); float room = Mathf.Min(Clear, Mathf.Max(height, 0f)) * 0.7f;      // what has to be left over a crest: never more than there is here already, or low down the plain ground would count as an obstacle
            wait5 = Mathf.MoveTowards(wait5, Mathf.Clamp(best * 0.5f, 0f, 5f), dt * 2f); float steep = 0f;
            float need = (Clear - height) / Mathf.Max(height < Clear ? speed * 5f : 0.35f * Mile, 100f) * Mathf.Rad2Deg, moved = (at.x - Shown.From.x) * Shown.Way.x + (at.z - Shown.From.z) * Shown.Way.y;      // straight below: the radar altimeter, the scan does not look there
            for (int i = 0; i < Shown.Count; i++) { float r = Shown.At[i].Along - moved; if (r < 30f) continue; float a = Mathf.Atan2(Shown.At[i].Height - at.y, r) * Mathf.Rad2Deg; need = Mathf.Max(need, a - Line(r)); steep = Mathf.Max(steep, Mathf.Atan2(Shown.At[i].Height + room - at.y, r) * Mathf.Rad2Deg); }
            // Ground at the scan's upper edge goes on above it, nobody knows how far: with less than 25 seconds to go it counts as more than we can climb.
            if (Shown.Count > 0 && Shown.At[Shown.Count - 1].Angle > High - 0.01f && Shown.At[Shown.Count - 1].Along - moved < speed * 25f) steep = 90f;
            Command = Mathf.Clamp(need, Low, 20f);
            // Warnings only on the way: once the height has been reached, and faster than one lands.
            if (speed < 40f * knot) armed = false; else if (height > Clear * 0.95f) armed = true;
            TooLow = armed && height < Clear * 0.8f; Climb = armed && height < Clear * 0.68f;
            bool cannot = speed > 40f * knot && steep > 3f && steep > best; obstacleFor = cannot ? obstacleFor + dt : 0f; if (obstacleFor > 0.6f) obstacleTill = clock + 2f; Obstacle = Cue && clock < obstacleTill;
            // To which side it is no use turning: ground as high as we are or higher, less than 12 seconds off. Three beams at least, one mast is no mountain. The real marks are known by name only.
            int l = 0, g = 0; if (Cue) foreach (Beam b in Sector)
            {
                float age = clock - b.Time, off = Mathf.Repeat(b.Angle - track + 180f, 360f) - 180f; if (b.High < 0f || age > 6f || Mathf.Abs(off) < 5f || Mathf.Abs(off) > Half + 1f) continue;
                if (b.High - speed * age * Mathf.Cos(off * Mathf.Deg2Rad) < speed * 12f) { if (off < 0f) l++; else g++; }
            }
            LeftBlocked = l >= 3; RightBlocked = g >= 3;
        }
    }
}
