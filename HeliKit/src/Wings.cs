using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HeliKit
{
    /// <summary>The model's stub wings: which piece belongs to which of StoresSettings.Wings, and which of those the model has. All of them ride on the same four parts of the helicopter, one is shown at a time.</summary>
    internal static class Wings
    {
        internal static readonly string[] Parts = { "wing_L", "wing_R", "wingtip_L", "wingtip_R" };

        /// <summary>By the beginning of a piece's name; what no wing asks for by name is the one's that asks for none.</summary>
        internal static int Of(string piece)
        {
            StoresSettings.Wing[] all = StoresSettings.Wings;
            for (int w = 0; w < all.Length; w++) foreach (string s in all[w].Pieces) if (piece.StartsWith(s, StringComparison.Ordinal)) return w;
            return Mathf.Max(0, Array.FindIndex(all, w => w.Pieces.Length == 0));
        }

        internal static bool Drawn(Model.Piece p) => Array.IndexOf(Parts, p.Part) >= 0 && (p.Kind == "body" || p.Kind == "glass" || p.Kind == "interior");
        internal static bool Draws(int wing, string part) => Model.Pieces.Any(p => p.Part == part && Drawn(p) && Of(p.Name) == wing);

        /// <summary>Where this wing has a place: its own marker (pylon_in_L becomes pylon_in_NAME_L) or else the one for all.</summary>
        internal static Model.Mark Mark(string place, int wing)
        {
            Model.Mark all = Dress.Mark(place), own = Dress.Mark(place.Insert(place.Length - 2, "_" + StoresSettings.Wings[wing].Name)); if (own == null || all == null || own.Part == all.Part) return own ?? all;
            Heli.Log.LogWarning($"{Heli.Key}: {own.Name} is on {own.Part}, but the weapon hangs on {all.Part}; {place} counts instead."); return all;
        }

        /// <summary>The kinds of places this wing has; 0 when a part that carries one of them has no piece of this wing.</summary>
        internal static int Takes(int wing, IEnumerable<(string marker, int kind)> places)
        {
            int takes = 0;
            foreach (var (marker, kind) in places)
            {
                if (!StoresSettings.Wings[wing].Takes.Any(t => WingChoice.Kind(t) == kind)) continue;
                if (!Draws(wing, Mark(marker, wing).Part)) return 0; takes |= kind;
            }
            return takes;
        }

        /// <summary>Hangs the switch for all this on the helicopter. The places are still empty here, so what is drawn on the four parts is only the wings themselves.</summary>
        internal static void Fit(Aircraft craft, List<HardpointSet> sets, List<(string marker, int kind)> places, int left, int right)
        {
            foreach (StubWings old in craft.GetComponents<StubWings>()) if (old.Key == Heli.Key) UnityEngine.Object.DestroyImmediate(old);
            StoresSettings.Wing[] all = StoresSettings.Wings; AeroPart[] parts = Parts.Select(Dress.Get).Where(p => p != null).ToArray();
            var w = craft.gameObject.AddComponent<StubWings>(); w.Key = Heli.Key; w.Craft = craft; w.Pylons = places.Count; w.Left = left; w.Right = right; var barred = new (HardpointSet set, int doors)[] { (Ropes.Place, StubWings.Both), (DoorTeam.Left, 2), (DoorTeam.Right, 1) }.Where(s => s.set != null).ToArray(); w.Barred = barred.Select(s => sets.IndexOf(s.set)).ToArray(); w.Doors = barred.Select(s => s.doors).ToArray(); w.Parts = parts;
            w.Cabin = StubWings.Squads = SquadSettings.Of.Select(o => sets.FindIndex(s => s.name == o.place)).Where(i => i >= 0).ToArray();
            w.Kinds = places.Select(p => p.kind).ToArray(); w.OnRight = places.Select(p => p.marker.EndsWith("_R")).ToArray(); w.Takes = all.Select((_, i) => Takes(i, places)).ToArray();
            if (w.Takes.Any(t => t != 0)) foreach (string n in all.Where((_, i) => w.Takes[i] == 0).Select(x => x.Name)) Heli.Log.LogInfo($"{Heli.Key}: the model has no {n} wing, {all[WingChoice.For(~0, w.Takes)].Name} serves for all loads.");

            w.Looks = parts.SelectMany(p => p.GetComponentsInChildren<Renderer>(true)).Where(r => r is MeshRenderer && r.TryGetComponent(out MeshFilter f) && f.sharedMesh != null).Distinct().ToArray(); w.LookOf = w.Looks.Select(r => Dress.WingOf(r.transform)).ToArray();
            w.Shapes = parts.SelectMany(p => p.GetComponents<Collider>()).ToArray(); w.ShapeOf = w.Shapes.Select(c => { string n = Dress.HitName(c); return n == null ? ~0 : 1 << Of(n); }).ToArray();
            for (int i = 0; i < all.Length; i++) foreach (AeroPart p in parts)
            {
                if (w.Takes[i] == 0 || !Draws(i, p.name)) continue; int[] on = Enumerable.Range(0, w.Shapes.Length).Where(k => w.Shapes[k].transform == p.transform).ToArray(); if (on.Any(k => (w.ShapeOf[k] & 1 << i) != 0)) continue;
                Heli.Log.LogWarning($"{Heli.Key}: no hit shape for the {all[i].Name} wing on {p.name}, it borrows the other's."); foreach (int k in on) w.ShapeOf[k] |= 1 << i;
            }

            w.Places = sets.Take(places.Count).Select(s => s.hardpoints[0].transform).ToArray(); w.At = new Vector3[all.Length * places.Count]; w.Turn = new Quaternion[w.At.Length];
            w.Kg = new float[all.Length * parts.Length]; w.Drag = new float[w.Kg.Length]; w.Area = new float[w.Kg.Length];
            for (int i = 0; i < all.Length; i++)
            {
                for (int k = 0; k < places.Count; k++) { Model.Mark m = Mark(places[k].marker, i); Transform on = w.Places[k].parent; int at = i * places.Count + k; w.At[at] = on.InverseTransformPoint(Dress.World(m.At)); w.Turn[at] = Quaternion.Inverse(on.rotation) * m.Turn; }
                for (int k = 0; k < parts.Length; k++)
                {
                    int at = i * parts.Length + k; w.Drag[at] = parts[k].dragArea; w.Area[at] = parts[k].WingArea;
                    foreach (var n in all[i].Parts) if (parts[k].name == n.part + "_L" || parts[k].name == n.part + "_R") { w.Kg[at] = n.kg; w.Drag[at] = n.drag; w.Area[at] = n.area; }
                }
            }
        }
    }

    internal static partial class Dress
    {
        private static readonly Dictionary<Transform, int> wingCarriers = new Dictionary<Transform, int>();
        /// <summary>The wing this drawn thing belongs to, as a bit; all bits when it is not one of the model's wing pieces.</summary>
        internal static int WingOf(Transform t) => t.parent != null && wingCarriers.TryGetValue(t.parent, out int w) ? 1 << w : ~0;

        /// <summary>Before Draw joins all that rides on one thing into one mesh: each wing's pieces get a carrier of their own on each part.</summary>
        private static void WingRiders()
        {
            wingCarriers.Clear();
            foreach (var g in Model.Pieces.Where(Wings.Drawn).GroupBy(p => (p.Part, wing: Wings.Of(p.Name))))
            {
                Transform t = new GameObject($"{Heli.Key} {StoresSettings.Wings[g.Key.wing].Name} wing").transform; t.SetParent(Host(g.Key.Part).transform, false); wingCarriers[t] = g.Key.wing;
                foreach (Model.Piece p in g) riders[Plain(p.Name)] = t;
            }
        }
    }
}
