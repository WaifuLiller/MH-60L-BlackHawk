using System;
using UnityEngine;

namespace HeliKit
{
    /// <summary>What the displays show, in plain numbers. Filled from the game by CockpitReader, by the tests with made-up flights. Metres, seconds, degrees; shares 0..1 where nothing else is said.</summary>
    internal sealed class Flight
    {
        // Attitude: nose up and right side down are positive.
        internal float Pitch, Roll, Heading, Track, AirSpeed, GroundSpeed, Climb, Height, RadarHeight, Side, Load;      // Side: sideways force in g, right positive
        internal float WindFrom, WindSpeed;
        internal float Rotor; internal readonly float[] Speed = new float[2], Torque = new float[2], Power = new float[2]; internal readonly byte[] Engine = new byte[2];      // Power in kW
        internal const byte Off = 0, Starting = 1, Runs = 2, Failed = 3;
        internal float Lever, Mass, FuelFlow, FuelTotal, FuelCapacity; internal int Tanks; internal readonly float[] Fuel = new float[4], FuelFull = new float[4]; internal readonly string[] TankName = new string[4];
        internal bool Hover, Assist, WheelsDown, HasStabilator; internal float Stabilator; internal float Hours; internal double Clock;               // Hours: time of day; Clock: seconds since take-over

        // --- the units the player has chosen
        internal float PerSpeed = 1.94384f, PerHeight = 3.28084f, PerFar = 1f / 1852f; internal string SpeedUnit = "KT", HeightUnit = "FT", FarUnit = "NM";

        // --- weapons
        internal struct Station { internal string Name; internal int Ammo, Full; internal bool Reloads, Active; }
        internal readonly Station[] Stations = new Station[10]; internal int StationCount; internal bool Safe;
        internal readonly Station[] Measures = new Station[4]; internal int MeasureCount, Flares;      // Flares: how many are left

        // --- what flies and stands around. X east, Z north, from the middle of the map
        internal float X, Z, MapSize, MapDeep; internal Texture Map; internal string Grid = "", Target = ""; internal float TargetFar, TargetBearing; internal bool HasTarget;
        internal const byte Ground = 0, Plane = 1, Ship = 2, Building = 3, Missile = 4, Base = 5, Goal = 6;
        internal struct Contact { internal float X, Z, Heading; internal byte Kind; internal sbyte Side; internal bool Old, Chosen; internal string Name; }      // Side: 1 own, -1 enemy, 0 nobody's
        internal readonly Contact[] Contacts = new Contact[256]; internal int ContactCount; internal readonly Contact[] Places = new Contact[64]; internal int PlaceCount;
        internal struct Threat { internal float Bearing, Far, Strength; internal byte Level; internal string Name; }                                              // Level: 1 sweeps us, 2 has us as its target, 3 missile
        internal readonly Threat[] Threats = new Threat[16]; internal int ThreatCount, Missiles; internal bool PullUp;

        /// <summary>Warnings flash as long as there is a reason for them, as an MH-47E's do: the word goes out for a moment, its box stays.</summary>
        internal bool Lit => Clock % 0.7 < 0.47;

        // --- messages, worst first
        internal const byte Advice = 0, Caution = 1, Warning = 2;
        internal readonly string[] Words = new string[32]; internal readonly byte[] Weight = new byte[32]; internal int WordCount;
        internal void Say(byte weight, string word) { if (WordCount >= Words.Length) return; Words[WordCount] = word; Weight[WordCount++] = weight; }

        // --- the game's own screen: its left pane (target camera, or radar) and which it is
        internal Texture Sight; internal Rect SightPart; internal bool SightLive; internal string SightMode = "";
        internal float MapRange = 10000f;
        internal TerrainRadar Radar; internal bool RadarFitted = true;      // the nose radar
        internal Cmws Warner;                                               // the missile warning's control indicator; null: it is dark
    }

    /// <summary>The pages. Look and colours after photos of the MH-60M's and MH-60T's cockpits, the arrangement is our own. Knows nothing of the game.</summary>
    internal static partial class Pages
    {
        internal const int Wide = 768, High = 1024;
        internal static readonly string[] Names = { "PFD", "MAP", "EICAS", "VIDEO", "WEAPONS", "RADAR" };

        private static Color C(int rgb, float a = 1f) { var c = new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f).linear; c.a = a; return c; }
        internal static readonly Color Ground = C(0x04060a);
        private static readonly Color White = C(0xf2f5f7), Grey = C(0x8a949c), Dim = C(0x39424a), Black = C(0x04060a), Green = C(0x35e06a), Cyan = C(0x6fd3f5), Yellow = C(0xffd83a), Red = C(0xff3a2e), Magenta = C(0xf06ae6), Blue = C(0x4f8dff), Label = C(0xa9cbe8), Shade = C(0x04060a, 0.72f),
            SkyTop = C(0x1546b8), SkyLow = C(0x4f94e8), EarthTop = C(0x8a5a2a), EarthLow = C(0x4a2c12);

        private static float Turned(float a) => Mathf.Repeat(a + 180f, 360f) - 180f;
        private static int Round360(float a) { int h = Ink.Whole(Mathf.Repeat(a, 360f)); return h == 0 ? 360 : h; }

        internal static void Draw(Ink k, Flight f, int page)
        {
            switch (page) { case 0: Primary(k, f); break; case 1: Map(k, f); break; case 2: Engines(k, f); break; case 3: Video(k, f); break; case Terrain: TerrainRadarPage(k, f); break; default: Weapons(k, f); break; }
        }

        /// <summary>The words along the upper edge, beside the bezel's keys; the page shown stands in a light box.</summary>
        internal const float HeadFirst = 64f, HeadStep = 128f, HeadHalf = 60f, HeadClick = 53f;
        private static void Head(Ink k, int page)
        {
            k.Fill(0, 0, Wide, 44, Black);
            for (int i = 0; i < Names.Length; i++)
            {
                float x = HeadFirst + i * HeadStep; if (i == page) { k.Fill(x - HeadHalf, 6, x + HeadHalf, 38, Label); k.Text(Names[i], x, 22, Ink.S, Black, Ink.Middle); } else k.Text(Names[i], x, 22, Ink.S, Label, Ink.Middle);
            }
        }

        /// <summary>The two worst messages and how many more there are, along the lower edge.</summary>
        private static void Foot(Ink k, Flight f)
        {
            k.Fill(0, 976, Wide, High, Black); int shown = 0;
            for (int i = 0; i < f.WordCount && shown < 2; i++)
            {
                if (f.Weight[i] == Flight.Advice) break; Color c = f.Weight[i] == Flight.Warning ? Red : Yellow; float x = 8 + shown * 330; shown++;
                k.Box(x, 981, x + 322, 1020, 2.5f, c); if (f.Weight[i] == Flight.Warning && !f.Lit) continue; k.Put(f.Words[i], 14); k.Text(x + 161, 1001, Ink.M, c, Ink.Middle);
            }
            int more = 0; for (int i = 0; i < f.WordCount; i++) if (f.Weight[i] != Flight.Advice) more++;
            if (more > shown) k.Put('+').Num(more - shown).Text(Wide - 10, 1001, Ink.M, Yellow, Ink.Right);
        }

