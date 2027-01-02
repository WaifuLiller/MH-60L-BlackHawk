using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// What is hidden on a weapon stays hidden while the game hangs it on our helicopter. The F-4E Phantom II mod (1.5.1, Patch_Hardpoint_SpawnMount) switches every shape of every weapon on every aircraft on at that moment:
    /// our minigun showed the game's gun in it. Noted before any other mod's turn, put back after the last. Pass this class to Harmony.PatchAll.
    /// </summary>
    [HarmonyPatch(typeof(Hardpoint), nameof(Hardpoint.SpawnMount))]
    internal static class HungLooks
    {
        private struct Look { internal Renderer Of; internal bool On, Off; }
        private static readonly List<Look> looks = new List<Look>(); private static GameObject noted;

        [HarmonyPostfix, HarmonyPriority(Priority.First)]
        private static void Note(Aircraft aircraft, GameObject __result)
        {
            looks.Clear(); noted = null; if (__result == null || aircraft == null || !Registry.Mine(aircraft.definition)) return;
            noted = __result; foreach (Renderer r in __result.GetComponentsInChildren<Renderer>(true)) looks.Add(new Look { Of = r, On = r.enabled, Off = r.forceRenderingOff });
        }

        [HarmonyPostfix, HarmonyPriority(Priority.Last)]
        private static void PutBack(GameObject __result)
        {
            if (noted != null && noted == __result) foreach (Look l in looks) if (l.Of != null) { if (l.Of.enabled != l.On) l.Of.enabled = l.On; if (l.Of.forceRenderingOff != l.Off) l.Of.forceRenderingOff = l.Off; }
            looks.Clear(); if (noted != null && noted == __result) CargoLook.On(noted); noted = null;
        }
    }

    /// <summary>The helicopter has a cargo hook of its own in the belly, which is always there. The game's comes out of it on its line and is only seen while the line is out; its winch is never seen.</summary>
    internal sealed class CargoLook : MonoBehaviour
    {
        private SlingloadHook of; private Renderer[] hook, rest; private bool seen;

        internal static void On(GameObject mount)
        {
            if (!StoresSettings.HookOwn) return;
            foreach (SlingloadHook s in mount.GetComponentsInChildren<SlingloadHook>(true)) if (s.hook != null && !s.TryGetComponent(out CargoLook _)) s.gameObject.AddComponent<CargoLook>().Begin(s);
        }
        private void Begin(SlingloadHook s)
        {
            of = s; Renderer[] all = s.GetComponentsInChildren<Renderer>(true).Where(r => !(r is LineRenderer)).ToArray(); hook = all.Where(r => r.transform.IsChildOf(s.hook)).ToArray(); rest = all.Except(hook).ToArray(); if (hook.Length == 0) { hook = rest; rest = new Renderer[0]; }
            foreach (Renderer r in rest) r.forceRenderingOff = true; Show(s.deployState != SlingloadHook.DeployState.Retracted);
        }
        private void Show(bool on) { seen = on; foreach (Renderer r in hook) if (r != null) r.forceRenderingOff = !on; }
        private void LateUpdate() { bool on = of != null && of.deployState != SlingloadHook.DeployState.Retracted; if (on != seen) Show(on); }
    }
}
