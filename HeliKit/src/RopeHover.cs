using System;
using HarmonyLib;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// The hover for the ropes, for the player's own helicopter only: brakes, holds a spot that the stick moves, and hands back gently. It takes the place of the game's auto hover, which only slows down,
    /// at the very point where that would work the controls; so the game's switch, light and lever reading go on as for its own.
    /// </summary>
    internal sealed class RopeHover
    {
        internal static RopeHover Now { get; private set; }

        internal readonly Aircraft Craft; internal bool Men;      // somebody hangs on a rope
        private readonly HeloControlsFilter filter; private HoverHold hold; private float leaving = -1f, waited, still, weak, since; private Vector3 below; private bool warned, pushed;
        private RopeHover(Aircraft craft, HeloControlsFilter filter) { Craft = craft; this.filter = filter; }

        internal bool Leaving => leaving >= 0f;
        /// <summary>Slow and level for long enough to throw the ropes.</summary>
        internal bool Ready => hold != null && !Leaving && still > 0.4f;
        internal float Since => since;

        internal static bool For(Aircraft craft) => Now != null && craft != null && ReferenceEquals(Now.Craft, craft);

        /// <summary>Why it cannot start here, or null.</summary>
        internal static string Against(Aircraft craft)
        {
            if (craft.radarAlt > RopeStore.HoverBelow) return $"Too high for the ropes: below {RopeStore.HoverBelow:0} m";
            if (Flat(craft.rb.linearVelocity - Below(craft)).magnitude > RopeStore.HoverSlower) return "Too fast for the ropes: slow down";
            return null;
        }

        internal static bool Start(Aircraft craft)
        {
            if (!HoverSettings.On || !HoverSettings.Works || craft == null || craft.disabled || craft.radarAlt < 1f || !(craft.GetControlsFilter() is HeloControlsFilter f) || !f.HasAutoHover()) return false;
            if (For(craft)) { if (Now.Leaving) { Now.leaving = -1f; Now.hold = null; Centre(); } return true; }
            Now = new RopeHover(craft, f); Centre(); f.SetAutoHover(true); if (f.IsAutoHoverEnabled()) return true;
            Now = null; return false;
        }

        /// <summary>Hands back over a second or so, also with the stick held, as he may be flying off. Only at full stick, as every key gives, it first waits a little to be let go; and as long as it takes after he pushed his way out, when it would roll over.</summary>
        internal void Leave() { if (Leaving) return; leaving = waited = 0f; pushed = false; if (hold != null) { hold.Going = true; Match(hold.Lever); } }

        /// <summary>At once.</summary>
        internal void Stop()
        {
            if (Now != this) return;
            Now = null; if (hold != null && Craft != null && leaving <= 0f) Match(hold.Lever); if (Craft != null && filter != null && filter.IsAutoHoverEnabled()) filter.SetAutoHover(false);
        }

        /// <summary>In place of the game's own hover: takes what the hands give and leaves what the fly-by-wire shall get.</summary>
        internal void Fly(ControlInputs inputs)
        {
            float dt = Time.fixedDeltaTime; since += dt; PilotPlayerState pilot = Player(Craft);
            if (Craft.disabled || Craft.rb == null || pilot == null) { Stop(); return; }
            if (Craft.radarAlt < 1f) { Say("Rope hover off"); Stop(); return; }
            if (!Leaving && TailGone(Craft)) { Say("Tail rotor lost: rope hover off"); Leave(); }
            below = Vector3.MoveTowards(below, Below(Craft), 4f * dt); if (hold == null) below = Below(Craft);
            Transform t = Craft.transform; Vector3 v = Craft.rb.linearVelocity - below;
            var air = new HoverHold.Air { Speed = v, Turning = t.InverseTransformDirection(Craft.rb.angularVelocity), Right = t.right, Up = t.up, Ahead = t.forward, Rates = filter.heloFlyByWire.maxAngularVel, Height = Craft.radarAlt };
            if (hold == null) { hold = new HoverHold(air, Mathf.Clamp01(Hand(pilot) + rest)); rest = 0f; }

            // The lever from where the game keeps it: with the map open or blacked out it does not read it, and the input is still what we gave. The stick then stays as it was left, too.
            var hands = new HoverHold.Hands { Pitch = inputs.pitch, Roll = inputs.roll, Yaw = inputs.yaw, Lever = Hand(pilot) };
            if (PlayerSettings.virtualJoystickEnabled) { if (DynamicMap.mapMaximized || RadialMenuMain.IsInUse()) hands.Pitch = hands.Roll = hands.Yaw = 0f; else if (CameraStateManager.cameraMode != CameraMode.cockpit) Centre(); }      // from outside the mouse cannot bring its stick back
            hold.Pull = RopeTeam.Pull(Craft); hold.Carried = Craft.GetMass() + RopeTeam.Off(Craft); HoverHold.Hands o = hold.Step(air, hands, Men, dt);

            still = hold.Steady && Mathf.Abs(v.y) < 0.7f ? still + dt : 0f;
            // Out of power it still comes down level, which is the best there is.
            weak = o.Lever > 0.97f && v.y < -1f ? weak + dt : 0f; if (weak > 0.7f) { weak = -8f; Say("Not enough power to hover"); }
            if (!Leaving && hold.Forced > HoverSettings.Break) { Say("Rope hover off"); Leave(); pushed = true; }
            else if (!Leaving && hold.Forced > HoverSettings.Break * 0.5f) { if (!warned) Say("Keep pushing to leave the rope hover"); warned = true; } else warned = false;

            float mine = 1f;
            if (Leaving)
            {
                waited += dt; if (leaving > 0f || new Vector2(hands.Roll, hands.Pitch).magnitude < 0.85f || waited > 4f && !pushed) leaving += dt;
                if (Mathf.Abs(Hand(pilot) - was) < 0.005f) Match(hold.Lever);      // to the very end, unless he takes the lever himself: levelling out of the flare it needs more than at first
                mine = 1f - Mathf.SmoothStep(0f, 1f, leaving / HoverSettings.Let);
            }
            inputs.pitch = Mathf.Lerp(hands.Pitch, o.Pitch, mine); inputs.roll = Mathf.Lerp(hands.Roll, o.Roll, mine); inputs.yaw = Mathf.Lerp(hands.Yaw, o.Yaw, mine); inputs.throttle = Mathf.Lerp(Mathf.Clamp01(Hand(pilot) + rest), o.Lever, mine);
            if (hold.Level != Vector3.zero) Craft.rb.AddForce(hold.Level * (Craft.GetMass() * mine));
            if (mine <= 0f) Stop();
        }

        // The game keeps the lever as a number that keys and axes move. For keys that number is set to what the rotor gets, and the helicopter neither drops nor leaps on being handed back.
        // A real lever cannot be put elsewhere, and its first twitch would throw the rotor to where it stands: there the missing part is added, and goes by half of every move of the lever.
        private static float rest, was; private static bool real, used;
        private void Match(float lever) { Give(Craft, lever); hold.Regrip(); }
        /// <summary>Hands the lever back at this place.</summary>
        internal static void Give(Aircraft craft, float lever)
        {
            PilotPlayerState s = Player(craft); if (s == null) return;
            if (real) { was = Hand(s); rest = lever - was; used = false; } else { rest = 0f; Put(s, lever); was = Hand(s); }
        }
        /// <summary>The lever as the rotor has it now; what was missing in his own is taken over with it.</summary>
        internal static float Take(PilotPlayerState s) { float x = Mathf.Clamp01(Hand(s) + rest); rest = 0f; return x; }

        /// <summary>In every physics step of the player's own one that is not in our hover.</summary>
        internal static void Rest(Aircraft craft, ControlInputs inputs)
        {
            if (!Heli.Is(craft) || !GameManager.IsLocalAircraft(craft)) return; PilotPlayerState s = Player(craft); if (s == null) return;
            Watch(s); if (rest == 0f) return; if (craft.radarAlt < 0.5f || craft.disabled || craft.IsAutoHoverEnabled()) { rest = 0f; return; }
            float hand = Hand(s), moved = Mathf.Abs(hand - was); if (moved > 0.005f) { was = hand; used = true; rest = Mathf.MoveTowards(rest, 0f, moved * 0.5f); }
            if (used && (hand > 0.98f && rest < 0f || hand < 0.02f && rest > 0f)) rest = Mathf.MoveTowards(rest, 0f, 0.4f * Time.fixedDeltaTime);      // pushed to its end he wants all of it
            inputs.throttle = Mathf.Clamp01(hand + rest);
        }

        /// <summary>Keys give all or nothing; anything between comes from a lever.</summary>
        private static void Watch(PilotPlayerState s) { if (real || s.player == null) return; float raw = Mathf.Abs(s.player.GetAxisRaw("Throttle")); real = !PlayerSettings.throttleUseRelative && raw > 0.02f && raw < 0.98f; }

        /// <summary>The mod is being reloaded: without our patches the game's own hover would go on in our place, and the missing part of the lever would be gone.</summary>
        internal static void Abandon()
        {
            HoverSettings.On = false; Aircraft craft = Now?.Craft; Now?.Stop();
            if (rest != 0f && (craft != null || GameManager.GetLocalAircraft(out craft)) && Player(craft) is PilotPlayerState s) Put(s, Mathf.Clamp01(Hand(s) + rest)); rest = 0f;
        }

        internal static PilotPlayerState Player(Aircraft craft) { foreach (Pilot p in craft.pilots) if (p != null && p.currentState is PilotPlayerState s) return s; return null; }
        internal static float Hand(PilotPlayerState s) { float x = PlayerSettings.throttleUseNegative ? 0.5f * (s.simulatedThrottle + 1f) : s.simulatedThrottle; return Mathf.Clamp01(s.collective && PlayerSettings.invertCollective ? 1f - x : x); }
        private static void Put(PilotPlayerState s, float lever) { float x = s.collective && PlayerSettings.invertCollective ? 1f - lever : lever; s.simulatedThrottle = PlayerSettings.throttleUseNegative ? 2f * x - 1f : x; }
        /// <summary>The mouse's stick stays where it was left, in the flare for example.</summary>
        internal static void Centre() { if (PlayerSettings.virtualJoystickEnabled && SceneSingleton<FlightHud>.i != null) SceneSingleton<FlightHud>.i.SetVirtualJoystick(Vector3.zero); }

        /// <summary>How fast the ground is: a ship's deck moves.</summary>
        internal static Vector3 Below(Aircraft craft) { RaycastHit h = craft.hit; return h.collider != null && h.rigidbody != null && !h.rigidbody.isKinematic ? h.rigidbody.GetPointVelocity(h.point) : Vector3.zero; }
        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        private static Aircraft fanOf; private static DuctedFan fan;
        /// <summary>Nothing holds the nose any more: no hover can be kept.</summary>
        internal static bool TailGone(Aircraft a)
        {
            if (!ReferenceEquals(fanOf, a)) { fanOf = a; fan = null; if (a != null && a.TryGetComponent(out HeliBody b)) foreach (AeroPart p in b.Parts) if (p != null && fan == null) fan = p.GetComponentInChildren<DuctedFan>(true); }
            return !ReferenceEquals(fan, null) && (fan == null || fan.inoperable || fan.GetComponentInParent<UnitPart>() is UnitPart on && on.IsDetached());
        }
        internal static void Say(string text) { if (SceneSingleton<AircraftActionsReport>.i != null) SceneSingleton<AircraftActionsReport>.i.ReportText(text, 3f); }
    }

    /// <summary>Pass this class to Harmony.PatchAll.</summary>
    internal static class HoverPatch
    {
        [HarmonyPatch(typeof(ControlsFilter.AutoHover), nameof(ControlsFilter.AutoHover.Hover)), HarmonyPrefix]
        private static bool InPlace(ControlsFilter.AutoHover __instance, ControlInputs inputs, Aircraft aircraft)
        {
            if (SeatFlight.Flies(aircraft)) { try { SeatFlight.Fly(inputs, aircraft.GetControlsFilter() as HeloControlsFilter); } catch (Exception ex) { Heli.Log.LogError($"{Heli.Key}: gunner's seat: {ex}"); SeatFlight.Stop(); } return false; }
            if (!RopeHover.For(aircraft)) { RopeHover.Rest(aircraft, inputs); return true; }
            if (!__instance.Active) { RopeHover.Now.Stop(); return true; }      // switched off by someone else
            try { RopeHover.Now.Fly(inputs); } catch (Exception ex) { Heli.Log.LogError($"{Heli.Key}: rope hover: {ex}"); RopeHover.Now?.Stop(); }
            return false;
        }

        /// <summary>The game's own hover key: switches ours off, pressed twice at once, and with the ropes out it switches ours on instead of the game's. At a gun, where the game's does nothing, whoever flies meanwhile stops and hovers; with that one switched off it is the game's hover again.</summary>
        [HarmonyPatch(typeof(ControlsFilter), nameof(ControlsFilter.ToggleAutoHover)), HarmonyPrefix]
        private static bool Key(ControlsFilter __instance)
        {
            Aircraft craft = __instance.aircraft; if (craft == null || !Heli.Is(craft) || !GameManager.IsLocalAircraft(craft)) return true;
            if (RopeHover.For(craft)) { if (RopeHover.Now.Leaving) RopeHover.Now.Stop(); else RopeHover.Now.Leave(); RopeHover.Say("Rope hover off"); return false; }
            if (__instance.IsAutoHoverEnabled() || !craft.TryGetComponent(out HeliBody body) || !(body.Roped is IRopes r) || !(r.Out(1) || r.Out(-1)) || RopeHover.Against(craft) != null || !RopeHover.Start(craft)) { if (!SeatFlight.Halt(craft)) return true; RopeHover.Say("Stopping to hover"); return false; }
            RopeHover.Say("Rope hover on"); return false;
        }
    }
}
