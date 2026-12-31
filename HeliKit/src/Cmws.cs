using System;

namespace HeliKit
{
    /// <summary>
    /// What the missile warning's control indicator (CMWS) says: quarter of each threat, R, D, the flares, the start-up. It only shows, it releases nothing. Knows neither the game nor Unity, so that the tests run it alone.
    /// Each step: Begin, See for each missile, End. Goes by the time given, never by counted steps. Texts, arrows, R and D follow an Army aeroplane's manual (TM 1-1510-262-10, figure 4-12). Our own choice, no published figure: every time below, LOW at a quarter, the 5 and 80 degrees, R staying lit at 0 flares.
    /// </summary>
    internal sealed class Cmws
    {
        internal const byte FrontRight = 1, RearRight = 2, RearLeft = 4, FrontLeft = 8;
        internal const char Block = '\u007f';                      // a cell with all its points lit
        private const float LampEnd = 1.5f, VersionEnd = 3f, WaitEnd = 6f, TestEnd = 8f, StartEnd = 10f;      // s after power on
        private const float Half = 0.25f, Held = 1f, Swap = 1f, Lost = 0.5f, Least = 1f, Past = 5f, Steep = 80f;     // s: half a flash, D after a release, LOW and OUT against the count, unseen until dropped, shortest stay; degrees: beyond a quarter's border, too steep for a direction

        // --- for the page
        internal bool Lit, Bright, Ready, Dispensing; internal byte Ring, Quads;      // Ring: 0 blank, 1 normal, 2 lamp test. Quads: the flashing quarters, shown while Bright
        internal bool Armed = true;      // the ARM switch: R only shows with it
        internal readonly char[] Cells = new char[8]; internal int Key;                // Key: another number whenever the picture is another one
        // --- for a voice later on: true whether or not a display is drawn
        internal int Threats, Declared; internal uint NewestId; internal byte NewestQuad; internal float NewestAhead;      // Declared: one more with each new missile; NewestId: the youngest one still there, 0 without any; its direction stands still while it is steeper than Steep

        private struct Track { internal uint Id; internal float First, Seen, Ahead; internal byte Quad; }
        private readonly Track[] tracks = new Track[16];
        private bool on, starting, flies, latched, low; private float now, started, warned, released, lowSince; private int flares = -1, full;

        internal Cmws() { Forget(); Blank(); }

        /// <summary>time in seconds; flies: no weight on the wheels; flares -1: there is no ejector.</summary>
        internal void Begin(float time, bool power, bool flies, int flares, int full)
        {
            if (time < now) Forget(); now = time; this.flies = flies;
            if (!power) { Forget(); this.flares = flares; return; }
            if (!on) { on = true; started = time; starting = !flies; }
            if (flares >= 0 && flares < this.flares) released = time; this.flares = flares; this.full = full;
            if (starting && time - started >= StartEnd) starting = false;
        }

        /// <summary>The start-up once more: TEST, or switched on in the air. After Begin; a missile ends it at once.</summary>
        internal void Test() { if (!on) return; starting = true; started = now; }

        /// <summary>A missile coming at us. ahead: degrees from the nose, right positive; up: above the hull's level.</summary>
        internal void See(uint id, float ahead, float up)
        {
            if (!on || !(ahead >= -180f && ahead <= 180f)) return;
            for (int i = 0; i < Threats; i++) if (tracks[i].Id == id)
            {
                ref Track t = ref tracks[i]; t.Seen = now; if (Math.Abs(up) > Steep) return;
                t.Ahead = ahead; float off = ahead - Centre(t.Quad); if (off > 180f) off -= 360f; else if (off < -180f) off += 360f; if (Math.Abs(off) > 45f + Past) t.Quad = Quarter(ahead);
                if (id == NewestId) { NewestQuad = t.Quad; NewestAhead = ahead; } return;
            }
            if (Threats == tracks.Length) return; warned = now;      // the flash begins anew, so that a new quarter is bright at once
            tracks[Threats++] = new Track { Id = id, First = now, Seen = now, Ahead = ahead, Quad = Quarter(ahead) }; Declared++; NewestId = id; NewestQuad = Quarter(ahead); NewestAhead = ahead;
        }

        internal void End()
        {
            if (!on) { Blank(); return; }
            int kept = 0; for (int i = 0; i < Threats; i++) if (now - tracks[i].Seen < Lost || now - tracks[i].First < Least) tracks[kept++] = tracks[i]; Threats = kept;
            if (kept == 0) { NewestId = 0; NewestQuad = 0; NewestAhead = 0f; } else { Track t = tracks[kept - 1]; NewestId = t.Id; NewestQuad = t.Quad; NewestAhead = t.Ahead; }
            Quads = 0; for (int i = 0; i < Threats; i++) Quads |= tracks[i].Quad; if (Threats > 0) starting = false;
            Bright = Quads != 0 && ((int)((now - warned) / Half) & 1) == 0;
            bool fresh = now - released < Held; latched = Threats > 0 && (latched || fresh); Dispensing = !starting && (fresh || latched); Ready = !starting && flies && Armed && flares >= 0;
            bool few = flares >= 0 && (flares == 0 || flares * 4 <= full); if (few && !low) lowSince = now; low = few;
            Lit = true; int stage;
            if (starting)
            {
                float t = now - started; Ring = 0;
                if (t < LampEnd) { stage = 1; Ring = 2; for (int i = 0; i < 8; i++) Cells[i] = Block; } else if (t < VersionEnd) { stage = 2; Say("CIV 1.01"); } else if (t < WaitEnd) { stage = 3; Say("COMMFAIL"); } else if (t < TestEnd) { stage = 4; Say("BIT I/P "); } else { stage = 5; Ring = 1; Say("SYS PASS"); }
            }
            else
            {
                Ring = 1; bool word = low && ((int)((now - lowSince) / Swap) & 1) == 1;
                if (flares < 0) { stage = 6; Say("        "); } else if (word && flares == 0) { stage = 7; Say("FOUT    "); } else if (word) { stage = 8; Say("FLOW    "); }
                else { int n = Math.Min(flares, 999); stage = 9 + n; Say("F       "); Cells[3] = (char)('0' + n % 10); if (n > 9) Cells[2] = (char)('0' + n / 10 % 10); if (n > 99) Cells[1] = (char)('0' + n / 100); }
            }
            Key = stage << 8 | (Ready ? 128 : 0) | (Dispensing ? 64 : 0) | (Bright ? 32 : 0) | Quads;
        }

        private void Say(string s) { for (int i = 0; i < 8; i++) Cells[i] = s[i]; }
        private void Forget() { on = starting = latched = low = false; Threats = 0; NewestId = 0; NewestQuad = 0; NewestAhead = 0f; released = float.NegativeInfinity; flares = -1; }
        private void Blank() { Lit = Bright = Ready = Dispensing = false; Ring = Quads = 0; Key = 0; Say("        "); }

        // Dead ahead and dead astern count as right.
        private static byte Quarter(float a) => a == -180f || a > 90f ? RearRight : a >= 0f ? FrontRight : a >= -90f ? FrontLeft : RearLeft;
        private static float Centre(byte quad) => quad == FrontRight ? 45f : quad == RearRight ? 135f : quad == RearLeft ? -135f : -45f;
    }
}
