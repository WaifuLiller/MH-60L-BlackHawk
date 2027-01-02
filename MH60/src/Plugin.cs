using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using HeliKit;
using UnityEngine;

namespace MH60
{
    /// <summary>Adds the MH-60L Black Hawk as its own helicopter: a copy of the SAH-46 Chicane with the Black Hawk's shape, weights, rotors and guns. Up to 1.2.9 its keys, settings and files went by another name: OldName.</summary>
    [BepInPlugin(Id, "MH-60L", Version)]
    public sealed class Plugin : BaseUnityPlugin
    {
        private const string Id = "local.mh60", Version = "1.0.2";
        private Harmony harmony; private bool quitting; private float nextCheck; private int failed;
        private ConfigEntry<KeyboardShortcut> doorKey; private ConfigEntry<bool> sideslip, fastStart;
        private ConfigEntry<bool> doors, pilotDoors, log, flight, gunners, clicks; private ConfigEntry<string> parts; private ConfigEntry<float> leverUp, looseGun, sightLight;

        private void Awake()
        {
            // An error here would only reach Unity's own log, and the helicopter would be missing without a word.
            // Every one of the 86 settings would write the whole file again.
            Config.SaveOnConfigSet = false;
            try { Begin(); }
            catch (Exception ex) { Logger.LogError("MH-60L could not start: " + ex); }
            finally { Config.SaveOnConfigSet = true; Config.Save(); }
        }

        private void Begin()
        {
            Heli.Log = Logger;
            Heli.Key = "MH60L"; Files.Mark = "MH60PACK"; Heli.Name = "MH-60L Black Hawk"; Heli.Code = "MH-60L";
            Heli.BaseKey = "AttackHelo1"; Heli.PrefabHash = 0x4D483630;
            OldName.Key = "UH60L"; OldName.Id = "local.uh60"; OldName.Heading = "UH-60L"; OldName.NewHeading = "MH-60L"; OldName.Settings(Config);
            Heli.Description = "The Black Hawk of the US Army's special operations aviators. Door miniguns, room for infantry, fast ropes, missile jammers, and wings for rockets and missiles. Hold Switch View for the gunner's seat. In multiplayer only where the host allows it, and without ropes and soldiers.";

            CraftSettings();
            BodyNumbers.Set(); RotorNumbers.Set(); GunNumbers.Set(); SoundNumbers.Set(); DircmNumbers.Set(); RopeNumbers.Set(); GuestNumbers.Set(); CockpitNumbers.Set(); ClickNumbers.Set(); SkinNumbers.Set(() => pilotDoors.Value, () => doors.Value); WiperNumbers.Set(); LampNumbers.Set(); RopeHoverRow(); CockpitSettings();
            Tuning(); SkinTable.Read(parts.Value); SkinMode.Save = () => parts.Value = SkinTable.Write(); Menu.Fold(); Apply(); Config.SettingChanged += Changed;

            Online.Version = Version; Online.Wanted = together.Value; Online.Begin();
            harmony = new Harmony(Id);
            foreach (Type t in new[] { typeof(Patches), typeof(HeadPatch), typeof(GearPatch), typeof(ColdStart), typeof(RotorPatch), typeof(LiftSpawn), typeof(HungLooks), typeof(GunLog), typeof(RoundStart), typeof(OwnRounds), typeof(NoWayBack), typeof(BlastOnce), typeof(HurtPatch), typeof(FuelBurn), typeof(HoverPatch), typeof(TeamPatch), typeof(ExitPatch), typeof(GroundPatch), typeof(SeatPatch), typeof(SightPatch), typeof(WingPatch), typeof(SkinPatch), typeof(LiveryPatch), typeof(OnlinePatch), typeof(OldMissions) }) Hook(t);
            if (Encyclopedia.Lookup != null && Encyclopedia.Lookup.Count > 0) { Registry.Register(Encyclopedia.i); if (Registry.Registered) Rotor.AdoptAll(); }
            Logger.LogInfo($"MH-60L {Version} loaded.");
        }

        /// <summary>Each by itself: where another mod has spoiled one of the game's methods, only what hangs on that one is missing, not all that comes after it.</summary>
        private void Hook(Type t)
        {
            try { harmony.PatchAll(t); }
            catch (Exception ex) { Logger.LogError($"MH-60L: {t.Name} could not be set up, most likely because of another mod; the rest goes on: {ex}"); if (t == typeof(HoverPatch)) HoverSettings.Works = false; }
        }

