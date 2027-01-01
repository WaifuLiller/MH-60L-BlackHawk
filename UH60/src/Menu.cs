using System;
using System.Collections.Generic;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using UnityEngine;

namespace UH60
{
    /// <summary>
    /// Where a setting stands in the settings window (F1). Only there: the settings file keeps its sections and names, so nobody's values are lost.
    /// Headings come in the order in which their first setting is bound, rows in the order they are bound. A heading that starts with Debug is folded away until the button is pressed.
    /// </summary>
    internal static class Menu
    {
        internal const string Craft = "Helicopter", Cockpit = "Cockpit", Clicking = "Cockpit clicking", Seat = "Gunner's seat", Online = "Multiplayer", Keys = "Keybinds";
        internal const string Debug = "Debug", DebugCockpit = "Debug: cockpit", DebugFlight = "Debug: flight", DebugRopes = "Debug: fast ropes", DebugOther = "Debug: other";
        private const string Window = "com.bepis.bepinex.configurationmanager";
        private static readonly List<ConfigurationManagerAttributes> folded = new List<ConfigurationManagerAttributes>();
        private static ConfigEntry<bool> open; private static int row;

        /// <summary>group null: never shown, the mod keeps it for itself.</summary>
        internal static ConfigDescription Row(string group, string text, AcceptableValueBase range = null, string name = null, Action<ConfigEntryBase> draw = null)
        {
            var a = new ConfigurationManagerAttributes { Category = group, DispName = name, Order = --row, CustomDrawer = draw };
            if (group == null) a.Browsable = false; else if (group.StartsWith(Debug + ":")) { a.Browsable = false; folded.Add(a); }
            return new ConfigDescription(text, range, a);
        }

        /// <summary>The button that folds the debug settings out. Bind it before the first of them, and call Fold after the last.</summary>
        internal static ConfigEntry<bool> Button(ConfigFile file)
        {
            ConfigDescription d = Row(Debug, "Shows the tuning, test and log settings in the F1 menu.", null, null, Draw); var a = (ConfigurationManagerAttributes)d.Tags[0]; a.HideSettingName = a.HideDefaultButton = true;
            return open = file.Bind(Debug, "Show debug settings", false, d);
        }

        internal static void Fold() { foreach (ConfigurationManagerAttributes a in folded) a.Browsable = open.Value; }

        private static void Draw(ConfigEntryBase e)
        {
            if (!GUILayout.Button(new GUIContent(open.Value ? "Hide debug settings" : $"Show debug settings ({folded.Count})", "Tuning, tests and logs. Not needed for flying."), GUILayout.ExpandWidth(true))) return;
            open.Value = !open.Value; Fold();
            // The window copied the rows when it was opened: it has to read them again.
            var window = Chainloader.PluginInfos[Window].Instance; window.GetType().GetMethod("BuildSettingList").Invoke(window, null);
        }
    }
}
