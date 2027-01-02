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
        internal static bool SlowRotor;                         // the rotor at full speed as the start-up sound ends (RotorStart.cs)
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
            RotorVoice voice = null;
            if (outside != null && inside != null)
            {
                s.exteriorSound = outside; s.interiorSound = inside; r.clip = outside; Loud(r); s.pitch = Steady; if (RotorRange > 0f) r.minDistance = RotorRange;
                var v = voice = s.gameObject.AddComponent<RotorVoice>(); v.Shaft = s; v.Rotor = r; v.Out = RotorOut > 0f ? RotorOut : s.volume; v.In = RotorIn > 0f ? RotorIn : s.volume; s.volume = v.Out;
                if (slap != null && Slap > 0f) { v.Slap = Like(r, slap); v.Loud = Slap; v.Always = SlapAlways; }
            }
            if (far != null) { craft.distantAudio.clip = far; Loud(craft.distantAudio); }
            AudioSource once = null;      // both engines share it
            foreach (TurbineEngine t in craft.GetComponentsInChildren<TurbineEngine>(true))
            {
                // Pitch 0: the base's engines sound lower the more they give, up to a third; a real one keeps its speed, and its sound only grows.
                if (turbine != null) { AudioSource a = t.GetComponent<AudioSource>(); a.clip = turbine; Loud(a); t.pitch = 0f; if (Turbine > 0f) t.volume = Turbine; if (TurbineRange > 0f) a.minDistance = TurbineRange; }
                if (start != null && t.startupAudio != null) { t.startupAudio.clip = start; if (once != t.startupAudio)
                    {
                        AudioSource a = t.startupAudio; a.volume = Mathf.Min(a.volume * Start, 1f); var end = a.gameObject.AddComponent<StartSound>(); end.Craft = craft; end.Source = a; end.Engine = t; end.Full = a.volume; if (voice != null) voice.Start = end; Carry(a); a.priority = Mathf.Min(a.priority, 32);      // the base's 128 is the first to be dropped once 64 sounds play, as on a busy ship: half a minute that must not have a hole
                        if (SlowRotor) { var turn = craft.gameObject.AddComponent<RotorStart>(); turn.Craft = craft; turn.Shaft = s; turn.Engine = t; turn.Takes = start.length; }
                    }
                    once = t.startupAudio;
                }
            }
            Heli.Log.LogInfo($"{Heli.Key}: own helicopter sounds:{(done == "" ? " none" : done)}, mixer channel {(full != null ? full.name : "as the base")}.");
        }

        /// <summary>The base's start-up is heard whole up to 3 m and not at all from 8 m on: a cockpit sound. Ours is the engines themselves: half at 40 m, then half as loud at about double the distance, gone at 1,500 m.</summary>
        private static void Carry(AudioSource a)
        {
            const float max = 1500f; float Gain(float d) => 1f / (1f + Mathf.Pow(d / 40f, 1.2f)) * (1f - Mathf.SmoothStep(0f, 1f, (d - 600f) / (max - 600f)));
            var keys = new System.Collections.Generic.List<Keyframe> { new Keyframe(0f, 1f, 0f, 0f) };
            for (float d = 2f; d < max; d *= 1.5f) { float k = (Gain(d * 1.02f) - Gain(d * 0.98f)) / (d * 0.04f) * max; keys.Add(new Keyframe(d / max, Gain(d), k, k)); }
            keys.Add(new Keyframe(1f, 0f, 0f, 0f));
            a.minDistance = 3f; a.maxDistance = max; a.rolloffMode = AudioRolloffMode.Custom; a.SetCustomCurve(AudioSourceCurveType.CustomRolloff, new AnimationCurve(keys.ToArray()));
            a.SetCustomCurve(AudioSourceCurveType.Spread, new AnimationCurve(new Keyframe(0f, 0.5f, 0f, 0f), new Keyframe(6f / max, 0.5f, 0f, 0f), new Keyframe(40f / max, 0.06f, 0f, 0f), new Keyframe(1f, 0.02f, 0f, 0f)));      // all around in the cockpit, from its place outside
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
