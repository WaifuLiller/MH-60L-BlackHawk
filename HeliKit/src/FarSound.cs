using UnityEngine;
using UnityEngine.Audio;

namespace HeliKit
{
    /// <summary>
    /// A gun's sound from far away: snd_(name)far_start, _loop, _end.wav. The game plays a gun at once at any distance and not at all past a kilometre (Gun.ShotSound); with this it is heard late, by the distance over the speed of sound, goes
    /// over from the near sound into the far one, gets darker and fades out some kilometres away. Up close the gun's own sources go on as ever and only their volume is held here; past SoundDelay.Free their place is taken by a FarSpeaker, which
    /// has all its sounds. With snd_(name)mid_start, _loop, _end.wav there is one more between the two (FarMix). In the cockpit of the helicopter it is on, CabinSound has the word and nothing is done here.
    /// </summary>
    internal sealed class FarSound : MonoBehaviour
    {
        public Gun Gun; public AudioClip Start0, Loop0, End0, Start1, Loop1, End1, StartM, LoopM, EndM; public float Volume, Reach; public bool Cabin; public AudioMixerGroup Group;      // Group: the gun's own channel; CabinSound puts its sources into another one for a while
        private FarSpeaker speaker; private float own = -1f;

        /// <summary>On the prefab, after CabinSound.Fit. Without the files nothing is added, and the gun sounds as the game plays it.</summary>
        internal static void Fit(Gun gun, string name, float volume, float reach)
        {
            if (string.IsNullOrEmpty(name) || volume <= 0f || !Files.Has($"snd_{name}far_loop.wav") || !Sounds.Gun(name + "far", out AudioClip s, out AudioClip l, out AudioClip e)) return;
            var c = gun.gameObject.AddComponent<FarSound>(); c.Gun = gun; c.Start0 = gun.fireStart; c.Loop0 = gun.fireSustained; c.End0 = gun.fireEnd; c.Start1 = s; c.Loop1 = l; c.End1 = e; c.Volume = volume; c.Reach = reach; c.Cabin = gun.GetComponent<CabinSound>() != null; if (gun.sources != null && gun.sources.Length > 0 && gun.sources[0] != null) c.Group = gun.sources[0].outputAudioMixerGroup;
            if (Files.Has($"snd_{name}mid_loop.wav") && Sounds.Gun(name + "mid", out s, out l, out e)) { c.StartM = s; c.LoopM = l; c.EndM = e; }
        }

        /// <summary>As the game tells it for its own loop, with one more physics step, since this is asked once a picture.</summary>
        internal static bool Fires(Gun g) => g.enabled && Time.timeSinceLevelLoad - g.lastFired < g.fireInterval + 2f * Time.fixedDeltaTime;
        internal static bool Inside(Gun g, CameraStateManager cam) => cam.currentState == cam.cockpitState && cam.followingUnit != null && cam.followingUnit == g.attachedUnit;

        // Also while it is silent: the first shot sounds before anything here runs again.
        private void LateUpdate()
        {
            CameraStateManager cam = SceneSingleton<CameraStateManager>.i; if (cam == null || Gun == null || Gun.sources == null || Gun.sources.Length < 2) return;
            if (Cabin && Inside(Gun, cam)) own = -1f;      // CabinSound sets the volume
            else
            {
                own = FarMix.Own(Vector3.Distance(transform.position, cam.transform.position)); float v = own * Gun.volume;
                foreach (AudioSource s in Gun.sources) if (s != null && s.volume != v) s.volume = v;
            }
            if (speaker != null ? !speaker.enabled && Fires(Gun) : Fires(Gun)) { if (speaker == null) speaker = FarSpeaker.Make(this); speaker.enabled = true; }
        }

        private void OnDestroy() { if (own >= 0f && Gun != null && Gun.sources != null) foreach (AudioSource s in Gun.sources) if (s != null) s.volume = Gun.volume; }
    }

    /// <summary>Stands where the sound that arrives now was made. An object of its own, not on the gun: what a gun has fired is still under way when the gun is gone.</summary>
    internal sealed class FarSpeaker : MonoBehaviour
    {
        private sealed class Layer
        {
            internal AudioSource Shots, Loop; internal AudioLowPassFilter Air; internal AudioClip Start, End; internal float Attack; private float fade;

            internal void Play(SoundDelay h, float gain, float volume, float cutoff)
            {
                bool heard = gain > 0.0005f; float v = gain * volume;
                if (h.Cut) Shots.Stop();      // the echo of another place
                Shots.volume = v; Shots.pitch = Loop.pitch = h.Pitch; bool dull = cutoff < 21000f; if (Air.enabled != dull) Air.enabled = dull; if (dull) Air.cutoffFrequency = cutoff;
                if (heard && h.Started) Shots.PlayOneShot(Start);
                if (!heard || !h.On) { if (Loop.isPlaying) Loop.Stop(); fade = 0f; }
                else
                {
                    bool begin = !Loop.isPlaying; if (begin && h.Started) fade = Attack <= 0f ? 1f : 0f;
                    fade = Mathf.MoveTowards(fade, 1f, Time.unscaledDeltaTime / Mathf.Max(Attack, 0.05f)); Loop.volume = v * fade;
                    if (begin) { Loop.Play(); Loop.time = Random.Range(0f, Loop.clip.length * 0.99f); }
                }
                if (heard && h.Ended) Shots.PlayOneShot(End);
            }

