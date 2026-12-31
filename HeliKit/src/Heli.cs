using System;
using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;

namespace HeliKit
{
    /// <summary>What the mod using the kit is called and how it sits; set by the mod before Registry.Register.</summary>
    internal static class Heli
    {
        internal static string Key, Name, Code, Description, BaseKey;
        internal static Vector3 Fit;              // model space to root space
        internal static int PrefabHash;           // each mod its own; the next free one is taken when another unit has it
        internal static ManualLogSource Log;
        internal static string Folder => Key;      // under BepInEx\config

        /// <summary>The mod's own numbers for the definition (size, price, speeds), on top of a copy of the base aircraft's.</summary>
        internal static Action<AircraftDefinition> Define;

        /// <summary>One of ours. By its definition, not by our component: after a hot reload the old build's aircraft still fly.</summary>
        internal static bool Is(Unit u) => u != null && u.definition != null && u.definition.jsonKey == Key;

        private static readonly HashSet<string> said = new HashSet<string>();
        /// <summary>For things that would otherwise fill the log every frame.</summary>
        internal static void WarnOnce(string text) { if (said.Add(text)) Log.LogWarning(text); }
    }
}
