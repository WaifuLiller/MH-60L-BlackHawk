using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// The nose radar's page: above the ground ahead seen from above (terrain avoidance), below its profile (terrain following). The profile is drawn after a photo of an MH-47G's displays, which the MH-60M shares: the places of the
    /// range lines, scale, texts and curves are measured there; what the labels say cannot be read in it and is ours. Everything else: notes\terrain_radar.md.
    /// </summary>
    internal static partial class Pages
    {
        internal const int Terrain = 5;
        /// <summary>Boxes on the page that can be clicked (ClickNumbers): x, y, w, h in pixels.</summary>
        internal static readonly Rect RangeKey = new Rect(604, 452, 154, 42), ClearKey = new Rect(604, 924, 154, 42);
        private static readonly Color Bright = C(0x3cf070), Core = C(0xd8ffe2), Faint = C(0x12602c), Pale = C(0xcfeef2), Command = C(0xa8f5dc), Sheer = C(0x6fd3f5, 0.45f);

        private const float Zero = 706f, PerDegree = 16.4f, Split = 512f, Floor = 972f, Edge = 104f;
        /// <summary>Where a range stands along the page: 1, 2, 5 and 10 miles at 33, 48, 72.5 and 93 % of its width, evenly by its logarithm between. Inside the first mile a logarithm would never reach the nose (it ran off the page at 750 m, and a mountain side nearer than that was not drawn at all): from there the scale runs down to 0 at the left edge.</summary>
        private static float Across(float metres)
        {
            float n = Mathf.Max(metres / TerrainRadar.Mile, 0f); if (n < 1f) return Edge + (Wide * 0.33f - Edge) * Mathf.Pow(n, 0.75f); float l = Mathf.Log(n, 2f);
            return Wide * (n < 2f ? 0.33f + 0.15f * l : n < 5f ? 0.48f + 0.245f * (l - 1f) / 1.3219f : 0.725f + 0.205f * (l - 2.3219f));
        }
        private static float Up(float degrees) => Zero - degrees * PerDegree;

        private static void TerrainRadarPage(Ink k, Flight f)
        {
            TerrainRadar r = f.Radar; bool on = r != null && r.Running && !r.Failed && f.RadarFitted; k.Fill(0, 44, Wide, 976, Black);
            Avoidance(k, f, r, on); k.Line(0, Split, Wide, Split, 2f, Dim); Following(k, f, r, on); Head(k, Terrain); Foot(k, f);
        }

        private static void Key(Ink k, Rect b, string word) { k.Fill(b.x, b.y, b.xMax, b.yMax, Black); k.Box(b.x, b.y, b.xMax, b.yMax, 2f, Pale); k.Text(word, b.x + 8, b.y + b.height * 0.5f, Ink.S, Pale); }

        private static void Avoidance(Ink k, Flight f, TerrainRadar r, bool on)
        {
            const float x = 384f, y = 486f, full = 420f; float range = TerrainRadar.RangeMiles * TerrainRadar.Mile, per = full / range, track = f.GroundSpeed > 3f ? f.Track : f.Heading; k.Clip(0, 46, Wide, y + 4);
            if (on)
            {
                float t = track * Mathf.Deg2Rad, ts = Mathf.Sin(t), tc = Mathf.Cos(t);
                for (int i = 0; i < TerrainRadar.Beams; i++)
                {
                    TerrainRadar.Beam b = r.Sector[i]; float off = Turned(b.Angle - track); if (r.Clock - b.Time > 6f || off < -46f || off > 46f || b.Range != range) continue;
                    float e = b.X - f.X, n = b.Z - f.Z, ox = x + (e * tc - n * ts) * per, oy = y - (e * ts + n * tc) * per, a0 = (off - 0.55f) * Mathf.Deg2Rad, a1 = (off + 0.55f) * Mathf.Deg2Rad, s0 = Mathf.Sin(a0), c0 = Mathf.Cos(a0), s1 = Mathf.Sin(a1), c1 = Mathf.Cos(a1), cell = full / TerrainRadar.Cells;
                    for (int j = 0; j < TerrainRadar.Cells;)
                    {
                        byte l = b.Level[j]; int from = j; while (j < TerrainRadar.Cells && b.Level[j] == l) j++; if (l == 0) continue; float q0 = from * cell, q1 = j * cell;
                        k.Quad(ox + s0 * q0, oy - c0 * q0, ox + s1 * q0, oy - c1 * q0, ox + s1 * q1, oy - c1 * q1, ox + s0 * q1, oy - c0 * q1, l == 2 ? Bright : Faint);
                    }
                }
                float w = Turned(r.Sector[Mathf.Clamp(r.Sweep, 0, TerrainRadar.Beams - 1)].Angle - track); k.Tick(x, y, 0, full, w, 2f, Sheer);
            }
            foreach (float s in Sides) k.Quad(x, y, x + s * 470, y - 470, x + s * 530, y - 410, x + s * 60, y + 60, Black);      // older beams stand a little beside the edge by now
            k.Arc(x, y, full, -45, 45, 2f, Pale); k.Arc(x, y, full * 0.5f, -45, 45, 2f, Pale, true); k.Tick(x, y, 24, full, -45, 2f, Pale); k.Tick(x, y, 24, full, 45, 2f, Pale); k.Tick(x, y, full - 16, full + 8, 0, 3f, Pale);
            // The way that has to be free, 950 ft to each side for a mile: only at the closest range, as on the MH-53's.
            if (TerrainRadar.RangeMiles < 3f) foreach (float s in Sides) k.Line(x + s * 290f * per, y - 24, x + s * 290f * per, y - TerrainRadar.Mile * per, 2.5f, Pale);
            Own(k, x, y - 8, 0.8f, White); k.NoClip();
            k.Text("TA", 14, 70, Ink.M, Pale); k.Num(Round360(track), 3).Put(" TRK").Text(754, 70, Ink.M, Pale, Ink.Right);
            float far = range * f.PerFar; Dial(k, far).Text(x + full * 0.7071f + 10, y - full * 0.7071f - 8, Ink.S, Pale); Dial(k, far * 0.5f).Text(x + full * 0.3536f + 10, y - full * 0.3536f, Ink.S, Pale);
            if (on) { k.Fill(14, 420, 34, 440, Bright); k.Text("AT OR ABOVE", 42, 430, Ink.S, Pale); k.Fill(14, 454, 34, 474, Faint); k.Put("WITHIN ").Num(Shown(f)).Text(42, 464, Ink.S, Pale); }
            Key(k, RangeKey, "RNG"); Dial(k, far).Text(RangeKey.xMax - 8, RangeKey.y + 21, Ink.M, Bright, Ink.Right);
        }
        private static readonly float[] Sides = { -1f, 1f }, Lines = { 1f, 2f, 5f, 10f };
        private static Ink Dial(Ink k, float v) => Mathf.Abs(v - Mathf.Round(v)) < 0.06f ? k.Num(v) : k.Dec(v, Mathf.Abs(v * 10f - Mathf.Round(v * 10f)) > 0.4f && v < 2f ? 2 : 1);
        /// <summary>The set clearance in the player's units, metres to the nearest five.</summary>
        private static float Shown(Flight f) => f.PerHeight < 2f ? Mathf.Round(TerrainRadar.Clear / 5f) * 5f : TerrainRadar.ClearFeet;

        private static void Following(Ink k, Flight f, TerrainRadar r, bool on)
        {
            k.Clip(Edge, Split + 2, Wide, Floor); float moved = 0f;
            if (on && r.Shown.Count > 0)
            {
                TerrainRadar.Profile p = r.Shown; moved = (f.X - p.From.x) * p.Way.x + (f.Z - p.From.z) * p.Way.y;
                for (int pass = 0; pass < 2; pass++)
                {
                    float lx = 0f, ly = 0f; bool had = false;
                    for (int i = 0; i < p.Count; i++)
                    {
                        float far = p.At[i].Along - moved; if (far < 30f) { had = false; continue; } float px = Across(far), py = Up(Mathf.Atan2(p.At[i].Height - f.Height, far) * Mathf.Rad2Deg); float w = pass == 0 ? 26f : 11f; Color c = pass == 0 ? Bright : Core;
                        bool join = had && p.At[i].Joined; if (join) Band(k, lx, ly, px, py, w * 0.5f, c); if (!join || i == p.Count - 1 || !p.At[i + 1].Joined) k.Fill(px - 7, py - w * 0.5f, px + 7, py + w * 0.5f, c); lx = px; ly = py; had = true;
                    }
                }
                for (float x = Edge + 16; x < Wide; x += 19f) k.Line(x, Split + 2, x, Floor, 3f, Black);      // the return comes in short blocks
            }
            for (int i = 0; i < Lines.Length; i++)
            {
                float m = f.PerFar > 0.0008f ? (i == 0 ? 2000f : i == 1 ? 5000f : i == 2 ? 10000f : 18000f) : Lines[i] * TerrainRadar.Mile, x = Across(m); k.Line(x, 556, x, Floor, 2f, Pale); k.Num(m * f.PerFar).Text(x, 540, Ink.S, Pale, Ink.Middle);
            }
            k.Line(Edge, Zero, Wide, Zero, 1.5f, Sheer);
            if (on && r.Cue)
            {
                float lx = 0f, ly = 0f; for (int i = 0; i <= 60; i++) { float far = 60f * Mathf.Pow(TerrainRadar.Far / 60f, i / 60f), px = Across(far), py = Up(r.Line(far)); if (i > 0) k.Line(lx, ly, px, py, 3f, Command); lx = px; ly = py; }
                if (Mathf.Abs(r.Lead) > 0.5f) k.Tri(420 + r.Lead * 20f, 574, 412 + r.Lead * 20f, 560, 428 + r.Lead * 20f, 560, Command);      // looks into the turn
            }
            k.NoClip();
            // scale, and on it where we are going and where we should
            k.Line(56, Up(10), 56, Up(-15), 2f, Pale); for (int d = -15; d <= 10; d += 5) { k.Line(48, Up(d), 64, Up(d), 2f, Pale); if (d != -15) k.Num(d).Text(44, Up(d), Ink.S, Pale, Ink.Right); }
            if (on && r.Cue)
            {
                float c = Up(Mathf.Clamp(r.Command, -14f, 9f)), v = Up(Mathf.Clamp(r.Path, -14.5f, 9.5f)); Leader(k, 84, c, 1f, 0f, 24f, 5f, 0f, r.Obstacle || r.Climb ? Red : Command);
                k.Circle(84, v, 8, 3f, Bright); k.Line(66, v, 76, v, 3f, Bright); k.Line(92, v, 102, v, 3f, Bright);
            }
            k.Put("TF ").Num(Shown(f)).Text(462, 540, Ink.S, Pale, Ink.Middle);      // between the figures 2 and 5; the left side is where near ground stands
            k.Fill(8, 924, 196, 966, Black); k.Put("GS ").Num(f.GroundSpeed * f.PerSpeed).Text(14, 945, Ink.M, Pale);
            k.Fill(604, 874, 758, 918, Black); k.Text("RALT", 612, 896, Ink.S, Pale); float h = f.RadarHeight * f.PerHeight; if (h > 2500f) k.Put("---"); else k.Num(h); k.Text(750, 896, Ink.M, on && r.TooLow ? Yellow : Bright, Ink.Right);
            Key(k, ClearKey, "CLR"); k.Num(Shown(f)).Text(ClearKey.xMax - 8, ClearKey.y + 21, Ink.M, Bright, Ink.Right);
            string say = !f.RadarFitted ? "NO RADAR" : r != null && r.Running && r.Failed ? "TF FAIL" : !on ? "TF STBY" : r.Cue ? "TF ACTIVE" : "TF NO CUE"; bool bad = on == false && r != null && r.Running; k.Fill(300, 926, 480, 966, Black); k.Text(say, 390, 946, Ink.M, bad ? Red : Bright, Ink.Middle);
            if (!on) { if (bad && f.RadarFitted) Shout(k, f, "CLIMB", Red); return; }
            if (r.Climb) Shout(k, f, "CLIMB", Red); else if (r.Obstacle) Shout(k, f, "OBSTACLE", Red); else if (r.TooLow) Shout(k, f, "ALT LOW", Yellow); else if (r.TurnRate) Shout(k, f, "TURN RATE", Yellow);
        }
        /// <summary>A stroke thicker than Ink's lines go, cut upright or level at its ends.</summary>
        private static void Band(Ink k, float ax, float ay, float bx, float by, float h, Color c) { if (Mathf.Abs(bx - ax) >= Mathf.Abs(by - ay)) k.Quad(ax, ay - h, bx, by - h, bx, by + h, ax, ay + h, c); else k.Quad(ax - h, ay, bx - h, by, bx + h, by, ax + h, ay, c); }
        private static void Shout(Ink k, Flight f, string word, Color c) { k.Fill(380, 772, 692, 824, Black); k.Box(380, 772, 692, 824, 3f, c); if (c != Red || f.Lit) k.Text(word, 536, 798, Ink.L, c, Ink.Middle); }

        /// <summary>The command: a small aircraft from behind, wing tips, a ring for its body and a fin, as in a drawing of an MH-47E's display. rc, rs: how it is turned.</summary>
        private static void Leader(Ink k, float x, float y, float rc, float rs, float half, float dot, float fin, Color c)
        {
            float ring = dot * 1.25f; foreach (float d in Sides) { k.Line(x + d * ring * rc, y + d * ring * rs, x + d * half * rc, y + d * half * rs, dot * 0.7f, c); Dot(k, x + d * half * rc, y + d * half * rs, dot, c); }
            k.Circle(x, y, ring, dot * 0.55f, c); if (fin > 0f) { k.Line(x + ring * rs, y - ring * rc, x + fin * rs, y - fin * rc, dot * 0.6f, c); Dot(k, x + fin * rs, y - fin * rc, dot * 0.9f, c); }
        }
        /// <summary>A full dot: two squares, one on its corner.</summary>
        private static void Dot(Ink k, float x, float y, float r, Color c) { float q = r * 0.8f; k.Quad(x - q, y - q, x + q, y - q, x + q, y + q, x - q, y + q, c); r *= 1.1f; k.Quad(x, y - r, x + r, y, x, y + r, x - r, y, c); }

        /// <summary>On the attitude display while the radar leads: the path we fly, the small aircraft to lay it on, the marks for high ground to the left and right, and OBSTACLE.</summary>
        private static void Lead(Ink k, Flight f, float x, float y, float per)
        {
            TerrainRadar r = f.Radar; if (r == null || !r.Cue || !f.RadarFitted) return; float a = -f.Roll * Mathf.Deg2Rad, s = Mathf.Sin(a), c = Mathf.Cos(a); void At(float angle, out float px, out float py) { float q = Mathf.Clamp(f.Pitch - angle, -19f, 19f) * per; px = x - q * s; py = y + q * c; }
            Color hue = r.Obstacle || r.Climb ? Red : Magenta; At(r.Command, out float bx, out float by);
            // It goes up and down for the ground, and to the side for the way to go, which the radar does not know: that is the next goal.
            int n = -1; for (int i = 0; i < f.PlaceCount && n < 0; i++) if (f.Places[i].Kind == Flight.Goal) n = i;
            if (n >= 0)
            {
                float e = f.Places[n].X - f.X, o = f.Places[n].Z - f.Z, off = Mathf.Clamp(Turned(Mathf.Atan2(e, o) * Mathf.Rad2Deg - f.Track), -20f, 20f) * 4.5f;
                if (e * e + o * o > 250000f) { bx += off * c; by += off * s; }
            }
            Leader(k, bx, by, c, s, 44f, 7f, 30f, hue);
            At(r.Path, out float vx, out float vy); k.Circle(vx, vy, 9, 3.5f, Green); k.Line(vx - 24, vy, vx - 9, vy, 3.5f, Green); k.Line(vx + 9, vy, vx + 24, vy, 3.5f, Green); k.Line(vx, vy - 9, vx, vy - 18, 3.5f, Green);
            foreach (float d in Sides) if (d < 0f ? r.LeftBlocked : r.RightBlocked) k.Tri(x + d * 176, y - 30, x + d * 150, y - 45, x + d * 150, y - 15, Yellow);
            if (r.Obstacle) { k.Fill(x - 104, 124, x + 104, 164, Black); k.Box(x - 104, 124, x + 104, 164, 3f, Red); if (f.Lit) k.Text("OBSTACLE", x, 144, Ink.M, Red, Ink.Middle); }
        }
    }
}
