using System;
using UnityEngine;

namespace HeliKit
{
    /// <summary>The player's own cabin doors, by the switch in the cockpit or a key. The same choice as a click in the aircraft menu, kept the same way.</summary>
    internal static class CabinDoors
    {
        internal const string Choice = "cabin_doors";
        /// <summary>Was the key pressed just now. null: there is none.</summary>
        internal static Func<bool> Key;

        private static HeliBody Own => GameManager.GetLocalAircraft(out Aircraft a) && a != null && !a.disabled && a.TryGetComponent(out HeliBody b) ? b : null;
        internal static bool Open { get { HeliBody b = Own; return b != null && (b.Open || b.Held); } }
        internal static bool Held { get { HeliBody b = Own; return b != null && b.Held; } }
        internal static void Toggle() { HeliBody b = Own; if (b != null) Switch(b); }

        /// <summary>By the key: not while a menu, the big map or the chat has the keys.</summary>
        internal static void Press(HeliBody b)
        {
            if (b.Craft.disabled || Cursor.visible || !Application.isFocused || !GameManager.flightControlsEnabled || DynamicMap.mapMaximized) return; Switch(b);
        }
        private static void Switch(HeliBody b)
        {
            SkinTable.Choice c = SkinTable.Find(Choice); if (c == null || b.Held) return;      // ropes or men in the doors: they stay open
            SkinTable.Take(c, b.Open ? 1 : 0); SkinMode.Save?.Invoke();
        }
    }
}