        private ConfigEntry<string> wipers; private ConfigEntry<bool> together;
        private ConfigEntry<bool> displays; private ConfigEntry<float> radarClear, radarRange; private ConfigEntry<float> displayLight, nightLight, lampLight, mapRange, voice; private ConfigEntry<bool> voiceAll, autoFlares; private ConfigEntry<float>[] brights; private ConfigEntry<float> warnerLight; private ConfigEntry<string>[] pages;
        private void CraftSettings()
        {
            doors = Config.Bind("MH-60L", "Doors open", true, Menu.Row(Menu.Craft, "The cabin's sliding doors stand open. Changes at once, on all helicopters of this kind. Yours can also be clicked one by one in the aircraft menu; what you did last counts."));
            doorKey = Config.Bind("MH-60L", "Cabin doors key", KeyboardShortcut.Empty, Menu.Row(Menu.Keys, "Opens and shuts both cabin doors in flight. None as it comes. For one door alone use the two CABIN DOORS switches on the console between the pilots. A door stays open while ropes or men are in it."));
            CabinDoors.Key = () => doorKey.Value.MainKey != KeyCode.None && Input.GetKeyDown(doorKey.Value.MainKey) && doorKey.Value.Modifiers.All(Input.GetKey); ClickNumbers.DoorsOpen = () => CabinDoors.Open; ClickNumbers.DoorsHeld = () => CabinDoors.Held; ClickNumbers.Door = CabinDoors.Turn;
            ClickNumbers.BrakeOff = () => OwnTail() is Castor c && c.Pushed; ClickNumbers.BrakeTurn = () => { if (OwnTail() is Castor c) c.Pushed = !c.Pushed; };
            sideslip = Config.Bind("MH-60L", "Sideslip", true, Menu.Row(Menu.Craft, "On: as on the real one, it drifts to one side with level wings: to the right in the hover, a little to the left when fast. Off: with level wings it goes straight. Only the helicopter you fly. Changes at once."));
            fastStart = Config.Bind("MH-60L", "Fast start-up", false, Menu.Row(Menu.Craft, "On: the rotor is up to speed some 18 seconds after the engines start. Off: it takes its time and gets there as the start-up sound ends, after some 32 seconds. Helicopters flown by players; the computer's always start fast. Changes at once."));
            pilotDoors = Config.Bind("MH-60L", "Pilot doors off", false, Menu.Row(Menu.Craft, "Takes the two cockpit doors off, as crews do in warm places. Changes at once, on all helicopters of this kind. Yours can also be clicked in the aircraft menu; what you did last counts."));
            autoFlares = Config.Bind("Cockpit", "Automatic flares", true, Menu.Row(Menu.Craft, "While a heat-seeking missile is after you, one flare a second, left and right in turn, in the air with the power on (R on the missile warning panel). Off: only by hand. The ARM switch on the console's flare panel does the same."));
            voice = Config.Bind("Cockpit", "Warning voice", 0.6f, Menu.Row(Menu.Craft, "How loud the voice calls missiles, radars and lasers. 0: silent. The AUDIO knob on the missile warning panel turns it too. The game's own sliders for missile and radar warnings count too.", new AcceptableValueRange<float>(0f, 1f)));
            voiceAll = Config.Bind("Cockpit", "Voice calls radars and lasers", true, Menu.Row(Menu.Craft, "Off: the voice calls missiles only."));
        }
        private void CockpitSettings()
        {
            displayLight = Config.Bind("Cockpit", "Display brightness", 1f, Menu.Row(Menu.Cockpit, "All displays together, times the normal; each has its own setting too. They dim by themselves at night.", new AcceptableValueRange<float>(0.2f, 3f)));
            lampLight = Config.Bind("Cockpit", "Cockpit lamps", 1f, Menu.Row(Menu.Cockpit, "The green lamps in the cockpit and cabin after dark, on top of Night lighting. 0: off.", new AcceptableValueRange<float>(0f, 3f)));
            mapRange = Config.Bind("Cockpit", "Map range", 10f, Menu.Row(Menu.Cockpit, "Kilometres to the outer ring of the moving map.", new AcceptableValueRange<float>(1f, 80f)));
            click = Config.Bind("Cockpit", "Clickable", true, Menu.Row(Menu.Clicking, "The words and keys of the five big displays and the engine levers, the master caution light, the screen brightness, wiper and panel light knobs, the missile warning panel and the console's flare switches can be clicked, with the mouse or a controller.", name: "Clickable cockpit"));
            clickLook = Config.Bind("Cockpit", "Click where you look", false, Menu.Row(Menu.Clicking, "On: the dot stays in the middle of the view, you look at a control and click. Off: with a head tracker the mouse moves the dot; without one the mouse turns the view, so the dot is in the middle anyway."));
            clickKey = Config.Bind("Cockpit", "Click button", KeyCode.Mouse0, Menu.Row(Menu.Keys, "What clicks. For a button on the stick: JoystickButton0 and up. If the same button does something in the game too, it does both.", name: "Cockpit click button"));
            clickBack = Config.Bind("Cockpit", "Click back button", KeyCode.Mouse1, Menu.Row(Menu.Keys, "Turns a knob one step back; the click button turns it one on, and from the last step to the first.", name: "Cockpit click back button"));
            clickPad = Config.Bind("Cockpit", "Controller click button", PadInput.RightStick, Menu.Row(Menu.Keys, "A button on a controller, stick or throttle that clicks as well. As it comes: the right stick pressed in, on any gamepad. Choose: press the one you want instead; the D-pad and triggers can be used too. While you point at a control it does nothing else in the game. Choose it on the ground: the game hears the press as well.", name: "Cockpit click button, controller", draw: e => Choose(e, false)));
            clickStick = Config.Bind("Cockpit", "Controller dot stick", "", Menu.Row(Menu.Keys, "A small stick, hat or D-pad that moves the dot, also without a head tracker. Take one that does nothing else in the game: it keeps doing that too.", name: "Cockpit dot stick, controller", draw: e => Choose(e, true)));
            clickSpeed = Config.Bind("Cockpit", "Dot speed", 1f, Menu.Row(Menu.Clicking, "How far the mouse or the stick moves the dot.", new AcceptableValueRange<float>(0.2f, 4f)));
            seatKey = Config.Bind("MH-60L", "Gunner seat key", "", Menu.Row(Menu.Keys, "Press once to go to the door gun, again to go back. Choose: press a key, a mouse button or a button on a controller. None: hold Switch View instead. With a key chosen here, holding Switch View opens the game's camera menu again. Take one that does nothing else in the game.", name: "Gunner's seat key", draw: ChooseKey));
            looseGun = Config.Bind("MH-60L", "Loose gun", 1f, Menu.Row(Menu.Seat, "In the gunner's seat (hold Switch View to go there and back, or press your own key if you chose one): how far the gun hangs behind your eyes, trembles while it fires, and how much the view moves with the helmet. 0: the gun is fixed to the view. Changes at once.", new AcceptableValueRange<float>(0f, 2f)));
            together = Config.Bind("Multiplayer", "Black Hawk in games you host (experimental)", false, Menu.Row(Menu.Online, "EXPERIMENTAL, expect faults. On: in multiplayer games you host, everyone can fly the MH-60L. Everyone who joins needs this mod in the same version; others are told so and cannot join. Joining somebody else needs no setting: if the host has it on, you have it too. Fast ropes, soldiers and door men stay single player. Counts from the next game you open.", name: "Host with the Black Hawk (experimental)"));
            debug = Menu.Button(Config);
            displays = Config.Bind("Cockpit", "Live displays", true, Menu.Row(Menu.DebugCockpit, "The displays show the flight. Off: the game's own target screen on the pilot's inner display. Changes at once, like all in this group."));
            nightLight = Config.Bind("Cockpit", "Night lighting", 1f, Menu.Row(Menu.DebugCockpit, "Lit writing and the small lamps after dark. 0: none.", new AcceptableValueRange<float>(0f, 4f)));
            wipers = Config.Bind("MH-60L", "Windscreen wipers", "Auto-Low", Menu.Row(Menu.DebugCockpit, "Auto: they run while rain lands on the glass, faster in heavy rain (needs the Better Weather mod). Auto-Low and Auto-High: they start and park by themselves too, but always at that speed. Changes at once; switched off they finish the stroke and park.", new AcceptableValueList<string>("Auto", "Auto-Low", "Auto-High", "Off", "Low", "High")));
            string[] first = { "PFD", "WEAPONS", "EICAS", "VIDEO", "PFD" }, where = { "outer left", "inner left", "middle", "inner right", "outer right" }; pages = first.Select((p, i) => Config.Bind("Cockpit", $"Display {i + 1}", p, Menu.Row(Menu.DebugCockpit, $"The {where[i]} display. VIDEO has the game's target camera or radar and a small map, RADAR the ground ahead from the nose radar; the pilot sits on the right.", new AcceptableValueList<string>(Pages.Names)))).ToArray();
            brights = pages.Select((p, i) => Config.Bind("Cockpit", $"Display {i + 1} brightness", 1f, Menu.Row(Menu.DebugCockpit, "This display alone; its knob and the tall switches at its lower corners turn it.", new AcceptableValueRange<float>(0.2f, 3f)))).ToArray();
            warnerLight = Config.Bind("Cockpit", "Missile warning brightness", 1f, Menu.Row(Menu.DebugCockpit, "The missile warning panel alone; its LAMP knob turns it.", new AcceptableValueRange<float>(0.2f, 3f)));
            radarClear = Config.Bind("Cockpit", "Radar clearance", 300f, Menu.Row(Menu.DebugCockpit, "Feet over the ground the nose radar leads you at. On the RADAR page the CLR box changes it too.", new AcceptableValueList<float>(TerrainRadar.Clears)));
            radarRange = Config.Bind("Cockpit", "Radar range", 5f, Menu.Row(Menu.DebugCockpit, "Nautical miles the nose radar's view from above reaches. On the RADAR page the RNG box changes it too.", new AcceptableValueList<float>(TerrainRadar.Ranges)));
            clickLoud = Config.Bind("Cockpit", "Click loudness", 1f, Menu.Row(Menu.DebugCockpit, "Of keys and engine levers. 0: silent.", new AcceptableValueRange<float>(0f, 1f)));
            clickLean = Config.Bind("Cockpit", "Lean to the overhead knobs", true, Menu.Row(Menu.DebugCockpit, "Without a head tracker: looking at the wiper and panel light knobs for a moment ducks your head a little, so that you see them from below. Looking down at the console leans you over to it."));
            sightLight = Config.Bind("MH-60L", "Gun sight light", 1f, Menu.Row(Menu.DebugCockpit, "How bright the red ring and dot in the door guns' sight are, times the normal. They are seen only through its window, from behind the gun, and dim by themselves at night. 0: off. Changes at once.", new AcceptableValueRange<float>(0f, 3f)));
            lastAuto = Config.Bind("Cockpit", "Wiper knob auto", "Auto-Low", Menu.Row(null, "Which kind of auto the wiper knob goes back to; set by itself to the last one used.", new AcceptableValueList<string>("Auto", "Auto-Low", "Auto-High"))); ClickNumbers.Auto = lastAuto.Value;
            ClickNumbers.SetRadarClear = v => radarClear.Value = v; ClickNumbers.SetRadarRange = v => radarRange.Value = v; ClickNumbers.Metric = () => PlayerSettings.unitSystem == PlayerSettings.UnitSystem.Metric;
            ClickNumbers.Wiper = () => wipers.Value; ClickNumbers.SetWiper = v => wipers.Value = v; ClickNumbers.Panel = () => nightLight.Value; ClickNumbers.SetPanel = v => nightLight.Value = v; ClickNumbers.Screen = i => brights[i].Value; ClickNumbers.SetScreen = (i, v) => brights[i].Value = v;
            ClickNumbers.Voice = () => voice.Value; ClickNumbers.SetVoice = v => voice.Value = v; ClickNumbers.WarnerLight = () => warnerLight.Value; ClickNumbers.SetWarnerLight = v => warnerLight.Value = v; ClickNumbers.Armed = () => autoFlares.Value; ClickNumbers.SetArmed = v => autoFlares.Value = v; ClickNumbers.MayRipple = () => CockpitLife.Rippable;
            Click.SetPage = (display, page) => pages[display].Value = Pages.Names[page];
        }
        /// <summary>Bound with the helicopter's own settings, though it sits with the ropes in the file.</summary>
        private void RopeHoverRow() => Switch(Rope, "Rope hover", HoverSettings.On, v => HoverSettings.On = v, "The first press brakes into a hover over one spot and throws the ropes when steady; the stick then moves the spot. Off: the ropes fall at once and you hover yourself.", Menu.Craft);
        private ConfigEntry<bool> debug; private ConfigEntry<string> clickPad, clickStick, seatKey; private PadChoice choice; private ConfigEntryBase choosing;
        /// <summary>The row in the settings window: what is chosen, and a button to choose by pressing.</summary>
        private void Choose(ConfigEntryBase e, bool stick)
        {
            string now = (string)e.BoxedValue, first = now.Split(';')[0]; string[] p = first.Split('|'); bool mine = choosing == e && choice != null;
            if (mine && Event.current.type == EventType.Repaint)
            {
                choice.Step(ClickPad.Pads, Time.unscaledTime);
                if (choice.Done) e.BoxedValue = choice.Result; if (choice.Done || choice.GaveUp) { choosing = null; choice = null; }
            }
            GUILayout.Label(mine && choice != null ? "Now " + choice.Asks + " ..." : now == PadInput.RightStick ? "Right stick click, any gamepad" : p.Length == 4 ? $"{p[0].Trim()}: {p[1].Trim()}{(stick ? " and the rest" : "")}" : "none", GUILayout.ExpandWidth(true));
            if (GUILayout.Button(mine ? "Stop" : "Choose", GUILayout.ExpandWidth(false))) { choosing = mine ? null : e; choice = mine ? null : new PadChoice(stick); }
            if (GUILayout.Button("None", GUILayout.ExpandWidth(false))) { if (mine) { choosing = null; choice = null; } e.BoxedValue = ""; }
        }
        /// <summary>The same for the gunner's seat, where a key will do as well.</summary>
        private void ChooseKey(ConfigEntryBase e)
        {
            bool mine = choosing == e && choice != null; Event now = Event.current;
            if (mine && now.type == EventType.KeyDown && now.keyCode == KeyCode.Escape) { choosing = null; choice = null; now.Use(); }
            else if (mine && SeatKey.From(now) is SeatKey k) { e.BoxedValue = k.ToString(); choosing = null; choice = null; now.Use(); }
            else if (mine && now.type == EventType.Repaint) { choice.Step(ClickPad.Pads, Time.unscaledTime); if (choice.Done) e.BoxedValue = choice.Result; if (choice.Done || choice.GaveUp) { choosing = null; choice = null; } }
            GUILayout.Label(mine ? "Now press the key or button ..." : SeatKey.Read((string)e.BoxedValue)?.Called ?? "none", GUILayout.ExpandWidth(true));
            if (GUILayout.Button(mine ? "Stop" : "Choose", GUILayout.ExpandWidth(false))) { choosing = mine ? null : e; choice = mine ? null : new PadChoice(false); GUI.FocusControl(null); }
            if (GUILayout.Button("None", GUILayout.ExpandWidth(false))) { if (mine) { choosing = null; choice = null; } e.BoxedValue = ""; }
        }
        private ConfigEntry<bool> click, clickLook; private ConfigEntry<KeyCode> clickKey, clickBack; private ConfigEntry<bool> clickLean; private ConfigEntry<float> clickSpeed, clickLoud;
        private void ApplyCockpit()
        {
            CockpitFit.Live = displays.Value; CockpitFit.DisplayLight = displayLight.Value; for (int i = 0; i < brights.Length; i++) CockpitFit.Bright[i] = brights[i].Value; CockpitFit.WarnerLight = warnerLight.Value; CockpitFit.NightLight = nightLight.Value; CockpitFit.LampLight = lampLight.Value; CockpitFit.MapRange = mapRange.Value; TerrainRadar.ClearFeet = radarClear.Value; TerrainRadar.RangeMiles = radarRange.Value; CmwsSpeaker.Loud = voice.Value; AutoFlares.On = autoFlares.Value; CmwsSpeaker.Others = voiceAll.Value; CockpitFit.Shown = pages.Select(p => Mathf.Max(0, Array.IndexOf(Pages.Names, p.Value))).ToArray();
            Click.On = click.Value; Click.Look = clickLook.Value; Click.Button = clickKey.Value; Click.Back = clickBack.Value; Click.Lean = clickLean.Value; if (padRead != clickPad.Value) { ClickPad.Unmute(); ClickPad.Button = PadInput.Read(padRead = clickPad.Value); } ClickPad.Stick = PadStick.Read(clickStick.Value); Click.Speed = clickSpeed.Value; Click.Loud = clickLoud.Value;
        }

