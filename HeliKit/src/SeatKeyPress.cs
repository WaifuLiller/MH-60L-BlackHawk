using NuclearOption.MissionEditorScripts;
using System.Collections.Generic;
using Rewired;
using UnityEngine;

namespace HeliKit
{
    internal sealed partial class SeatKey
    {
        private static bool With(bool want, KeyCode left, KeyCode right) => !want || Input.GetKey(left) || Input.GetKey(right);
        private bool Pressed() => Pad != null ? Fresh(Pad.Held(ClickPad.Pads)) : Input.GetKeyDown(Key) && With(Control, KeyCode.LeftControl, KeyCode.RightControl) && With(Shift, KeyCode.LeftShift, KeyCode.RightShift) && With(Alt, KeyCode.LeftAlt, KeyCode.RightAlt);

        private const string View = "Switch View"; private bool same; private float asked = -1f;
        /// <summary>He chose the very key that is Switch View already. Looked up once a second: he may change the game's keys too.</summary>
        private bool Same { get { if (asked < 0f || Time.unscaledTime - asked > 1f) { asked = Time.unscaledTime; same = Look(); } return same; } }
        private bool Look()
        {
            if (!ReInput.isReady || GameManager.playerInput == null) return false; if (Pad != null) return ClickPad.Does(Pad, View);
            int button = Key - KeyCode.Mouse0, id = -1; if (button >= 0) { IList<ControllerElementIdentifier> of = ReInput.controllers.Mouse.ButtonElementIdentifiers; if (button < of.Count) id = of[button].id; }
            foreach (ControllerMap map in GameManager.playerInput.controllers.maps.GetAllMaps(button >= 0 ? ControllerType.Mouse : ControllerType.Keyboard)) foreach (ActionElementMap a in map.ElementMapsWithAction(View, false)) if (button >= 0 ? a.elementIdentifierId == id : a.keyCode == Key) return true;
            return false;
        }

        /// <summary>Holding Switch View is ours only while he has no key of his own; with one it is the game's again and opens its camera menu. On the same key the hold stays ours, and the press is left to the game.</summary>
        internal static bool HoldIsOurs => Now == null || Now.Same;

        /// <summary>Every frame, before the game looks at Switch View. A button that clicks in the cockpit clicks while a control is pointed at.</summary>
        internal static void Step(CameraStateManager cam)
        {
            if (Now == null || !Now.Pressed() || !GunSeat.Holds(cam)) return;
            if (Cursor.visible || !Application.isFocused || !GameManager.flightControlsEnabled || DynamicMap.mapMaximized || RadialMenuMain.IsInUse() || InputFieldChecker.InsideInputField) return;
            if (Now.Same || Now.Pad != null && ClickPad.Points) return;
            GunSeat.Hold(cam);
        }
    }
}
