using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// Main rotor and engines: the base aircraft's RotorShaft and SwashRotors with our geometry and numbers. Any number of blades (2-6), either direction.
    /// Places come from the markers rotor_hub and blade_hinge_1..n (z outward), shapes from the pieces blade_seg1..k, modelled for the direction the mod sets.
    /// The mod fills in the numbers before Registry.Register. Those marked "live" also reach aircraft already flying after Retune().
    /// </summary>
    internal static class Rotor
    {
        // Geometry
        internal static int Blades = 4;
        internal static bool Anticlockwise;                 // seen from above
        internal static float Length, HingeOffset;          // m from the hinge to the tip; HingeOffset only counts when the model has no hinge markers
        internal static float BladeMass, Rpm;
        // The blade section, as the game counts it: summed over 3 places along each blade. There is no chord: Lift is per degree and (m/s)2, already with the blade's area in it.
        internal static float Lift, Stall, DragBase, DragExponent, Washout;      // live
        internal static bool Slips = true; internal static float Ease; internal const float Follow = 0.0025f;                                        // the real drift to one side; live
        internal static float Cyclic, Collective, CollectiveMin;                  // degrees at full stick, at full lever; live
        internal static float PhaseLag;                     // degrees the swashplate is turned so that a push on the stick only pitches; its sign follows the direction of turning; live
        internal static float StickRate;                    // full throws per second; live
        internal static float SpringUp, SpringDown, FlapDamp;                     // live
        internal static float Power, TorqueLimit, Friction; // W at nominal speed (the governor gives up to 1.1 of it), Nm; live
        internal static float VortexSpeed, VortexStrength;  // sink rate where the vortex ring starts, m/s it then takes; live
        internal static float DragRise, DragRiseFrom = 0.22f; // in fast flight the blade going back runs out of air: how steeply the blades' drag grows once flying speed over tip speed passes From. 0: never; live
        internal static float FastPower = 1f;               // share of Power the rotor gets from 80 kt on, all of it up to 40 kt: the gearbox's two limits; live
        internal static float LeverTime;                    // s the lever's push takes to reach the blades, on top of StickRate; 0: only that; live
        internal static float ClimbLoss;                    // wash added per m/s of climb, for what the hull costs in its own rotor's wind; live
        internal static float Shudder;                      // 1: the light shaking between about 10 and 25 kt, when the rotor leaves its own wash; live
        internal static bool DetachOnEject;                 // the base shatters its blades for its ejection seats
        internal static float SoundPitch;                   // 0: worked out from the base's, by blades passing per second
        internal static float HubDrag;                      // m2 as the game counts it, for hub and blades; 0 leaves the part's own
        // Engines
        internal static float EnginePower, FuelBurn;        // W and kg/s at full power, each; 0 keeps the base's
        // The low speed warning
        internal static float WarnRpm, GaugeRpm;            // sounds below the first; the gauge is all green at the second
        // Flight help and autopilot
        internal static float HoverThrottle;
        internal static Vector3? MaxRates, RateP, RateD;    // pitch, yaw, roll; null keeps the base's

        // Switches, for the mod's own config
        /// <summary>
        /// Downwash by momentum theory instead of the game's line, for our aircraft only; live. The game has the arguments of an InverseLerp swapped (RotorShaft.RotorPhysics): no downwash at all below
        /// 8.2 m/s, all of it at once from there to 12.3, then fading. So a hover needs little lever and power, and the helicopter sinks while speeding up, just where a real one gains lift.
        /// </summary>
        internal static bool TrueDownwash = true;
        internal static float DownwashFactor = 1.15f, DownwashTime = 0.4f;       // real wash is uneven and costs more than the ideal; s until it follows; live
        /// <summary>Blades can hit our own hull. Off: the game tests a line along each blade against everything, and with the real, thin gaps a flexing joint would cost a rotor.</summary>
        internal static bool HitsOwnHull = false;

        private static int version;
        /// <summary>After changing a live number: rotors already turning take it over at their next step.</summary>
        internal static void Retune() => version++;
        internal static int Version => version;
        internal static int Direction => Anticlockwise ? -1 : 1;

        internal static void Fit(Aircraft craft, AircraftDefinition basis, AircraftDefinition def, Encyclopedia e)
        {
            RotorShaft s = craft.GetComponentsInChildren<RotorShaft>(true).Single(); Transform hub = s.transform, spin = s.hubRotator;
            if (Length <= 0f || Rpm <= 0f || Blades < 2 || Blades > 6) throw new Exception("the rotor's numbers are not set");
            Model.Mark at = Dress.Mark("rotor_hub"); if (at == null) throw new Exception("no marker rotor_hub");
            float before = s.nominalRPM * s.rotors.Length;
            hub.SetPositionAndRotation(Dress.World(at.At), at.Turn); spin.localPosition = Vector3.zero; spin.localRotation = Quaternion.identity;

            Hinges(craft, s, spin); var pins = new List<Transform>(); Shapes(craft, s, pins); spin.localRotation = Quaternion.Euler(0f, RotorFold.Parked, 0f);      // the markers are for the blades straight ahead; the shaft starts from where the hub stands
            s.nominalRPM = Rpm; s.turnDirection = Anticlockwise ? RotorShaft.TurnDirection.anticlockwise : RotorShaft.TurnDirection.clockwise;
            s.bladeLength = Length; s.bladeMass = BladeMass; s.hubRadius = s.rotors[0].GetDistanceFromAxis();
            s.rotorHinges = new RotorShaft.RotorHinge[0]; RotorFold.Fit(craft, s, pins); s.detachOnEject = DetachOnEject; s.yawCollective = 0f;
            s.pitch = SoundPitch > 0f ? SoundPitch : s.pitch * Rpm * Blades / before;
            Numbers(s);
            if (HubDrag > 0f && s.unitPart is AeroPart p) p.dragArea = HubDrag;
            RotorTune tune = hub.gameObject.AddComponent<RotorTune>(); tune.Version = version; HeadLinks.Fit(craft, s);

            Engines(craft); Controls(craft); MirrorHull(craft, basis);
            float middle = s.hubRadius + Length;
            Heli.Log.LogInfo($"{Heli.Key}: rotor {2f * middle:0.00} m, {Blades} blades of {Length:0.00} m, hinges {s.hubRadius:0.000} m out, {Rpm:0} rpm {(Anticlockwise ? "anticlockwise" : "clockwise")}, tip {middle * Rpm * 0.10472f:0} m/s, shaft {Quaternion.Angle(hub.rotation, Quaternion.identity):0.0} deg off upright.");
        }

        private const float Seized = 25f;
        /// <summary>A gearbox that is broken drags the rotor to a stop in seconds; with the friction of a sound one it turned on for a minute.</summary>
        internal static void Seize(RotorShaft s) { if (s.condition <= 0f && !s.detached) s.shaftFriction = Friction * Seized; }

        /// <summary>What may change while it turns.</summary>
        internal static void Numbers(RotorShaft s)
        {
            s.liftNumber = Lift; s.stallAngle = Stall; s.dragBase = DragBase; s.dragExponent = DragExponent; s.washout = Washout;
            s.cyclicTravel = Cyclic; s.collectiveTravel = Collective; s.collectiveMin = CollectiveMin; s.phaseLag = PhaseLag; s.maxInputRate = StickRate;
            s.flapSpringUp = SpringUp; s.flapSpringDown = SpringDown; s.flapDamp = FlapDamp;
            s.nominalPower = Power; s.torqueLimit = TorqueLimit; s.VRSThreshold = VortexSpeed; s.VRSStrength = VortexStrength;
            if (!s.detached) s.shaftFriction = Friction * (s.condition <= 0f ? Seized : 1f);
            // Once awake the blades and the swashplate have their own copies.
            if (s.swashPlate != null) s.swashPlate.localEulerAngles = new Vector3(0f, PhaseLag, 0f);
            foreach (SwashRotor r in s.rotors)
            {
                r.cyclicTravel = Cyclic; r.collectiveTravel = Collective; r.washout = Washout;
                r.flapSpringUp = SpringUp; r.flapSpringDown = SpringDown; r.flapDamp = FlapDamp;
            }
        }

        /// <summary>
        /// A helicopter spawned before a hot reload wears the marks of the build before, which this build's patches do not know: it would fly on with our numbers but the game's own downwash.
        /// Its marks are swapped for ours, with what they held. Cheap when there is nothing to do; for the plugin's Update.
        /// </summary>
        internal static void AdoptAll()
        {
            if (UnitRegistry.allAircraft == null) return;
            foreach (Aircraft a in UnitRegistry.allAircraft)
            {
                if (!Heli.Is(a) || a.partLookup == null) continue;
                try { Adopt(a); }
                catch (Exception ex) { if (told.Add(a.GetInstanceID())) Heli.Log.LogError($"{Heli.Key}: could not take over a helicopter already flying: {ex}"); }
            }
        }

        private static readonly HashSet<int> told = new HashSet<int>();
        private static void Adopt(Aircraft a)
        {
            // Flown by the player the parts are no longer children of the aircraft.
            RotorShaft s = a.partLookup.Where(p => p != null).Select(p => p.GetComponentInChildren<RotorShaft>(true)).FirstOrDefault(r => r != null);
            if (s == null || s.TryGetComponent(out RotorTune _)) return;
            MonoBehaviour was = Foreign(s.gameObject, typeof(RotorTune)); if (was == null) return;
            var fan = (DuctedFan)Read(was, nameof(RotorTune.Fan)); var arm = (float)Read(was, nameof(RotorTune.Arm));
            RotorTune t = s.gameObject.AddComponent<RotorTune>(); t.Fan = fan; t.Arm = arm; t.Version = version - 1;      // takes our numbers at its next step
            UnityEngine.Object.Destroy(was);
            if (HubDrag > 0f && s.unitPart is AeroPart hub) hub.dragArea = HubDrag;
            foreach (HeloControlsFilter f in Everywhere<HeloControlsFilter>(a)) { if (HoverThrottle > 0f) f.autoHover.hoverBaseThrottle = HoverThrottle; f.tailRotor = null; }
            foreach (AutopilotHelo p in Everywhere<AutopilotHelo>(a)) if (HoverThrottle > 0f) p.hoverController.hoverThrottle = HoverThrottle;
            if (fan != null) t.Pedal = Mathf.Sign(fan.yawCoef) * Tail.Pedal;
            bool tail = Stabilator.Adopt(a); int guns = Tracers.Adopt(Everywhere<Gun>(a));
            Heli.Log.LogInfo($"{Heli.Key}: a helicopter already in the mission now flies with this build's rotor{(tail ? " and stabilator" : "")}, {guns} of its guns fire with this build's tracers. Ropes and soldiers need a new helicopter.");
        }

        /// <summary>Under the aircraft and under each of its parts: with full physics the game takes the parts out from under the aircraft (AeroPart.CreateRB).</summary>
        internal static IEnumerable<T> Everywhere<T>(Aircraft a) where T : Component => a.GetComponentsInChildren<T>(true).Concat(a.partLookup.Where(p => p != null).SelectMany(p => p.GetComponentsInChildren<T>(true))).Distinct();
        /// <summary>The same component as another build made it: same name, other assembly.</summary>
        internal static MonoBehaviour Foreign(GameObject g, Type ours) => g.GetComponents<MonoBehaviour>().Where(m => m != null && m.GetType() != ours && m.GetType().FullName == ours.FullName).OrderByDescending(m => m.enabled).FirstOrDefault();
        internal static object Read(MonoBehaviour m, string field) => AccessTools.Field(m.GetType(), field).GetValue(m);

        // --- blades

        private static void Hinges(Aircraft craft, RotorShaft s, Transform spin)
        {
            var list = s.rotors.ToList(); LODGroup lod = craft.GetComponentInChildren<LODGroup>(true);
            while (list.Count > Blades) { SwashRotor last = list[list.Count - 1]; list.RemoveAt(list.Count - 1); Forget(lod, last.hinge.GetComponentsInChildren<Renderer>(true)); UnityEngine.Object.DestroyImmediate(last.hinge.gameObject); }
            while (list.Count < Blades)
            {
                Transform t = UnityEngine.Object.Instantiate(list[0].hinge.gameObject, spin).transform; t.name = "hinge" + (list.Count + 1);
                SwashRotor r = t.GetComponentInChildren<SwashRotor>(true); r.name = "blade" + (list.Count + 1); list.Add(r);
            }
            s.rotors = list.ToArray();
            for (int i = 0; i < Blades; i++)
            {
                Transform h = list[i].hinge; Model.Mark m = Dress.Mark("blade_hinge_" + (i + 1));
                if (m != null) h.SetPositionAndRotation(Dress.World(m.At), m.Turn);
                // Without markers: evenly round the shaft, from the tail on in the direction of turning.
                else { Quaternion q = Quaternion.Euler(0f, 180f + Direction * i * 360f / Blades, 0f); h.localRotation = q; h.localPosition = q * new Vector3(0f, 0f, HingeOffset); }
                list[i].transform.localPosition = Vector3.zero; list[i].transform.localRotation = Quaternion.identity;
                list[i].stiffnessMultiplier = 1f;
            }
        }

        private static void Shapes(Aircraft craft, RotorShaft s, List<Transform> pins)
        {
            Model.Piece[] segs = Model.Pieces.Where(p => p.Kind == "blade" && p.Lod == 0 && !p.Name.EndsWith("_blur", StringComparison.Ordinal)).OrderBy(p => p.At.z).ToArray();
            if (segs.Length == 0) throw new Exception("the model has no blade pieces");
            var box = new Bounds(); bool any = false;
            foreach (Model.Piece p in segs) { var b = new Bounds(p.At + p.Mesh.bounds.center, p.Mesh.bounds.size); if (any) box.Encapsulate(b); else box = b; any = true; }
            LODGroup lod = craft.GetComponentInChildren<LODGroup>(true); Material smear = null; const string skin = "blades"; RotorBlur.Clear();
            try { smear = RotorBlur.Paint(s.rotors[0].segments[0].fastMaterial, skin); } catch (Exception e) { Heli.Log.LogWarning($"{Heli.Key}: {e.Message}"); } if (smear == null) Heli.Log.LogWarning($"{Heli.Key}: no blur for the main rotor, its blades stay sharp.");
            foreach (SwashRotor r in s.rotors)
            {
                Forget(lod, r.GetComponentsInChildren<Renderer>(true));
                SwashRotor.RotorSegment[] old = r.segments; var now = new SwashRotor.RotorSegment[segs.Length]; Transform on = r.transform; Vector3 from = Vector3.zero;
                if (RotorFold.On) { Cuff(r, lod, old[0].transform.gameObject.layer, old[0].meshRenderer.renderingLayerMask); from = RotorFold.PinOf(pins.Count); pins.Add(on = RotorFold.Pivot(r, from)); }
                // The base's objects carry the shapes on, each hanging from the one before: that is how the blade bends when it stands still and breaks off piece by piece.
                for (int i = 0; i < segs.Length; i++)
                {
                    Model.Piece p = segs[i], blur = Model.Find(p.Name + "_blur"); GameObject g;
                    if (i < old.Length) { g = old[i].transform.gameObject; now[i] = old[i]; }
                    else { g = new GameObject("segment" + (i + 1)) { layer = old[0].transform.gameObject.layer }; g.AddComponent<MeshFilter>(); g.AddComponent<MeshRenderer>().renderingLayerMask = old[0].meshRenderer.renderingLayerMask; now[i] = new SwashRotor.RotorSegment(); }
                    Transform t = g.transform; t.SetParent(on, false); t.localPosition = new Vector3(p.At.x - from.x, p.At.y, p.At.z - from.z); t.localRotation = Quaternion.identity; t.localScale = Vector3.one; on = t; from = new Vector3(0f, 0f, p.At.z);
                    Material[] paint = p.Materials.Select(m => Dress.Paint(m)).ToArray();
                    var f = g.GetComponent<MeshFilter>(); f.sharedMesh = p.Mesh; var draw = g.GetComponent<MeshRenderer>(); draw.sharedMaterials = paint;
                    now[i].transform = t; now[i].meshFilter = f; now[i].meshRenderer = draw; now[i].slowMesh = p.Mesh; now[i].slowMaterial = paint[0];
                    now[i].fastMesh = blur != null ? blur.Mesh : p.Mesh; now[i].fastMaterial = blur != null ? Dress.Paint(blur.Materials[0]) : paint[0];
                    Watch(lod, draw, 0, int.MaxValue); Mesh drawn = blur == null && smear != null ? RotorBlur.Shape(p, HingeOffset + p.At.z, skin) : null; if (drawn == null) continue;
                    now[i].fastMesh = drawn; now[i].fastMaterial = smear; var dark = new GameObject("shadow") { layer = g.layer }; dark.transform.SetParent(t, false); dark.AddComponent<MeshFilter>().sharedMesh = p.Mesh;
                    var d = dark.AddComponent<MeshRenderer>(); d.sharedMaterials = paint; d.renderingLayerMask = draw.renderingLayerMask; d.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly; Watch(lod, d, 0, int.MaxValue);
                }
                for (int i = old.Length - 1; i >= segs.Length; i--) UnityEngine.Object.DestroyImmediate(old[i].transform.gameObject);
                r.segments = now;
                if (r.tip != null && r.tip != r.transform) r.tip.localPosition = new Vector3(0f, 0f, Length);
                if (r.TryGetComponent(out BoxCollider c)) { c.center = box.center; c.size = box.size; }      // for bullets and blast; on the layer that nothing bumps into
            }
            float reach = box.max.z; if (Mathf.Abs(reach - Length) > 0.05f) Heli.Log.LogWarning($"{Heli.Key}: the blade's shape is {reach:0.00} m long, its number {Length:0.00} m.");
        }

        /// <summary>What stays on the head when the blade folds away from it; it flaps and pitches with the blade.</summary>
        private static void Cuff(SwashRotor r, LODGroup lod, int layer, uint mask)
        {
            foreach (Model.Piece p in Model.Pieces.Where(p => p.Kind == "cuff" && p.Lod == 0))
            {
                var g = new GameObject(p.Name) { layer = layer }; g.transform.SetParent(r.transform, false); g.transform.localPosition = p.At; g.AddComponent<MeshFilter>().sharedMesh = p.Mesh;
                var m = g.AddComponent<MeshRenderer>(); m.sharedMaterials = p.Materials.Select(x => Dress.Paint(x)).ToArray(); m.renderingLayerMask = mask; Watch(lod, m, 0, int.MaxValue);
            }
        }

        /// <summary>Takes renderers out of all detail levels.</summary>
        internal static void Forget(LODGroup g, Renderer[] gone)
        {
            if (g == null) return;
            LOD[] l = g.GetLODs(); for (int i = 0; i < l.Length; i++) l[i].renderers = l[i].renderers.Where(r => r != null && Array.IndexOf(gone, r) < 0).ToArray();
            g.SetLODs(l);
        }

        /// <summary>Shows a renderer in these detail levels, so that it goes with the rest of the aircraft when far away.</summary>
        internal static void Watch(LODGroup g, Renderer r, int first, int last)
        {
            if (g == null) return;
            LOD[] l = g.GetLODs(); for (int i = 0; i < l.Length; i++) if (i >= first && i <= last && !l[i].renderers.Contains(r)) l[i].renderers = l[i].renderers.Append(r).ToArray();
            g.SetLODs(l);
        }

        // --- engines, controls, hull

        private static void Engines(Aircraft craft)
        {
            foreach (TurbineEngine t in craft.GetComponentsInChildren<TurbineEngine>(true))
            {
                if (EnginePower > 0f && t.maxPower > 1f) t.maxPower = EnginePower;      // one that Dress took out of service stays out
                if (FuelBurn > 0f) t.maxFuelConsumption = FuelBurn;
            }
        }

        private static void Controls(Aircraft craft)
        {
            foreach (HeloControlsFilter f in craft.GetComponentsInChildren<HeloControlsFilter>(true))
            {
                if (HoverThrottle > 0f) f.autoHover.hoverBaseThrottle = HoverThrottle;
                if (MaxRates.HasValue) f.heloFlyByWire.maxAngularVel = MaxRates.Value;
                if (RateP.HasValue) f.heloFlyByWire.pFactor = RateP.Value;
                if (RateD.HasValue) f.heloFlyByWire.dFactor = RateD.Value;
            }
            foreach (AutopilotHelo a in craft.GetComponentsInChildren<AutopilotHelo>(true)) { a.compoundHelo = false; if (HoverThrottle > 0f) a.hoverController.hoverThrottle = HoverThrottle; }
        }

        /// <summary>The base's hull surfaces stand a few degrees askew to lean against its tail rotor in fast flight. Turning the other way, that has to be the other way round.</summary>
        private static void MirrorHull(Aircraft craft, AircraftDefinition basis)
        {
            Aircraft from = basis.unitPrefab.GetComponentInChildren<Aircraft>(true); RotorShaft was = from.GetComponentInChildren<RotorShaft>(true);
            if ((was.turnDirection == RotorShaft.TurnDirection.anticlockwise) == Anticlockwise) return;
            var stock = from.GetComponentsInChildren<AeroPart>(true).ToDictionary(p => p.transform == from.transform ? "" : p.name);
            foreach (AeroPart p in craft.GetComponentsInChildren<AeroPart>(true))
            {
                string name = p.transform == craft.transform ? "" : p.name;
                if (p.liftNormal == null || p.liftNormal == p.transform || !stock.TryGetValue(name, out AeroPart o) || o.liftNormal == null) continue;
                Vector3 right = o.liftNormal.right, ahead = o.liftNormal.forward; if (Mathf.Abs(right.y) < 0.7f || Vector3.Angle(p.liftNormal.right, right) > 1f || Vector3.Angle(p.liftNormal.forward, ahead) > 1f) continue;      // only those that push sideways, and not one the mod has set itself
                ahead.x = -ahead.x; Vector3 up = Vector3.Cross(ahead, new Vector3(-right.x, right.y, right.z)); p.liftNormal.rotation = Quaternion.LookRotation(ahead, up);
            }
        }
    }

    /// <summary>On our rotor head: tells it apart from everyone else's, also from those of another mod with this kit, and remembers which numbers it has.</summary>
    internal sealed class RotorTune : MonoBehaviour { public int Version; public DuctedFan Fan; public float Arm, Pedal; internal float Push, Rest; internal HeliBody Body; internal Vector3 Was; internal bool Known; internal void Free() { Push = Rest = 0f; Known = false; } }

    /// <summary>Pass this class to Harmony.PatchAll. Touches only rotors with our RotorTune.</summary>
    internal static class RotorPatch
    {
        /// <summary>The computer's pilot leaves a helicopter that has not moved for 30 s after spawning. Its clock waits for the blades; 2: past the moment in which it waits for the lift itself.</summary>
        [HarmonyPatch(typeof(AIHeloTakeoffState), nameof(AIHeloTakeoffState.FixedUpdateState)), HarmonyPrefix]
        private static void Patience(AIHeloTakeoffState __instance) { if (__instance.rotorShaft != null && __instance.rotorShaft.TryGetComponent(out RotorFold f) && f.Busy) __instance.spawnTime = Mathf.Min(__instance.spawnTime, 2f); }

        [HarmonyPatch(typeof(RotorShaft), nameof(RotorShaft.RotorStrike)), HarmonyPostfix]
        private static void Struck(RotorShaft __instance) { if (__instance.TryGetComponent(out RotorTune _)) Rotor.Seize(__instance); }

        /// <summary>
        /// Only where it is flown does a strike break the gearbox; for everybody else a dead rotor went on turning. The strike itself comes to all, as damage of a blade with nothing but its new length, which gunfire never is.
        /// </summary>
        [HarmonyPatch(typeof(SwashRotor), nameof(SwashRotor.ApplyDamage)), HarmonyPostfix]
        private static void Told(SwashRotor __instance, float pierceDamage, float blastDamage, float fireDamage)
        {
            RotorShaft s = __instance.rotorShaft; if (pierceDamage > 0f || blastDamage > 0f || fireDamage > 0f || s == null || __instance.aircraft == null || __instance.aircraft.LocalSim || !s.TryGetComponent(out RotorTune _)) return;
            s.condition = Mathf.Max(s.condition - 0.5f, 0f); Rotor.Seize(s);
        }

        /// <summary>The game opens the engines by what is asked for, divided by what all of them could give, the dead ones too: with one lost the other never got beyond 78 % in fast flight, and the rotor sagged. It is divided by what still runs.</summary>
        [HarmonyPatch(typeof(Transmission), "FixedUpdate"), HarmonyPrefix]
        private static void Living(Transmission __instance)
        {
            float all = 0f, live = 0f; bool ours = false; IPowerSource[] from = __instance.sourceInterfaces; if (from == null) return;
            for (int i = 0; i < from.Length; i++) { float w = from[i].GetMaxPower(); all += w; if (!(from[i] is TurbineEngine e)) { live += w; continue; } ours |= Heli.Is(e.aircraft); if (e.IsOperable()) live += w; }
            if (ours) __instance.maxPowerOutput = live > 0f ? live : all;
        }

        [HarmonyPatch(typeof(RotorShaft), "RotorPhysics"), HarmonyPrefix]
        private static void Before(RotorShaft __instance, out float __state)
        {
            __state = float.NaN;      // not ours, or not wanted; the game's own wash can be a little below zero
            if (!__instance.TryGetComponent(out RotorTune t)) return;
            if (t.Version != Rotor.Version) { t.Version = Rotor.Version; Rotor.Numbers(__instance); }
            if (Rotor.TrueDownwash) __state = __instance.downdraft;
            RotorShaft s = __instance; float ahead = Vector3.ProjectOnPlane(Air(s), s.xform.up).magnitude, tip = Mathf.Max(s.angularSpeed * (s.bladeLength + s.hubRadius), 1f);
            float past = Mathf.Clamp(ahead / tip - Rotor.DragRiseFrom, 0f, 0.4f); s.dragBase = Rotor.DragBase * (1f + Rotor.DragRise * past * past);
            s.nominalPower = Rotor.Power * Mathf.Lerp(1f, Rotor.FastPower, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(20.6f, 41.2f, ahead)));
            if (Rotor.LeverTime > 0f && !s.aircraft.disabled) Lever(s);
        }

        /// <summary>Air speed of the rotor head.</summary>
        private static Vector3 Air(RotorShaft s) => s.unitPart.rb.linearVelocity - Wind(s.unitPart);
        private static Vector3 Wind(UnitPart p) => NetworkSceneSingleton<LevelInfo>.i != null ? NetworkSceneSingleton<LevelInfo>.i.GetWind(p.xform.GlobalPosition()) : Vector3.zero;

        /// <summary>The game moves the blades to the lever at StickRate, sudden enough to double the real kick. Here they close in on it; set one full step short on the far side, the game's own step lands on it.</summary>
        private static void Lever(RotorShaft s)
        {
            float dt = Time.fixedDeltaTime, step = s.maxInputRate * dt, to = s.unfolded ? s.inputs.throttle + s.inputs.yaw * s.yawCollective : 0f, at = s.swashPlateCollective;
            float next = Mathf.Clamp(at + Mathf.Clamp((to - at) * Mathf.Min(dt / Rotor.LeverTime, 1f), -step, step), 0f, 1.1f);
            s.swashPlateCollective = to >= next ? next - step : next + step;
        }

        /// <summary>The ideal wash of a lifting disc at this speed and thrust, less near the ground (Cheeseman and Bennett: by its height in rotor sizes; the game's own knows no size).</summary>
        [HarmonyPatch(typeof(RotorShaft), "RotorPhysics"), HarmonyPostfix]
        private static void After(RotorShaft __instance, float __state)
        {
            RotorShaft s = __instance;
            // The game's flight help holds the tail against the rotor's torque, but the computer's pilot only uses it from 1 m up: until then the nose would swing round. The same sum, always.
            if (!s.TryGetComponent(out RotorTune t)) return;
            if (t.Fan != null && t.Arm > 0f) Trim(s, t);
            if (!Rotor.Slips || Rotor.Ease > 0f) Hold(s, t); else t.Free();
            if (Rotor.Shudder > 0f) Shake(s);
            if (float.IsNaN(__state) || !Rotor.TrueDownwash) return;
            Aircraft a = s.aircraft; Transform x = s.xform;
            Vector3 air = Air(s), v = Vector3.ProjectOnPlane(air, x.up);
            float radius = s.bladeLength + s.hubRadius, v2 = v.sqrMagnitude, still = Mathf.Max(s.currentThrust, 0f) / (2f * Mathf.Max(a.airDensity, 0.1f) * Mathf.PI * radius * radius);      // still air wash, squared
            float wash = Mathf.Sqrt(Mathf.Max(Mathf.Sqrt(v2 * v2 * 0.25f + still * still) - v2 * 0.5f, 0f));
            float height = Mathf.Max(a.radarAlt + a.definition.spawnOffset.y + a.transform.InverseTransformPoint(x.position).y, 1f), near = Mathf.Min(radius / (4f * height), 0.7f);
            wash = wash * (1f - near * near) * Rotor.DownwashFactor + Rotor.ClimbLoss * Mathf.Max(air.y, 0f);
            s.downdraft = Mathf.Max(Mathf.Lerp(__state, wash, Time.fixedDeltaTime / Mathf.Max(Rotor.DownwashTime, 0.02f)), 0f);
        }

        /// <summary>
        /// What the tail rotor pushes with the pedals in the middle: enough against the main rotor's torque, less what the fin already gives in fast flight, and less what the air blowing through it from the side takes
        /// or adds. So the pedals stay near the middle in cruise, and run out at about 45 kt sideways. Flying backwards beyond 40 kt the tail rotor works in stirred air and the pedals fade.
        /// </summary>
        private static void Trim(RotorShaft s, RotorTune t)
        {
            DuctedFan f = t.Fan; if (f.unitPart == null || f.unitPart.rb == null) return;
            if (t.Pedal == 0f) t.Pedal = f.yawCoef;
            Vector3 v = f.unitPart.rb.GetPointVelocity(f.thrustVector.position) - Wind(f.unitPart), nose = f.unitPart.rb.transform.forward; float ahead = Vector3.Dot(v, nose), dense = s.aircraft.airDensity / 1.225f, fast = Mathf.Max(ahead, 0f);
            f.SetDesiredBaseThrust(s.GetTorque() / t.Arm - (Tail.FinShare * fast * fast + Tail.SideAir * Vector3.Dot(v, f.thrustVector.forward)) * dense);
            f.yawCoef = t.Pedal * (1f - Tail.Astern * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(20.6f, 30.9f, -ahead)));
        }

        /// <summary>
        /// For those who do not want the real drift (Rotor.Slips): the tail rotor pushes the whole helicopter sideways, and the tilt of the disc that balances its roll adds to it, so with level wings it slides off to the right; in fast flight fin and hull push it left.
        /// Rotor and tail rotor are taken back at the centre of mass, where that turns nothing. What is left over shows in how the centre of mass moves sideways beyond what gravity gives it, and is taken back too. A bank still moves it, by the lift.
        /// With the drift on, Rotor.Ease of that same push is taken back and nothing else: it leans and slides that much less.
        /// At speed it follows its nose about as well as the real one, or the pedals would no longer turn the flight. Simulation: work\drift\h.py.
        /// </summary>
        private static void Hold(RotorShaft s, RotorTune t)
        {
            Aircraft a = s.aircraft; DuctedFan f = t.Fan; if (a == null || a.disabled || a.remoteSim || s.detached || a.Player == null || f == null || f.inoperable || f.unitPart == null || f.unitPart.IsDetached()) { t.Free(); return; }
            if (t.Body == null && !a.TryGetComponent(out t.Body)) return; Vector3 right = a.transform.right; float spin = f.rpm / f.maxRPM, dt = Time.fixedDeltaTime;
            Vector3 force = s.forceAndTorque.force / s.frameSamples + f.thrustVector.forward * (f.currentThrust * spin * spin); t.Push += (-Vector3.Dot(force, right) - t.Push) * Mathf.Min(dt / 0.15f, 1f);
            t.Body.Middle(out Vector3 at, out Vector3 v, out float kg);
            if (Rotor.Slips) { t.Rest = 0f; t.Known = false; s.unitPart.rb.AddForceAtPosition(right * (t.Push * Rotor.Ease), at); return; }
            if (a.radarAlt < 1f || kg <= 0f) { t.Rest = 0f; t.Known = false; }      // wheels on something push too
            else
            {
                Vector3 air = v - Wind(s.unitPart); float slip = Mathf.Clamp(Vector3.Dot(air, right), -15f, 15f), follow = Rotor.Follow * Mathf.Max(Vector3.Dot(air, a.transform.forward) - 10f, 0f);
                if (t.Known) t.Rest = Mathf.Clamp(t.Rest - kg * (Vector3.Dot(v - t.Was - Physics.gravity * dt, right) + follow * slip * dt) / 0.3f, -1.5f * kg, 1.5f * kg);
                t.Was = v; t.Known = true;
            }
            s.unitPart.rb.AddForceAtPosition(right * (t.Push + t.Rest), at);
        }

        /// <summary>The light shaking on the way out of the hover and back into it, strongest at 17 kt. Off the ground only, and only while the rotor carries the helicopter.</summary>
        private static void Shake(RotorShaft s)
        {
            Aircraft a = s.aircraft; if (a.disabled || s.detached || a.radarAlt < a.definition.spawnOffset.y + 0.5f || s.currentThrust < a.GetMass() * 5f) return;
            float v = Vector3.ProjectOnPlane(Air(s), s.xform.up).magnitude, much = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5.1f, 8.7f, v)) * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(8.7f, 12.9f, v));
            if (much > 0.02f) a.ShakeAircraft(0.008f * Rotor.Shudder * much, 0f);      // the vortex ring's is 0.02
        }

        private static readonly RaycastHit[] hits = new RaycastHit[16];
        private static readonly int Hard = ~((int)PhysicsLayers.ExclusionZonesMask | (int)PhysicsLayers.IgnoreCollisionsMask | (int)PhysicsLayers.MusicAreaMask);

        /// <summary>
        /// The game's own test, but blind for the helicopter the blade belongs to: it stops at the first thing it meets, so with our own hull in between a blade that touched something further out was cut at the hull.
        /// </summary>
        [HarmonyPatch(typeof(SwashRotor), nameof(SwashRotor.CheckCollisions)), HarmonyPrefix]
        private static bool OwnHull(SwashRotor __instance, ref bool __result)
        {
            SwashRotor r = __instance; if (Rotor.HitsOwnHull || r.rotorShaft == null || !r.rotorShaft.TryGetComponent(out RotorTune _)) return true;
            Vector3 from = r.span.position, along = r.span.forward; int n = Physics.RaycastNonAlloc(from, along, hits, r.length, Hard), near = -1; bool own = false;
            for (int i = 0; i < n; i++) if (Own(hits[i], r.aircraft)) own = true; else if (near < 0 || hits[i].distance < hits[near].distance) near = i;
            if (!own || n == hits.Length) return true;      // nothing of ours in the way: the game's own does it right
            bool wet = Datum.WaterPlane().Raycast(new Ray(from, along), out float water) && water < r.length && water > 0f; __result = near >= 0 || wet; if (!__result) return false;
            if (wet && (near < 0 || water < hits[near].distance)) near = -1; Strike(r, near < 0 ? water : hits[near].distance, near < 0 ? (RaycastHit?)null : hits[near]); return false;
        }

        /// <summary>As in the game's SwashRotor.CheckCollisions, from what it hit on. No hit: water.</summary>
        private static void Strike(SwashRotor r, float at, RaycastHit? hit)
        {
            Vector3 way = r.hinge.forward * r.shaftAngularSpeed * r.length, from = r.span.position, normal = hit?.normal ?? Vector3.up; r.rotorShaft.RotorStrike(r.length * 1000f); if (way.sqrMagnitude < 100f) return;
            if (r.aircraft.LocalSim) r.aircraft.Damage(r.damageableIndex, new DamageInfo(0f, 0f, 0f, at / r.originalLength));
            ParticleEffectManager fx = SceneSingleton<ParticleEffectManager>.i; if (fx == null) return; Vector3 off = (Vector3.Reflect(way.normalized, normal) + Vector3.Reflect((r.tip.position - from).normalized, normal)) / 2f;
            GameObject what = !hit.HasValue ? GameAssets.i.rotorStrike_water : hit.Value.collider.sharedMaterial == GameAssets.i.terrainMaterial ? GameAssets.i.rotorStrike_dirt : GameAssets.i.rotorStrike_solid;
            fx.GetPrefabEffect(what).Play(from + r.span.forward * at, Quaternion.LookRotation(off));
        }

        private static bool Own(RaycastHit h, Aircraft a)
        {
            // Flown by the player every part is a body of its own, and no longer a child of the aircraft.
            if (h.collider == null) return true;
            UnitPart p = h.collider.GetComponentInParent<UnitPart>(); if (p != null) return p.parentUnit == a && !p.IsDetached();
            return h.collider.transform.IsChildOf(a.transform) || h.rigidbody != null && h.rigidbody == a.rb;
        }

        // The warning speeds are absolute and the base's own: below another rotor's normal speed the horn would never stop.
        [HarmonyPatch(typeof(RPMGauge), nameof(RPMGauge.Initialize)), HarmonyPostfix]
        private static void Gauge(RPMGauge __instance, Aircraft aircraft)
        {
            if (Rotor.WarnRpm <= 0f || !Heli.Is(aircraft)) return;
            __instance.warningThreshold = Rotor.WarnRpm; __instance.maxRPM = Rotor.GaugeRpm;
        }

        [HarmonyPatch(typeof(NuclearOption.PhysicalHUD.PhysicalRPMGauge), nameof(NuclearOption.PhysicalHUD.PhysicalRPMGauge.Initialize)), HarmonyPostfix]
        private static void Gauge(NuclearOption.PhysicalHUD.PhysicalRPMGauge __instance, Aircraft aircraft)
        {
            if (Rotor.WarnRpm <= 0f || !Heli.Is(aircraft)) return;
            __instance.rpmWarningThreshold = Rotor.WarnRpm; __instance.maxRpm = Rotor.GaugeRpm;
        }
    }
}
