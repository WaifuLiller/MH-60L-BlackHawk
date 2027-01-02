using System;
using UnityEngine;

namespace HeliKit
{
    /// <summary>The player's own cabin doors, each for itself by its switch in the cockpit, both by a key. The same choice as a click in the aircraft menu, kept the same way. Sides as bits: 1 right, 2 left.</summary>
    internal static partial class CabinDoors
    {
        /// <summary>Was the key pressed just now. null: there is none.</summary>
        internal static Func<bool> Key;

        private static HeliBody Own => GameManager.GetLocalAircraft(out Aircraft a) && a != null && !a.disabled && a.TryGetComponent(out HeliBody b) ? b : null;
        /// <summary>Which are open or opening, and which have to stay so.</summary>
        internal static int Open { get { HeliBody b = Own; return b != null ? b.OpenDoors : 0; } }
        internal static int Held { get { HeliBody b = Own; return b != null ? b.HeldDoors : 0; } }

        /// <summary>The other way with this door.</summary>
        internal static void Turn(int side) { HeliBody b = Own; if (b != null) Set(b, b.OpenDoors ^ side); }

        /// <summary>By the key, both: not while a menu, the big map or the chat has the keys.</summary>
        internal static void Press(HeliBody b)
        {
            if (b.Craft.disabled || Cursor.visible || !Application.isFocused || !GameManager.flightControlsEnabled || DynamicMap.mapMaximized) return; Set(b, DoorSteps.Together(b.OpenDoors, b.HeldDoors));
        }
        private static void Set(HeliBody b, int open)
        {
            bool any = false; for (int side = Right; side <= Left; side++)
            {
                if (((b.OpenDoors ^ open) & ~b.HeldDoors & side) == 0) continue;      // as it is, or ropes or men in it: it stays open
                SkinTable.Choice c = SkinTable.Find(Choice(side)); if (c != null && SkinTable.Take(c, (open & side) != 0 ? 0 : 1)) any = true;
            }
            if (any) SkinMode.Save?.Invoke();
        }
    }
}
