using System;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// The helicopter used to go by another key, its mod by another id and its settings by another heading. What players kept under those is still read: their settings once, missions each time they are opened. The old names stand nowhere else.
    /// </summary>
    internal static class OldName
    {
        /// <summary>Set beside Heli.Key. No Key: there is no old name.</summary>
        internal static string Key, Id, Heading, NewHeading;

        /// <summary>Before the first setting is read. Only while there is no file under the new name; the old one stays as it is, for somebody who goes back to the former version.</summary>
        internal static void Settings(ConfigFile to)
        {
            string old = Path.Combine(Path.GetDirectoryName(to.ConfigFilePath), Id + ".cfg"); if (File.Exists(to.ConfigFilePath) || !File.Exists(old)) return;
            try
            {
                File.WriteAllLines(to.ConfigFilePath, File.ReadAllLines(old).Select(l => l.Trim() == "[" + Heading + "]" ? "[" + NewHeading + "]" : l).ToArray()); to.Reload();
                Heli.Log.LogInfo($"{Heli.Key}: your settings were taken over from {Path.GetFileName(old)}.");
            }
            catch (Exception e) { Heli.Log.LogWarning($"{Heli.Key}: the settings in {Path.GetFileName(old)} could not be taken over, so all are as they come: {e.Message}"); }
            // Liveries already made ready for the graphics card: the same pictures, so not once more.
            try { foreach (string f in Directory.GetFiles(Paths.CachePath, Key + "_livery_*.bin")) { string n = Path.Combine(Paths.CachePath, Heli.Key + Path.GetFileName(f).Substring(Key.Length)); if (File.Exists(n)) File.Delete(f); else File.Move(f, n); } }
            catch (Exception) { }      // they are made anew
        }

        /// <summary>A mission's text with the helicopter, its guns and its men under their names of today. Whole names in quotes only, so nobody's own words are touched.</summary>
        internal static string Today(string json) => Key == null || json == null || json.IndexOf("\"" + Key, StringComparison.Ordinal) < 0 ? json : json.Replace("\"" + Key + "\"", "\"" + Heli.Key + "\"").Replace("\"" + Key + "_", "\"" + Heli.Key + "_");

        /// <summary>A helicopter under the old name is in the game's lists: an old file is there too, or one has just been replaced by a hot reload and goes by itself.</summary>
        internal static bool Beside => Key != null && Encyclopedia.Lookup != null && Encyclopedia.Lookup.ContainsKey(Key);

        /// <summary>A file of the former version still lying beside this one has its own id, so the loader starts both: two of the same helicopter in the menu. It is sent away the way a hot reload does it, and takes its helicopter along within seconds.</summary>
        internal static void Retire()
        {
            foreach (BaseUnityPlugin p in Resources.FindObjectsOfTypeAll<BaseUnityPlugin>())      // the loaders hide their mods, and FindObjectsByType passes over what is hidden
                if (MetadataHelper.GetMetadata(p) is BepInPlugin m && m.GUID == Id) { Heli.Log.LogWarning($"{Heli.Key}: an old version ({m.Version}) of this mod is installed as well. It has been switched off; please delete its file: {(string.IsNullOrEmpty(p.Info?.Location) ? "look in BepInEx\\plugins and BepInEx\\scripts" : p.Info.Location)}"); UnityEngine.Object.Destroy(p); }
        }
    }

    /// <summary>Every mission, the game's, the player's and the workshop's, is read here.</summary>
    [HarmonyPatch(typeof(MissionSaveLoad), nameof(MissionSaveLoad.TryReadJson))]
    internal static class OldMissions
    {
        private static void Prefix(ref string json) => json = OldName.Today(json);
    }
}
