using System;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// A gun's second set of sounds, for whoever sits in the helicopter it is on: snd_(name)in_start, _loop, _end.wav (stereo, the cabin already in it). They take the place of the outside ones while the camera is in the cockpit of
    /// this helicopter, also in the middle of fire, and give it back in every other view. Heard only here: other views and other helicopters keep the outside sound.
    /// </summary>
    internal sealed class CabinSound : MonoBehaviour
    {
        /// <summary>How much of it stays at the gun's place; the rest is all around, as in a cabin.</summary>
        private const float Placed = 0.35f;

        public Gun Gun; public AudioClip Start0, Loop0, End0, Start1, Loop1, End1; public float Volume0, Volume1;
        private Aircraft craft; private AudioSource[] own; private float[] blend; private bool inside;

        /// <summary>On the prefab: every gun in the game is a copy of it. Without the files nothing is added, and the outside sound is heard everywhere.</summary>
        internal static void Fit(Gun gun, string name, float volume)
        {
            if (string.IsNullOrEmpty(name) || !Files.Has($"snd_{name}in_loop.wav") || !Sounds.Gun(name + "in", out AudioClip s, out AudioClip l, out AudioClip e)) return;
            var c = gun.gameObject.AddComponent<CabinSound>(); c.Gun = gun; c.Start0 = gun.fireStart; c.Loop0 = gun.fireSustained; c.End0 = gun.fireEnd; c.Start1 = s; c.Loop1 = l; c.End1 = e; c.Volume0 = gun.volume; c.Volume1 = volume;
        }

        // Late: the camera has changed its view by then, and the gun has started or stopped its sound for this frame.
        private void LateUpdate()
        {
            if (Gun == null || Gun.sources == null || Gun.sources.Length < 2) return;
            if (craft == null) craft = Gun.attachedUnit as Aircraft;
            CameraStateManager cam = SceneSingleton<CameraStateManager>.i;
            bool now = cam != null && craft != null && cam.currentState == cam.cockpitState && cam.followingUnit == craft;
            if (now != inside) Change(now);
        }

        private void Change(bool now)
        {
            if (own == null) { own = Gun.sources; blend = Array.ConvertAll(own, a => a != null ? a.spatialBlend : 1f); }
            inside = now; Gun.fireStart = now ? Start1 : Start0; Gun.fireSustained = now ? Loop1 : Loop0; Gun.fireEnd = now ? End1 : End0;
            for (int i = 0; i < own.Length; i++) if (own[i] != null) { own[i].volume = now ? Volume1 : Volume0; own[i].spatialBlend = now ? Mathf.Min(Placed, blend[i]) : blend[i]; }
            AudioSource loop = own[1]; if (loop == null) return;
            bool on = loop.isPlaying; if (on) loop.Stop(); loop.clip = Gun.fireSustained;      // Unity stops a source whose clip is changed
            if (on) { loop.Play(); loop.time = UnityEngine.Random.Range(0f, loop.clip.length); }
        }

        private void OnDestroy() { if (inside && Gun != null) Change(false); }
    }
}
