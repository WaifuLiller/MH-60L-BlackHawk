using System;
using System.Collections.Generic;
using UnityEngine;

namespace HeliKit
{
    /// <summary>Fills Flight from the game, for the player's own helicopter only. Each number is the game's own or worked out from it as said beside it.</summary>
    internal sealed class CockpitReader
    {
        internal readonly Flight Now = new Flight(); internal bool Flies;      // Flies: from CockpitLife, before each Read
        private readonly Aircraft craft; private readonly HeliBody body; private readonly float started;
        private RotorShaft rotor; private readonly TurbineEngine[] engines = new TurbineEngine[2]; private UnitPart tail; private DuctedFan fan; private StabilatorMotor stabilator; private float nextSlow, nextRare;
        private struct Ping { internal Unit From; internal float At; internal byte Level; }
        private readonly Ping[] pings = new Ping[12]; private const float Remembered = 6f;         // s; a search radar comes round every few seconds
        private readonly List<MissionPosition.PositionResult> goals = new List<MissionPosition.PositionResult>();
        internal float Ambient = 0.4f;                                                              // the game's light, as in GunHeat

        internal CockpitReader(Aircraft a)
        {
            craft = a; a.TryGetComponent(out body); started = Time.timeSinceLevelLoad; a.onRadarWarning += Swept; a.TryGetComponent(out stabilator);
            // In flight the parts are no longer children of the aircraft.
            foreach (UnitPart p in a.partLookup)
            {
                if (p == null) continue; if (rotor == null) rotor = p.GetComponentInChildren<RotorShaft>(); DuctedFan f = tail == null ? p.GetComponentInChildren<DuctedFan>() : null; if (f != null) { fan = f; tail = f.GetComponentInParent<UnitPart>(); }
                foreach (TurbineEngine t in p.GetComponentsInChildren<TurbineEngine>()) { int side = a.cockpit.transform.InverseTransformPoint(t.transform.position).x < 0f ? 0 : 1; if (engines[side] == null || engines[side] == t) engines[side] = t; else if (engines[1 - side] == null) engines[1 - side] = t; }
            }
        }
        internal void Close() { if (craft != null) craft.onRadarWarning -= Swept; }

        private void Swept(Aircraft.OnRadarWarning s)
        {
            if (s.emitter == null || s.emitter is Missile) return; int at = 0;
            for (int i = 0; i < pings.Length; i++) { if (ReferenceEquals(pings[i].From, s.emitter)) { at = i; break; } if (pings[i].At < pings[at].At) at = i; }
            pings[at] = new Ping { From = s.emitter, At = Time.timeSinceLevelLoad, Level = (byte)(s.detected && s.isTarget ? 2 : 1) };
        }

        /// <summary>Before a page is drawn: attitude and speeds always, the rest a few times a second.</summary>
        internal void Read()
        {
            Flight f = Now; Transform t = craft.cockpit.transform; Rigidbody rb = craft.CockpitRB(); if (rb == null) return; float time = Time.timeSinceLevelLoad;
            Vector3 fwd = t.forward, right = t.right, v = rb.linearVelocity; GlobalPosition at = t.GlobalPosition(); f.X = at.x; f.Z = at.z;
            f.Pitch = Mathf.Asin(Mathf.Clamp(fwd.y, -1f, 1f)) * Mathf.Rad2Deg; f.Roll = Mathf.Atan2(-right.y, t.up.y) * Mathf.Rad2Deg; f.Heading = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
            Vector3 wind = NetworkSceneSingleton<LevelInfo>.i != null ? NetworkSceneSingleton<LevelInfo>.i.GetWind() : Vector3.zero;      // the steady part: the gusts would make the numbers jump
            f.AirSpeed = Mathf.Max(0f, Vector3.Dot(v - wind, fwd)) * Mathf.Sqrt(Mathf.Max(craft.airDensity, 0f) / 1.225f); f.GroundSpeed = new Vector2(v.x, v.z).magnitude; if (f.GroundSpeed > 1f) f.Track = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
            f.WindSpeed = new Vector2(wind.x, wind.z).magnitude; f.WindFrom = Mathf.Atan2(-wind.x, -wind.z) * Mathf.Rad2Deg; f.Climb = v.y; f.Height = at.y; f.RadarHeight = Mathf.Max(0f, craft.radarAlt);
            Vector3 felt = craft.accel + Vector3.up; f.Load = Mathf.Lerp(f.Load, Vector3.Dot(felt, t.up), 0.2f); f.Side = Mathf.Lerp(f.Side, Vector3.Dot(felt, right), 0.1f);      // Aircraft.accel: change of speed, in g
            f.Lever = craft.GetInputs().throttle; if (rotor != null) f.Rotor = Mathf.Abs(rotor.GetRPMRatio()); f.PullUp = craft.cockpitWarningLights != null && craft.cockpitWarningLights.terrainWarningActive;
            for (int i = 0; i < 2; i++)
            {
                TurbineEngine e = engines[i]; if (e == null) { f.Engine[i] = Flight.Failed; f.Speed[i] = f.Torque[i] = f.Power[i] = 0f; continue; }
                f.Speed[i] = e.RPMRatio; f.Power[i] = e.currentPower / 1000f; f.Torque[i] = e.maxPower > 0f ? e.currentPower / e.maxPower / Mathf.Max(e.RPMRatio, 0.2f) : 0f;      // torque = power by speed, both as shares of the most
                f.Engine[i] = !e.operable ? Flight.Failed : !craft.Ignition || !e.hasFuel ? Flight.Off : e.startedAmount < 1f ? Flight.Starting : Flight.Runs;
            }
            Threats(f, t.position, time);
            if (time >= nextSlow || nextSlow - time > 1f) { nextSlow = time + 0.25f; Slow(f, t, at, time); }
            if (time >= nextRare || nextRare - time > 3f) { nextRare = time + 1f; Rare(f, at); }
        }