        // --- flight

        private static void Primary(Ink k, Flight f)
        {
            const float x = 384, y = 300, bottom = 560; k.Clip(0, 44, Wide, bottom); Horizon(k, f, x, y, 9f, 900f, Ink.M);
            // roll scale
            k.Arc(x, y, 214, -60, 60, 2.5f, White); foreach (int a in Rolls) k.Tick(x, y, 214, a % 30 == 0 ? 236 : 227, a, 3f, White); k.Tri(x, y - 214, x - 11, y - 236, x + 11, y - 236, White);
            float r = Mathf.Clamp(Turned(f.Roll), -65f, 65f) * -1f, rs = Mathf.Sin(r * Mathf.Deg2Rad), rk = Mathf.Cos(r * Mathf.Deg2Rad); Vector2 P(float px, float py) => new Vector2(x + px * rk - py * rs, y + px * rs + py * rk);
            Vector2 t0 = P(0, -212), t1 = P(-12, -190), t2 = P(12, -190); k.Tri(t0.x, t0.y, t1.x, t1.y, t2.x, t2.y, Yellow);
            // slip: the bar under the triangle wanders to the side the ball would
            float slip = Mathf.Clamp(-f.Side * 220f, -40f, 40f); Vector2 b0 = P(slip - 14, -182), b1 = P(slip + 14, -182); k.Line(b0.x, b0.y, b1.x, b1.y, 6f, Yellow);
            Lead(k, f, x, y, 9f); Wings(k, x, y, 1f); k.NoClip();

            SpeedTape(k, f, 0, 60, 128, 540); HeightTape(k, f, 628, 60, Wide, 540);
            k.Line(0, bottom, Wide, bottom, 2f, Grey);

            // engines at the left, rotor and height over the ground at the right
            Pair(k, f, 8, 578, 176, 968); Radar(k, f, 668, 664, 90);
            k.Text("NR", 584, 800, Ink.M, Label); Digits(k, f.Rotor * 100f, 654, 776, 760, 826, Ink.L, RotorColour(f.Rotor));
            for (int i = 0; i < 2; i++) { k.Put("NG").Num(i + 1).Text(584, 856 + i * 46, Ink.M, Label); k.Num(f.Speed[i] * 100f).Text(756, 856 + i * 46, Ink.L, EngineColour(f, i), Ink.Right); }
            k.Put("G ").Dec(f.Load).Text(756, 948, Ink.M, White, Ink.Right);
            Compass(k, f, 384, 830, 178); Head(k, 0); Foot(k, f);
        }
        private static readonly int[] Rolls = { -60, -45, -30, -20, -10, 0, 10, 20, 30, 45, 60 };

        private static void Wings(Ink k, float x, float y, float s)
        {
            for (int o = 0; o < 2; o++)
            {
                Color c = o == 0 ? Black : Yellow; float w = (o == 0 ? 11f : 6f) * s;
                k.Line(x - 130 * s, y, x - 52 * s, y, w, c); k.Line(x - 54 * s, y - 2 * s, x - 54 * s, y + 20 * s, w, c); k.Line(x + 52 * s, y, x + 130 * s, y, w, c); k.Line(x + 54 * s, y - 2 * s, x + 54 * s, y + 20 * s, w, c);
                float d = (o == 0 ? 7f : 4.5f) * s; k.Fill(x - d, y - d, x + d, y + d, c);
            }
        }

        private static void Horizon(Ink k, Flight f, float x, float y, float perDegree, float reach, int size)
        {
            float a = -f.Roll * Mathf.Deg2Rad, s = Mathf.Sin(a), c = Mathf.Cos(a), h = f.Pitch * perDegree;
            float X(float px, float py) => x + px * c - py * s; float Y(float px, float py) => y + px * s + py * c;      // px, py: in the turned picture; the horizon lies at py = h
            void Band(float p0, float p1, Color c0, Color c1) => k.Fade(X(-reach, p0), Y(-reach, p0), X(reach, p0), Y(reach, p0), X(reach, p1), Y(reach, p1), X(-reach, p1), Y(-reach, p1), c0, c1);
            float d1 = 40f * perDegree; Band(h, h - d1, SkyLow, SkyTop); Band(h - d1, h - 3000f, SkyTop, SkyTop); Band(h, h + d1, EarthTop, EarthLow); Band(h + d1, h + 3000f, EarthLow, EarthLow);
            k.Line(X(-reach, h), Y(-reach, h), X(reach, h), Y(reach, h), 3.5f, White);
            float cap = Ink.Cap(size), wide = perDegree * 9f; int step = perDegree < 5f ? 10 : 5;
            for (int d = -90; d <= 90; d += step)
            {
                float p = h - d * perDegree; if (d == 0 || Mathf.Abs(p) > 20f * perDegree) continue; bool ten = d % 10 == 0; float w = ten ? wide : wide * 0.5f;
                if (d > 0) k.Line(X(-w, p), Y(-w, p), X(w, p), Y(w, p), 2.5f, White); else { k.Dashed(X(-w, p), Y(-w, p), X(-8, p), Y(-8, p), 2.5f, White, 14f, 8f); k.Dashed(X(w, p), Y(w, p), X(8, p), Y(8, p), 2.5f, White, 14f, 8f); }
                if (!ten) continue; int n = Mathf.Abs(d); float o = w + cap * 1.1f; k.Num(n).Text(X(-o, p), Y(-o, p), size, White, Ink.Middle, -f.Roll); k.Num(n).Text(X(o, p), Y(o, p), size, White, Ink.Middle, -f.Roll);
            }
        }

        private static void SpeedTape(Ink k, Flight f, float x0, float y0, float x1, float y1)
        {
            float y = (y0 + y1) * 0.5f, v = f.AirSpeed * f.PerSpeed; const float per = 3.6f; k.Fill(x0, y0, x1, y1, Shade); k.Clip(x0, y0, x1, y1);
            for (int n = Mathf.Max(0, (int)((v - (y1 - y) / per) / 10f)) * 10; n <= v + (y - y0) / per + 10f; n += 10) { float at = y + (v - n) * per; bool big = n % 20 == 0; k.Line(x1 - (big ? 22 : 13), at, x1, at, 2.5f, White); if (big) k.Num(n).Text(x1 - 30, at, Ink.M, White, Ink.Right); }
            k.NoClip(); k.Line(x1, y0, x1, y1, 2f, White); k.Fill(x0 + 2, y - 36, x1 - 16, y + 36, Black); k.Box(x0 + 2, y - 36, x1 - 16, y + 36, 2.5f, White); k.Num(v).Text(x1 - 22, y, Ink.L, White, Ink.Right);
            k.Fill(x0, y1 - 38, x1, y1, Black); k.Text(f.SpeedUnit, x0 + 8, y1 - 18, Ink.S, Label);
        }

