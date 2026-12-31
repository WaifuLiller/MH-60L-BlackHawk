using System;

namespace HeliKit
{
    /// <summary>
    /// What the warning voice says next, and when. Knows neither the game nor Unity, so that the tests run it alone. Each step: Begin, then See, Lase, Ping and Aim for what there is, then Next.
    /// Missiles go before everything and cut a radar or laser call short; a missile call is always finished. Each threat is called once, not on and on. All times are our own choice.
    /// With beeps: three when a missile comes, its call, then on and on until none is coming. They pause for a call, and one once begun is finished.
    /// </summary>
    internal sealed class CmwsVoice
    {
        internal const int None = -1, Laser = 8, Search = 20, Track = 32, Launch = 44, Range = 56, Count = 68;      // the first line of each kind; below Laser: missiles
        private const float Fresh = 0.3f, Breath = 0.25f, Late = 4f, Held = 12f, Between = 6f, Again = 20f;      // s: still there; between two calls; too late to call; the same for a radar that tracks us; between two radar calls of one kind; a lock gone this long is a new one
        private const float ShotGone = 10f, BeamGone = 10f, RadarGone = 30f, FinderGone = 20f;                              // s unseen until forgotten, and called again if it comes back

        internal bool Cut;      // with a line from Next, or with Lead: what is being said stops
        internal bool Lead, Beep;      // from Next: the three first beeps begin now; the beeps should go on
        internal const float Rest = 0.1f;      // s from the end of a call to the next beep

        private struct Shot { internal uint Id; internal float Born, Seen, Ahead; internal bool Radar, Said, Told; }
        private struct Beam { internal uint Id; internal float Born, Seen, Ahead; internal bool Said, Finder; }      // Finder: a range finder, else a designator
        private struct Set { internal uint Id; internal float Heard, Locked, Asked, Ahead; internal byte Wants, Said; }      // 1 searching, 2 tracking
        private readonly Shot[] shots = new Shot[16]; private readonly Beam[] beams = new Beam[32]; private readonly Set[] sets = new Set[48];
        private int shotCount, beamCount, setCount, saying = None; private float now, spoken, searched, tracked, ranged; private bool on, playing, all, beeping, beeps, alarm;

        internal CmwsVoice() { Forget(); }
        private void Forget() { shotCount = beamCount = setCount = 0; saying = None; alarm = false; spoken = searched = tracked = ranged = float.NegativeInfinity; }

        /// <summary>The name of a line's sound file.</summary>
        internal static string File(int line)
        {
            if (line < Laser) return "snd_warn_missile_" + new[] { "forward", "forward_right", "right", "aft_right", "aft", "aft_left", "left", "forward_left" }[line] + ".wav";
            int kind = (line - Laser) / 12, hour = (line - Laser) % 12; return $"snd_warn_{new[] { "laser_designating", "radar_searching", "radar_tracking", "radar_launch", "laser_ranging" }[kind]}_{(hour == 0 ? 12 : hour):00}.wav";
        }
        internal static int Eighth(float ahead) => (int)Math.Floor(ahead / 45f + 8.5f) % 8;       // 0 ahead, then clockwise
        internal static int Hour(float ahead) => (int)Math.Floor(ahead / 30f + 12.5f) % 12;       // 0 is twelve o'clock

        /// <summary>time in seconds; on: the set has power; playing: a line can still be heard; all: not only missiles; beeps: their sounds are there; beeping: one can still be heard.</summary>
        internal void Begin(float time, bool on, bool playing, bool all = true, bool beeps = false, bool beeping = false)
        {
            if (time < now) Forget(); now = time; this.on = on; this.playing = playing; this.beeps = beeps; this.beeping = beeping; Cut = false; if (!on) Forget(); this.all = all; if (!all) beamCount = setCount = 0; if (playing) spoken = time; else saying = None;
            int n = 0; for (int i = 0; i < shotCount; i++) if (now - shots[i].Seen < ShotGone) shots[n++] = shots[i]; shotCount = n;
            n = 0; for (int i = 0; i < beamCount; i++) if (now - beams[i].Seen < (beams[i].Finder ? FinderGone : BeamGone)) beams[n++] = beams[i]; beamCount = n;
            n = 0; for (int i = 0; i < setCount; i++) if (now - sets[i].Heard < RadarGone) sets[n++] = sets[i]; setCount = n;
        }

        private static bool Good(float ahead) => ahead >= -180f && ahead <= 180f;

        /// <summary>A missile coming at us, each step it does. radar: guided by radar, so its launch is called too.</summary>
        internal void See(uint id, float ahead, bool radar)
        {
            if (!on || !Good(ahead)) return; for (int i = 0; i < shotCount; i++) if (shots[i].Id == id) { shots[i].Seen = now; shots[i].Ahead = ahead; shots[i].Radar = radar; return; }
            if (shotCount < shots.Length) shots[shotCount++] = new Shot { Id = id, Born = now, Seen = now, Ahead = ahead, Radar = radar };
        }

        /// <summary>Somebody's laser is on us, each time one looks. finder: it measures how far we are, on the ground; else it points a weapon at us.</summary>
        internal void Lase(uint id, float ahead, bool finder = false)
        {
            if (!on || !all || !Good(ahead)) return; for (int i = 0; i < beamCount; i++) if (beams[i].Id == id) { beams[i].Seen = now; beams[i].Ahead = ahead; return; }
            if (beamCount < beams.Length) beams[beamCount++] = new Beam { Id = id, Born = now, Seen = now, Ahead = ahead, Finder = finder };
        }