        private void Threats(Flight f, Vector3 here, float time)
        {
            f.ThreatCount = f.Missiles = 0; List<Missile> known = craft.GetMissileWarningSystem()?.knownMissiles;
            if (known != null) for (int i = 0; i < known.Count; i++) { Missile m = known[i]; if (m == null || m.disabled) continue; f.Missiles++; if (f.ThreatCount < 8) Threat(f, m.transform.position - here, 3, "MSL"); }
            for (int i = 0; i < pings.Length; i++) { Unit u = pings[i].From; if (u == null || u.disabled || pings[i].At > time || time - pings[i].At > Remembered || f.ThreatCount >= f.Threats.Length) continue; Threat(f, u.transform.position - here, pings[i].Level, u.definition != null ? u.definition.code : "RDR"); }
        }
        private static void Threat(Flight f, Vector3 way, byte level, string name) { ref Flight.Threat t = ref f.Threats[f.ThreatCount++]; t.Bearing = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg; t.Far = way.magnitude; t.Level = level; t.Name = name; }

        private void Slow(Flight f, Transform t, GlobalPosition at, float time)
        {
            bool metric = PlayerSettings.unitSystem == PlayerSettings.UnitSystem.Metric; f.PerSpeed = metric ? 3.6f : 1.94384f; f.PerHeight = metric ? 1f : 3.28084f; f.PerFar = metric ? 0.001f : 1f / 1852f; f.SpeedUnit = metric ? "KM/H" : "KT"; f.HeightUnit = metric ? "M" : "FT"; f.FarUnit = metric ? "KM" : "NM";
            f.Clock = time - started; f.Assist = craft.flightAssist || craft.GetControlsFilter() is ControlsFilter c && !c.HasFlightAssist(); f.Hover = craft.IsAutoHoverEnabled(); f.Stabilator = stabilator != null ? stabilator.Angle : 0f; f.HasStabilator = stabilator != null && stabilator.Whole; f.WheelsDown = craft.gearDeployed;
            LevelInfo level = NetworkSceneSingleton<LevelInfo>.i; if (level != null) { f.Hours = level.timeOfDay; Ambient = level.GetAmbientLight(); }

            f.FuelTotal = f.FuelCapacity = 0f; List<FuelTank> tanks = craft.GetFuelTanks(); f.Tanks = Mathf.Min(tanks.Count, f.Fuel.Length);
            for (int i = 0; i < tanks.Count; i++)
            {
                FuelTank k = tanks[i]; if (k != null && k.part != null && k.part.IsDetached()) k = null; float kg = k != null ? k.fuelMass : 0f, full = k != null ? k.fuelCapacity : 0f; f.FuelTotal += kg; f.FuelCapacity += full; if (i >= f.Fuel.Length) continue;
                f.Fuel[i] = kg; f.FuelFull[i] = full; float x = k != null ? t.InverseTransformPoint(k.transform.position).x : 0f; f.TankName[i] = x < -0.4f ? "LEFT" : x > 0.4f ? "RIGHT" : "MAIN";
            }
            // As the engines draw it (FuelBurn.cs), once a second.
            f.FuelFlow = 0f; for (int i = 0; i < 2; i++) if (engines[i] != null && f.Engine[i] >= Flight.Starting && f.Engine[i] != Flight.Failed) f.FuelFlow += FuelBurn.Of(engines[i]) * 3600f;

            f.StationCount = 0; List<WeaponStation> all = craft.weaponStations; WeaponStation mine = craft.weaponManager != null ? craft.weaponManager.currentWeaponStation : null; bool safe = true;
            for (int i = 0; all != null && i < all.Count && f.StationCount < f.Stations.Length; i++)
            {
                WeaponStation s = all[i]; if (s == null || s.WeaponInfo == null) continue; ref Flight.Station to = ref f.Stations[f.StationCount++]; string shorter = s.WeaponInfo.shortName; to.Name = string.IsNullOrEmpty(shorter) ? s.WeaponInfo.weaponName : shorter; to.Ammo = Aboard(s); to.Full = Most(f.StationCount - 1, s, to.Ammo); to.Reloads = s.Reloading; to.Active = ReferenceEquals(s, mine);
            }
            if (mine != null) safe = mine.SafetyIsOn(craft); f.Safe = safe;
            CountermeasureManager cm = craft.countermeasureManager; f.MeasureCount = f.Flares = 0;
            for (int i = 0; cm != null && i < cm.countermeasureStations.Count; i++) { var l = cm.countermeasureStations[i].countermeasures; for (int j = 0; j < l.Count; j++) if (l[j] is FlareEjector e && e != null) f.Flares += e.ammo; }
            for (int i = 0; cm != null && i < cm.countermeasureStations.Count && f.MeasureCount < f.Measures.Length; i++) { var s = cm.countermeasureStations[i]; ref Flight.Station to = ref f.Measures[f.MeasureCount++]; to.Name = s.displayName; to.Ammo = s.ammo; to.Full = Full(s); to.Reloads = false; to.Active = cm.activeIndex.HasValue && cm.activeIndex.Value == i; }

            f.HasTarget = false; List<Unit> aims = craft.weaponManager != null ? craft.weaponManager.GetTargetList() : null; FactionHQ hq = craft.NetworkHQ;
            if (aims != null && aims.Count > 0 && aims[0] != null && !aims[0].disabled && hq != null && hq.TryGetKnownPosition(aims[0], out GlobalPosition p))
            {
                float e = p.x - at.x, n = p.z - at.z, h = p.y - at.y; f.HasTarget = true; f.Target = aims[0].definition != null ? aims[0].definition.unitName : ""; f.TargetBearing = Mathf.Atan2(e, n) * Mathf.Rad2Deg; f.TargetFar = Mathf.Sqrt(e * e + n * n + h * h);
            }
            TargetCam cam = craft.targetCam; f.SightLive = cam != null && cam.cam != null && cam.cam.enabled; f.SightMode = !f.SightLive ? "RADAR" : cam.currentMode == TargetCam.CamMode.landingMode ? "LANDING" : cam.UsingIR() ? "IR" : "TV";

            Words(f);
        }

