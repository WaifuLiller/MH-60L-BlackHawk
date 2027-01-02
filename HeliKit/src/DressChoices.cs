using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HeliKit
{
    internal static partial class Dress
    {
        /// <summary>Pieces of the model that come or go with what is chosen in the loadout menu, by name without the ending for the detail level. Set before Registry.Register.</summary>
        internal sealed class Choice
        {
            internal (string place, string mount)[] Of; internal int Least = 1;                  // holds when this many of these mounts hang in their places
            internal string[] Shows = Array.Empty<string>(), PutsAway = Array.Empty<string>();   // there only when it holds; there only when it doesn't
            internal bool Covers;                                                                // ours take the place of the mounts' own look; the mounts themselves stay and work
            internal int Opens;                                                                  // these cabin doors stand open while it holds: 1 right, 2 left, 3 both
            internal double[][] Room = Array.Empty<double[]>();                                  // what the fast ropes meet of these pieces: boxes as in RopeSettings.Full
            internal (string piece, int side)[] Yields = Array.Empty<(string, int)>();           // of what it shows: away while the fast rope on that side is out (1 right, -1 left)
            internal string[] Men = Array.Empty<string>();                                       // of what it shows: men who may leave one by one (ChoiceLook.Leaves), so each has a carrier of his own
            internal (string piece, string with, bool away)[] With = Array.Empty<(string, string, bool)>();      // of what it shows: more that ChoiceLook.Leaves switches, by the name in the middle; there until that has left (away false) or only from then on: a man's belt, worn and undone
            internal string Group = "";                                                          // choices of one group are there together or, with a piece of theirs missing, not at all
            internal bool Fills;                                                                 // no floor is left in the cabin: the fast ropes then hang in bags outside (Ropes.cs)
        }
        internal static readonly List<Choice> Choices = new List<Choice>();

        private static readonly HashSet<Transform> chosen = new HashSet<Transform>(); private static ChoiceLook look;
        private static readonly HashSet<string> broken = new HashSet<string>();
        /// <summary>After Fit: every piece of that group is in the model.</summary>
        internal static bool Whole(string group) => !broken.Contains(group);

        /// <summary>
        /// Carriers for those pieces, before Draw joins pieces into one mesh: only so can they be switched. Pieces that always come and go together share one.
        /// All or nothing in each group: with a piece missing from the model the game's own look would be hidden with nothing in its place.
        /// </summary>
        private static void ChoiceRiders(Aircraft craft)
        {
            chosen.Clear(); broken.Clear(); look = null; if (Choices.Count == 0) return;
            if (Choices.Count > 31) throw new Exception("more than 31 choices");      // one bit each
            var has = Model.Pieces.Where(p => p.Kind == "body" || p.Kind == "glass" || p.Kind == "interior").GroupBy(p => Plain(p.Name)).ToDictionary(g => g.Key, g => g.First());
            foreach (var g in Choices.GroupBy(c => c.Group))
            {
                string[] missing = g.SelectMany(c => c.Shows).Distinct().Where(n => !has.ContainsKey(n)).ToArray(); if (missing.Length == 0) continue;
                broken.Add(g.Key); Heli.Log.LogWarning($"{Heli.Key}: the model has no {string.Join(", ", missing)}; {(g.Any(c => c.Covers) ? "the game's own look stays" : "no " + g.Key)}.");
            }
            if (Choices.Any(c => Whole(c.Group)))
            {
                look = craft.gameObject.AddComponent<ChoiceLook>(); look.Craft = craft; look.Least = Choices.Select(c => Whole(c.Group) ? c.Least : int.MaxValue).ToArray(); look.Opens = Choices.Select(c => c.Opens).ToArray(); look.Fills = Choices.Select(c => c.Fills).ToArray(); look.Covers = Choices.Select(c => c.Covers).ToArray();
                var of = Choices.SelectMany((c, i) => c.Of.Select(o => (o.place, o.mount, i))).ToArray(); look.Places = of.Select(o => o.place).ToArray(); look.Mounts = of.Select(o => o.mount).ToArray(); look.For = of.Select(o => o.i).ToArray();
            }
            foreach (var g in has.Keys.GroupBy(n => (part: Host(has[n].Part).transform, shows: Bits(c => c.Shows, n), away: Bits(c => c.PutsAway, n), side: Choices.SelectMany(c => c.Yields).FirstOrDefault(y => y.piece == n).side, man: Man(n), late: With(n).away)).Where(g => g.Key.shows != 0 || g.Key.away != 0))
            {
                Transform t = new GameObject(Heli.Key + " " + string.Join(", ", g) + " by choice").transform; t.SetParent(g.Key.part, false); chosen.Add(t); Switch(t, g.Key.shows, g.Key.away, g.Key.side, g.Key.man, g.Key.late);
                foreach (string n in g) { if (riders.ContainsKey(n)) Heli.Log.LogWarning($"{Heli.Key}: {n} moves or is switched already, now only its choice counts."); riders[n] = t; }
            }
        }

        private static (string piece, string with, bool away) With(string piece) => Choices.SelectMany(c => c.With).FirstOrDefault(w => w.piece == piece);
        /// <summary>The name by which a piece leaves; "" for all that stays.</summary>
        private static string Man(string piece) => Choices.Any(c => c.Men.Contains(piece)) ? piece : With(piece).with ?? "";
        private static int Bits(Func<Choice, string[]> names, string piece) => Choices.Select((c, i) => names(c).Contains(piece) ? 1 << i : 0).Sum();
        private static void Switch(Transform t, int shows, int away, int side = 0, string man = "", bool late = false)
        {
            t.gameObject.SetActive(shows == 0); if (look == null) return;
            look.Things = look.Things.Append(t).ToArray(); look.Shows = look.Shows.Append(shows).ToArray(); look.PutsAway = look.PutsAway.Append(away).ToArray(); look.Yields = look.Yields.Append(side).ToArray(); look.Men = look.Men.Append(man).ToArray(); look.Late = look.Late.Append(late).ToArray();
        }

        /// <summary>For a piece another Fit draws itself. It must not switch this very object as well, but one above it: then both have their say.</summary>
        internal static void ByChoice(string piece, Transform t) { int shows = Bits(c => c.Shows, piece), away = Bits(c => c.PutsAway, piece); if (shows != 0 || away != 0) Switch(t, shows, away); }
    }

    /// <summary>The fast ropes that hang in the helicopter: is the one on that side thrown and not yet let go. HeliBody.Roped is one.</summary>
    internal interface IRopes { bool Out(int side); }

    /// <summary>
    /// Switches the pieces of Dress.Choices whenever the game has hung up a loadout: in the menu, at spawn and after rearming, on every copy of the helicopter, also other players' and the computer's. Does nothing in between.
    /// The pieces are part of the helicopter's own parts and go with them when one breaks off.
    /// </summary>
    internal sealed class ChoiceLook : MonoBehaviour
    {
        public Aircraft Craft; public int[] Least; public bool[] Covers, Fills; public int[] Opens;      // one of each for every choice
        public string[] Places, Mounts; public int[] For;                                              // the mounts that count, and for which choice
        public Transform[] Things = new Transform[0]; public int[] Shows = new int[0], PutsAway = new int[0], Yields = new int[0]; public string[] Men = new string[0]; public bool[] Late = new bool[0];      // what is switched: the choices, as bits; the side whose rope it makes way for; the name by which it leaves, if it may; there only once that has left
        private readonly HashSet<string> gone = new HashSet<string>();      // men who have left their seats, and belts that are open
        private int holds; private HeliBody body;      // the choices that hold now, as bits

        /// <summary>Men get out on foot: the belts across the doors are open, as for a rope.</summary>
        internal bool Walks;
        public bool Full { get; private set; }
        /// <summary>For the ropes: who sits in the doorways now.</summary>
        internal double[][] Room { get; private set; } = Array.Empty<double[]>();

        private void Awake() => Craft.weaponManager.OnWeaponsLoaded += Look;
        private void OnDestroy() { if (Craft != null && Craft.weaponManager != null) Craft.weaponManager.OnWeaponsLoaded -= Look; }

        private void Look()
        {
            HardpointSet[] sets = Craft.weaponManager.hardpointSets; int now = 0; bool full = false; int open = 0; double[][] room = Array.Empty<double[]>();
            for (int c = 0; c < Least.Length; c++)
            {
                int n = 0; for (int i = 0; i < For.Length; i++) if (For[i] == c && Hangs(sets, i) != null) n++;
                if (n < Least[c]) continue;
                now |= 1 << c; full |= Fills[c]; open |= Opens[c]; if (Dress.Choices[c].Room.Length > 0) room = room.Concat(Dress.Choices[c].Room).ToArray();
                if (Covers[c]) for (int i = 0; i < For.Length; i++) if (For[i] == c && Hangs(sets, i) is HardpointSet s) foreach (Hardpoint h in s.hardpoints) Cover(h.GetSpawnedPrefab());
            }
            Guests = 0; OtherSquads.Loaded(Craft); Full = full; Room = room; if (body == null) body = GetComponent<HeliBody>(); if (body != null) { if (open != 0) body.OpenAtOnce(this, open); else body.LetGo(this); }
            holds = now; gone.Clear(); Show();      // a loadout newly hung up has all its men
        }

        /// <summary>A man of Dress.Choice.Men has left his seat, or it is filled again; a belt of Dress.Choice.With has been opened or closed.</summary>
        internal void Leaves(string man, bool left) { if (left ? gone.Add(man) : gone.Remove(man)) Show(); }
        /// <summary>He belongs to what hangs there now, whether he has left or not.</summary>
        internal bool Seen(string man) { int i = Array.IndexOf(Men, man); return i >= 0 && (holds & Shows[i]) != 0 && (holds & PutsAway[i]) == 0; }

        /// <summary>Also called by the ropes when one goes out or is let go: they are asked anew each time, nothing is remembered here.</summary>
        internal void Show()
        {
            IRopes ropes = body != null ? body.Roped as IRopes : null;
            for (int i = 0; i < Things.Length; i++)
            {
                if (Things[i] == null) continue; bool on = (Shows[i] == 0 || (holds & Shows[i]) != 0) && (holds & PutsAway[i]) == 0 && !(Yields[i] != 0 && (Walks || ropes != null && ropes.Out(Yields[i]))) && (Men[i].Length == 0 || gone.Contains(Men[i]) == Late[i]);
                if (Guests > 0) { int g = Guest(Things[i].name); if (g > 0 && g <= Guests) on = true; else if (g < 0 && -g <= Guests) on = false; }
                if (Things[i].gameObject.activeSelf != on) Things[i].gameObject.SetActive(on);
            }
        }

        /// <summary>So many rows of seats another mod's soldiers need, on top of what our own men have (OtherSquads).</summary>
        internal int Guests;
        /// <summary>The row a piece belongs to; less than 0: it makes room for that row. The switched object carries its pieces' names.</summary>
        private static int Guest(string thing) { for (int r = 0; r < GuestSettings.SeatPieces.Length; r++) if (thing.Contains(GuestSettings.SeatPieces[r])) return r + 1; else if (thing.Contains(GuestSettings.Away[r])) return -r - 1; return 0; }

        /// <summary>The place, when the mount that counts hangs there.</summary>
        private HardpointSet Hangs(HardpointSet[] sets, int i)
        {
            foreach (HardpointSet s in sets) { WeaponMount m = s.name == Places[i] ? s.mount.WeaponMount : null; if (m != null && (m.jsonKey == Mounts[i] || m.name == Mounts[i])) return s; }
            return null;
        }

        /// <summary>Only the renderers: the weapon sits on the same object. Its detail group chooses among them but never switches one on. The game makes a new mount each time, so nothing has to be undone.</summary>
        private static void Cover(GameObject mount) { if (mount != null) foreach (Renderer r in mount.GetComponentsInChildren<Renderer>(true)) r.enabled = false; }
    }
}
