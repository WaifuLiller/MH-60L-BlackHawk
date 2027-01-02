using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// On the start-up's sound source. The game plays the clip when the engines are switched on and slower than 0.3 of their speed, and only stops it when one fails. Ours lasts half a minute with the APU and the
    /// engine winding up in it, so it has to begin with the cockpit's start-up film, at its first sample, and die away when the engines are switched off again.
    /// A helicopter appears with its engines on, and the cockpit (BootHandler) switches them off a few frames later until the first throttle: that first go is kept silent.
    /// </summary>
    internal sealed class StartSound : MonoBehaviour
    {
        public Aircraft Craft; public AudioSource Source; public TurbineEngine Engine; public float Full;      // set on the model, copied with every helicopter
        private const float Dies = 2.5f, Appears = 1.5f;      // s
        private const float Quiet = 0.3f, From = 18f, To = 33f;      // the rotor's share of its loudness until From, all of it at To (s into the clip)
        private float left = 1f, age; private bool settled, was;
        private float clock, at; private bool heard, dropped;      // for the log: the game's time since it began, and how far it has played

        /// <summary>How much of the rotor is to be heard: it comes up to speed meanwhile, with flat blades, and would hide the engines.</summary>
        internal float Rotor
        {
            get
            {
                if (Source == null || Craft == null || !settled || !Craft.Ignition || !Source.isPlaying) return 1f;
                return Mathf.Lerp(Quiet, 1f, Mathf.SmoothStep(0f, 1f, (Source.time - From) / (To - From)));
            }
        }

        private void Update()
        {
            if (Craft == null || Source == null) return;
            Watch(); bool on = Craft.Ignition, back = on && !was; was = on;
            if (!settled)
            {
                age += Time.deltaTime; bool stays = on && age >= Appears;
                if (on && !stays) { Source.volume = 0f; return; }
                settled = true; if (!on) { if (Source.isPlaying) Source.Stop(); } else if (Source.isPlaying) Source.timeSamples = 0;
                Whole(); return;
            }
            if (!Source.isPlaying) { if (left < 1f) Whole(); return; }
            if (back && left < 1f && (Engine == null || Engine.RPMRatio < 0.3f)) { Source.timeSamples = 0; Whole(); return; }      // a new start, not the old one going on
            float now = on ? Mathf.Min(left + Time.deltaTime / 0.5f, 1f) : left - Time.deltaTime / Dies; if (now == left) return;
            left = now; if (left <= 0f) { Source.Stop(); Whole(); return; }
            Source.volume = Full * left * left;
        }

        /// <summary>Says in the log when the player's own start is dropped by the game's limit of sounds, stopped before its end, or has run away from the game's time.</summary>
        private void Watch()
        {
            if (!settled || Craft.Player == null || !GameManager.GetLocalAircraft(out Aircraft mine) || mine != Craft) return;
            bool plays = Source.isPlaying; float now = plays ? Source.time : at;
            if (plays && (!heard || now < at - 0.5f)) { heard = true; dropped = false; clock = now; Heli.Log.LogInfo($"{Heli.Key}: start-up sound begins, loudness {Source.volume:0.00}, importance {Source.priority}."); }
            else if (!plays && heard) { heard = false; Heli.Log.LogInfo($"{Heli.Key}: start-up sound over at {at:0.0} of {(Source.clip != null ? Source.clip.length : 0f):0.0} s, {clock:0.0} s by the game's time, engines {(Craft.Ignition ? "on" : "off")}."); return; }
            if (!heard) return;
            clock += Time.deltaTime; at = now; bool gone = Source.isVirtual; if (gone == dropped) return;
            dropped = gone; Heli.Log.LogInfo($"{Heli.Key}: start-up sound {(gone ? "dropped by the game" : "heard again")} at {at:0.0} s, loudness {Source.volume:0.00}.");
        }

        private static readonly System.Collections.Generic.List<StartSound> all = new System.Collections.Generic.List<StartSound>();
        private void OnEnable() => all.Add(this);
        private void OnDisable() => all.Remove(this);
        internal static StartSound Of(Aircraft a) { foreach (StartSound s in all) if (s.Craft == a) return s; return null; }
        /// <summary>The start as the cockpit's: from the first sample, heard at once.</summary>
        internal void Begin() { settled = true; was = Craft.Ignition; if (Source.isPlaying) Source.timeSamples = 0; Whole(); }

        private void Whole() { left = 1f; Source.volume = Full; }
    }
}
