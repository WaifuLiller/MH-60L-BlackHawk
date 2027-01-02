using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// What can be changed on the helicopter by clicking it in the selection screen, and which version the player has chosen. Knows nothing of the game: MH60\tools\skintest runs the very same code.
    /// Nothing is kept twice: a choice with a Place is the loadout menu's own list, which the click only turns on; all others are kept here, and only where they differ from the version they start with.
    /// </summary>
    internal static class SkinTable
    {
        /// <summary>One version. Shows: pieces of the model, by name without the ending for the detail level, that are there only with it. Brass: its own fields in hull.sdf, bits from 1 << 16 on: empty cases do not bounce off what is not there.</summary>
        internal sealed class Version { internal string Id, Name; internal string[] Shows = Array.Empty<string>(); internal int Brass; }

        internal sealed class Choice
        {
            internal string Id, Name; internal Version[] Versions = Array.Empty<Version>();
            internal string Place;                                                             // the loadout menu's place this belongs to; null: kept here
            internal Func<int> Start;                                                          // the version the computer's helicopters have, and the player's until he clicks: an older setting. null: the first
            internal Func<Component, int, bool> Can; internal string Why = "";                 // is that version possible on this helicopter now, with what it carries. null: always. One that is not is passed over and stays remembered; with one left it cannot be clicked and Why is shown; with none the whole choice is not there
            internal Action<Component, int, bool> Wear;                                        // for what is more than pieces that come and go: put this version on that helicopter; true: at once, nobody is to see it change
            internal string[] Also = Array.Empty<string>();                                    // pieces that are always there and can be pointed at too
            internal (Vector3 at, float radius, string rides)[] Feet = Array.Empty<(Vector3, float, string)>();      // balls to point at when this version has nothing to show: the way back. Model space; rides: the piece it moves with, or null
            internal int[] FootOf = null;                                                      // for each foot the version it is for; null: all for any
            internal bool Thin;                                                                // thin strokes with gaps between: the balls count while it is there too
            internal string[] Tucked = Array.Empty<string>(); internal Func<Component, bool> Tuck;      // of the pieces above: those that are out of sight on this helicopter now, whatever version it has (what a wing's cover would cut through)
            internal bool Loadout => Place != null;
        }

        /// <summary>Set before Registry.Register.</summary>
        internal static readonly List<Choice> Choices = new List<Choice>();
        internal static Choice Find(string id) { foreach (Choice c in Choices) if (c.Id == id) return c; return null; }
        /// <summary>Something was chosen, here or in the settings. Stamp goes up with it.</summary>
        internal static event Action Changed; internal static int Stamp { get; private set; }
        internal static void Tell() { Stamp++; Changed?.Invoke(); }

        private static readonly Dictionary<string, string> kept = new Dictionary<string, string>();

        // --- which versions there are

        /// <summary>One whose pieces the model really has. One alone is no choice: such a part does not answer the mouse until its other version is modelled.</summary>
        internal static bool Has(Version v, Func<string, bool> inModel) { foreach (string s in v.Shows) if (!inModel(s)) return false; return true; }
        internal static bool Real(Choice c, Func<string, bool> inModel) { int n = 0; foreach (Version v in c.Versions) if (Has(v, inModel)) n++; return n > 1; }

        /// <summary>The version it starts with.</summary>
        internal static int First(Choice c) { int i = c.Start != null ? c.Start() : 0; return i >= 0 && i < c.Versions.Length ? i : 0; }
        /// <summary>The player's own. A name nobody knows any more, or one whose pieces are missing, falls back to the start; what was kept stays kept, for a later build may have it again.</summary>
        internal static int Now(Choice c, Func<string, bool> inModel)
        {
            if (kept.TryGetValue(c.Id, out string id)) for (int i = 0; i < c.Versions.Length; i++) if (c.Versions[i].Id == id && Has(c.Versions[i], inModel)) return i;
            return First(c);
        }

        internal const int None = -1, Unset = -2;
        internal static bool Possible(Choice c, int i, Component craft, Func<string, bool> inModel) => Has(c.Versions[i], inModel) && (c.Can == null || c.Can(craft, i));
        internal static int Ways(Choice c, Component craft, Func<string, bool> inModel) { int n = 0; for (int i = 0; i < c.Versions.Length; i++) if (Possible(c, i, craft, inModel)) n++; return n; }

        /// <summary>What a helicopter wears. mine: the player's, or the one in his menu, gets what he chose; the computer's the start. If that is not possible now: the start, else the first that is, else None. worn: what one he has left has on; it stays so.</summary>
        internal static int For(Choice c, Component craft, bool mine, bool left, int worn, Func<string, bool> inModel)
        {
            if (left && worn != Unset) return worn; int i = mine ? Now(c, inModel) : First(c); if (Possible(c, i, craft, inModel)) return i; i = First(c); if (Possible(c, i, craft, inModel)) return i;
            for (i = 0; i < c.Versions.Length; i++) if (Possible(c, i, craft, inModel)) return i; return None;
        }

        /// <summary>The next version that is possible, way 1 on, -1 back, round and round.</summary>
        internal static int Next(Choice c, int now, int way, Component craft, Func<string, bool> inModel)
        {
            int n = c.Versions.Length; for (int k = 1; k < n; k++) { int i = ((now + way * k) % n + n) % n; if (Possible(c, i, craft, inModel)) return i; } return now;
        }

        /// <summary>False for a loadout choice: that is the menu's to change.</summary>
        internal static bool Take(Choice c, int version)
        {
            if (c.Loadout || version < 0 || version >= c.Versions.Length) return false;
            if (version == First(c)) kept.Remove(c.Id); else kept[c.Id] = c.Versions[version].Id; Tell(); return true;
        }

        /// <summary>The setting it starts with was changed by hand: that counts now. True when something else had been chosen before.</summary>
        internal static bool Drop(string id) => kept.Remove(id);

        /// <summary>Is this piece there: null when no choice kept here speaks of it.</summary>
        internal static bool? Shown(string piece, Func<Choice, int> version)
        {
            bool named = false; foreach (Choice c in Choices) { if (c.Loadout) continue; for (int i = 0; i < c.Versions.Length; i++) if (Array.IndexOf(c.Versions[i].Shows, piece) >= 0) { named = true; if (version(c) == i) return true; } }
            return named ? false : (bool?)null;
        }

        /// <summary>Is it out of the way of something the loadout has put there.</summary>
        internal static bool Hidden(string piece, Component craft) { foreach (Choice c in Choices) if (c.Tuck != null && Array.IndexOf(c.Tucked, piece) >= 0 && c.Tuck(craft)) return true; return false; }

        /// <summary>A choice of an older build that has become several: its name and theirs.</summary>
        internal static readonly Dictionary<string, string[]> Split = new Dictionary<string, string[]>();

        // --- the one line in the settings file: hoist=off; probe=off

        internal static string Write() => string.Join("; ", kept.Where(k => { Choice c = Find(k.Key); return c == null || c.Versions.Length == 0 || c.Versions[First(c)].Id != k.Value; }).OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => k.Key + "=" + k.Value));
        internal static void Read(string line)
        {
            kept.Clear(); foreach (string s in (line ?? "").Split(';')) { int e = s.IndexOf('='); if (e <= 0) continue; string id = s.Substring(0, e).Trim(), v = s.Substring(e + 1).Trim(); if (id.Length == 0 || v.Length == 0) continue; if (!Split.TryGetValue(id, out string[] now)) kept[id] = v; else foreach (string n in now) if (!kept.ContainsKey(n)) kept[n] = v; } Tell();
        }
    }
}
