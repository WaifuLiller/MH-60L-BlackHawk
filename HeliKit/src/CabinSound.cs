using System;
using UnityEngine;
using UnityEngine.Audio;

namespace HeliKit
{
    /// <summary>
    /// A gun's second set of sounds, for whoever sits in the helicopter it is on: snd_(name)in_start, _loop, _end.wav (stereo, the cabin already in it). They take the place of the outside ones while the camera is in the cockpit of
    /// this helicopter, also in the middle of fire, and give it back in every other view. Heard only here: other views and other helicopters keep the outside sound.
    /// With snd_(name)open_... there is a third set for a helicopter whose cockpit is open (Open): clear, and through the mixer's inside channel, past the filter the game puts over everything outside. Only the guns: the rest stays as dull as it was.
    /// </summary>
    internal sealed class CabinSound : MonoBehaviour
    {
        /// <summary>How much of it stays at the gun's place; the rest is all around, as in a cabin.</summary>
        private const float Placed = 0.35f, PlacedOpen = 0.5f;
        /// <summary>The mixer's channel for sounds inside the aircraft (beside Effects_Main, where the cockpit filter sits), and how loud against the one the guns are in, which the game keeps 3 dB down.</summary>
        private const string Clear = "Effects_Internal"; private const float ClearGain = 0.85f;

        /// <summary>Is the cockpit of that helicopter open to the wind. Set by the mod; null: never.</summary>
        internal static Func<Aircraft, bool> Open;

        public Gun Gun; public AudioClip Start0, Loop0, End0, Start1, Loop1, End1, Start2, Loop2, End2; public float Volume0, Volume1;
        private Aircraft craft; private AudioSource[] own; private float[] blend; private AudioMixerGroup[] groups; private AudioMixerGroup clear; private int set; private static bool told;      // set: 0 outside, 1 in the cabin, 2 in the open cockpit

        /// <summary>On the prefab: every gun in the game is a copy of it. Without the files nothing is added, and the outside sound is heard everywhere.</summary>
        internal static void Fit(Gun gun, string name, float volume)
        {
            if (string.IsNullOrEmpty(name) || !Files.Has($"snd_{name}in_loop.wav") || !Sounds.Gun(name + "in", out AudioClip s, out AudioClip l, out AudioClip e)) return;
            var c = gun.gameObject.AddComponent<CabinSound>(); c.Gun = gun; c.Start0 = gun.fireStart; c.Loop0 = gun.fireSustained; c.End0 = gun.fireEnd; c.Start1 = s; c.Loop1 = l; c.End1 = e; c.Volume0 = gun.volume; c.Volume1 = volume;
            if (Files.Has($"snd_{name}open_loop.wav") && Sounds.Gun(name + "open", out s, out l, out e)) { c.Start2 = s; c.Loop2 = l; c.End2 = e; }
        }

        // Late: the camera has changed its view by then, and the gun has started or stopped its sound for this frame.
        private void LateUpdate()
        {
            if (Gun == null || Gun.sources == null || Gun.sources.Length < 2) return;
            if (craft == null) craft = Gun.attachedUnit as Aircraft;
            CameraStateManager cam = SceneSingleton<CameraStateManager>.i;
            bool now = cam != null && craft != null && cam.currentState == cam.cockpitState && cam.followingUnit == craft;
            int want = !now ? 0 : Loop2 != null && Open != null && Open(craft) ? 2 : 1; if (want != set) Change(want);
        }

        private void Change(int now)
        {
            if (own == null) { own = Gun.sources; blend = Array.ConvertAll(own, a => a != null ? a.spatialBlend : 1f); groups = Array.ConvertAll(own, a => a != null ? a.outputAudioMixerGroup : null); clear = Inside(); }
            set = now; Gun.fireStart = now == 2 ? Start2 : now == 1 ? Start1 : Start0; Gun.fireSustained = now == 2 ? Loop2 : now == 1 ? Loop1 : Loop0; Gun.fireEnd = now == 2 ? End2 : now == 1 ? End1 : End0;
            bool past = now == 2 && clear != null;
            for (int i = 0; i < own.Length; i++) if (own[i] != null) { own[i].volume = now == 0 ? Volume0 : past ? Volume1 * ClearGain : Volume1; own[i].spatialBlend = now == 0 ? blend[i] : Mathf.Min(now == 2 ? PlacedOpen : Placed, blend[i]); own[i].outputAudioMixerGroup = past ? clear : groups[i]; }
            AudioSource loop = own[1]; if (loop == null) return;
            bool on = loop.isPlaying; if (on) loop.Stop(); loop.clip = Gun.fireSustained;      // Unity stops a source whose clip is changed
            if (on) { loop.Play(); loop.time = UnityEngine.Random.Range(0f, loop.clip.length); }
        }

        private static AudioMixerGroup Inside()
        {
            SoundManager m = SoundManager.i; AudioMixerGroup g = null; if (m != null && m.EffectsMixer != null) foreach (AudioMixerGroup x in m.EffectsMixer.audioMixer.FindMatchingGroups(Clear)) if (x.name == Clear) g = x;
            if (g == null && !told) { told = true; Heli.Log.LogWarning($"{Heli.Key}: no sound channel {Clear}; the guns stay under the cockpit's filter with the doors off."); } return g;
        }

        private void OnDestroy() { if (set != 0 && Gun != null) Change(0); }
    }
}
