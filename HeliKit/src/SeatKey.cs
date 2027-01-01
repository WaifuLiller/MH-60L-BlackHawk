using System;
using System.Linq;
using UnityEngine;

namespace HeliKit
{
    /// <summary>A key, mouse button or controller button of the player's choice that goes to the gunner's seat and back, beside holding Switch View. Written to the settings as: Key | G | Control Shift, or as PadInput writes a controller's.</summary>
    internal sealed partial class SeatKey
    {
        internal KeyCode Key; internal bool Control, Shift, Alt; internal PadInput Pad; private bool was;
        /// <summary>null: none.</summary>
        internal static SeatKey Now;

        public override string ToString() => Pad != null ? Pad.ToString() : $"Key | {Key} |{(Control ? " Control" : "")}{(Shift ? " Shift" : "")}{(Alt ? " Alt" : "")}";
        internal string Called => Pad != null ? Pad.Any ? "Right stick click, any gamepad" : $"{Pad.Device}: {Pad.Called}" : $"{(Control ? "Ctrl + " : "")}{(Shift ? "Shift + " : "")}{(Alt ? "Alt + " : "")}{Key}";

        internal static SeatKey Read(string s)
        {
            string[] p = (s ?? "").Split('|').Select(x => x.Trim()).ToArray();
            if (p.Length == 3 && p[0] == "Key") { if (!Enum.TryParse(p[1], out KeyCode k) || !Takes(k)) return null; string[] with = p[2].Split(' '); return new SeatKey { Key = k, Control = with.Contains("Control"), Shift = with.Contains("Shift"), Alt = with.Contains("Alt") }; }
            PadInput pad = PadInput.Read(s); return pad == null ? null : new SeatKey { Pad = pad };
        }

        /// <summary>Not the two mouse buttons that fire and click, nor Escape and F1, which shut windows; a controller's have their own names.</summary>
        internal static bool Takes(KeyCode k) => k != KeyCode.None && k != KeyCode.Mouse0 && k != KeyCode.Mouse1 && k != KeyCode.Escape && k != KeyCode.F1 && k < KeyCode.JoystickButton0;

        /// <summary>What was pressed in the settings window, or null.</summary>
        internal static SeatKey From(Event e)
        {
            KeyCode k = e.type == EventType.KeyDown ? e.keyCode : e.type == EventType.MouseDown ? KeyCode.Mouse0 + e.button : KeyCode.None;
            return Takes(k) ? new SeatKey { Key = k, Control = e.control, Shift = e.shift, Alt = e.alt } : null;
        }

        /// <summary>Only the moment it goes down, also where it began while it may do nothing.</summary>
        internal bool Fresh(bool down) { bool now = down && !was; was = down; return now; }
    }
}
