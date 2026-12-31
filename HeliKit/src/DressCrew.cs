using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HeliKit
{
    internal static partial class Dress
    {
        internal static bool Gunners = true;           // still figures on the gunner seats; they can't be hit
        internal static float PelvisUp = 0.03f;         // how far a figure's hips are above a seat marker
        internal static Vector3? ScreenAt;              // middle of the target screen; null: as far from the eye as on the base
        internal static float ScreenSize = 1f;          // times the base's
        internal static string Stick, Collective;       // pieces that move with the player's hands, when the model has them apart
        internal static float DownwashThrust;           // N at which the dust is at its thickest; 0: the base's

        /// <summary>
        /// The player on the pilot's side, the base's second man beside him. The screen, the warning lights, the stick and the collective keep their place in front of the player's eye; the head-up
        /// display hangs on that eye by itself. Nobody has an ejection seat: they climb out, and nothing is blown off first.
        /// </summary>
        /// <summary>The gunners' renderers, for the detail levels.</summary>
        private static readonly List<Renderer> figures = new List<Renderer>();

        private static void Crew(Aircraft craft, Before before)
        {
            Transform cockpit = craft.cockpit.transform; Model.Mark mine = Mark("eye_pilot") ?? throw new Exception("no place for eye_pilot");
            Vector3 at = World(mine.At), shift = at - before.Eye;
            foreach (var c in before.Cockpit) { c.t.SetParent(cockpit, true); c.t.SetPositionAndRotation(c.at + shift, c.turn); }
            // Not on the figure's head as before: that one nods with its animation.
            var eye = new GameObject(Heli.Key + " eye").transform; eye.SetParent(cockpit, false); eye.SetPositionAndRotation(at, mine.Turn); craft.cockpitViewPoint = eye;
            Renderer screen = craft.targetCam != null ? craft.targetCam.targetScreenRenderer : null;
            if (screen != null && ScreenAt.HasValue && screen.TryGetComponent(out MeshFilter shape) && shape.sharedMesh != null)
            {
                Transform t = screen.transform; t.localScale = Vector3.one * ScreenSize; t.position = World(ScreenAt.Value) - t.rotation * (shape.sharedMesh.bounds.center * ScreenSize);
            }
            Cockpit hands = craft.GetComponentInChildren<Cockpit>(true);
            if (hands.joysticks.Length > 0) Grip(Stick, hands.joysticks[0].transform);
            if (hands.throttles.Length > 0) Grip(Collective, hands.throttles[0].transform);

            string[] seats = { "eye_pilot", "eye_copilot" };
            for (int i = 0; i < craft.pilots.Length && i < seats.Length; i++)
            {
                Pilot p = craft.pilots[i]; Model.Mark seat = Mark(seats[i]); if (seat == null) { Heli.Log.LogWarning($"{Heli.Key}: no place for {seats[i]}."); continue; }
                Transform t = p.transform; t.SetParent(cockpit, true); t.SetPositionAndRotation(World(seat.At) - before.FromPilot, Quaternion.identity);
                p.unitPart = craft.cockpit; p.pilotType = Pilot.PilotType.Helo; p.ejectionSeat = false;
                p.exitDirection = seat.At.x > 0f ? Pilot.ExitDirection.Right : Pilot.ExitDirection.Left;
                foreach (MeshCollider c in t.GetComponentsInChildren<MeshCollider>(true)) UnityEngine.Object.DestroyImmediate(c);      // the ejection seat's
            }
            foreach (Canopy c in craft.GetComponentsInChildren<Canopy>(true)) { c.ejectionTransform = null; c.canopyHinges = new Canopy.CanopyHinge[0]; }
            foreach (RotorShaft r in craft.GetComponentsInChildren<RotorShaft>(true)) r.detachOnEject = false;

            // The figure is the skinned mesh and its bones, side by side under one object that animates them.
            Renderer skin = craft.pilots[craft.pilots.Length - 1].skinnedMeshRenderer; Transform figure = skin != null ? skin.transform.parent : null; if (!Gunners || figure == null || Rig.Has("gunner")) return;      // the model's own take their place in Draw
            foreach (string n in new[] { "gunner_L", "gunner_R" })
            {
                Model.Mark seat = Mark(n); if (seat == null) continue;
                Transform g = UnityEngine.Object.Instantiate(figure.gameObject, Host(seat.Part).transform).transform; g.name = Heli.Key + " " + n;
                g.SetPositionAndRotation(World(seat.At) + Vector3.up * PelvisUp, seat.Turn); figures.AddRange(g.GetComponentsInChildren<Renderer>(true));
            }
        }

        private static void Grip(string piece, Transform moves)
        {
            Model.Piece p = string.IsNullOrEmpty(piece) ? null : Model.Pieces.FirstOrDefault(x => Plain(x.Name) == piece); if (p == null || moves == null) return;
            moves.position = World(p.At); riders[piece] = moves;
        }

        /// <summary>The base's lamps (left, right, tail, then its two spotlights) at our places, on the parts those are on.</summary>
        private static void Lights(Aircraft craft)
        {
            if (Lamps.Fit(craft, Host)) return;
            NavLights lamps = craft.GetComponentInChildren<NavLights>(true); if (lamps == null) return;
            var free = new List<string> { "landing_light", "search_light" };
            foreach (NavLights.NavLight l in lamps.navLights)
            {
                Transform first = l.objects.Where(o => o != null).Select(o => o.transform).FirstOrDefault(); if (first == null) continue;
                bool spot = first.GetComponent<Light>() != null; string name;      // the position lights have theirs on a child, or none
                if (spot) { if (free.Count == 0) continue; name = free[0]; free.RemoveAt(0); }
                else name = Mathf.Abs(Side(l)) < 0.3f ? "nav_tail" : Side(l) < 0f ? "nav_L" : "nav_R";
                Model.Mark at = Mark(name); if (at == null) { Heli.Log.LogWarning($"{Heli.Key}: no place for {name}."); continue; }
                AeroPart on = Host(at.Part);
                if (l.renderer != null) { l.renderer.transform.SetParent(on.transform, true); l.renderer.transform.SetPositionAndRotation(World(at.At), Quaternion.identity); }
                foreach (GameObject o in l.objects) if (o != null) { if (l.renderer == null) o.transform.SetParent(on.transform, true); if (spot) o.transform.SetPositionAndRotation(World(at.At), at.Turn); else o.transform.position = World(at.At); }
                l.part = on;
            }
        }

        // By the part it was on: that one has already been moved, but never to the other side.
        private static float Side(NavLights.NavLight l) => l.part != null ? l.part.transform.position.x : l.renderer.transform.position.x;

        /// <summary>Heat, shimmer and engine fires at our exhausts.</summary>
        private static void Exhausts(Aircraft craft)
        {
            TurbineEngine[] engines = craft.GetComponentsInChildren<TurbineEngine>(true);
            foreach (TurbineEngine t in engines)
            {
                bool right = t.transform.position.x > 0f; Model.Mark at = Mark(right ? "exhaust_R" : "exhaust_L"); if (at == null) continue;
                Transform on = Host(at.Part).transform; Vector3 p = World(at.At);
                if (t.IRSourceTransform != null) { t.IRSourceTransform.SetParent(on, true); t.IRSourceTransform.SetPositionAndRotation(p, at.Turn); }
                foreach (ParticleSystem s in t.heatHazeParticles) if (s != null) { s.transform.SetParent(on, true); s.transform.SetPositionAndRotation(p, at.Turn); }
                if (t.failureTransform == null) continue;
                // The game's flames start 0.8 m ahead of this and fly backwards from there: outside the pipe, and turned round.
                t.failureTransform.SetPositionAndRotation(p + at.Turn * Vector3.forward * 0.7f, at.Turn * Quaternion.Euler(0f, 180f, 0f));
                if (!OpenEngine.HasValue) continue; var bare = OpenEngine.Value; float s_ = right ? 1f : -1f; Vector3 way = World(new Vector3(s_ * bare.Way.x, bare.Way.y, bare.Way.z)) - World(Vector3.zero), end = World(new Vector3(s_ * bare.At.x, bare.At.y, bare.At.z));
                Transform owner = t.failureTransform.parent; var e = t.gameObject.AddComponent<EngineFire>(); e.Exhaust = Host(at.Part); e.At = t.failureTransform; e.Bare = owner.InverseTransformPoint(end); e.BareTurn = Quaternion.Inverse(owner.rotation) * Quaternion.LookRotation(-way, Vector3.up);
            }
            if (!OneEngine || engines.Length < 2) return;
            TurbineEngine gone = engines.First(t => t.transform.position.x > 0f); GameObject g = gone.gameObject;
            GameObject[] Without(GameObject[] a) => a.Where(x => x != g).ToArray();
            foreach (Transmission t in craft.GetComponentsInChildren<Transmission>(true)) t.powerSources = Without(t.powerSources);
            foreach (PowerSupply s in craft.GetComponentsInChildren<PowerSupply>(true)) s.powerSources = Without(s.powerSources);
            foreach (Cockpit c in craft.GetComponentsInChildren<Cockpit>(true)) c.engineSources = Without(c.engineSources);
            foreach (ParticleSystem s in gone.heatHazeParticles) if (s != null) UnityEngine.Object.DestroyImmediate(s.gameObject);
            UnityEngine.Object.DestroyImmediate(gone);
        }

        private static void Others(Aircraft craft)
        {
            foreach (FlareEjector f in craft.GetComponentsInChildren<FlareEjector>(true))
                foreach (var p in f.ejectionPoints)
                {
                    Model.Mark at = Mark(p.transform.name.EndsWith("R", StringComparison.Ordinal) ? "flare_R" : "flare_L"); if (at == null) continue;
                    AeroPart on = Host(at.Part); p.transform.SetParent(on.transform, true); p.transform.SetPositionAndRotation(World(at.At), at.Turn); p.part = on;
                }
            TargetCam cam = craft.GetComponentInChildren<TargetCam>(true);
            if (cam != null)
            {
                // The game turns the front and rear ones itself, straight ahead and straight back.
                void Put(Transform t, string mark) { Model.Mark at = Mark(mark); if (t != null && at != null) t.SetPositionAndRotation(World(at.At), at.Turn); }
                Put(cam.camMountForward, "cam_target"); Put(cam.camMountLanding, "cam_landing"); Put(cam.camMountRear, "cam_rear");
            }
            if (DownwashThrust > 0f) foreach (Downwash d in craft.GetComponentsInChildren<Downwash>(true)) foreach (var s in d.downwashSources) s.maxThrust = DownwashThrust;
            // Ladder and chocks made for the base aircraft.
            foreach (GameObject g in craft.groundEquipment) if (g != null) UnityEngine.Object.DestroyImmediate(g);
            craft.groundEquipment = new GameObject[0];
            if (!KeepJammer) foreach (RadarJammer j in craft.GetComponentsInChildren<RadarJammer>(true)) UnityEngine.Object.DestroyImmediate(j);
        }
    }
}