        /// <summary>What is still on the aircraft: the game counts on with a wing that is long gone.</summary>
        private static int Aboard(WeaponStation s)
        {
            int all = s.GetAmmoTotal(); if (s.Weapons == null) return all; bool lost = false; foreach (Weapon w in s.Weapons) if (w == null || !w.IsAttached()) { lost = true; break; } if (!lost) return all;
            int n = 0; foreach (Weapon w in s.Weapons) if (w != null && w.IsAttached()) n += w.GetAmmoTotal(); return Mathf.Min(n, all);
        }

        private readonly WeaponStation[] seen = new WeaponStation[10]; private readonly int[] most = new int[10];      // as many as Flight.Stations
        /// <summary>What a full station holds. The game counts a whole squad of men as one: for those the most seen so far.</summary>
        private int Most(int i, WeaponStation s, int now) { if (!ReferenceEquals(seen[i], s)) { seen[i] = s; most[i] = 0; } return most[i] = Mathf.Max(most[i], Mathf.Max(now, s.FullAmmo)); }

        /// <summary>The game fills in a station's maxAmmo only with a second ejector or at the first rearming; until then it is 0.</summary>
        private static int Full(CountermeasureManager.CountermeasureStation s) { int n = 0; for (int i = 0; i < s.countermeasures.Count; i++) if (s.countermeasures[i] is FlareEjector e) n += e.GetMaxAmmo(); return n > 0 ? n : s.maxAmmo; }

