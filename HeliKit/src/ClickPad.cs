using System;
using System.Collections.Generic;
using Rewired;
using UnityEngine;

namespace HeliKit
{
    /// <summary>Controllers, sticks and throttles for the cockpit's dot, read through the game's own Rewired.</summary>
    internal static class ClickPad
    {
        internal static PadInput Button; internal static PadStick Stick;

        private sealed class Pad : IPad
        {
            internal readonly Joystick J; internal Pad(Joystick j) { J = j; Id = j.deviceInstanceGuid; Name = string.IsNullOrEmpty(j.hardwareName) ? j.name : j.hardwareName; Buttons = j.buttonCount; Axes = j.axisCount; RightStick = -1; if (j.ImplementsTemplate(GamepadTemplate.typeGuid)) for (int i = 0; i < Buttons && RightStick < 0; i++) if (Array.IndexOf(rightStick, Called(false, i)) >= 0) RightStick = i; }
            private static readonly string[] rightStick = { "Right Stick Button", "R3", "R3 button", "RSB" };      // what Rewired calls it on the gamepads it knows
            public Guid Id { get; } public string Name { get; } public int Buttons { get; } public int Axes { get; } public int RightStick { get; }
            public bool Button(int i) => J.GetButton(i); public float Axis(int i) => J.GetAxisRaw(i);
            public string Called(bool axis, int i) { IList<ControllerElementIdentifier> of = axis ? J.AxisElementIdentifiers : J.ButtonElementIdentifiers; return i < of.Count && of[i] != null ? of[i].name : (axis ? "Axis " : "Button ") + (i + 1); }
        }

        private static readonly List<IPad> pads = new List<IPad>(); private static float look = -1f;
        /// <summary>What is plugged in; looked up once a second.</summary>
        internal static List<IPad> Pads
        {
            get
            {
                if (!ReInput.isReady) { pads.Clear(); return pads; } if (Time.unscaledTime < look && Time.unscaledTime > look - 2f) return pads; look = Time.unscaledTime + 1f;
                IList<Joystick> now = ReInput.controllers.Joysticks; bool same = now.Count == pads.Count; for (int i = 0; same && i < pads.Count; i++) same = ((Pad)pads[i]).J == now[i];
                if (!same) { pads.Clear(); foreach (Joystick j in now) pads.Add(new Pad(j)); } return pads;
            }
        }

        private static readonly List<ActionElementMap> silent = new List<ActionElementMap>(); private static bool muted;
        /// <summary>While a control is pointed at, the chosen button does nothing else in the game. Never in the middle of a press: a gun that fires goes on until the button is let go, and a click does not end as a shot.</summary>
        internal static void Mute(bool want, bool held)
        {
            if (want == muted || held) return; if (!want) { Unmute(); return; } muted = true; if (Button == null) return;
            if (Button.Any) { foreach (IPad g in Pads) if (g.RightStick >= 0) Silence((Pad)g, false, g.RightStick); } else if (Button.On(Pads) is Pad p) Silence(p, Button.IsAxis, Button.Index);
        }
        /// <summary>Does this button do that in the game as well. Also while it is silenced.</summary>
        internal static bool Does(PadInput b, string action)
        {
            foreach (IPad g in Pads)
            {
                int i = b.Any ? g.RightStick : b.On(Pads) == g ? b.Index : -1; var p = (Pad)g; IList<ControllerElementIdentifier> of = b.IsAxis ? p.J.AxisElementIdentifiers : p.J.ButtonElementIdentifiers; if (i < 0 || i >= of.Count) continue;
                foreach (ControllerMap map in GameManager.playerInput.controllers.maps.GetMaps(p.J)) foreach (ActionElementMap a in map.ElementMapsWithAction(action, false)) if (a.elementIdentifierId == of[i].id) return true;
            }
            return false;
        }
        private static void Silence(Pad p, bool axis, int index)
        {
            IList<ControllerElementIdentifier> of = axis ? p.J.AxisElementIdentifiers : p.J.ButtonElementIdentifiers; if (index >= of.Count) return; int id = of[index].id;
            foreach (Player player in ReInput.players.AllPlayers) foreach (ControllerMap map in player.controllers.maps.GetMaps(p.J)) foreach (ActionElementMap a in map.AllMaps) if (a.enabled && a.elementIdentifierId == id) { a.enabled = false; silent.Add(a); }
        }
        /// <summary>A control in the cockpit is pointed at.</summary>
        internal static bool Points => muted;
        internal static void Unmute() { foreach (ActionElementMap a in silent) a.enabled = true; silent.Clear(); muted = false; }
    }
}