            internal void Stop() { Shots.Stop(); Loop.Stop(); fade = 0f; }
            internal void Pause(bool on) { if (on) { Shots.Pause(); Loop.Pause(); } else { Shots.UnPause(); Loop.UnPause(); } }
        }

        private readonly SoundDelay history = new SoundDelay(); private Gun gun; private Layer near, middle, far; private float nearVolume, farVolume, reach, keep; private bool cabin, paused; private Vector3 last;

        internal static FarSpeaker Make(FarSound f)
        {
            var o = new GameObject(Heli.Key + " gun heard from afar"); if (Datum.origin != null) o.transform.SetParent(Datum.origin, false);
            var s = o.AddComponent<FarSpeaker>(); s.gun = f.Gun; s.nearVolume = f.Gun.volume; s.farVolume = f.Gun.volume * f.Volume; s.reach = f.Reach; s.cabin = f.Cabin;
            s.keep = f.Reach / SoundDelay.Speed + Mathf.Max(f.End0.length, f.End1.length, f.EndM != null ? f.EndM.length : 0f) * 2f + 0.5f;      // after this nothing of the last shot is left; at half speed at the worst
            // The near sound falls off exactly as at the gun itself; the far one's loudness is worked out here.
            s.near = Voices(o.transform, "near", f.Gun, f.Start0, f.Loop0, f.End0, true, f.Group); s.far = Voices(o.transform, "far", f.Gun, f.Start1, f.Loop1, f.End1, false, f.Group); s.far.Attack = 0.05f;
            if (f.LoopM != null) { s.middle = Voices(o.transform, "middle", f.Gun, f.StartM, f.LoopM, f.EndM, false, f.Group); s.middle.Attack = 0.05f; } return s;
        }

        private static Layer Voices(Transform root, string name, Gun g, AudioClip start, AudioClip loop, AudioClip end, bool same, AudioMixerGroup group)
        {
            var o = new GameObject(name); o.transform.SetParent(root, false); AudioSource One(AudioSource like)
            {
                AudioSource s = o.AddComponent<AudioSource>(); s.playOnAwake = false; s.outputAudioMixerGroup = group != null ? group : like.outputAudioMixerGroup; s.priority = like.priority; s.spatialBlend = 1f; s.dopplerLevel = 0f; s.volume = 0f;
                s.minDistance = like.minDistance; s.maxDistance = same ? like.maxDistance : 20000f; s.spread = same ? like.spread : 25f;
                if (same && like.rolloffMode != AudioRolloffMode.Custom) s.rolloffMode = like.rolloffMode;
                else { s.rolloffMode = AudioRolloffMode.Custom; s.SetCustomCurve(AudioSourceCurveType.CustomRolloff, same ? like.GetCustomCurve(AudioSourceCurveType.CustomRolloff) : AnimationCurve.Constant(0f, 1f, 1f)); }
                return s;
            }
            var l = new Layer { Shots = One(g.sources[0]), Loop = One(g.sources[1]), Start = start, End = end }; l.Loop.clip = loop; l.Loop.loop = true; l.Air = o.AddComponent<AudioLowPassFilter>(); l.Air.enabled = false; return l;
        }

        // It sleeps between bursts: what it knew of the gun's way is old by then.
        private void OnEnable() => history.Clear();

        private void LateUpdate()
        {
            CameraStateManager cam = SceneSingleton<CameraStateManager>.i; float dt = Time.deltaTime, t = Time.timeSinceLevelLoad; if (cam == null || near == null) return;
            bool still = dt <= 0f; if (still != paused) { paused = still; near.Pause(still); middle?.Pause(still); far.Pause(still); }      // game time stands still, and so does what is under way in it
            if (still) return;
            bool there = gun != null; if (there) last = gun.transform.GlobalPosition().AsVector3();
            history.Add(t, last, there && FarSound.Fires(gun)); history.Hear(t, dt, cam.transform.GlobalPosition().AsVector3());
            transform.position = new GlobalPosition(history.From).ToLocalPosition();
            float r = history.Range; bool mid = middle != null, inside = there && cabin && FarSound.Inside(gun, cam);
            near.Play(history, inside ? 0f : FarMix.Near(r, mid), nearVolume, FarMix.NearAir(r)); far.Play(history, inside ? 0f : FarMix.Far(r, reach, mid), farVolume, FarMix.FarAir(r));
            middle?.Play(history, inside ? 0f : FarMix.Mid(r, reach), farVolume, FarMix.MidAir(r));
            if (t - history.LastFire < keep) return;
            near.Stop(); middle?.Stop(); far.Stop(); if (there) enabled = false; else Destroy(gameObject);
        }
    }
}