        /// <summary>For Better Flares, which finds this by its name, no arguments and what it returns: our own flares' smoke, gzipped. Called once beside the game, so nothing of Unity here. Null when the file is not in this build; without Better Flares nobody asks and nothing is read.</summary>
        public static System.IO.Stream BetterFlaresData() => Files.Has(FlareFile) ? new System.IO.MemoryStream(Files.Read(FlareFile), false) : null;
        private const string FlareFile = "ribbon_mh60.gz";

        private const string Rope = "Fast ropes", Live = "Flight tuning, live", Later = "Flight tuning, after a restart";
        private readonly List<Action> tuned = new List<Action>(); private readonly List<ConfigEntry<float>> numbers = new List<ConfigEntry<float>>();

        /// <summary>Rotor numbers to try out in flight. What RotorNumbers has set just before is the default.</summary>
        private void Tuning()
        {
            Switch(Live, "Real downwash", Rotor.TrueDownwash, v => Rotor.TrueDownwash = v, "Downwash by momentum theory. Off: the game's own line, which has none at all when hovering.");
            Switch(Live, "Blades hit own hull", Rotor.HitsOwnHull, v => Rotor.HitsOwnHull = v, "As in the unchanged game. A flexing hull may then cost you the rotor.");
            Number(Live, "Downwash factor", Rotor.DownwashFactor, v => Rotor.DownwashFactor = v, "Times the ideal downwash. More: more lever and power in the hover.");
            Number(Live, "Downwash time", Rotor.DownwashTime, v => Rotor.DownwashTime = v, "Seconds until the downwash follows the thrust.");
            Number(Live, "Lift", Rotor.Lift, v => Rotor.Lift = v, "Lift of the blades, per degree.");
            Number(Live, "Collective", Rotor.Collective, v => Rotor.Collective = v, "Blade angle at full lever, degrees.");
            Number(Live, "Cyclic", Rotor.Cyclic, v => Rotor.Cyclic = v, "Blade angle at full stick, degrees.");
            Number(Live, "Phase lag", Rotor.PhaseLag, v => Rotor.PhaseLag = v, "Degrees the stick's push is turned ahead of the blades. Change it when pushing forward also rolls.");
            Number(Live, "Washout", Rotor.Washout, v => Rotor.Washout = v, "Degrees the blades are twisted from root to tip.");
            Number(Live, "Blade drag", Rotor.DragBase, v => Rotor.DragBase = v, "Drag of the blades at no angle.");
            Number(Live, "Blade drag with angle", Rotor.DragExponent, v => Rotor.DragExponent = v, "How fast their drag grows with the angle.");
            Number(Live, "Blade spring up", Rotor.SpringUp, v => Rotor.SpringUp = v, "Stiffness of the blades upwards. More: a firmer, quicker answer to the stick.");
            Number(Live, "Blade spring down", Rotor.SpringDown, v => Rotor.SpringDown = v, "Stiffness downwards. Less: the blades hang lower at rest.");
            Number(Live, "Rotor power", Rotor.Power, v => Rotor.Power = v, "W the rotor gets at its normal speed.");
            Number(Live, "Drag rise when fast", Rotor.DragRise, v => Rotor.DragRise = v, "How steeply the blades' drag grows near top speed. Less: faster.");
            Number(Live, "Power when fast", Rotor.FastPower, v => Rotor.FastPower = Mathf.Clamp(v, 0.3f, 1.5f), "Share of the rotor power left from 80 kt on, the real gearbox's limit. More: climbs harder and flies faster.");
            Number(Live, "Lever time", Rotor.LeverTime, v => Rotor.LeverTime = Mathf.Clamp(v, 0f, 2f), "Seconds the lever's push takes to reach the blades. Less: a sharper kick.");
            Number(Live, "Climb loss", Rotor.ClimbLoss, v => Rotor.ClimbLoss = Mathf.Clamp(v, 0f, 1f), "What the hull costs in a climb. Less: climbs harder.");
            Number(Live, "Shudder", Rotor.Shudder, v => Rotor.Shudder = Mathf.Clamp(v, 0f, 4f), "Light shaking between about 10 and 25 kt, as on the real one. 0: none.");
            Number(Live, "Fin share", Tail.FinShare, v => Tail.FinShare = v, "N per (m/s)2 the pedals' middle takes off for the fin in fast flight.");
            Number(Live, "Side air on the tail rotor", Tail.SideAir, v => Tail.SideAir = v, "N per m/s. More: the pedals run out at a lower sideways speed.");
            Number(Live, "Pedals lost flying backwards", Tail.Astern, v => Tail.Astern = Mathf.Clamp01(v), "Share lost at 60 kt backwards, starting at 40.");
            Number(Live, "Stabilator down", Stabilator.Down, v => Stabilator.Down = v, "Degrees trailing edge down when slow.");
            Number(Live, "Stabilator cruise", Stabilator.Cruise, v => Stabilator.Cruise = v, "Degrees trailing edge down when fast.");
            Number(Live, "Stabilator from", Stabilator.From, v => Stabilator.From = v, "Air speed (m/s) at which it starts to come up.");
            Number(Live, "Stabilator to", Stabilator.To, v => Stabilator.To = v, "Air speed (m/s) at which it is up.");
            Number(Live, "Stabilator speed", Stabilator.Speed, v => Stabilator.Speed = v, "Degrees a second.");
            Number(Live, "Main rotor blur", RotorBlur.Arc, v => { RotorBlur.Arc = Mathf.Clamp(v, 0f, 14f); RotorBlur.Now(); }, "Degrees each turning main rotor blade is drawn out over, as on film. 0: sharp blades. 6 to 10 is slight; at most 14.");
            Number(Live, "DIRCM strength", DircmSettings.Strength, v => DircmSettings.Strength = v, "For the jammer turrets: confusion a second they cause in a heat-seeking missile, in the flares' own measure. More: it loses its lock sooner. Less changes little, as it gives up after a second of beam anyway. Radar guided missiles take three seconds whatever this is.");
            Number(Live, "DIRCM false target speed", DircmSettings.Decoy, v => DircmSettings.Decoy = v, "For the jammer turrets: m/s at which the point a turned away missile follows leaves sideways. More: it passes further away.");
            Switch(Live, "DIRCM log", DircmSettings.Log, v => DircmSettings.Log = v, "Writes to the log what became of every heat-seeking or radar guided missile, also without the jammer turrets fitted.");
            Number(Rope, "Hover: nudge speed", HoverSettings.Nudge, v => HoverSettings.Nudge = Mathf.Clamp(v, 0.3f, 4f), "m/s at which full stick moves the spot.");
            Number(Rope, "Hover: braking", HoverSettings.Slow, v => HoverSettings.Slow = Mathf.Clamp(v, 0.5f, 3f), "m/s2. More: stops shorter, with the nose higher.");
            Number(Rope, "Hover: pull to the spot", HoverSettings.Come, v => HoverSettings.Come = Mathf.Clamp(v, 0.05f, 1f), "How hard it goes back when pushed away. Less: it sways more.");
            Number(Rope, "Hover: sway", HoverSettings.Drift, v => HoverSettings.Drift = Mathf.Clamp(v, 0f, 3f), "How much it wanders about its spot by itself, at the ropes and at the gun. 0: stands quite still. Less with men on the ropes and at the gun.");
            Number(Rope, "Throw", (float)RopeSettings.Throw, v => RopeSettings.Throw = Mathf.Clamp(v, 0.5f, 6f), "m/s at which the ropes leave the hands. For the next throw.");
            Number(Rope, "Stiffness", (float)RopeSettings.Stiff, v => RopeSettings.Stiff = Mathf.Clamp(v, 0.05f, 20f), "How hard it is to bend, N m2. Less: limp, small curls. More: a stiff cable. At once, like the next two.");
            Number(Rope, "Deadness", (float)RopeSettings.Rub, v => RopeSettings.Rub = Mathf.Clamp(v, 0f, 2f), "How little it springs back from a bend, s.");
            Number(Rope, "Rotor air", (float)RopeSettings.Wash, v => RopeSettings.Wash = Mathf.Clamp(v, 0f, 3f), "Times the rotor's real wash on the rope. 0: none.");
            Number(Rope, "Coil memory", (float)RopeSettings.Memory, v => RopeSettings.Memory = Mathf.Clamp01(v), "How much of its coils it keeps when thrown, 0 to 1; they hang out in time. For the next ropes.");
            Number(Rope, "Length", (float)RopeSettings.Length, v => RopeSettings.Length = Mathf.Clamp(v, 6f, 36.6f), "m. For the next ropes.");
            Number(Rope, "New ropes after", RopeStore.Again, v => RopeStore.Again = v, "Seconds after dropping until new ropes lie ready, for trying them out. 0: only from the base.");
            Number(Later, "Pedal force", Tail.Pedal, v => Tail.Pedal = v, "N the tail rotor adds at full pedal. Read only when the helicopter is added to the game: restart.");
            Switch(Later, "Tail rotor turns the other way", Tail.SpinBack, v => Tail.SpinBack = v, "Only looks. Read only when the helicopter is added to the game: restart.");

            clicks = Config.Bind("MH-60L", "Click parts in the menu", true, Menu.Row(Menu.DebugOther, "In the aircraft menu, point at a part of the helicopter and click to change it: probe, hoist, aerials, doors, door guns and more. Only your own helicopter changes."));
            gunners = Config.Bind("MH-60L", "Gunners", true, Menu.Row(Menu.DebugOther, "Figures on the gunner seats. Needs a restart."));
            leverUp = Config.Bind("MH-60L", "Gear lever up at", 8f, Menu.Row(Menu.DebugOther, "The wheels are fixed, but the game shows its sights only with the gear lever up. Height (m) at which it goes up by itself; it comes down again when landing, and the gear key does nothing in this helicopter. 0: only by hand, with the gear key.", new AcceptableValueRange<float>(0f, 50f)));
            log = Config.Bind("MH-60L", "Log weights and wheels", true, Menu.Row(Menu.DebugOther, "Writes all parts, weights and wheel loads to the log when you get in."));
            flight = Config.Bind("MH-60L", "Log flight", true, Menu.Row(Menu.DebugOther, "Writes lever, rotor speed, power, speed and weight to the log every 5 s, also while you fly an unchanged SAH-46 Chicane."));
            parts = Config.Bind("MH-60L", "Clicked parts", "", Menu.Row(null, "What you have changed that way, for example hoist=off; probe=off. Empty: all as it comes."));

            // The settings file keeps every number it once had, so a new build's better ones would never arrive. Those left alone follow the new build, those changed by hand stay.
            string now = string.Join("; ", numbers.Select(n => (n.Definition.Section == Rope ? "Rope " : "") + n.Definition.Key + ":" + ((float)n.DefaultValue).ToString("R", CultureInfo.InvariantCulture)));
            ConfigEntry<string> built = Config.Bind(Later, "Defaults of the last build", now, Menu.Row(null, "Leave this alone: it tells the mod which numbers you have changed."));
            if (built.Value == now) return;
            foreach (string pair in built.Value.Split(';'))
            {
                int c = pair.LastIndexOf(':'); string[] kv = c < 0 ? new string[0] : new[] { pair.Substring(0, c), pair.Substring(c + 1) }; ConfigEntry<float> n = kv.Length == 2 ? numbers.FirstOrDefault(x => (x.Definition.Section == Rope ? "Rope " : "") + x.Definition.Key == kv[0].Trim()) : null;
                if (n != null && float.TryParse(kv[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float was) && Mathf.Abs(n.Value - was) <= 1e-5f * Mathf.Abs(was)) n.Value = (float)n.DefaultValue;
            }
            built.Value = now;
        }

        private static string Group(string section, string name) => section == Rope ? Menu.DebugRopes : name.StartsWith("DIRCM") ? Menu.DebugOther : Menu.DebugFlight;
        private void Number(string section, string name, float number, Action<float> set, string text, string group = null) { ConfigEntry<float> n = Config.Bind(section, name, number, Menu.Row(group ?? Group(section, name), text)); numbers.Add(n); tuned.Add(() => set(n.Value)); }
        private void Switch(string section, string name, bool on, Action<bool> set, string text, string group = null) { ConfigEntry<bool> n = Config.Bind(section, name, on, Menu.Row(group ?? Group(section, name), text)); tuned.Add(() => set(n.Value)); }

        // Not all of it for a page turned in flight: Apply has the rotor work itself out again.
        private void Changed(object s, SettingChangedEventArgs e)
        {
            if (e.ChangedSetting == debug) return;
            if (e.ChangedSetting == seatKey) { SeatKey.Now = SeatKey.Read(seatKey.Value); return; }
            if (e.ChangedSetting == parts) { if (parts.Value != SkinTable.Write()) SkinTable.Read(parts.Value); return; }
            if (e.ChangedSetting == doors && SkinTable.Drop(CabinDoors.Choice(CabinDoors.Left)) | SkinTable.Drop(CabinDoors.Choice(CabinDoors.Right)) || e.ChangedSetting == pilotDoors && SkinTable.Drop("pilot_doors")) parts.Value = SkinTable.Write();
            if (e.ChangedSetting == wipers) Wipe(); else if (e.ChangedSetting.Definition.Section == "Cockpit") ApplyCockpit(); else Apply();
        }
        private void Wipe()
        {
            Wipers.Wanted = (Wipers.Mode)Mathf.Max(0, Array.IndexOf(new[] { "Auto", "Off", "Low", "High", "Auto-Low", "Auto-High" }, wipers.Value)); if (wipers.Value.StartsWith("Auto")) lastAuto.Value = wipers.Value; ClickNumbers.Auto = lastAuto.Value;
        }
        private static Castor OwnTail() => GameManager.GetLocalAircraft(out Aircraft a) && a != null ? Castor.Of(a) : null;
        private ConfigEntry<string> lastAuto; private string padRead;
        private void Apply()
        {
            if (together != null) Online.Wanted = together.Value; Dress.DoorsOpen = doors.Value; Rotor.Slips = sideslip.Value; RotorStart.Fast = fastStart.Value; SkinMode.On = clicks.Value; Dress.Gunners = gunners.Value; Dress.LeverUp = leverUp.Value; GunSeat.Loose = looseGun.Value; SeatKey.Now = SeatKey.Read(seatKey.Value); SightDot.Bright = sightLight.Value; Dress.LeverDown = Mathf.Min(5f, leverUp.Value * 0.6f); Dress.LogSpawn = log.Value; FlightLog.On = flight.Value;
            Wipe(); ApplyCockpit(); foreach (Action a in tuned) a();
            SkinTable.Tell(); Rotor.Retune();
        }

        private void OnApplicationQuit() => quitting = true;

        /// <summary>Every couple of seconds: puts the helicopter back if a reload of this or another mod lost it.</summary>
        private void Update()
        {
            if (harmony == null) return;
            FlightLog.Tick(); Warm.Step(); GunLog.Step(); Model.Follow(); Liveries.Step(); Online.Step();
            if (failed >= 3 || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 2f;
            if (OldName.Beside) OldName.Retire();
            if (Registry.Registered) { Rotor.AdoptAll(); OtherSquads.Tick(Id); }
            if (Encyclopedia.Lookup == null || Encyclopedia.Lookup.Count == 0 || Registry.Registered) return;
            Registry.Register(Encyclopedia.i); failed = Registry.Registered ? 0 : failed + 1;
        }

        private void OnDestroy()
        {
            Config.SettingChanged -= Changed;
            Online.Abandon(quitting); GunSeat.Abandon(); HudSight.Abandon(); GetOut.Abandon(); RopeTeam.Abandon(); RopeHover.Abandon(); OtherSquads.Abandon(); ClickMode.Abandon(); SkinMode.Abandon();
            harmony?.UnpatchSelf();
            if (!quitting && harmony != null) Registry.Release();
        }
    }

    internal static class Patches
    {
        [HarmonyPatch(typeof(Encyclopedia), "AfterLoad", new Type[0]), HarmonyPostfix]
        private static void AfterLoad(Encyclopedia __instance) => Registry.Register(__instance);

        [HarmonyPatch(typeof(Airbase), nameof(Airbase.AddHangar)), HarmonyPrefix]
        private static void AddHangar(Hangar hangar) => Registry.Offer(hangar);
    }
}