        private void Words(Flight f)
        {
            f.WordCount = 0; bool flies = Flies; int run = 0; for (int i = 0; i < 2; i++) if (f.Engine[i] == Flight.Runs) run++;
            if (f.Missiles > 0) f.Say(Flight.Warning, "MISSILE"); if (f.PullUp) f.Say(Flight.Warning, "PULL UP");
            TerrainRadar r = f.Radar; if (r != null && r.Running && f.RadarFitted) { if (r.Failed) f.Say(Flight.Warning, "TF FAIL"); if (r.Climb) f.Say(Flight.Warning, "TF CLIMB"); if (r.Obstacle) f.Say(Flight.Warning, "OBSTACLE"); if (r.TooLow && !r.Climb) f.Say(Flight.Caution, "ALT LOW"); }
            if (f.Engine[0] == Flight.Failed) f.Say(Flight.Warning, "ENGINE 1 OUT"); if (f.Engine[1] == Flight.Failed) f.Say(Flight.Warning, "ENGINE 2 OUT");
            for (int i = 0; i < 2; i++) if (engines[i] != null && f.Engine[i] == Flight.Failed && engines[i].failureTransform != null && engines[i].failureTransform.GetComponentInChildren<DamageParticles>() != null) f.Say(Flight.Warning, i == 0 ? "ENG 1 FIRE" : "ENG 2 FIRE");
            if (flies && f.Rotor < 0.9f) f.Say(Flight.Warning, "LOW ROTOR RPM"); if (f.Rotor > 1.07f) f.Say(Flight.Warning, "HIGH ROTOR RPM");
            List<FuelTank> tanks = craft.GetFuelTanks(); bool fire = false, leak = false; for (int i = 0; i < tanks.Count; i++) if (tanks[i] != null) { fire |= tanks[i].onFire; leak |= tanks[i].leakRate > 0f; }
            if (fire) f.Say(Flight.Warning, "FUEL FIRE"); if (tail != null && (tail.IsDetached() || fan != null && fan.inoperable)) f.Say(Flight.Warning, "TAIL ROTOR");
            if (f.FuelCapacity > 0f && f.FuelTotal < f.FuelCapacity * 0.15f) f.Say(Flight.Caution, "FUEL LOW"); if (leak) f.Say(Flight.Caution, "FUEL LEAK");
            for (int i = 0; i < f.ThreatCount; i++) if (f.Threats[i].Level == 2) { f.Say(Flight.Caution, "RADAR LOCK"); break; }
            for (int i = 0; i < 2; i++) if (engines[i] != null && f.Engine[i] != Flight.Failed && engines[i].condition < 0.95f) f.Say(Flight.Caution, i == 0 ? "ENG 1 DAMAGE" : "ENG 2 DAMAGE");
            if (flies) for (int i = 0; i < 2; i++) if (f.Engine[i] == Flight.Off) f.Say(Flight.Caution, i == 0 ? "ENGINE 1 OFF" : "ENGINE 2 OFF");
            if (craft.partDamageTracker != null && craft.partDamageTracker.GetDetachedRatio() > 0f) f.Say(Flight.Caution, "PARTS LOST"); if (!f.Assist) f.Say(Flight.Caution, "SAS OFF");
            for (int i = 0; i < f.MeasureCount; i++) if (f.Measures[i].Full > 0 && f.Measures[i].Ammo == 0) { f.Say(Flight.Caution, "FLARES OUT"); break; }
            if (!flies) for (int i = 0; i < 2; i++) if (f.Engine[i] == Flight.Off) f.Say(Flight.Advice, i == 0 ? "ENGINE 1 OFF" : "ENGINE 2 OFF"); for (int i = 0; i < 2; i++) if (f.Engine[i] == Flight.Starting) f.Say(Flight.Advice, i == 0 ? "ENG 1 START" : "ENG 2 START");
            if (f.Hover) f.Say(Flight.Advice, "HOVER HOLD"); if (Dress.Sliding.Count > 0) f.Say(Flight.Advice, DoorWords[body != null ? body.OpenDoors : CabinDoors.Both]); if (f.Safe && f.StationCount > 0) f.Say(Flight.Advice, "GUNS SAFE"); if (run == 2) f.Say(Flight.Advice, "ENGINES RUN");
        }

