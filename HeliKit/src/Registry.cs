using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Mirage;
using UnityEngine;

namespace HeliKit
{
    /// <summary>Makes the helicopter's definition and prefab from a game aircraft, and offers it in the hangars that hold that aircraft.</summary>
    internal static class Registry
    {
        private static AircraftDefinition def, basis;
        private static GameObject holder;

        internal static bool Registered => def != null && Encyclopedia.Lookup != null && Encyclopedia.Lookup.ContainsKey(Heli.Key);

        /// <summary>For the mod's own patches and its Update; never throws.</summary>
        internal static void Register(Encyclopedia e)
        {
            try { if (def == null) { Ropes.Early(); LetterSheet.Drawing(); } Model.Together(() => Add(e)); }
            catch (Exception ex) { Heli.Log.LogError("Could not add " + Heli.Name + ": " + ex); Remove(); }
            finally { Sounds.Forget(); }
            if (Registered) Warm.Begin();
        }

        private static void Add(Encyclopedia e)
        {
            if (e == null || e.aircraft == null || Encyclopedia.Lookup == null) return;
            if (def != null) { if (!Registered) { Enlist(e); OfferAll(); } return; }      // the game rebuilt its lists
            basis = e.aircraft.FirstOrDefault(a => a != null && a.unitPrefab != null && a.jsonKey != Heli.Key && (a.jsonKey == Heli.BaseKey || a.unitPrefab.name == Heli.BaseKey));
            if (basis == null)
            {
                Heli.Log.LogError($"No aircraft called {Heli.BaseKey}. Known: " + string.Join(", ", e.aircraft.Where(a => a != null).Select(a => a.jsonKey + " (" + a.unitName + ")")));
                return;
            }
            // After a hot reload the previous build's definition is still there. It stays (flying aircraft, hangars and missions point at it), but gets a fresh prefab made by this build.
            AircraftDefinition old = Encyclopedia.Lookup.TryGetValue(Heli.Key, out UnitDefinition found) ? found as AircraftDefinition : null;
            if (!Model.Ready) Model.Load();      // loading again would take the shapes off those already flying

            holder = new GameObject(Heli.Key + " templates"); holder.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(holder);
            // Copied under a switched-off parent, so nothing on it wakes up until the game spawns it.
            GameObject prefab = UnityEngine.Object.Instantiate(basis.unitPrefab, holder.transform);
            prefab.name = Heli.Key;
            prefab.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Aircraft craft = prefab.GetComponentInChildren<Aircraft>(true);

            AircraftDefinition fresh = UnityEngine.Object.Instantiate(basis);
            fresh.aircraftParameters = UnityEngine.Object.Instantiate(basis.aircraftParameters);
            Describe(fresh); fresh.unitPrefab = prefab;
            ((Unit)craft).definition = old != null ? old : fresh;
            int hash = old != null && old.unitPrefab != null ? old.unitPrefab.GetComponent<NetworkIdentity>().PrefabHash : FreeHash();
            prefab.GetComponent<NetworkIdentity>().PrefabHash = hash;

            // All of it on the new prefab and definition first: if something fails, the previous build's are untouched.
            Derive(craft, fresh, e);
            fresh.CacheMass();
            if (old == null) { def = fresh; Enlist(e); }
            else
            {
                Transform before = old.unitPrefab != null ? old.unitPrefab.transform.parent : null; AircraftParameters parameters = old.aircraftParameters;
                Overwrite(old, fresh); def = old;
                UnityEngine.Object.Destroy(fresh);
                if (parameters != null && parameters != basis.aircraftParameters) UnityEngine.Object.Destroy(parameters);
                if (before != null && before.name == Heli.Key + " templates") UnityEngine.Object.Destroy(before.gameObject);
                foreach (GameObject g in Resources.FindObjectsOfTypeAll<GameObject>()) if (g != null && g.name == Handover.Waiting) g.name = Handover.Taken;
            }
            JoinMission(prefab.GetComponent<NetworkIdentity>());
            OfferAll(); if (old != null) SkinMode.Adopt(def);
            Heli.Log.LogInfo($"{Heli.Name} {(old == null ? "added" : "taken over after a hot reload (those already flying keep the previous build's parts)")}, based on {basis.jsonKey} ({basis.unitName}), prefab hash {hash}, mass {def.mass:0}, files from {Files.From}.");
        }

        private static void Describe(AircraftDefinition d)
        {
            d.name = Heli.Key; d.jsonKey = Heli.Key; d.unitName = Heli.Name; d.bogeyName = Heli.Code; d.code = Heli.Code; d.description = Heli.Description;
            // The Steam workshop files skins under this: skins for the base would not fit.
            d.WorkshopTag = "";
            d.spawnOffset = new Vector3(0f, -Heli.Fit.y, basis.spawnOffset.z);
            d.aircraftParameters.name = Heli.Key + "_parameters"; d.aircraftParameters.aircraftName = Heli.Name;
            d.aircraftParameters.rankRequired = 0;
            d.aircraftParameters.takeoffDistance = 0f;      // this is what makes the throttle a collective
            d.aircraftParameters.verticalLanding = true;
            Heli.Define?.Invoke(d);
        }

        /// <summary>Everything worked out from the base aircraft, always on a prefab no Fit has touched yet.</summary>
        private static void Derive(Aircraft craft, AircraftDefinition d, Encyclopedia e)
        {
            var steps = new (string name, Action<Aircraft, AircraftDefinition, AircraftDefinition, Encyclopedia> fit)[]
            {
                ("Dress", Dress.Fit), ("Rotor", Rotor.Fit), ("Tail", Tail.Fit), ("Stabilator", Stabilator.Fit), ("DoorGuns", DoorGuns.Fit), ("Dircm", Dircm.Fit), ("Ropes", Ropes.Fit), ("DoorTeam", DoorTeam.Fit), ("Stores", Stores.Fit), ("Sound", HeliSound.Fit), ("Cockpit", CockpitFit.Fit), ("Click", Click.Fit), ("Icons", Icons.Fit), ("Liveries", Liveries.Fit), ("BootFilm", BootFilm.Fit), ("Skin", Dress.SkinFit)
            };
            foreach (var s in steps)
            {
                try { s.fit(craft, basis, d, e); Heli.Log.LogInfo(Heli.Key + " " + s.name + " done."); }
                // Half moved parts would tear each other apart at spawn: without the body there is no helicopter. The others leave the base aircraft's working piece in place.
                catch (Exception ex) { if (s.name == "Dress") throw; Heli.Log.LogError(Heli.Key + " " + s.name + ": " + ex); }
            }
            Dress.Finish(craft);
        }

        internal static bool Mine(UnitDefinition d) => def != null && ReferenceEquals(d, def);
        /// <summary>Not to be had in this game: the game's own mark takes it out of missions and menus.</summary>
        internal static void Bar(bool on) { if (def != null && def.disabled != on) { def.disabled = on; if (on) Heli.Log.LogInfo($"{Heli.Key}: not in this multiplayer game."); } }

        /// <summary>
        /// Our entries to the end of the numbered list, whoever came after us (Blueprinter's aircraft do): somebody without ours, or with ours elsewhere, has the same number for everything else. Before a game begins, never in one.
        /// </summary>
        internal static void Last()
        {
            Encyclopedia e = Encyclopedia.i; if (e == null || e.IndexLookup == null || def == null) return;
            bool Our(INetworkDefinition d) => ReferenceEquals(d, def) || d is WeaponMount m && m != null && m.jsonKey != null && m.jsonKey.StartsWith(Heli.Key);
            List<INetworkDefinition> own = e.IndexLookup.Where(Our).ToList(); int first = e.IndexLookup.FindIndex(Our); if (first < 0 || first == e.IndexLookup.Count - own.Count) return;
            Online.Put(e, e.IndexLookup.Where(d => !Our(d)).Concat(own).ToList()); Heli.Log.LogInfo($"{Heli.Key}: its {own.Count} numbers go to the end of the list, from {first} to {e.IndexLookup.Count - own.Count}.");
        }

        internal static int Hash => def != null && def.unitPrefab != null ? def.unitPrefab.GetComponent<NetworkIdentity>().PrefabHash : 0;

        private static int FreeHash()
        {
            var taken = new HashSet<int>(Resources.FindObjectsOfTypeAll<NetworkIdentity>().Where(n => n != null).Select(n => n.PrefabHash));
            int hash = Heli.PrefabHash; while (hash == 0 || taken.Contains(hash)) hash++;
            return hash;
        }

        private static void Enlist(Encyclopedia e)
        {
            if (!e.aircraft.Contains(def)) e.aircraft.Add(def);
            e.aircraftAndVehiclesCache = null;
            Encyclopedia.Lookup[Heli.Key] = def;
            // At the end of the list, so no other unit's network number changes.
            if (!e.IndexLookup.Contains(def)) { ((INetworkDefinition)def).LookupIndex = e.IndexLookup.Count; e.IndexLookup.Add(def); }
        }

        /// <summary>Copies every value but the network number, which the lists already hold.</summary>
        private static void Overwrite(AircraftDefinition to, AircraftDefinition from)
        {
            int? index = ((INetworkDefinition)to).LookupIndex;
            for (Type t = typeof(AircraftDefinition); t != null && t != typeof(ScriptableObject); t = t.BaseType)
                foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (!f.IsInitOnly) f.SetValue(to, f.GetValue(from));
            ((INetworkDefinition)to).LookupIndex = index;
        }

        /// <summary>Tells a mission already running how to spawn it; at the start of a mission the game does this itself.</summary>
        private static void JoinMission(NetworkIdentity id)
        {
            var net = UnityEngine.Object.FindFirstObjectByType<NuclearOption.Networking.NetworkManagerNuclearOption>();
            if (net == null || net.Client == null || !net.Client.Active || GameManager.gameState == GameState.Multiplayer) return;
            net.ClientObjectManager.UnregisterSpawnHandler(id.PrefabHash);
            net.ClientObjectManager.RegisterPrefab(id);
            Heli.Log.LogInfo($"{id.name} added to the mission already running.");
        }

        private static void OfferAll()
        {
            foreach (Hangar h in UnityEngine.Object.FindObjectsByType<Hangar>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Offer(h);
        }

        /// <summary>Adds it to a hangar that holds the aircraft it is based on. In multiplayer only where the host has it (Online).</summary>
        internal static void Offer(Hangar h)
        {
            if (def == null || basis == null || h == null || h.availableAircraft == null || !Online.Allowed) return;
            if (Array.IndexOf(h.availableAircraft, basis) < 0 || Array.IndexOf(h.availableAircraft, def) >= 0) return;
            h.availableAircraft = h.availableAircraft.Append(def).ToArray();
        }

        /// <summary>The mod is unloading. The helicopter stays registered for a moment, for a reloaded build to take over.</summary>
        internal static void Release()
        {
            if (def == null) { Model.Unload(); return; }
            var g = new GameObject(Handover.Waiting); UnityEngine.Object.DontDestroyOnLoad(g); g.AddComponent<Handover>();
        }

        internal static void Remove()
        {
            if (holder != null) UnityEngine.Object.Destroy(holder);
            holder = null;
            if (def == null) return;
            foreach (Hangar h in Resources.FindObjectsOfTypeAll<Hangar>())
                if (h != null && h.availableAircraft != null && Array.IndexOf(h.availableAircraft, def) >= 0) h.availableAircraft = h.availableAircraft.Where(a => a != def).ToArray();
            Encyclopedia e = Encyclopedia.i;
            if (e != null)
            {
                e.aircraft.Remove(def); e.aircraftAndVehiclesCache = null;
                if (Encyclopedia.Lookup.TryGetValue(Heli.Key, out UnitDefinition mine) && ReferenceEquals(mine, def)) Encyclopedia.Lookup.Remove(Heli.Key);
                // Only off the end of the list, so no other unit's network number changes.
                if (GameManager.gameState != GameState.Multiplayer) Last();
                WeaponMount[] guns = DoorGuns.Remove(e).Concat(Dircm.Remove(e)).Concat(Ropes.Remove(e)).Concat(DoorTeam.Remove(e)).ToArray();
                while (e.IndexLookup.Count > 0 && (ReferenceEquals(e.IndexLookup[e.IndexLookup.Count - 1], def) || guns.Any(g => ReferenceEquals(e.IndexLookup[e.IndexLookup.Count - 1], g)))) e.IndexLookup.RemoveAt(e.IndexLookup.Count - 1);
            }
            // One still flying keeps asking its definition for things.
            if (!Dress.AnyFlying())
            {
                if (def.aircraftParameters != null && def.aircraftParameters != basis?.aircraftParameters) UnityEngine.Object.Destroy(def.aircraftParameters);
                UnityEngine.Object.Destroy(def);
            }
            def = null;
        }
    }

    /// <summary>Left behind by an unloading build: if no new build takes the helicopter over within 5 s it is removed. The shapes go once the last one wearing them is gone.</summary>
    internal sealed class Handover : MonoBehaviour
    {
        internal static string Waiting => Heli.Key + " handover";
        internal static string Taken => Heli.Key + " handover taken";

        private IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(5f);
            for (int i = 0; i < 60; i++) yield return null;      // frames too: loading can take all of the 5 s
            if (name != Taken) Registry.Remove();
            while (Dress.AnyFlying()) yield return new WaitForSecondsRealtime(5f);
            Dress.Free(); Model.Unload();
            Destroy(gameObject);
        }
    }
}
