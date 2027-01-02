using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// The cockpit's life: levers that move, displays that show the flight, light at night. The numbers come from the mod (CockpitNumbers); a piece the model has not is left out.
    /// Not called Cockpit: that is a class of the game.
    /// </summary>
    internal static class CockpitFit
    {
        // --- what moves. Turns as Unity counts them, about the model's own axes from the way the piece was made.
        internal const int Stick = 0, Lever = 1, Pedal = 2, Engine1 = 3, Engine2 = 4, Fuel = 5, Card = 6;
        /// <summary>
        /// Stick: a = degrees fore and aft, b = sideways. Lever: a = degrees up at full collective. Pedal: a = metres forward at full right yaw (less than 0 for a left pedal).
        /// Engine: a = degrees the hanging lever swings back from FLY to OFF, b = to IDLE. Fuel: a = degrees back to OFF. Card: the magnetic compass; a = degrees it can lean.
        /// </summary>
        internal static readonly List<(string piece, int drive, float a, float b)> Moving = new List<(string, int, float, float)>();
        /// <summary>Linings that go with a sliding door: piece and door.</summary>
        internal static readonly List<(string piece, string door)> Linings = new List<(string, string)>();

        // --- what shows. page: 0.. = Pages.Names; the small ones below; -1: chosen by the player in Shown
        internal const int Cmws = 9, Cdu1 = 10, Cdu2 = 11, Standby = 12, Compass = 13, FuelWindow = 14, Clock = 15, Radio = 16, Flares = 20;
        internal static readonly List<(string piece, int page, int wide, int high)> Screens = new List<(string, int, int, int)>();
        /// <summary>The pages of the big displays, from left to right; may change while flying.</summary>
        internal static int[] Shown = new int[0];
        /// <summary>Pieces that only need a mesh of their own, for whoever moves them (Click).</summary>
        internal static readonly List<string> Riding = new List<string>();
        /// <summary>Until when each big display stays dark: for a moment when its page changes, as the real ones do.</summary>
        internal static readonly float[] Dark = new float[8];
        /// <summary>Each big display's own brightness, times DisplayLight.</summary>
        internal static float WarnerLight = 1f;      // the missile warning's own knob
        internal static readonly float[] Bright = { 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f };
        internal static void Blank(int display) { if (display >= 0 && display < Dark.Length) Dark[display] = Time.unscaledTime + 0.09f; }
        /// <summary>The display that gets the base game's own target screen when ours cannot be made; its page is VIDEO.</summary>
        internal static string SightScreen; internal static float SightSize = 0.2f;

        // --- light
        /// <summary>A small lamp: place in the model, colour, range (m; under 3, or Better Weather's wet glass takes it for one outside), strength at 1. way: where it points, in the model; inner, outer: its cone, whole angles in degrees. Without them it shines all round.</summary>
        internal struct Lamp
        {
            internal string Part; internal Vector3 At, Way; internal Color Colour; internal float Range, Strength, Inner, Outer; internal bool Spot => Outer > 0f && Way != Vector3.zero;
            internal Lamp(string part, Vector3 at, Color colour, float range, float strength, Vector3 way = default, float inner = 0f, float outer = 0f) { Part = part; At = at; Colour = colour; Range = range; Strength = strength; Way = way; Inner = inner; Outer = outer; }
        }
        internal static readonly List<Lamp> Lamps = new List<Lamp>();
        /// <summary>
        /// "Light Layer 5" of the game's pipeline, which it uses for nothing: the cockpit's lamps, and all they may shine on. The glass is left out. The lamps throw no shadows, so nothing keeps their light off the panes as the real
        /// glareshield does, and they stood in the windscreen as green streaks.
        /// </summary>
        /// <summary>Setting: the lamps alone, on top of NightLight, which also counts for the lit writing.</summary>
        internal static float LampLight = 1f;
        internal const uint OwnLight = 1u << 5;
        /// <summary>Panes, and the displays' black glass, which mirrors just as well while it is switched off.</summary>
        internal static bool IsGlass(Material m) => m != null && (m.shader.name == "Shader Graphs/canopy_int" || m.shader.name == "Shader Graphs/glass" || m.name.StartsWith(Heli.Key + " screen", StringComparison.Ordinal));
        /// <summary>The same for a paint's name in the model.</summary>
        internal static bool Mirrors(string paint) => paint.StartsWith("screen", StringComparison.Ordinal);
        internal static float DisplayLight = 1f, NightLight = 1f, MapRange = 10f;      // settings; MapRange in km
        internal static bool Live = true;

        internal static readonly Dictionary<string, Transform> Carriers = new Dictionary<string, Transform>();

        /// <summary>After Dress: its pieces hang on our carriers by now.</summary>
        internal static void Fit(Aircraft craft, AircraftDefinition basis, AircraftDefinition d, Encyclopedia e)
        {
            var moves = Moving.Where(m => Carriers.ContainsKey(m.piece)).ToArray(); var screens = Screens.Where(s => Carriers.ContainsKey(s.piece)).ToArray();
            string[] missing = Moving.Select(m => m.piece).Concat(Screens.Select(s => s.piece)).Where(n => !Carriers.ContainsKey(n)).ToArray();
            if (missing.Length > 0) Heli.Log.LogInfo($"{Heli.Key}: cockpit pieces not in the model, left out: {string.Join(", ", missing)}.");
            if (moves.Length == 0 && screens.Length == 0) return;
            var c = craft.gameObject.AddComponent<CockpitLife>(); c.Craft = craft;
            c.Moves = moves.Select(m => Carriers[m.piece]).ToArray(); c.Drives = moves.Select(m => m.drive).ToArray(); c.A = moves.Select(m => m.a).ToArray(); c.B = moves.Select(m => m.b).ToArray();
            c.RestAt = c.Moves.Select(t => t.localPosition).ToArray(); c.RestTurn = c.Moves.Select(t => t.localRotation).ToArray();
            // Plain arrays of Unity's own kinds: only those are copied along when the game makes an aircraft from the prefab.
            var faces = screens.SelectMany(s => Carriers[s.piece].GetComponentsInChildren<MeshRenderer>(true).Select(r => (r, i: Screens.FindIndex(x => x.piece == s.piece)))).ToArray(); c.Faces = faces.Select(f => (Renderer)f.r).ToArray(); c.FaceOf = faces.Select(f => f.i).ToArray();
            Renderer own = craft.targetCam != null ? craft.targetCam.targetScreenRenderer : null; c.GameScreen = own; c.Paint = own != null ? own.sharedMaterial : null;
            c.LampSpots = Lamps.Select((l, i) => { Transform t = new GameObject($"{Heli.Key} cockpit lamp {i}").transform; t.SetParent(Dress.HostOf(l.Part), false); t.position = Dress.World(l.At); if (l.Spot) t.rotation = Quaternion.LookRotation(l.Way, Mathf.Abs(l.Way.normalized.y) > 0.99f ? Vector3.forward : Vector3.up); return t; }).ToArray();
            Heli.Log.LogInfo($"{Heli.Key}: {moves.Length} controls move, {screens.Length} displays, light from {c.LampSpots.Length} lamps, display material {(c.Paint != null ? c.Paint.name : "none")}.");
        }

        /// <summary>Things all cockpits share. Nothing of ours may be left once no aircraft of this build flies.</summary>
        internal static void Unload() { CockpitNight.Unload(); Carriers.Clear(); }
    }

    internal static partial class Dress
    {
        internal static Transform HostOf(string part) => Host(part).transform;

        /// <summary>Carriers for the cockpit's moving pieces and displays, before Draw joins pieces into one mesh; and the base's target screen on its display, in case ours fails.</summary>
        private static void CockpitRiders(Aircraft craft)
        {
            CockpitFit.Carriers.Clear();
            try
            {
                foreach (string name in CockpitFit.Moving.Select(m => m.piece).Concat(CockpitFit.Screens.Select(s => s.piece)).Concat(CockpitFit.Riding).Distinct())
                {
                    Model.Piece p = Model.Find(name); if (p == null) continue;
                    var t = new GameObject(Heli.Key + " " + name + " moves").transform; t.SetParent(Host(p.Part).transform, false); t.SetPositionAndRotation(World(p.At), Quaternion.identity); riders[name] = t; CockpitFit.Carriers[name] = t;
                }
                foreach (var l in CockpitFit.Linings) if (riders.TryGetValue(l.door, out Transform door)) riders[l.piece] = door;
                Renderer screen = craft.targetCam != null ? craft.targetCam.targetScreenRenderer : null; Model.Piece at = CockpitFit.SightScreen != null ? Model.Find(CockpitFit.SightScreen) : null;
                if (screen != null && at != null && screen.TryGetComponent(out MeshFilter shape) && shape.sharedMesh != null)
                {
                    Transform t = screen.transform; t.localScale = Vector3.one * CockpitFit.SightSize; t.position = World(at.At + at.Turn * at.Mesh.bounds.center) + new Vector3(0f, 0.01f, -0.02f) - t.rotation * (shape.sharedMesh.bounds.center * CockpitFit.SightSize);
                }
            }
            catch (Exception ex) { Heli.Log.LogError($"{Heli.Key}: cockpit pieces: {ex}"); }
        }
    }
}
