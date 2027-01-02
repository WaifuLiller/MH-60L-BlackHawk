using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using NuclearOption.PhysicalHUD;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// The player at a window gun, looking along it. For the game he is still in the cockpit view: so its sight, trigger, zoom, map and night vision go on, and its turret points where the camera looks.
    /// Only the eye is somewhere else, and the helicopter is drawn as from outside: the cockpit's own camera paints over everything, the gun too.
    /// Switch View held goes to the gun and back, from the cockpit and from outside, with any weapon chosen; tapped it changes between cockpit and outside as ever. Held it would open the game's camera menu, which is off while he has no key of his own for the seat (SeatKey) and
    /// he flies this helicopter. Next Weapon changes to the other side, or back to the pilot with any other weapon. SeatPilot flies meanwhile.
    /// </summary>
    internal static class GunSeat
    {
        internal static bool Allowed = true; internal static float Loose = 1f;      // 0: the gun is nailed to the eye, 1: as meant, 2: very loose
        // The eye from the point the gun tips about, along the look: straight behind the window of the sight, close behind the magnifier when that is swung in, and behind the bare gun without them (SightView). 7.4 cm to the window frame at the least.
        private static GameObject sight, tube; private static float wide;      // wide: the game's own zoom while the magnifier makes more of it, else 0
        private static bool There(GameObject g) => g != null && g.activeInHierarchy;
        private const float Near = 0.03f, NearPilot = 0.2f;

        private static Aircraft craft; private static Turret turret; private static Gun gun; private static WeaponStation station; private static Gunner man; private static Vector3 look;
        private static readonly SeatGun hang = new SeatGun(); private static Vector2 behind; private static float firing, lean;

        internal static bool On => craft != null;
        internal static bool In(Aircraft a) => On && ReferenceEquals(a, craft);

        /// <summary>The chosen weapon's gun, when it is one of our windows'.</summary>
        private static bool Chosen(Aircraft a, out WeaponStation s, out Turret t, out Gun g)
        {
            s = a.weaponManager != null ? a.weaponManager.currentWeaponStation : null; return Window(s, out t, out g);
        }
        private static bool Window(WeaponStation s, out Turret t, out Gun g)
        {
            t = null; g = null; if (s == null || DoorGuns.Of(s.WeaponInfo) == null || s.Turrets == null) return false;
            foreach (Turret x in s.Turrets) if (x != null && !x.disabled && x.elevationTransform != null) { t = x; g = x.GetComponentInChildren<Gun>(); break; }
            return t != null && g != null && g.IsAttached();      // shot off, it falls away with its window
        }

        /// <summary>How long Switch View is held, s. The game's own is 1.</summary>
        internal const float HoldFor = 0.4f;
        private static int last = -1; private static WeaponStation before;      // the gun he was at last, by number; what was chosen before he went, or null when that was a gun already. The station itself: a new loadout makes new ones, and others get its number

        /// <summary>He flies one of ours, so holding Switch View is ours too.</summary>
        internal static bool Holds(CameraStateManager cam) => Allowed && cam != null && cam.followingUnit is Aircraft a && !a.disabled && Heli.Is(a) && GameManager.IsLocalAircraft(a) && RopeHover.Player(a) != null;

        /// <summary>He chose a weapon that is no window gun: that is the one he has now, and the earlier one is forgotten. A look from outside changes nothing.</summary>
        internal static void Picked(Aircraft a) { if (before != null && !On && Heli.Is(a) && GameManager.IsLocalAircraft(a) && DoorGuns.Of(a.weaponManager.currentWeaponStation?.WeaponInfo)?.Locked != false) before = null; }

        /// <summary>Switch View was held: to the gun, or from it back to the pilot's seat and the weapon he had.</summary>
        internal static void Hold(CameraStateManager cam)
        {
            var a = (Aircraft)cam.followingUnit; if (On) { WeaponStation had = before; Exit(cam, true); if (had != null && a.weaponStations.Contains(had)) Choose(a, had.Number); return; }
            WeaponStation now = a.weaponManager.currentWeaponStation, to = null; bool there = Window(now, out _, out _);
            if (!there)
            {
                foreach (WeaponStation s in a.weaponStations) if (Window(s, out _, out _) && (to == null || s.Number == last)) to = s;
                if (to == null) { bool pins = false; foreach (WeaponStation s in a.weaponStations) pins |= DoorGuns.Of(s.WeaponInfo)?.Locked == true; RopeHover.Say(pins ? "No gunner's seat: the miniguns are locked forward" : "No gunner's seat: no door gun left to use"); return; }
            }
            if (cam.currentState != cam.cockpitState) cam.SwitchState(cam.cockpitState);
            if (!there) Choose(a, to.Number);
            if (Enter(cam)) { if (!there) before = now; } else if (!there && now != null) Choose(a, now.Number);
        }

        /// <summary>As the game's Next Weapon does it.</summary>
        private static void Choose(Aircraft a, int number)
        {
            if (a == null || a.disabled || number < 0 || number >= a.weaponStations.Count) return; a.SetActiveStation((byte)number); CombatHUD hud = SceneSingleton<CombatHUD>.i; if (hud != null) hud.ShowWeaponStation(a.weaponManager.currentWeaponStation);
            (AccessTools.Field(typeof(WeaponManager), nameof(WeaponManager.OnStationChanged)).GetValue(a.weaponManager) as Action)?.Invoke();
        }

        /// <summary>From the pilot's seat to the gun; false when there is none to go to.</summary>
        internal static bool Enter(CameraStateManager cam)
        {
            var a = cam.followingUnit as Aircraft; if (!Allowed || On || a == null || !Heli.Is(a) || !GameManager.IsLocalAircraft(a) || a.disabled || RopeHover.Player(a) == null || !Chosen(a, out WeaponStation s, out Turret t, out Gun g)) return false;
            craft = a; SeatFlight.Start(a); Sit(s, t, g);
            a.SetCockpitRenderers(false); foreach (Pilot p in a.pilots) if (p != null) p.TogglePilotVisibility(true);
            cam.cockpitCamRender.enabled = false; cam.mainCamera.nearClipPlane = Near; a.UpdateCanopyAudioFilter(); return true;
        }

        private static void Sit(WeaponStation s, Turret t, Gun g)
        {
            Stand(); station = s; last = s.Number; turret = t; gun = g; look = t.elevationTransform.forward; sight = tube = null; foreach (SkinPiece p in t.GetComponentsInChildren<SkinPiece>(true)) if (!p.Piece.Contains("glass")) { if (p.Piece.Contains("magnifier_in")) tube = p.gameObject; else if (p.Piece.Contains("sight")) sight = p.gameObject; } hang.Rest(behind = new Vector2(t.traverseAngle, t.elevationAngle)); firing = lean = 0f; man = Gunner.At(craft, t); if (man != null) man.Head(false);
            RopeHover.Say($"{(g.info.name.Contains("_R") ? "Right" : "Left")} gunner's seat{SeatFlight.Says}");
        }

        /// <summary>From this gun: its gunner has it again.</summary>
        private static void Stand()
        {
            if (man != null) man.Head(true); man = null; Turret t = turret; turret = null; gun = null; sight = tube = null;
            // Free aim meant no target; one that is still marked is the gun's again while it stays the chosen weapon.
            if (t != null && craft != null && !craft.disabled && craft.weaponManager.currentWeaponStation == station && craft.weaponManager.targetList.Count > 0 && craft.weaponManager.targetList[0] != null) { PersistentID id = craft.weaponManager.targetList[0].persistentID; t.SetTarget(id, station.Number); if (!Online.Alone) craft.SetStationTurretTarget(station.Number, t.turretIndex, id); }
            owed = false;
            station = null;
        }

        /// <summary>back: to the pilot's seat; otherwise the game is leaving the cockpit view and sets everything itself.</summary>
        internal static void Exit(CameraStateManager cam, bool back)
        {
            if (!On) return; Aircraft a = craft; try { Stand(); SeatFlight.Stop(); } finally { craft = null; if (back) before = null; }
            // Shot down with him still in it, too: until he bails out he looks from the pilot's seat, and without its cockpit he would hang in the air.
            if (cam == null) return; Game(cam); wide = 0f; cam.mainCamera.nearClipPlane = NearPilot; if (!back || a == null) return;
            a.SetCockpitRenderers(true); foreach (Pilot p in a.pilots) if (p != null) p.TogglePilotVisibility(false);
            cam.cockpitCamRender.enabled = true; cam.cockpitState.panView = cam.cockpitState.tiltView = 0f; cam.transform.localRotation = Quaternion.identity; cam.transform.localPosition = Vector3.zero; a.UpdateCanopyAudioFilter();
        }

        /// <summary>The mod is being unloaded.</summary>
        internal static void Abandon() { Allowed = false; CameraStateManager cam = SceneSingleton<CameraStateManager>.i; Exit(cam, cam != null && cam.currentState == cam.cockpitState); }

        /// <summary>The game goes on from its own zoom.</summary>
        internal static void Game(CameraStateManager cam) { if (wide > 0f) cam.mainCamera.fieldOfView = cam.cockpitCamRender.fieldOfView = wide; }

        private static float told; private static bool owed;
        /// <summary>What the others are told of this gun: where it points.</summary>
        internal static void Points(Aircraft a, byte number, ref Vector3 way) { if (On && turret != null && station != null && ReferenceEquals(a, craft) && number == station.Number) way = turret.elevationTransform.forward; }
        /// <summary>Every frame, right after the game has placed its cockpit camera.</summary>
        internal static void Step(CameraStateManager cam)
        {
            if (!On) return;
            if (cam.currentState != cam.cockpitState || cam.followingUnit != craft) { Exit(cam, false); return; }
            if (!Chosen(craft, out WeaponStation s, out Turret t, out Gun g)) { Exit(cam, true); return; }
            if (t != turret) Sit(s, t, g);
            if (turret.target != null) { turret.target = null; owed = !Online.Alone; }
            if (owed && Time.unscaledTime >= told) { owed = false; told = Time.unscaledTime + 0.5f; craft.SetStationTurretTarget(s.Number, turret.turretIndex, PersistentID.None); }      // else it follows that and not the eye, here and at the others

            bool near = There(tube) && There(sight); float field = cam.mainCamera.fieldOfView; wide = near ? field : 0f; if (near) field = SightView.Field(wide, cam.desiredFOV, cam.cockpitState.minFOV);
            Transform swing = turret.transform.parent; Vector3 up = craft.transform.up;
            // What he looks at stays where it is while the helicopter rocks; the mouse moves on from there. No head tracker: it would swing the gun with every nod.
            Vector3 d = Quaternion.Inverse(Level(up)) * look; float pan = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, tilt = -Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) * Mathf.Rad2Deg;
            if (GameManager.flightControlsEnabled && !Cursor.visible && !DynamicMap.mapMaximized && !RadialMenuMain.IsInUse())
            {
                float much = 120f * PlayerSettings.viewSensitivity * Time.unscaledDeltaTime * Mathf.Min(1f, field / Mathf.Max(cam.desiredFOV, 1f));
                pan += GameManager.playerInput.GetAxis("Pan View") * much; tilt += GameManager.playerInput.GetAxis("Tilt View") * much * (PlayerSettings.viewInvertPitch ? -1f : 1f);
            }
            look = Level(up) * (Quaternion.Euler(Mathf.Clamp(tilt, -89f, 89f), pan, 0f) * Vector3.forward);

            // As far as the mount goes, no further: the edge is felt, not guessed.
            Vector3 q = swing.InverseTransformDirection(look); float turn = Mathf.Clamp(Mathf.Atan2(q.x, q.z) * Mathf.Rad2Deg, -turret.traverseRange, turret.traverseRange), tip = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(q.y, -1f, 1f)) * Mathf.Rad2Deg, -turret.maxElevation, -turret.minElevation);
            look = swing.TransformDirection(Quaternion.Euler(tip, turn, 0f) * Vector3.forward);

            // Where it must not fire the gun stops beside, as with the game.
            if (!FiringConeChecker.VectorWithinFiringCones(turret.firingCones, look, out Vector3 may)) { q = swing.InverseTransformDirection(may); turn = Mathf.Clamp(Mathf.Atan2(q.x, q.z) * Mathf.Rad2Deg, -turret.traverseRange, turret.traverseRange); tip = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(q.y, -1f, 1f)) * Mathf.Rad2Deg, -turret.maxElevation, -turret.minElevation); }
            float dt = Mathf.Min(Time.deltaTime, 0.1f), time = Time.time; bool fires = Time.timeSinceLevelLoad - gun.lastFired < 0.1f; firing = Mathf.MoveTowards(firing, fires ? 1f : 0f, dt * (fires ? 12f : 5f));
            // The gun has weight: he looks, and it swings after his eyes and a little past. While it fires it trembles in his hands, and the rounds with it. Moved here with the picture: the game's fifty steps a second are seen this close.
            hang.Step(new Vector2(turn, tip), new Vector2(turret.traverseRange, 0f), -turret.maxElevation, -turret.minElevation, Loose, dt);
            Vector2 at = hang.At + new Vector2(Noise(time * 13f, 3f), Noise(time * 13f, 11f)) * (0.9f * Loose * firing);
            turret.traverseAngle = Mathf.Clamp(at.x, -turret.traverseRange, turret.traverseRange); turret.elevationAngle = Mathf.Clamp(at.y, -turret.maxElevation, -turret.minElevation);
            turret.transform.localEulerAngles = new Vector3(0f, turret.traverseAngle, 0f); turret.elevationTransform.localEulerAngles = new Vector3(turret.elevationAngle, 0f, 0f);

            // The helmet: behind the gun, coming after it a little later, pushed about by the helicopter, and never quite still. Only the picture: what he aims at stays.
            Vector2 lag = hang.At - behind; behind += lag * (1f - Mathf.Exp(-dt * 14f)); Vector3 back = swing.TransformDirection(Quaternion.Euler(behind.y, behind.x, 0f) * Vector3.forward);
            Vector3 pushed = Vector3.ClampMagnitude(cam.cockpitState.camRelativePos * 0.4f, 0.02f) * Loose; lean = Mathf.Lerp(lean, Mathf.Clamp((turn - hang.At.x) * 0.12f, -1.6f, 1.6f), 1f - Mathf.Exp(-dt * 6f));
            Vector3 nod = new Vector3(Noise(time * 0.6f, 21f), Noise(time * 0.5f, 27f), 0f) * 0.9f + new Vector3(Noise(time * 17f, 31f), Noise(time * 17f, 37f), 0f) * 0.09f + new Vector3(Noise(time * 24f, 41f), Noise(time * 24f, 47f), Noise(time * 19f, 53f) * 1.4f) * (0.75f * firing);
            nod.z -= lean; Quaternion facing = Quaternion.LookRotation(look, up) * Quaternion.Euler(nod * Loose); Vector3 shake = new Vector3(Noise(time * 23f, 0f), Noise(time * 23f, 7f), Noise(time * 23f, 13f)) * (0.008f * firing * Loose);
            if (!near) { cam.transform.SetPositionAndRotation(turret.elevationTransform.position + Quaternion.LookRotation(back, up) * ((There(sight) ? SightView.Behind : SightView.Bare) + shake) + pushed, facing); return; }
            // At the eyepiece his head goes with the gun, or he would see nothing but the tube's wall: a little late still, by a millimetre or two. He looks where the gun points, not ahead of it.
            Transform it = tube.transform; Vector3 slip = Vector3.ClampMagnitude(it.InverseTransformPoint(turret.elevationTransform.position + Quaternion.LookRotation(back, up) * SightView.Close) - SightView.Close, 0.02f) * 0.08f;
            cam.transform.SetPositionAndRotation(it.TransformPoint(SightView.Close + slip + shake * 0.08f), Quaternion.LookRotation(it.forward, up) * Quaternion.Euler(nod * (0.12f * Loose))); cam.mainCamera.fieldOfView = cam.cockpitCamRender.fieldOfView = field;
        }

        private static float Noise(float x, float y) => Mathf.PerlinNoise(x, y) - 0.5f;

        /// <summary>The game holds fire while its turret points beside the camera. Here the gun is meant to: it fires where it points. The places it must never fire into are still asked about.</summary>
        internal static void Aim(Turret t, ref Vector3 way) { if (On && ReferenceEquals(t, turret)) way = t.elevationTransform.forward; }
        internal static bool Mine(Turret t) => On && ReferenceEquals(t, turret);

        /// <summary>Upright as the helicopter is, but not turning with it: the same turn for the same up.</summary>
        private static Quaternion Level(Vector3 up) => Quaternion.FromToRotation(Vector3.up, up);

        /// <summary>The trigger. The game leaves turrets out while its guns are linked; here he sits at this one.</summary>
        internal static bool Fire(WeaponManager m)
        {
            if (!On || m != craft.weaponManager || !m.gunsLinked || station == null) return true;
            if (!craft.remoteSim && !station.SafetyIsOn(craft) && station.Ready()) station.Fire(craft, null); return false;
        }
    }

    /// <summary>Flies the helicopter while its player is at the gun, by the game's fly-by-wire. The rope hover, when it is on, goes on instead.</summary>
    internal static class SeatFlight
    {
        private static readonly float[] far = { 1.5f, 3f, 5f, 7f, 9f, 12f, 16f };      // s ahead where the ground is looked at
        private static Aircraft craft; private static SeatPilot pilot; private static float climb, next, tired; private static int bad; private static bool halt, spins;      // spins: he has been told that the tail rotor is gone; tired: s the rotor has been too slow; halt: it is to begin by stopping

        /// <summary>He has switched it off for this helicopter and flies himself from the gun, as from the pilot's seat: nothing of ours touches stick, pedals, lever or the game's hover. Kept when he leaves the gun and comes back; a new helicopter begins with it on.</summary>
        private static Aircraft by; internal static bool Hands(Aircraft a) => a != null && ReferenceEquals(by, a);
        internal static bool Flies(Aircraft a) => craft != null && ReferenceEquals(a, craft) && !Hands(a) && !Roped(a);

        /// <summary>The game's flight assist key, tapped at the gun. On again it begins anew from the speed and height of that moment; if he had the game's hover on, ours takes it over.</summary>
        internal static void Switch(Aircraft a)
        {
            if (Hands(a)) { by = null; Start(a); } else { if (pilot != null) RopeHover.Give(a, pilot.Lever); pilot = null; halt = false; by = a; }
            RopeHover.Say((Hands(a) ? "Gunner's autopilot off" : "Gunner's autopilot on") + (RopeHover.For(a) ? ", the rope hover goes on" : Says));
        }
        /// <summary>The rope hover has it; afterwards ours begins anew from there.</summary>
        private static bool Roped(Aircraft a) { if (!RopeHover.For(a)) return false; pilot = null; return true; }
        internal static string Says => craft == null ? "" : Hands(craft) ? ": you fly" : craft.radarAlt < 1f ? "" : halt || Vector3.Dot(craft.rb.linearVelocity, craft.transform.forward) < SeatPilotSettings.Slow ? ": it holds the hover" : ": it keeps course and speed";

        internal static void Start(Aircraft a)
        {
            craft = null; pilot = null; climb = -99f; next = tired = 0f; bad = 0; halt = spins = false;
            // The game's hover does nothing while ours flies, and would brake all at once when he is back. So it is switched off here, ours hovers in its place, and begins with the lever that one had.
            if (!Hands(a) && !RopeHover.For(a) && a.IsAutoHoverEnabled() && a.GetControlsFilter() is HeloControlsFilter f) { if (a.radarAlt >= 1f) { halt = true; RopeHover.Give(a, f.autoHover.throttleOverride); f.ToggleAutoHover(); } else f.SetAutoHover(false); }
            craft = a; RopeHover.Centre();
        }
        /// <summary>The game's hover key at the gun: ours stops and hovers. False when it does not fly.</summary>
        internal static bool Halt(Aircraft a) { if (!Flies(a) || a.radarAlt < 1f) return false; if (pilot != null) pilot.Halt(); else halt = true; return true; }
        internal static void Stop() { if (pilot != null && craft != null && !craft.disabled) RopeHover.Give(craft, pilot.Lever); pilot = null; craft = null; RopeHover.Centre(); }

        /// <summary>In every physics step, between the player's hands and the fly-by-wire.</summary>
        internal static void Fly(ControlInputs inputs, HeloControlsFilter filter)
        {
            PilotPlayerState s = RopeHover.Player(craft); if (craft.disabled || craft.rb == null || s == null || filter == null) return;
            // On the ground it stays with the player's own hands; the mouse has its stick in the middle.
            if (craft.radarAlt < 1f) { if (pilot != null) { RopeHover.Give(craft, pilot.Lever); pilot = null; } return; }
            Transform t = craft.transform; Vector3 v = craft.rb.linearVelocity, below = RopeHover.Below(craft); if (craft.radarAlt > 40f) below = Vector3.zero;
            var air = new HoverHold.Air { Speed = v - below, Turning = t.InverseTransformDirection(craft.rb.angularVelocity), Right = t.right, Up = t.up, Ahead = t.forward, Rates = filter.heloFlyByWire.maxAngularVel, Height = craft.radarAlt };
            if (pilot == null) pilot = new SeatPilot(air, RopeHover.Take(s)); if (halt) { halt = false; pilot.Halt(); }
            if (Time.timeSinceLevelLoad >= next || next > Time.timeSinceLevelLoad + 1f) { next = Time.timeSinceLevelLoad + 0.1f; climb = Look(v); }
            var hands = new HoverHold.Hands { Pitch = inputs.pitch, Roll = inputs.roll, Yaw = inputs.yaw, Lever = RopeHover.Hand(s) };
            if (PlayerSettings.virtualJoystickEnabled && (DynamicMap.mapMaximized || RadialMenuMain.IsInUse())) hands.Pitch = hands.Roll = hands.Yaw = 0f;
            RotorShaft rotor = filter.GetRotorShaft(); HoverHold.Hands o = pilot.Step(air, hands, climb, rotor != null ? Mathf.Abs(rotor.GetRPMRatio()) : 1f, Time.fixedDeltaTime);
            // It only spares the rotor; landing without engines is his.
            tired = pilot.Failing ? tired + Time.fixedDeltaTime : Mathf.Min(tired, 0f); if (tired > 0.5f) { tired = float.NegativeInfinity; RopeHover.Say("No power: take the controls"); }
            if (!spins && RopeHover.TailGone(craft)) { spins = true; RopeHover.Say("Tail rotor lost: take the controls"); }
            // A number that is none would go on into the game's physics.
            if (float.IsNaN(o.Pitch + o.Roll + o.Yaw + o.Lever)) { pilot = null; if (++bad == 1) Heli.Log.LogWarning($"{Heli.Key}: the flying from the gunner's seat lost its numbers and began again."); return; }
            inputs.pitch = o.Pitch; inputs.roll = o.Roll; inputs.yaw = o.Yaw; inputs.throttle = o.Lever;
        }

        /// <summary>How fast it has to climb to clear the ground, the houses and the ships on its way.</summary>
        private static float Look(Vector3 v)
        {
            v.y = 0f; if (v.sqrMagnitude < 25f) return -99f; Vector3 at = craft.transform.position; float low = at.y - craft.definition.spawnOffset.y, need = -99f; int what = (int)PhysicsLayers.StaticsMask | (int)PhysicsLayers.ShipsMask | (int)PhysicsLayers.WaterMask;
            foreach (float s in far) if (Physics.Raycast(at + v * s + Vector3.up * 600f, Vector3.down, out RaycastHit h, 1200f, what)) need = Mathf.Max(need, (h.point.y + SeatPilotSettings.Room - low) / s);
            return need;
        }
    }

    /// <summary>Pass this class to Harmony.PatchAll.</summary>
    internal static class SeatPatch
    {
        private static void Safe(Action what) { try { what(); } catch (Exception e) { Heli.Log.LogError($"{Heli.Key}: gunner's seat: {e}"); GunSeat.Abandon(); } }

        [HarmonyPatch(typeof(CameraCockpitState), nameof(CameraCockpitState.UpdateState)), HarmonyPrefix]
        private static void Zoom(CameraStateManager cam) { if (GunSeat.On) GunSeat.Game(cam); }
        [HarmonyPatch(typeof(CameraCockpitState), nameof(CameraCockpitState.UpdateState)), HarmonyPostfix]
        private static void Placed(CameraStateManager cam) { if (GunSeat.On) Safe(() => GunSeat.Step(cam)); }

        /// <summary>Switch View held. The game asks for it in one place and then opens or shuts its camera menu; let go after that, it does not change the view as well.</summary>
        [HarmonyPatch(typeof(CameraStateManager), "LateUpdate"), HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Sooner(IEnumerable<CodeInstruction> code)
        {
            int asks = 0, opens = 0; foreach (CodeInstruction c in code)
            {
                if (c.operand is MethodInfo m && m.Name == "GetButtonTimedPressDown") { asks++; yield return new CodeInstruction(OpCodes.Ldarg_0); yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(SeatPatch), nameof(HoldTime))); }
                if (c.operand is MethodInfo o && o.Name == nameof(CameraControlUI.ToggleMenu)) { opens++; c.opcode = OpCodes.Call; c.operand = AccessTools.Method(typeof(SeatPatch), nameof(Held)); }
                yield return c;
            }
            if (asks != 1 || opens != 1) Heli.Log.LogWarning($"{Heli.Key}: the game asks in {asks} places whether Switch View is held and opens its camera menu in {opens}, expected one each.");
        }
        private static float HoldTime(float games, CameraStateManager cam) => SeatKey.HoldIsOurs && GunSeat.Holds(cam) ? GunSeat.HoldFor : games;
        private static void Held(CameraControlUI menu)
        {
            CameraStateManager cam = SceneSingleton<CameraStateManager>.i; if (menu.isOpen || !SeatKey.HoldIsOurs || !GunSeat.Holds(cam)) menu.ToggleMenu(); else Safe(() => GunSeat.Hold(cam));      // one that is open can always be shut
        }

        /// <summary>The player's own key for it, when he has chosen one.</summary>
        [HarmonyPatch(typeof(CameraStateManager), "LateUpdate"), HarmonyPrefix]
        private static void Own(CameraStateManager __instance) { if (SeatKey.Now != null) Safe(() => SeatKey.Step(__instance)); }

        /// <summary>To outside, dead, bailed out, another aircraft: whatever way it is left.</summary>
        [HarmonyPatch(typeof(CameraCockpitState), nameof(CameraCockpitState.LeaveState)), HarmonyPrefix]
        private static void Left(CameraStateManager cam) { if (GunSeat.On) Safe(() => GunSeat.Exit(cam, false)); }

        [HarmonyPatch(typeof(Aircraft), nameof(Aircraft.SetActiveStation)), HarmonyPostfix]
        private static void Picked(Aircraft __instance) => GunSeat.Picked(__instance);

        [HarmonyPatch(typeof(Turret), nameof(Turret.AimTurret), typeof(Vector3)), HarmonyPrefix]
        private static void Aim(Turret __instance, ref Vector3 aimVector) => GunSeat.Aim(__instance, ref aimVector);

        /// <summary>No sight on the glass at the gun: the tracers show where it hits. Both kinds of HUD the game has; it sets all of this anew every frame once he is back in the pilot's seat.</summary>
        [HarmonyPatch(typeof(HUDTurretCrosshair), nameof(HUDTurretCrosshair.Refresh)), HarmonyPostfix]
        private static void Sight(HUDTurretCrosshair __instance) { if (GunSeat.Mine(__instance.turret)) __instance.crosshair.enabled = __instance.circle.enabled = __instance.readinessCircle.enabled = false; }
        [HarmonyPatch(typeof(PhysicalHUDTurretCrosshair), nameof(PhysicalHUDTurretCrosshair.Refresh)), HarmonyPostfix]
        private static void Sight(PhysicalHUDTurretCrosshair __instance) { if (GunSeat.Mine(__instance.turret)) __instance.crosshairRenderer.enabled = __instance.circleRenderer.enabled = __instance.readinessCircleRenderer.enabled = false; }
        [HarmonyPatch(typeof(HUDTurretState), nameof(HUDTurretState.UpdateWeaponDisplay)), HarmonyPostfix]
        private static void Middle(HUDTurretState __instance, Aircraft aircraft) { if (GunSeat.In(aircraft) && __instance.targetDesignator != null) __instance.targetDesignator.color = Color.clear; }
        /// <summary>The diamond in the middle of the view. Seen through, but not Color.clear: the display's shader (HUDQuadAdditive) takes black for "no colour set" and draws it in full green.</summary>
        [HarmonyPatch(typeof(PhysicalHUDTurretState), nameof(PhysicalHUDTurretState.UpdateWeaponDisplay)), HarmonyPostfix]
        private static void Middle(PhysicalHUDTurretState __instance, Aircraft aircraft) { if (GunSeat.In(aircraft) && __instance.targetDesignator != null) __instance.targetDesignator.SetColor(new Color(0f, 1f, 0f, 0f)); }

        /// <summary>The mouse aims the gun, so its stick stays in the middle.</summary>
        [HarmonyPatch(typeof(FlightHud), nameof(FlightHud.SetVirtualJoystick)), HarmonyPrefix]
        private static void Stick(ref Vector3 joystickPos) { if (GunSeat.On) joystickPos = Vector3.zero; }

        [HarmonyPatch(typeof(WeaponManager), nameof(WeaponManager.Fire)), HarmonyPrefix]
        private static bool Trigger(WeaponManager __instance) => GunSeat.Fire(__instance);

        /// <summary>The flight assist key, tapped. This helicopter has no flight assist, as the one it is made from: there the key does nothing, and Aircraft.flightAssist says nothing. At the gun it switches the flying from there off and on.</summary>
        [HarmonyPatch(typeof(Aircraft), nameof(Aircraft.TogglePitchLimiter)), HarmonyPostfix]
        private static void Assist(Aircraft __instance) { if (GunSeat.In(__instance)) Safe(() => SeatFlight.Switch(__instance)); }

        /// <summary>He sits in an open window: no muffling as behind the canopy.</summary>
        [HarmonyPatch(typeof(Aircraft), nameof(Aircraft.UpdateCanopyAudioFilter)), HarmonyPrefix]
        private static bool Open(Aircraft __instance) { if (!GunSeat.In(__instance)) return true; AudioMixerVolume.SetEffectsAudioFilterStrength(22000f, 1f); return false; }
    }
}
