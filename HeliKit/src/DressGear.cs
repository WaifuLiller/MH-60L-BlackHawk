using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// Wheels that are always down. The game's gear stays the working part (springs, tyres, brakes, breaking off), only its place and numbers change and it never folds. The aircraft's own gear
    /// lever keeps moving, because the sight, the lights and the flight help ask for it.
    /// </summary>
    internal static partial class Dress
    {
        internal sealed class WheelNumbers
        {
            internal string Mark;                       // the wheel's centre when parked
            internal string[] Turns = new string[0];    // pieces that spin with the wheel
            internal string[] Rides = new string[0];    // pieces that go up and down (and steer) with it
            internal string Arm;                        // a piece that swings about its pivot to follow the wheel
            internal float Radius, Travel, Loaded;      // m; Loaded: how far the weight presses it in when parked
            /// <summary>A leg that hangs further down in the air than its spring alone would let it (0: a plain spring). Up to Loaded it is soft, there it bears what the firm spring bears pressed in by this much (m), and from there on it is that spring.</summary>
            internal float Firm;
            internal string Sleeve; internal float SleeveRoom;      // the cylinder on the leg: it stays up where the leg is hung, the leg slides out at its lower end; pressed in by more than this (m) it goes up with it
            internal Vector3? LegTop;                   // where the sliding leg (Rides) is hung up: it leans to its wheel, which swings on the arm
            internal float Breaks;                      // m of travel at which it collapses
            internal float Spring, Damper;              // N/m, N s/m
            internal float Mass;                        // what is lost with it
            internal bool Brakes, Castors;
            /// <summary>Castors, and the pedals do not steer it: the piece that swivels with the wheel, and how far the wheel trails behind its pivot (m). Needs Arm.</summary>
            internal string Fork; internal float Trail;
            internal float Lock, SteerSpeed, Align;     // degrees either way; degrees/s towards the pedals; how fast it swings into the direction of travel
        }

        /// <summary>Left, right, steered: matched to the base's gear by side.</summary>
        internal static readonly List<WheelNumbers> Wheels = new List<WheelNumbers>();
        /// <summary>For a mod with its own ground contact, such as skids: called instead of the wheels, with the base's gear still in place.</summary>
        internal static Action<Aircraft, LandingGear[]> OwnGear;
        /// <summary>The gear lever moves by itself with height, for the player's own aircraft: up above the first (m), down below the second when slow. 0: only by hand.</summary>
        internal static float LeverUp = 8f, LeverDown = 5f, LeverSlow = 15f;

        private static readonly Dictionary<string, Transform> riders = new Dictionary<string, Transform>();
        private static readonly List<(Transform arm, Transform wheel)> arms = new List<(Transform, Transform)>();

        private static readonly List<(Transform hub, Transform swing, Transform leg, Transform sleeve, float room, Vector3 top)> legs = new List<(Transform, Transform, Transform, Transform, float, Vector3)>();

        private static void Gear(Aircraft craft, AeroPart[] all)
        {
            legs.Clear();
            LandingGear[] gears = craft.GetComponentsInChildren<LandingGear>(true);
            if (OwnGear != null) { OwnGear(craft, gears); return; }
            var free = gears.ToList();
            foreach (WheelNumbers w in Wheels)
            {
                Model.Mark at = Mark(w.Mark) ?? throw new Exception("no place for " + w.Mark);
                // The side is read off the wheel part it is bolted to: the right one of the base's is a mirrored left one.
                LandingGear g = free.FirstOrDefault(f => f.steering == w.Castors && (w.Castors || Mathf.Sign(f.attachedPart.transform.position.x) == Mathf.Sign(at.At.x)));
                if (g == null) throw new Exception("the base aircraft has no gear left for " + w.Mark);
                free.Remove(g); SetWheel(craft, g, w, at);
            }
            foreach (LandingGear g in free) UnityEngine.Object.DestroyImmediate(g.gearHinge.gameObject);
        }

        private static void SetWheel(Aircraft craft, LandingGear g, WheelNumbers w, Model.Mark at)
        {
            AeroPart part = Host(at.Part); Transform gear = g.transform, old = g.gearHinge; Transform wheel = g.wheels[0], hub = g.unsprung.transform, stop = g.bumpStop.transform;
            Transform was = old; while (was.parent != null && was.parent.GetComponent<AeroPart>() == null) was = was.parent;

            // The leg's folding animation goes: it would keep pulling at the wheel.
            foreach (string n in new[] { "RigBuilder", "Animator" }) foreach (Component c in g.GetComponents<Component>()) if (c != null && c.GetType().Name == n) UnityEngine.Object.DestroyImmediate(c);      // in this order: one needs the other
            foreach (Transform c in gear.Cast<Transform>().ToArray()) if (c != hub && c != stop) UnityEngine.Object.DestroyImmediate(c.gameObject);

            // A plain upright chain, all with the aircraft's own axes: hinge (what comes off when it breaks), gear, stop, hub, wheel.
            float full = w.Travel - w.Loaded;           // what is left of the travel when parked
            Vector3 centre = World(at.At), top = centre + Vector3.up * (full - w.Radius);      // the ray to the ground starts here and is Travel long
            var hinge = new GameObject(Heli.Key + " " + w.Mark + " hinge").transform;
            Set(hinge, part.transform, centre); Set(gear, hinge, centre); Set(stop, gear, top); Set(hub, gear, centre); Set(wheel, hub, centre);
            foreach (Transform c in hub.Cast<Transform>().ToArray()) if (c != wheel) UnityEngine.Object.DestroyImmediate(c.gameObject);
            if (was != gear && was != hinge) UnityEngine.Object.DestroyImmediate(was.gameObject);

            g.attachedPart = part; g.gearHinge = hinge; g.hingeBaseAngles = Vector3.zero; g.hingeFoldMotion = Vector3.zero; g.castPoint = stop; g.axle = hub; g.strutRotationTransform = hub; g.strutRotation = 0f;
            g.foldDegrees = 1f; g.foldSpeed = 1f; g.movingParts = new GearPart[0]; g.gearDoors = new List<LandingGear.GearDoor>(); g.joints = new LandingGear.IKJoint[0];
            g.wheelRadius = w.Radius; g.suspensionTravel = w.Travel; g.maxCompression = w.Breaks; g.springRate = w.Spring; g.dampingRate = w.Damper; g.mass = w.Mass;
            g.extendedDrag = part.dragArea;            // the part's own figure already has the leg in it
            g.braked = w.Brakes; g.steering = w.Castors; g.steeringLock = -w.Lock; g.steeringSpeed = w.SteerSpeed; g.aligningStrength = w.Align;
            if (g.gearCollider is BoxCollider box) { box.center = Vector3.zero; box.size = new Vector3(0.25f, 2f * w.Radius, 2f * w.Radius); box.enabled = false; }

            Transform swing = hub;
            if (w.LegTop != null)
            {
                // The game moves the hub straight up and down; the wheel goes round the arm's pivot, and the leg leans after it (HeliBody.LateUpdate).
                swing = new GameObject(Heli.Key + " " + w.Mark + " swing").transform; Set(swing, hub, centre); wheel.SetParent(swing, true);
                var leg = new GameObject(Heli.Key + " " + w.Mark + " leg").transform; Set(leg, hub, centre); Transform sleeve = null; if (w.Sleeve != null) { sleeve = new GameObject(Heli.Key + " " + w.Mark + " sleeve").transform; Set(sleeve, hub, centre); riders[w.Sleeve] = sleeve; }
                legs.Add((hub, swing, leg, sleeve, w.SleeveRoom, World(w.LegTop.Value)));
                foreach (string n in w.Rides) riders[n] = leg;
            }
            else foreach (string n in w.Rides) riders[n] = hub;
            foreach (string n in w.Turns) riders[n] = wheel;
            if (string.IsNullOrEmpty(w.Arm)) return;
            Model.Piece piece = Model.Pieces.FirstOrDefault(p => Plain(p.Name) == w.Arm); if (piece == null) return;
            var arm = new GameObject(Heli.Key + " " + w.Arm + " pivot").transform; Set(arm, part.transform, World(piece.At));
            riders[w.Arm] = arm; arms.Add((arm, swing));
            if (string.IsNullOrEmpty(w.Fork) || !Model.Pieces.Any(p => Plain(p.Name) == w.Fork)) return;
            // The fork hangs on the arm, the wheel in the fork; the game's hub goes on holding the axle's line for the tyre.
            var fork = new GameObject(Heli.Key + " " + w.Fork + " swivel").transform; Set(fork, arm, centre + Vector3.forward * w.Trail); wheel.SetParent(fork, true); riders[w.Fork] = fork;
            g.steeringLock = 180f; g.steeringSpeed = g.aligningStrength = 0f; Castor c0 = gear.gameObject.AddComponent<Castor>(); c0.Gear = g; c0.Fork = fork; c0.Wheel = wheel; c0.Hinge = hinge; c0.Trail = w.Trail;
        }

        private static void Set(Transform t, Transform parent, Vector3 at)
        {
            t.SetParent(parent, false); t.localScale = Vector3.one; t.SetPositionAndRotation(at, Quaternion.identity);
        }
    }

    internal static class GearPatch
    {
        /// <summary>The lever moved: the game would fold the legs and, with the gear up, switch the springs off.</summary>
        [HarmonyPatch(typeof(LandingGear), "LandingGear_OnSetGear"), HarmonyPrefix]
        private static bool StayDown(LandingGear __instance)
        {
            if (!Heli.Is(__instance.aircraft)) return true;
            __instance.foldAmount = 0f; __instance.enabled = true;      // the part's drag stays as it is: a door gun may have added its own
            return false;
        }

        /// <summary>The game turns the steered wheel with the pedals in the air too. A real one is locked straight back before take-off: off the ground ours goes straight and stays so. One that swivels freely (Castor) never hears of the pedals.
        /// It reads no pedals for that moment, and they are put back right after. Not by changing the game's code: the F-4 Phantom mod rewrites the same line, and ours was then not found.
        /// Parked (Castor.Parked), it reads the main wheels' brake as pulled, the same way. One pair for both: Harmony keeps one __state for all patches of a class on one method, and a second pair's "nothing to do" once went into the pedals of every aircraft (1.8.11). NaN: left alone.</summary>
        [HarmonyPatch(typeof(LandingGear), "FixedUpdate"), HarmonyPrefix]
        private static void Straight(LandingGear __instance, ref ControlInputs ___controlInputs, out Vector3 __state)
        {
            __state = new Vector3(float.NaN, float.NaN, 0f); if (___controlInputs == null || !Heli.Is(__instance.aircraft)) return;
            if (__instance.braked && Castor.Of(__instance.aircraft) is Castor tail)
            {
                if (tail.Parked && !tail.Pushed) { __state.y = ___controlInputs.brake; ___controlInputs.brake = 1f; }
                else if (tail.Pushed && !(___controlInputs.brake > 0.02f)) { __state.z = 1f; __instance.braked = false; }      // pushed in: the brake the game sets by itself stays off as well; the player's own brake key still works
            }
            if (!__instance.steering) return;
            if (__instance.TryGetComponent(out Castor c)) c.Step(Time.fixedDeltaTime, Foot(__instance.aircraft, ___controlInputs), ___controlInputs.throttle); else if (__instance.compressionDistance > 0f) return;
            __state.x = ___controlInputs.yaw; ___controlInputs.yaw = 0f;
        }
        /// <summary>What the player's own feet do. The pedals the helicopter gets also have the fly-by-wire's hand in them, which answers every swing of a ship's deck.</summary>
        private static float Foot(Aircraft a, ControlInputs i) => a.pilots != null && a.pilots.Length > 0 && a.pilots[0] != null && a.pilots[0].currentState is PilotPlayerState s ? Mathf.Clamp(s.yawInput, -1f, 1f) : i.yaw;
        [HarmonyPatch(typeof(LandingGear), "FixedUpdate"), HarmonyFinalizer]
        private static void Back(LandingGear __instance, ref ControlInputs ___controlInputs, Vector3 __state)
        {
            if (__state.z == 1f) __instance.braked = true;
            if (!float.IsNaN(__state.x)) ___controlInputs.yaw = __state.x; if (!float.IsNaN(__state.y)) ___controlInputs.brake = __state.y;
        }
        /// <summary>The brake's sign beside the wheels on the glass: as it really is.</summary>
        [HarmonyPatch(typeof(GearIndicator), "Refresh"), HarmonyPostfix]
        private static void Sign(GearIndicator __instance)
        {
            Aircraft a = __instance.aircraft; if (!Heli.Is(a) || a.gearState != LandingGear.GearState.LockedExtended || !(Castor.Of(a) is Castor c)) return;
            bool own = a.speed < 1f && __instance.inputs.throttle < 0.1f; __instance.brakeIcon.enabled = __instance.inputs.brake > 0.02f || !c.Pushed && (c.Parked || own);
        }

        /// <summary>The game's spring is a straight line. For a leg that hangs low it is set each time to what the leg bears where it is: soft until it stands, then firm.</summary>
        [HarmonyPatch(typeof(LandingGear), "FixedUpdate"), HarmonyPrefix]
        private static void Soft(LandingGear __instance, ref float ___springRate)
        {
            if (!Heli.Is(__instance.aircraft)) return; Dress.WheelNumbers w = Leg(__instance); if (w != null) ___springRate = Rate(w, __instance.compressionDistance);
        }
        /// <summary>The tyre's noise is the load divided by that number: as loud as with the firm spring.</summary>
        [HarmonyPatch(typeof(LandingGear), "FixedUpdate"), HarmonyPostfix]
        private static void Noise(LandingGear __instance, float ___springRate, AudioSource ___tireNoiseSound)
        {
            if (!(__instance.compressionDistance > 0f) || ___tireNoiseSound == null || !Heli.Is(__instance.aircraft)) return; Dress.WheelNumbers w = Leg(__instance); if (w != null) ___tireNoiseSound.volume *= ___springRate / w.Spring;
        }
        private static Dress.WheelNumbers Leg(LandingGear g) { foreach (Dress.WheelNumbers w in Dress.Wheels) if (w.Firm > 0f && w.Castors == g.steering) return w; return null; }
        internal static float Rate(Dress.WheelNumbers w, float pressed) => pressed <= w.Loaded ? w.Spring * w.Firm / w.Loaded : w.Spring * (w.Firm + pressed - w.Loaded) / pressed;

        /// <summary>The player's gear key does nothing in ours: the wheels are fixed and the lever, which only the sights follow, moves by itself. With that switched off (LeverUp 0) the key is the only hand on it and stays.</summary>
        [HarmonyPatch(typeof(PilotPlayerState), "PlayerControls"), HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> NoKey(IEnumerable<CodeInstruction> code)
        {
            bool gear = false; int found = 0;
            foreach (CodeInstruction c in code)
            {
                yield return c; if (c.opcode == OpCodes.Ldstr) { gear = (string)c.operand == "Gear"; continue; }
                if (gear && c.operand is MethodInfo m && m.Name == "GetButtonDown") { found++; yield return new CodeInstruction(OpCodes.Ldarg_0); yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(GearPatch), nameof(Counts))); }
                gear = false;
            }
            if (found != 1) Heli.Log.LogWarning($"{Heli.Key}: the game reads its gear key in {found} places, expected one.");
        }
        private static bool Counts(bool pressed, PilotPlayerState s) => pressed && !ByItself(s.pilot.aircraft);
        private static bool ByItself(Aircraft a) => Dress.LeverUp > 0f && Heli.Is(a);

        /// <summary>The same for the gear entry of the game's radial menu, which moves the lever without the key: up there it would take the sights away.</summary>
        [HarmonyPatch(typeof(RadialMenuAction), nameof(RadialMenuAction.TriggerAction)), HarmonyPrefix]
        private static bool NoEntry(RadialMenuAction __instance, Aircraft aircraft) => __instance.actionType != RadialMenuAction.ActionType.Gear || !ByItself(aircraft);
    }
}