        private static void HeightTape(Ink k, Flight f, float x0, float y0, float x1, float y1)
        {
            float y = (y0 + y1) * 0.5f, v = f.Height * f.PerHeight, per = 0.62f; int step = 50, big = 100; if (f.PerHeight < 2f) { per = 1.9f; step = 10; big = 50; }
            k.Fill(x0, y0, x1, y1, Shade); k.Clip(x0, y0, x1, y1);
            for (int n = Mathf.FloorToInt((v - (y1 - y) / per) / step) * step; n <= v + (y - y0) / per; n += step) { float at = y + (v - n) * per; bool b = n % big == 0; k.Line(x0, at, x0 + (b ? 18 : 11), at, 2.5f, White); if (b) k.Num(n).Text(x1 - 6, at, Ink.M, White, Ink.Right); }
            k.NoClip(); k.Line(x0, y0, x0, y1, 2f, White); k.Fill(x0 + 10, y - 36, x1, y + 36, Black); k.Box(x0 + 10, y - 36, x1, y + 36, 2.5f, White); k.Num(v).Text(x1 - 6, y, Ink.Whole(v) > 9999 || v < -999.5f ? Ink.M : Ink.L, White, Ink.Right);
            k.Fill(x0, y1 - 38, x1, y1, Black); k.Put(f.HeightUnit).Put(" MSL").Text(x0 + 10, y1 - 18, Ink.S, Label);
            // climb: a bar beside the tape, full at 2,000 ft a minute, and the number in hundreds
            float full = 10.16f, c = Mathf.Clamp(f.Climb / full, -1f, 1f), half = (y1 - y0) * 0.5f - 60f, vx = x0 - 20; k.Fill(vx - 11, y - half, vx + 11, y + half, Shade);
            for (int i = -2; i <= 2; i++) k.Line(vx - 11, y - i * half * 0.5f, vx + 11, y - i * half * 0.5f, 2f, i == 0 ? White : Grey);
            if (Mathf.Abs(c) > 0.01f) k.Fill(vx - 6, Mathf.Min(y, y - c * half), vx + 6, Mathf.Max(y, y - c * half), Green);
            float rate = f.PerHeight < 2f ? f.Climb : f.Climb * f.PerHeight * 60f; k.Fill(vx - 72, y1 - 38, x0, y1, Black); if (f.PerHeight < 2f) { k.Put(rate >= 0f ? '+' : '-').Dec(Mathf.Abs(rate)); } else k.Put(rate >= 0f ? '+' : '-').Num(Mathf.Round(Mathf.Abs(rate) / 50f) * 50f);
            k.Text(x0 - 6, y1 - 18, Ink.S, Green, Ink.Right);
        }

        private static Color RotorColour(float r) => r > 1.07f || r < 0.9f ? Red : r < 0.95f ? Yellow : Green;
        private static Color EngineColour(Flight f, int i) => f.Engine[i] == Flight.Failed ? Red : f.Engine[i] == Flight.Runs ? White : f.Engine[i] == Flight.Starting ? Yellow : Grey;
        private static Color TorqueColour(float t) => t > 1.1f ? Red : t > 1f ? Yellow : Green;