        private static readonly string[] DoorWords = { "DOORS SHUT", "R DOOR OPEN", "L DOOR OPEN", "DOORS OPEN" };

        /// <summary>Once a second: what the game's own map knows.</summary>
        private void Rare(Flight f, GlobalPosition at)
        {
            f.Mass = craft.GetMass(); f.MapRange = CockpitFit.MapRange * 1000f; LevelInfo level = NetworkSceneSingleton<LevelInfo>.i; MapSettings map = level != null ? level.LoadedMapSettings : null;
            f.Map = null;
            if (map != null && map.MapImage != null && map.MapSize.x > 0f && map.MapSize.y > 0f)
            {
                // A sprite may be only a piece of a larger picture; then the map stays plain rather than wrong.
                Texture2D t = map.MapImage.texture; if (t != null && Mathf.Abs(map.MapImage.rect.width - t.width) < 2f && Mathf.Abs(map.MapImage.rect.height - t.height) < 2f) { f.Map = t; f.MapSize = map.MapSize.x; f.MapDeep = map.MapSize.y; } else Heli.WarnOnce($"{Heli.Key}: the map's picture is part of another, the moving map has no ground.");
            }
            DynamicMap board = SceneSingleton<DynamicMap>.i; f.Grid = board != null && board.gridLabels != null ? board.gridLabels.GetGridPosition(at) : "";

            f.PlaceCount = f.ContactCount = 0; FactionHQ hq = craft.NetworkHQ;
            if (board != null) foreach (KeyValuePair<Airbase, AirbaseMapIcon> pair in board.airbaseIconLookup)
            {
                Airbase b = pair.Key; if (b == null || b.center == null || f.PlaceCount >= 40) continue; GlobalPosition p = b.center.GlobalPosition(); ref Flight.Contact c = ref f.Places[f.PlaceCount++]; c.Kind = Flight.Base; c.X = p.x; c.Z = p.z; c.Side = Side(hq, b.CurrentHQ); c.Name = b.SavedAirbase != null ? b.SavedAirbase.DisplayName : null; c.Old = c.Chosen = false;
            }
            if (hq == null) return; MissionPosition.GetAllPositionsResults(hq, at, false, goals);
            for (int i = 0; i < goals.Count && f.PlaceCount < f.Places.Length; i++) { ref Flight.Contact c = ref f.Places[f.PlaceCount++]; c.Kind = Flight.Goal; c.X = goals[i].Position.x; c.Z = goals[i].Position.z; c.Side = 0; c.Name = goals[i].Objective.SavedObjective.DisplayName; c.Old = c.Chosen = false; }
            List<Unit> aims = craft.weaponManager != null ? craft.weaponManager.GetTargetList() : null;
            foreach (KeyValuePair<PersistentID, TrackingInfo> pair in hq.trackingDatabase) if (pair.Value.TryGetUnit(out Unit u) && u != null && !u.disabled) Contact(f, u, pair.Value.GetPosition(), Side(hq, u.NetworkHQ), !pair.Value.Observed(), aims != null && aims.Contains(u), at);
            for (int i = 0; i < hq.factionUnits.Count; i++) if (UnitRegistry.TryGetUnit(hq.factionUnits[i], out Unit u) && u != null && u != craft && !u.disabled) Contact(f, u, u.GlobalPosition(), 1, false, false, at);
        }
        private static sbyte Side(FactionHQ own, FactionHQ other) => (sbyte)(other == null || own == null ? 0 : ReferenceEquals(own, other) ? 1 : -1);
        private void Contact(Flight f, Unit u, GlobalPosition p, sbyte side, bool old, bool chosen, GlobalPosition at)
        {
            UnitDefinition d = u.definition; if (d == null || d is SceneryDefinition || f.ContactCount >= f.Contacts.Length) return; float e = p.x - at.x, n = p.z - at.z, far = f.MapRange * 2f; if (e * e + n * n > far * far) return;
            ref Flight.Contact c = ref f.Contacts[f.ContactCount++]; c.Kind = d is AircraftDefinition ? Flight.Plane : d is ShipDefinition ? Flight.Ship : d is BuildingDefinition ? Flight.Building : d is MissileDefinition ? Flight.Missile : Flight.Ground;
            c.X = p.x; c.Z = p.z; c.Heading = u.transform.eulerAngles.y; c.Side = side; c.Old = old; c.Chosen = chosen; c.Name = null;
        }
    }
}