        /// <summary>A radar has swept over us and sees us. tracking: it has also picked us as its target.</summary>
        internal void Ping(uint id, float ahead, bool tracking)
        {
            if (!on || !all || !Good(ahead)) return; int k = 0; while (k < setCount && sets[k].Id != id) k++;
            if (k == setCount) { if (setCount == sets.Length) { if (!tracking) return; k = 0; while (k < setCount && (sets[k].Said == 2 || sets[k].Wants == 2)) k++; if (k == setCount) return; } else setCount++; sets[k] = new Set { Id = id, Locked = float.NegativeInfinity }; }
            ref Set s = ref sets[k]; s.Heard = now; s.Ahead = ahead;
            if (tracking) { if (s.Said == 2 && now - s.Locked > Again) s.Said = 1; s.Locked = now; if (s.Said < 2 && s.Wants < 2) { s.Wants = 2; s.Asked = now; } }
            else if (s.Said == 0 && s.Wants == 0) { s.Wants = 1; s.Asked = now; }
        }

        /// <summary>Where a radar is by now: we turn between two sweeps. False: it is forgotten.</summary>
        internal bool Aim(uint id, float ahead) { for (int i = 0; i < setCount; i++) if (sets[i].Id == id) { if (Good(ahead)) sets[i].Ahead = ahead; return true; } return false; }

        /// <summary>The line to begin now, or None.</summary>
        internal int Next()
        {
            Lead = Beep = false; if (!on) return None; bool coming = false, owed = false, launch = false;
            for (int i = 0; i < shotCount; i++) if (Owed(i)) coming = owed = true; else if (now - shots[i].Seen < Fresh) { coming = true; launch |= all && shots[i].Said && Untold(i); }
            // One that lost us (a hill in between) and takes us again is not called twice, but beeps at once: the game's own alarm is silent.
            alarm = coming && beeps && (alarm || !owed); bool wants = false; int line = Line(ref wants);
            Beep = alarm && !Lead && !wants && !launch && line < 0 && !playing && now - spoken >= Rest; return line;
        }
        /// <summary>A missile not called yet. It still is when it was beaten during the first beeps or during another call: the author wants every call to be heard.</summary>
        private bool Owed(int i) => !shots[i].Said && now - shots[i].Seen < Late;
        private bool Untold(int i) => shots[i].Radar && !shots[i].Told && now - shots[i].Seen < Fresh && now - shots[i].Born < Late * 2f;

        /// <summary>wants: there is a line, but a beep has to end first.</summary>
        private int Line(ref bool wants)
        {
            if (playing && saying != None && saying < Laser) return None;
            for (int i = 0; i < shotCount; i++) if (Owed(i))
            {
                if (beeps && !alarm) { alarm = Lead = true; Cut = playing; return None; } if (beeping) { wants = true; return None; }
                int to = Eighth(shots[i].Ahead); for (int j = i; j < shotCount; j++) if (Eighth(shots[j].Ahead) == to) shots[j].Said = true;      // several from one side: one call
                Cut = playing; return Say(to);
            }
            if (!all || playing || now - spoken < Breath) return None;
            for (int i = 0; i < shotCount; i++) if (Untold(i))
            {
                if (beeping) { wants = true; return None; }
                int to = Hour(shots[i].Ahead); for (int j = i; j < shotCount; j++) if (Hour(shots[j].Ahead) == to) shots[j].Told = true;
                for (int j = 0; j < setCount; j++) if (sets[j].Wants != 0 && Hour(sets[j].Ahead) == to) { sets[j].Said = sets[j].Wants; sets[j].Wants = 0; }      // it has fired: that it searches or tracks is old news
                return Say(Launch + to);
            }
            for (int i = 0; i < beamCount; i++) if (!beams[i].Said && !beams[i].Finder && now - beams[i].Seen < 2f * Fresh)
            {
                if (beeping) { wants = true; return None; }
                int to = Hour(beams[i].Ahead); for (int j = i; j < beamCount; j++) if (!beams[j].Finder && Hour(beams[j].Ahead) == to) beams[j].Said = true; return Say(Laser + to);
            }
            // A column of vehicles is not read out one by one: as with the radars, one call at a time and what is late counts as called.
            int near = -1; for (int i = 0; i < beamCount; i++) if (beams[i].Finder && !beams[i].Said) { if (now - beams[i].Born > Held) beams[i].Said = true; else if (near < 0 && now - beams[i].Seen < 2f * Fresh) near = i; }
            if (near >= 0 && now - ranged >= Between)
            {
                if (beeping) { wants = true; return None; }
                int to = Hour(beams[near].Ahead); for (int j = near; j < beamCount; j++) if (beams[j].Finder && Hour(beams[j].Ahead) == to) beams[j].Said = true; ranged = now; return Say(Range + to);
            }
            for (byte what = 2; what > 0; what--)
            {
                // Too late: it counts as called. Many radars at once would else be read out for minutes.
                int best = -1; for (int i = 0; i < setCount; i++) if (sets[i].Wants == what) { if (now - sets[i].Asked > (what == 2 ? Held : Late)) { sets[i].Said = what; sets[i].Wants = 0; } else if (best < 0) best = i; }
                if (best < 0 || now - (what == 2 ? tracked : searched) < Between) continue;
                if (alarm && what == 1) continue; if (beeping) { wants = true; return None; }      // a radar that only searches does not interrupt the beeps
                int to = Hour(sets[best].Ahead); for (int i = best; i < setCount; i++) if (sets[i].Wants == what && Hour(sets[i].Ahead) == to) { sets[i].Said = what; sets[i].Wants = 0; }
                if (what == 2) tracked = now; else searched = now; return Say((what == 2 ? Track : Search) + to);
            }
            return None;
        }
        private int Say(int line) { saying = line; spoken = now; return line; }
    }
}