        private static void Digits(Ink k, float v, float x0, float y0, float x1, float y1, int size, Color c) { k.Fill(x0, y0, x1, y1, Black); k.Box(x0, y0, x1, y1, 2f, Grey); k.Num(v).Text((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, v > 99.5f && x1 - x0 < 98f ? Ink.M : size, c, Ink.Middle); }

        /// <summary>Both engines' torque: numbers over upright bars with a scale to 120 % between them.</summary>
        private static void Pair(Ink k, Flight f, float x0, float y0, float x1, float y1)
        {
            float m = (x0 + x1) * 0.5f, top = y0 + 92, low = y1 - 10; k.Text("TQ %", m, y0 + 12, Ink.S, Label, Ink.Middle); float At(float v) => low - Mathf.Clamp(v, 0f, 1.2f) / 1.2f * (low - top);
            for (int i = 0; i < 2; i++)
            {
                float a = i == 0 ? x0 : m + 4, x = i == 0 ? x0 + 26 : x1 - 26; bool dead = f.Engine[i] == Flight.Failed; Digits(k, f.Torque[i] * 100f, a, y0 + 30, a + (x1 - x0) * 0.5f - 4, y0 + 76, Ink.L, dead ? Red : TorqueColour(f.Torque[i]));
                k.Fill(x - 14, top, x + 14, low, Dim); k.Fill(x - 14, At(f.Torque[i]), x + 14, low, TorqueColour(f.Torque[i])); k.Line(x - 18, At(1f), x + 18, At(1f), 4f, Red); if (dead) Cross(k, x - 20, top, x + 20, low);
            }
            for (int n = 0; n <= 120; n += 20) { float y = At(n / 100f); k.Num(n).Text(m, y, Ink.S, White, Ink.Middle); }
        }
        private static void Cross(Ink k, float x0, float y0, float x1, float y1) { k.Line(x0, y0, x1, y1, 5f, Red); k.Line(x1, y0, x0, y1, 5f, Red); }

        /// <summary>Height over the ground: even up to 100, from there to 1,000 ever closer.</summary>
        private static void Radar(Ink k, Flight f, float x, float y, float r)
        {
            float v = f.RadarHeight * f.PerHeight; float At(float h) => h <= 100f ? h * 1.6f : 160f + 140f * Mathf.Log10(Mathf.Min(h, 1000f) / 100f); float low = f.PerHeight < 2f ? 15f : 50f;
            k.Arc(x, y, r - 5, 0, At(low), 6f, Red); k.Circle(x, y, r, 2.5f, White);
            for (int n = 0; n <= 100; n += 10) k.Tick(x, y, r - (n % 50 == 0 ? 18 : 10), r, At(n), 2.5f, White); foreach (int n in Highs) k.Tick(x, y, r - 14, r, At(n), 2.5f, White);
            bool lost = v > 2500f; if (!lost) { float a = At(v) * Mathf.Deg2Rad, s = Mathf.Sin(a), c = -Mathf.Cos(a), e = r - 14; k.Tri(x + s * e, y + c * e, x + s * (e - 19) + c * 8, y + c * (e - 19) - s * 8, x + s * (e - 19) - c * 8, y + c * (e - 19) + s * 8, White); }
            if (lost) k.Put("---"); else k.Num(v); k.Text(x, y, v > 999.5f ? Ink.M : Ink.L, !lost && v < low ? Yellow : Green, Ink.Middle); k.Put(f.HeightUnit).Text(x, y + 36, Ink.S, Label, Ink.Middle);
        }
        private static readonly int[] Highs = { 200, 300, 500, 1000 };

        /// <summary>The compass: all round, turning under the nose, with track, wind, target and the nearest places.</summary>
        private static void Compass(Ink k, Flight f, float x, float y, float r)
        {
            k.Clip(180, 562, 580, 976); k.Circle(x, y, r, 2.5f, White); k.Arc(x, y, r * 0.5f, 0, 360, 2f, Grey, true);
            for (int d = 0; d < 360; d += 10)
            {
                float a = d - f.Heading; bool big = d % 30 == 0; k.Tick(x, y, r - (big ? 18 : 10), r, a, 2.5f, White); if (!big) continue;
                float q = a * Mathf.Deg2Rad, s = Mathf.Sin(q), c = -Mathf.Cos(q), w = r - 36; if (d == 0) k.Put('N'); else if (d == 90) k.Put('E'); else if (d == 180) k.Put('S'); else if (d == 270) k.Put('W'); else k.Num(d / 10); k.Text(x + s * w, y + c * w, d % 90 == 0 ? Ink.M : Ink.S, d == 0 ? Yellow : White, Ink.Middle, a);
            }
            if (f.GroundSpeed > 2f) { float a = f.Track - f.Heading; k.Tick(x, y, 40, r - 60, a, 3f, Green); Diamond(k, x, y, r, a, 9f, Green); }
            if (f.HasTarget) Arrow(k, x, y, r - 52, f.TargetBearing - f.Heading, Magenta);
            Own(k, x, y, 1f, White); k.Tri(x, y - r + 2, x - 12, y - r - 20, x + 12, y - r - 20, White);
            k.NoClip(); k.Fill(x - 62, 572, x + 62, 628, Black); k.Box(x - 62, 572, x + 62, 628, 2.5f, White); k.Num(Round360(f.Heading), 3).Text(x, 600, Ink.L, White, Ink.Middle);
            k.Put("GS ").Num(f.GroundSpeed * f.PerSpeed).Text(192, 580, Ink.S, Green); if (f.WindSpeed > 0.5f) { k.Num(Round360(f.WindFrom), 3).Put('/').Num(f.WindSpeed * f.PerSpeed).Text(192, 610, Ink.S, Green); Wind(k, 204, 648, f.WindFrom - f.Heading); }
            if (f.HasTarget) { k.Text("TGT", 572, 580, Ink.S, Magenta, Ink.Right); k.Dec(f.TargetFar * f.PerFar).Text(572, 610, Ink.S, Magenta, Ink.Right); }
        }
        private static void Diamond(Ink k, float x, float y, float r, float a, float s, Color c) { float q = a * Mathf.Deg2Rad, px = x + Mathf.Sin(q) * r, py = y - Mathf.Cos(q) * r; k.Quad(px, py - s, px + s, py, px, py + s, px - s, py, c); }
        private static void Arrow(Ink k, float x, float y, float r, float a, Color c)
        {
            float q = a * Mathf.Deg2Rad, s = Mathf.Sin(q), o = -Mathf.Cos(q); k.Tick(x, y, 36, r - 16, a, 4f, c); k.Tick(x, y, 36, r - 16, a + 180f, 4f, c); k.Tri(x + s * r, y + o * r, x + s * (r - 24) + o * 11, y + o * (r - 24) - s * 11, x + s * (r - 24) - o * 11, y + o * (r - 24) + s * 11, c);
        }
        /// <summary>Points where the wind goes.</summary>
        private static void Wind(Ink k, float x, float y, float from) { float q = (from + 180f) * Mathf.Deg2Rad, s = Mathf.Sin(q), c = -Mathf.Cos(q); k.Line(x - s * 18, y - c * 18, x + s * 8, y + c * 8, 3f, Green); k.Tri(x + s * 20, y + c * 20, x + s * 4 + c * 8, y + c * 4 - s * 8, x + s * 4 - c * 8, y + c * 4 + s * 8, Green); }
        /// <summary>Our helicopter from above: rotor cross, body, tail.</summary>
        private static void Own(Ink k, float x, float y, float s, Color c) { k.Circle(x, y - 4 * s, 17 * s, 2f, c); k.Line(x, y - 18 * s, x, y + 32 * s, 5f * s, c); k.Line(x - 9 * s, y + 29 * s, x + 9 * s, y + 29 * s, 4f * s, c); }

        // --- engines

        private static void Engines(Ink k, Flight f)
        {
            const float top = 138, low = 452; k.Fill(0, 44, Wide, 500, Black);
            Bar(k, 67, top, low, f.Torque[0], 0f, 1.2f, 1f, 1.1f, 0f, 0f, "TQ1", f.Engine[0] == Flight.Failed, 20); Bar(k, 183, top, low, f.Torque[1], 0f, 1.2f, 1f, 1.1f, 0f, 0f, "TQ2", f.Engine[1] == Flight.Failed, 20);
            Bar(k, 322, top, low, f.Rotor, 0f, 1.2f, 1.02f, 1.07f, 0.95f, 0.9f, "NR", false, 20);
            Bar(k, 466, top, low, f.Speed[0], 0f, 1.2f, 1.02f, 1.07f, 0f, 0f, "NG1", f.Engine[0] == Flight.Failed, 20); Bar(k, 582, top, low, f.Speed[1], 0f, 1.2f, 1.02f, 1.07f, 0f, 0f, "NG2", f.Engine[1] == Flight.Failed, 20);
            Bar(k, 700, top, low, f.Lever, 0f, 1f, 9f, 9f, 0f, 0f, "COLL", false, 20);
            k.Line(250, 70, 250, 490, 2f, Dim); k.Line(394, 70, 394, 490, 2f, Dim); k.Line(640, 70, 640, 490, 2f, Dim); k.Line(0, 506, Wide, 506, 2f, Grey);

            // messages: warnings and cautions left, the rest right
            int l = 0, r = 0, left = 0; for (int i = 0; i < f.WordCount; i++) if (f.Weight[i] != Flight.Advice) left++; for (int i = 0; i < f.WordCount; i++)
            {
                byte w = f.Weight[i]; if (w == Flight.Advice) { if (r < 6) { k.Put(f.Words[i], 15); k.Text(412, 536 + r++ * 38, Ink.M, White); } continue; }
                if (l >= 6) continue; float y = 536 + l++ * 38; k.Put(f.Words[i], 15); bool full = w == Flight.Warning && f.Lit; if (full) { k.Fill(8, y - 18, 360, y + 18, Red); k.Text(18, y, Ink.M, Black); } else if (w == Flight.Warning) { k.Box(8, y - 18, 360, y + 18, 2.5f, Red); k.Text(18, y, Ink.M, Red); } else k.Text(18, y, Ink.M, Yellow);
                if (l == 6 && left > 6) k.Put('+').Num(left - 6).Text(354, y, Ink.M, full ? Black : w == Flight.Warning ? Red : Yellow, Ink.Right);      // six lines are all there is room for
            }
            if (l == 0) k.Text("NO CAUTIONS", 18, 536, Ink.M, Grey);
            k.Line(386, 516, 386, 752, 2f, Dim); k.Line(0, 764, Wide, 764, 2f, Grey);

            // fuel
            k.Text("FUEL KG", 18, 790, Ink.S, Label); float x = 70;
            for (int i = 0; i < f.Tanks && i < 4; i++, x += 118)
            {
                float share = f.FuelFull[i] > 0f ? Mathf.Clamp01(f.Fuel[i] / f.FuelFull[i]) : 0f; Color c = share < 0.1f ? Yellow : Green; k.Fill(x - 24, 856, x + 24, 976, Dim); k.Fill(x - 24, 976 - share * 120f, x + 24, 976, c); k.Box(x - 26, 854, x + 26, 978, 2f, Grey);
                k.Num(f.Fuel[i]).Text(x, 832, Ink.M, c, Ink.Middle); k.Text(f.TankName[i], x, 1002, Ink.S, Label, Ink.Middle);
            }
            Line(k, "TOTAL", f.FuelTotal, 0, 806, f.FuelCapacity > 0f && f.FuelTotal < f.FuelCapacity * 0.15f ? Yellow : Green, Ink.L); Line(k, "KG/H", f.FuelFlow, 0, 856, White, Ink.L);
            k.Text("TIME", 412, 906, Ink.M, Label); if (f.FuelFlow > 5f) { int min = Mathf.Min(599, Ink.Whole(f.FuelTotal / f.FuelFlow * 60f)); k.Num(min / 60).Put(':').Num(min % 60, 2); } else k.Put("--:--"); k.Text(750, 906, Ink.L, White, Ink.Right);
            Line(k, "MASS KG", f.Mass, 0, 956, White, Ink.L); k.Put("PWR KW ").Num(f.Power[0]).Put(' ').Num(f.Power[1]).Text(750, 1002, Ink.S, Grey, Ink.Right);
            Head(k, 2);
        }
        private static void Line(Ink k, string name, float v, int places, float y, Color c, int size) { k.Text(name, 412, y, Ink.M, Label); k.Num(v).Text(750, y, size, c, Ink.Right); }

        /// <summary>An upright bar with its number in a box on top. Yellow and red begin at these values, going up and going down.</summary>
        private static void Bar(Ink k, float x, float top, float low, float v, float from, float to, float yellow, float red, float lowYellow, float lowRed, string name, bool dead, int step)
        {
            float At(float a) => low - Mathf.Clamp01((a - from) / (to - from)) * (low - top); Color c = dead ? Red : v >= red || v < lowRed ? Red : v > yellow || v < lowYellow ? Yellow : Green;
            Digits(k, v * 100f, x - 54, 58, x + 54, 112, Ink.L, c);
            k.Fill(x - 4, top, x + 30, low, Dim); k.Fill(x - 4, At(v), x + 30, low, c);
            if (red < 5f) k.Fill(x + 32, At(to), x + 38, At(red), Red); if (yellow < 5f) k.Fill(x + 32, At(red), x + 38, At(yellow), Yellow); if (lowYellow > 0f) { k.Fill(x + 32, At(lowYellow), x + 38, At(lowRed), Yellow); k.Fill(x + 32, At(yellow), x + 38, At(lowYellow), Green); } else k.Fill(x + 32, At(yellow), x + 38, At(from), Green);
            for (int n = Mathf.RoundToInt(from * 100f); n <= Mathf.RoundToInt(to * 100f); n += step) { float y = At(n / 100f); k.Line(x - 14, y, x - 4, y, 2f, White); k.Num(n).Text(x - 18, y, Ink.S, Grey, Ink.Right); }
            if (dead) Cross(k, x - 8, top, x + 34, low); k.Text(name, x, low + 28, Ink.S, Label, Ink.Middle);
        }

        // --- map

        private static void Map(Ink k, Flight f)
        {
            Area(k, f, 0, 44, Wide, 868, 384, 560, 420f);
            k.Fill(0, 868, Wide, High, Black); k.Line(0, 868, Wide, 868, 2f, Grey);
            k.Text("POS", 14, 898, Ink.S, Label); k.Text(f.Grid, 84, 898, Ink.M, White); k.Put("GS ").Num(f.GroundSpeed * f.PerSpeed).Put(' ').Put(f.SpeedUnit).Text(754, 898, Ink.M, Green, Ink.Right);
            Nearest(k, f, 940); Head(k, 1); Foot(k, f);
        }

        /// <summary>The nearest of our own bases: name, bearing, distance.</summary>
        private static void Nearest(Ink k, Flight f, float y)
        {
            int best = -1; float far = 1e12f; for (int i = 0; i < f.PlaceCount; i++) { if (f.Places[i].Kind != Flight.Base || f.Places[i].Side != 1) continue; float e = f.Places[i].X - f.X, n = f.Places[i].Z - f.Z, d = e * e + n * n; if (d < far) { far = d; best = i; } }
            if (best < 0) return; float a = Mathf.Atan2(f.Places[best].X - f.X, f.Places[best].Z - f.Z) * Mathf.Rad2Deg; k.Put(f.Places[best].Name, 17); k.Text(14, y, Ink.M, Cyan);
            k.Num(Round360(a), 3).Put(' ').Dec(Mathf.Sqrt(far) * f.PerFar).Put(' ').Put(f.FarUnit).Text(754, y, Ink.M, Cyan, Ink.Right);
        }

        /// <summary>A moving map, our heading up. x, y: where we are in it; r: pixels to the outer range ring.</summary>
        private static void Area(Ink k, Flight f, float x0, float y0, float x1, float y1, float x, float y, float r)
        {
            k.Clip(x0, y0, x1, y1); k.Fill(x0, y0, x1, y1, C0); float per = r / f.MapRange;
            // Darkened, so that the signs stand out.
            if (f.Map != null && f.MapSize > 0f) { k.Turned(f.Map, x, y, new Vector2(f.X / f.MapSize + 0.5f, f.Z / f.MapDeep + 0.5f), 1f / (f.MapSize * per), 1f / (f.MapDeep * per), f.Heading, MapTint); }
            k.Arc(x, y, r, 0, 360, 2f, White, true); k.Arc(x, y, r * 0.5f, 0, 360, 2f, White, true);
            for (int d = 0; d < 360; d += 30) { float a = d - f.Heading, q = a * Mathf.Deg2Rad; k.Tick(x, y, r - 12, r, a, 2.5f, White); if (d % 90 == 0) k.Text(d == 0 ? "N" : d == 90 ? "E" : d == 180 ? "S" : "W", x + Mathf.Sin(q) * (r - 30), y - Mathf.Cos(q) * (r - 30), Ink.M, d == 0 ? Yellow : White, Ink.Middle); }

            float h = f.Heading * Mathf.Deg2Rad, hs = Mathf.Sin(h), hc = Mathf.Cos(h); float px = 0f, py = 0f;
            bool At(ref Flight.Contact c) { float e = (c.X - f.X) * per, n = (c.Z - f.Z) * per; px = x + e * hc - n * hs; py = y - (e * hs + n * hc); return px > x0 - 30 && px < x1 + 30 && py > y0 - 30 && py < y1 + 30; }
            for (int i = 0; i < f.PlaceCount; i++)
            {
                if (!At(ref f.Places[i])) continue; Color c = SideColour(f.Places[i].Side);
                if (f.Places[i].Kind == Flight.Base) { k.Circle(px, py, 15, 3f, c); k.Line(px - 9, py, px + 9, py, 5f, c); } else { k.Box(px - 12, py - 12, px + 12, py + 12, 3f, Yellow); k.Fill(px - 3, py - 3, px + 3, py + 3, Yellow); }
                if (f.Places[i].Name != null) { k.Put(f.Places[i].Name, 12); k.Text(px, py + 32, Ink.S, f.Places[i].Kind == Flight.Goal ? Yellow : c, Ink.Middle); }
            }
            for (int i = 0; i < f.ContactCount; i++)
            {
                if (!At(ref f.Contacts[i])) continue; ref Flight.Contact c = ref f.Contacts[i]; Color col = SideColour(c.Side); if (c.Old) col = Color.Lerp(col, C0, 0.45f);
                Sign(k, px, py, c.Kind, c.Heading - f.Heading, col); if (c.Chosen) { k.Box(px - 19, py - 19, px + 19, py + 19, 3f, Magenta); }
            }
            k.Fill(x - 26, y - 30, x + 26, y + 38, Shade); Own(k, x, y, 1.2f, White);
            k.Fill(x0 + 8, y1 - 46, x0 + 140, y1 - 8, Shade); k.Num(f.MapRange * f.PerFar).Put(' ').Put(f.FarUnit).Text(x0 + 16, y1 - 27, Ink.M, White);
            k.Fill(x - 56, y0 + 6, x + 56, y0 + 54, Black); k.Box(x - 56, y0 + 6, x + 56, y0 + 54, 2.5f, White); k.Num(Round360(f.Heading), 3).Text(x, y0 + 30, Ink.L, White, Ink.Middle); k.NoClip();
        }
        private static readonly Color C0 = C(0x0a1420), MapTint = C(0xa8b0b8);
        private static Color SideColour(sbyte s) => s > 0 ? Cyan : s < 0 ? Red : White;

        private static void Sign(Ink k, float x, float y, byte kind, float a, Color c)
        {
            float q = a * Mathf.Deg2Rad, s = Mathf.Sin(q), o = -Mathf.Cos(q);
            switch (kind)
            {
                case Flight.Plane: k.Tri(x + s * 13, y + o * 13, x - s * 9 + o * 9, y - o * 9 - s * 9, x - s * 9 - o * 9, y - o * 9 + s * 9, c); break;
                case Flight.Ship: k.Line(x - s * 14, y - o * 14, x + s * 14, y + o * 14, 6f, c); k.Line(x - o * 7, y + s * 7, x + o * 7, y - s * 7, 4f, c); break;
                case Flight.Building: k.Box(x - 7, y - 7, x + 7, y + 7, 2.5f, c); break;
                case Flight.Missile: k.Line(x - s * 10, y - o * 10, x + s * 10, y + o * 10, 3f, Yellow); break;
                default: k.Fill(x - 7, y - 7, x + 7, y + 7, c); break;
            }
        }

        // --- the sight

        private static void Video(Ink k, Flight f)
        {
            const float top = 44, low = 630;      // the game's pane is 500 x 381
            k.Fill(0, top, Wide, low, Black); if (f.Sight != null) k.Picture(f.Sight, 0, top, Wide, low, f.SightPart, Color.white); else { k.Box(120, 220, 648, 440, 3f, Grey); k.Text("NO VIDEO", 384, 330, Ink.L, Grey, Ink.Middle); }
            k.Fill(0, low, Wide, 694, Black); k.Line(0, low, Wide, low, 2f, Grey);
            if (f.HasTarget) { k.Put(f.Target, 16); k.Text(12, 662, Ink.M, Magenta); k.Num(Round360(f.TargetBearing), 3).Put(' ').Dec(f.TargetFar * f.PerFar).Put(' ').Put(f.FarUnit).Text(756, 662, Ink.M, Magenta, Ink.Right); }
            else { k.Text("NO TARGET", 12, 662, Ink.M, Grey); k.Text(f.SightMode, 756, 662, Ink.M, Label, Ink.Right); }
            Area(k, f, 0, 694, Wide, 976, 384, 900, 180f); k.Line(0, 694, Wide, 694, 2f, Grey); Head(k, 3); Foot(k, f);
        }

        // --- weapons and threats

        private static void Weapons(Ink k, Flight f)
        {
            k.Fill(0, 44, Wide, 976, Black); k.Text("STATIONS", 14, 68, Ink.S, Label); k.Text(f.Safe ? "SAFE" : "ARMED", 754, 68, Ink.M, f.Safe ? Green : Red, Ink.Right);
            float y = 92; int rows = Mathf.Min(f.StationCount, 6); const float high = 54;
            // More than fit: the rows move on just so far that the chosen one is the last of them.
            int first = 0; for (int i = rows; i < f.StationCount; i++) if (f.Stations[i].Active) first = i - rows + 1; if (f.StationCount > rows) k.Put('+').Num(f.StationCount - rows).Put(" MORE").Text(384, 68, Ink.S, Yellow, Ink.Middle);
            for (int i = first; i < first + rows; i++, y += high) Row(k, ref f.Stations[i], i + 1, y, Green);
            if (rows == 0) { k.Text("NONE", 384, y + 26, Ink.M, Grey, Ink.Middle); y += high; }
            y += 6; k.Line(0, y, Wide, y, 2f, Dim); y += 6; for (int i = 0; i < f.MeasureCount && i < 2; i++, y += high) Row(k, ref f.Measures[i], 0, y, Cyan);
            k.Line(0, y + 4, Wide, y + 4, 2f, Grey);

            float cy = (y + 976) * 0.5f + 8, r = Mathf.Min(196f, (976 - y) * 0.5f - 24f); const float x = 384; k.Circle(x, cy, r, 2.5f, Grey); k.Arc(x, cy, r * 0.5f, 0, 360, 2f, Dim, true);
            for (int d = 0; d < 360; d += 30) k.Tick(x, cy, r, r + (d % 90 == 0 ? 14 : 8), d, 2.5f, Grey); Own(k, x, cy, 1f, White);
            for (int i = f.ThreatCount - 1; i >= 0; i--)
            {
                ref Flight.Threat t = ref f.Threats[i]; float a = (t.Bearing - f.Heading) * Mathf.Deg2Rad, d = r * (t.Level == 3 ? Mathf.Lerp(0.25f, 0.95f, Mathf.Clamp01(t.Far / 8000f)) : t.Level == 2 ? 0.6f : 0.85f), px = x + Mathf.Sin(a) * d, py = cy - Mathf.Cos(a) * d; Color c = t.Level == 3 ? Red : t.Level == 2 ? Yellow : Green;
                if (t.Level == 3) { k.Line(x, cy, px, py, 2.5f, Red); k.Tri(px, py - 14, px - 13, py + 10, px + 13, py + 10, Red); k.Dec(t.Far / 1000f).Text(px, py + 28, Ink.S, Red, Ink.Middle); }
                else { if (t.Level == 2) { k.Box(px - 34, py - 16, px + 34, py + 16, 2.5f, Yellow); } k.Put(t.Name, 4); k.Text(px, py, Ink.S, c, Ink.Middle); }
            }
            k.Text("THREATS", 14, y + 30, Ink.S, Label); if (f.Missiles > 0) { k.Fill(8, 926, 214, 970, Red); k.Put("MISSILE ").Num(f.Missiles).Text(111, 948, Ink.M, Black, Ink.Middle); } else if (f.ThreatCount == 0) k.Text("CLEAR", 14, 950, Ink.M, Green);
            Head(k, 4); Foot(k, f);
        }

        private static void Row(Ink k, ref Flight.Station s, int number, float y, Color c)
        {
            const float mid = 26; float share = s.Full > 0 ? Mathf.Clamp01(s.Ammo / (float)s.Full) : 0f; bool none = s.Ammo <= 0; Color ink = none ? Yellow : s.Active ? Black : c; if (s.Active) k.Fill(6, y + 2, 762, y + 50, none ? Dim : c);
            if (number > 0) k.Num(number).Text(30, y + mid, Ink.M, s.Active ? none ? Yellow : Black : Label, Ink.Middle); k.Put(s.Name, 17); k.Text(58, y + mid, Ink.M, ink);
            if (s.Active && !none) k.Fill(474, y + 16, 606, y + 38, Black); k.Fill(476, y + 18, 604, y + 36, Dim); k.Fill(476, y + 18, 476 + 128 * share, y + 36, none ? Yellow : c); if (s.Reloads) k.Text("RELOAD", 750, y + mid, Ink.M, s.Active ? ink : Yellow, Ink.Right); else k.Num(s.Ammo).Text(750, y + mid, Ink.L, ink, Ink.Right);
        }

        // --- the small ones. w, h: their pixels.

        private static readonly Color CduBack = Black, CduInk = Green, CduLabel = C(0x23a04c);
        /// <summary>The control units on the middle console: green on black (the author's wish). Left where we are and where to, right the state of things.</summary>
        internal static void Console(Ink k, Flight f, bool right, int w, int h)
        {
            k.Fill(0, 0, w, h, CduBack); k.Text(right ? "STATUS" : "POSITION", w * 0.5f, 26, Ink.M, CduInk, Ink.Middle); k.Num(right ? 2 : 1).Put("/2").Text(w - 10, 26, Ink.S, CduLabel, Ink.Right); k.Line(0, 48, w, 48, 2f, CduLabel);
            void Two(string a, float y) => k.Text(a, 12, y, Ink.S, CduLabel); const float x = 500; const float step = 54; float at = 78;
            if (!right)
            {
                Two("POS", at); k.Text(f.Grid, x, at, Ink.M, CduInk, Ink.Right); at += step; Two("HDG / TRK", at); k.Num(Round360(f.Heading), 3).Put(" / ").Num(Round360(f.Track), 3).Text(x, at, Ink.M, CduInk, Ink.Right); at += step;
                Two("GS", at); k.Num(f.GroundSpeed * f.PerSpeed).Put(' ').Put(f.SpeedUnit).Text(x, at, Ink.M, CduInk, Ink.Right); at += step; Two("WIND", at); k.Num(Round360(f.WindFrom), 3).Put('/').Num(f.WindSpeed * f.PerSpeed).Text(x, at, Ink.M, CduInk, Ink.Right); at += step;
                Two("NEXT", at); int n = -1; for (int i = 0; i < f.PlaceCount && n < 0; i++) if (f.Places[i].Kind == Flight.Goal) n = i;
                if (n < 0) k.Text("NONE", x, at, Ink.M, CduInk, Ink.Right);
                else { float e = f.Places[n].X - f.X, o = f.Places[n].Z - f.Z; k.Put(f.Places[n].Name ?? "GOAL", 14).Text(x, at, Ink.M, CduInk, Ink.Right); at += step; k.Num(Round360(Mathf.Atan2(e, o) * Mathf.Rad2Deg), 3).Put("  ").Dec(Mathf.Sqrt(e * e + o * o) * f.PerFar).Put(' ').Put(f.FarUnit).Text(x, at, Ink.M, CduInk, Ink.Right); }
                return;
            }
            for (int i = 0; i < 2; i++, at += step) { k.Put("ENG ").Num(i + 1).Text(12, at, Ink.S, CduLabel); k.Text(f.Engine[i] == Flight.Runs ? "RUN" : f.Engine[i] == Flight.Starting ? "START" : f.Engine[i] == Flight.Failed ? "FAIL" : "OFF", x, at, Ink.M, f.Engine[i] == Flight.Failed ? Yellow : CduInk, Ink.Right); }
            Two("FUEL KG", at); k.Num(f.FuelTotal).Text(x, at, Ink.M, CduInk, Ink.Right); at += step; Two("STAB", at); if (f.HasStabilator) k.Num(Mathf.Abs(f.Stabilator)).Put(f.Stabilator >= 0f ? " DN" : " UP"); else k.Put("--"); k.Text(x, at, Ink.M, CduInk, Ink.Right); at += step;
            Two("SAS", at); k.Text(f.Hover ? "HOVER HOLD" : f.Assist ? "ON" : "OFF", x, at, Ink.M, f.Assist ? CduInk : Yellow, Ink.Right); at += step; Two("TIME", at); Clock(k, f.Hours).Text(x, at, Ink.M, CduInk, Ink.Right);
        }
        private static Ink Clock(Ink k, float hours) { int s = (int)(Mathf.Repeat(hours, 24f) * 3600f); return k.Num(s / 3600, 2).Put(':').Num(s / 60 % 60, 2).Put(':').Num(s % 60, 2); }

        /// <summary>The standby instrument: attitude with speed and height at the sides.</summary>
        internal static void Standby(Ink k, Flight f, int w, int h)
        {
            float x = w * 0.5f, y = h * 0.46f; Horizon(k, f, x, y, 7f, 500f, Ink.M); k.Arc(x, y, 172, -45, 45, 2.5f, White); for (int a = -45; a <= 45; a += 15) k.Tick(x, y, 172, 186, a, 3f, White);
            float q = Mathf.Clamp(-Turned(f.Roll), -48f, 48f) * Mathf.Deg2Rad, s = Mathf.Sin(q), c = -Mathf.Cos(q); k.Tri(x + s * 170, y + c * 170, x + s * 148 + c * 12, y + c * 148 - s * 12, x + s * 148 - c * 12, y + c * 148 + s * 12, Yellow); Wings(k, x, y, 0.8f);
            k.Fill(0, h - 76, w, h, Black); k.Line(0, h - 76, w, h - 76, 2f, White); k.Num(f.AirSpeed * f.PerSpeed).Text(8, h - 48, Ink.L, White); k.Text(f.SpeedUnit, 8, h - 14, Ink.S, Label); k.Num(f.Height * f.PerHeight).Text(w - 8, h - 48, Ink.L, White, Ink.Right); k.Text(f.HeightUnit, w - 8, h - 14, Ink.S, Label, Ink.Right);
            k.Num(Round360(f.Heading), 3).Text(x, h - 40, Ink.L, Green, Ink.Middle);
        }

        /// <summary>The second small one: a compass with the height over the ground in it.</summary>
        internal static void SmallCompass(Ink k, Flight f, int w, int h)
        {
            float x = w * 0.5f, y = h * 0.54f, r = w * 0.5f - 14f; k.Circle(x, y, r, 3f, White);
            for (int d = 0; d < 360; d += 10) { float a = d - f.Heading; bool big = d % 30 == 0; k.Tick(x, y, r - (big ? 24 : 13), r, a, 3f, White); if (d % 90 == 0) { float q = a * Mathf.Deg2Rad; k.Text(d == 0 ? "N" : d == 90 ? "E" : d == 180 ? "S" : "W", x + Mathf.Sin(q) * (r - 50), y - Mathf.Cos(q) * (r - 50), Ink.L, d == 0 ? Yellow : White, Ink.Middle, a); } }
            k.Tri(x, y - r + 4, x - 13, y - r - 20, x + 13, y - r - 20, Yellow); float v = f.RadarHeight * f.PerHeight; if (v > 2500f) k.Put("---"); else k.Num(v); k.Text(x, y - 6, Ink.XL, Green, Ink.Middle); k.Put("RAD ").Put(f.HeightUnit).Text(x, y + 48, Ink.S, Label, Ink.Middle);
        }

        /// <summary>Two numbers in green, as the small fuel window between the displays.</summary>
        internal static void SmallFuel(Ink k, Flight f, int w, int h)
        {
            k.Text("FUEL KG", 12, 26, Ink.S, Label); k.Num(f.FuelTotal).Text(w - 12, 82, Ink.XL, Green, Ink.Right); k.Text("NR %", 12, 140, Ink.S, Label); k.Num(f.Rotor * 100f).Text(w - 12, 192, Ink.XL, RotorColour(f.Rotor), Ink.Right);
        }
        internal static void Time(Ink k, Flight f, int w, int h) { int s = (int)(Mathf.Repeat(f.Hours, 24f) * 3600f); k.Num(s / 3600, 2).Put(s % 2 == 0 ? ':' : ' ').Num(s / 60 % 60, 2).Text(w * 0.5f, h * 0.36f, Ink.XL, Green, Ink.Middle); int c = (int)Math.Min(f.Clock, 359999.0); k.Put("ET ").Num(c / 3600).Put(':').Num(c / 60 % 60, 2).Put(':').Num(c % 60, 2).Text(w * 0.5f, h * 0.8f, Ink.S, Green, Ink.Middle); }

        private const float WarnerDim = 0.14f;                              // of the light of a lit mark
        private static readonly Color WarnerArrow = C(0xe6e632), WarnerLetter = C(0xf0b040), WarnerLetterRest = new Color(WarnerLetter.r * WarnerDim, WarnerLetter.g * WarnerDim, WarnerLetter.b * WarnerDim, 1f), WarnerRest = new Color(WarnerArrow.r * WarnerDim, WarnerArrow.g * WarnerDim, WarnerArrow.b * WarnerDim, 1f);
        /// <summary>The missile warning's control indicator, after the drawing in an Army aeroplane's manual (TM 1-1510-262-10, figure 4-12): 2 x 4 letters, a ring with an arrow in each corner, D and R. Colours and the shapes of the arrows after a picture of an AH-64D's panel the author showed; the exact shades and the dim level are our choice, and chaff is left out (we have none). Drawn for 512 x 272.</summary>
        internal static void Warner(Ink k, Cmws c, int w, int h)
        {
            if (c == null || !c.Lit) return; const float x = 375, y = 133;
            for (int i = 0; i < 8; i++)
            {
                float cx = 44 + i % 4 * 56, cy = i < 4 ? 89 : 188; char ch = c.Cells[i];
                if (ch == Cmws.Block) k.Fill(cx - 18, cy - 28, cx + 18, cy + 28, Green); else if (ch != ' ') k.Put(ch).Text(cx, cy, Ink.XL, Green, Ink.Middle);
            }
            if (c.Ring == 0) return; bool all = c.Ring == 2; k.Text("D", x, 80, Ink.M, all || c.Dispensing ? WarnerLetter : WarnerLetterRest, Ink.Middle); k.Text("R", x, 187, Ink.M, all || c.Ready ? WarnerLetter : WarnerLetterRest, Ink.Middle);
            for (int i = 0; i < 24; i++)
            {
                int q = i / 6; bool hit = (c.Quads >> q & 1) != 0 || i % 6 == 0 && (c.Quads >> (q + 3) % 4 & 1) != 0; if (hit && !c.Bright) continue;      // a mark on the border belongs to both quarters
                Color ink = all || hit ? WarnerArrow : WarnerRest; if (i % 3 != 0) { k.Tick(x, y, 94, 110, i * 15, 4f, ink); continue; }
                float a = i * 15 * Mathf.Deg2Rad, s = Mathf.Sin(a), o = -Mathf.Cos(a), tip = i % 6 == 0 ? 116 : 113;
                Bar(k, x + s * 93, y + o * 93, x + s * 105, y + o * 105, 10f, ink); k.Tri(x + s * 103 - o * 10, y + o * 103 + s * 10, x + s * tip, y + o * tip, x + s * 103 + o * 10, y + o * 103 - s * 10, ink);
            }
            for (int q = 0; q < 4; q++)
            {
                bool hit = (c.Quads >> q & 1) != 0; if (hit && !c.Bright) continue; Color ink = all || hit ? WarnerArrow : WarnerRest;
                float sx = q < 2 ? 1 : -1, sy = q == 0 || q == 3 ? -1 : 1, ax = x + sx * 121, ay = y + sy * 121, bx = ax - sx * 20, by = ay - sy * 20, on = 21 * 0.70711f;
                k.Tri(ax, ay, ax - sx * 40, ay, ax, ay - sy * 40, ink); Bar(k, bx, by, bx - sx * on, by - sy * on, 26f, ink);
            }
        }
        /// <summary>A broad line; Ink.Line ends at 6 pixels.</summary>
        private static void Bar(Ink k, float x0, float y0, float x1, float y1, float w, Color c)
        {
            float dx = x1 - x0, dy = y1 - y0, l = Mathf.Sqrt(dx * dx + dy * dy), nx = -dy / l * w * 0.5f, ny = dx / l * w * 0.5f;
            k.Quad(x0 + nx, y0 + ny, x1 + nx, y1 + ny, x1 - nx, y1 - ny, x0 - nx, y0 - ny, c); k.Line(x0 + nx, y0 + ny, x1 + nx, y1 + ny, 1f, c); k.Line(x0 - nx, y0 - ny, x1 - nx, y1 - ny, 1f, c);
        }

        /// <summary>The game has no radio sets: the numbers are fixed, only for the look.</summary>
        /// <summary>The window for the flares on the console: how many are left. Drawn for 160 x 80.</summary>
        internal static void Left(Ink k, int left, int w, int h) => k.Num(left, 2).Text(w * 0.5f, h * 0.5f, Ink.XL, Ivory, Ink.Middle);
        private static readonly Color Ivory = C(0xd8dcd4);
        internal static void Radio(Ink k, int which, int w, int h) => k.Text(which == 1 ? "243.000" : which == 2 ? "121.500" : "40.500", w * 0.5f, h * 0.5f, h < 110 ? Ink.L : Ink.L, Green, Ink.Middle);
    }
}
