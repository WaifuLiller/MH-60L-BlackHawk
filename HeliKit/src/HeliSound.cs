using System;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// The helicopter's own rotor and engine sounds in the places where the base aircraft has its: snd_heli_out, _in, _far, _turbine, _start.wav. Each is optional: without the file the base's stays.
    /// The game goes on setting pitch and loudness by the rotor's and engines' speed; on top of that the rotor gets louder with its load, and snd_heli_slap.wav, the hard slap of the blades, comes in when a blade meets the
    /// wake of the one before. All rotor files are whole numbers of blade beats of Beat samples, so that slap and rotor stay on one beat.
    /// </summary>
    internal static class HeliSound
    {
        internal const int Beat = 2790;                      // samples from one blade to the next at 48 kHz: 17.2 a second, 258 rpm with four blades
        /// <summary>The game counts the rotor's speed against 1.06 of the normal one, and its governor holds about 1.015 of it in flight: this makes ours play at their own pitch then.</summary>
        private const float Steady = 1.06f / 1.015f;
        internal static float RotorOut, RotorIn, Slap, Turbine;      // loudness; 0 keeps the base's
        internal static float SlapAlways;                      // share of the slap that is there in all flight, heard from ahead; 0: only when the wake is hit
        internal static float Start = 1f;                      // loudness of the start-up, times the base's
        internal static float RotorRange, TurbineRange;      // m up to which it is at full loudness; 0 keeps the base's

        internal static void Fit(Aircraft craft, AircraftDefinition basis, AircraftDefinition def, Encyclopedia e)
        {
            RotorShaft s = craft.GetComponentInChildren<RotorShaft>(true); AudioSource r = s.rotorSource; string done = "";
            AudioClip Own(string name) { AudioClip c = Files.Has($"snd_heli_{name}.wav") ? Sounds.Clip($"snd_heli_{name}.wav") : null; if (c != null) done += " " + name; return c; }

            // The base's rotor, engines and far sound go through a channel of the mixer that is 3 dB down and is pushed down further while heavy sounds play. Its start-up goes to the full one, with the same dulling in the
            // cockpit: ours all do. And of the 64 sounds the game can play at once these are not the first to be dropped.
            UnityEngine.Audio.AudioMixerGroup full = null; foreach (TurbineEngine t in craft.GetComponentsInChildren<TurbineEngine>(true)) if (t.startupAudio != null && t.startupAudio.outputAudioMixerGroup != null) full = t.startupAudio.outputAudioMixerGroup;
            void Loud(AudioSource a) { if (full != null) a.outputAudioMixerGroup = full; a.priority = Mathf.Min(a.priority, 64); }

            AudioClip outside = Own("out"), inside = Own("in"), slap = Own("slap"), far = Own("far"), turbine = Own("turbine"), start = Own("start");
            // One number sets the pitch of both: ours play as they are at the rotor's normal speed. So both or none.
            if (outside != null && inside != null)
            {
                s.exteriorSound = outside; s.interiorSound = inside; r.clip = outside; Loud(r); s.pitch = Steady; if (RotorRange > 0f) r.minDistance = RotorRange;
                var v = s.gameObject.AddComponent<RotorVoice>(); v.Shaft = s; v.Rotor = r; v.Out = RotorOut > 0f ? RotorOut : s.volume; v.In = RotorIn > 0f ? RotorIn : s.volume; s.volume = v.Out;
                if (slap != null && Slap > 0f) { v.Slap = Like(r, slap); v.Loud = Slap; v.Always = SlapAlways; }
            }
            if (far != null) { craft.distantAudio.clip = far; Loud(craft.distantAudio); }
            AudioSource once = null;      // both engines share it
            foreach (TurbineEngine t in craft.GetComponentsInChildren<TurbineEngine>(true))
            {
                // Pitch 0: the base's engines sound lower the more they give, up to a third; a real one keeps its speed, and its sound only grows.
                if (turbine != null) { AudioSource a = t.GetComponent<AudioSource>(); a.clip = turbine; Loud(a); t.pitch = 0f; if (Turbine > 0f) t.volume = Turbine; if (TurbineRange > 0f) a.minDistance = TurbineRange; }
                if (start != null && t.startupAudio != null) { t.startupAudio.clip = start; if (once != t.startupAudio) t.startupAudio.volume = Mathf.Min(t.startupAudio.volume * Start, 1f); once = t.startupAudio; }
            }
            Heli.Log.LogInfo($"{Heli.Key}: own helicopter sounds:{(done == "" ? " none" : done)}, mixer channel {(full != null ? full.name : "as the base")}.");
        }

        private static AudioSource Like(AudioSource r, AudioClip clip)
        {
            AudioSource a = r.gameObject.AddComponent<AudioSource>(); a.playOnAwake = false; a.loop = true; a.clip = clip; a.volume = 0f;
            a.outputAudioMixerGroup = r.outputAudioMixerGroup; a.spatialBlend = r.spatialBlend; a.spread = r.spread; a.dopplerLevel = r.dopplerLevel; a.priority = r.priority;
            a.minDistance = r.minDistance; a.maxDistance = r.maxDistance; a.rolloffMode = r.rolloffMode;
            if (r.rolloffMode == AudioRolloffMode.Custom) a.SetCustomCurve(AudioSourceCurveType.CustomRolloff, r.GetCustomCurve(AudioSourceCurveType.CustomRolloff));
            return a;
        }
    }
}
