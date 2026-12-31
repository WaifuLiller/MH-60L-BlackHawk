using System.Collections.Generic;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// The warning voice in the player's own headset: tells CmwsVoice what the game knows and plays what it answers. Uses the game's own channels, so its sliders for missile and radar warnings count for the voice too.
    /// The game has no beam riders. Range finders are ours (GroundEyes): it gives its vehicles none, real ones have them. Laser weapons are not called. A radar that sweeps over us without seeing us is not called; "searching": it sees us; "tracking": it has also picked us as its target (RadarLock); "launch": a missile it guides is coming.
    /// </summary>
    internal sealed class CmwsSpeaker
    {
        internal static float Loud = 0.6f; internal static bool Others = true;      // settings; Others: radars and lasers too
        private const float Look = 0.25f, Hush = 25f;      // s between two looks for lasers, as often as the game's lasers look; how fast a call that is cut short fades, per s

        private readonly CmwsVoice voice = new CmwsVoice(); private readonly Aircraft craft; private readonly AudioClip[] clips = new AudioClip[CmwsVoice.Count];
        private readonly List<Unit> radars = new List<Unit>(); private GameObject at; private readonly AudioSource[] mouths = new AudioSource[2]; private readonly float[] began = new float[2]; private int mouth, loaded; private readonly GroundEyes eyes; private float nextLook; private bool held;

        // The beeps of a missile launch: three, the call, then on until none is coming. As loops of whole beeps, so that their beat does not hang on the frames.
        private AudioSource beeper; private AudioClip three, one, nothing; private readonly Dictionary<ThreatList.MissileAlarm, AudioClip> alerts = new Dictionary<ThreatList.MissileAlarm, AudioClip>();
        private const string Three = "snd_warn_beep_three.wav", One = "snd_warn_beep.wav";

        /// <summary>Whether all lines are among the mod's files.</summary>
        internal static bool Can() { for (int i = 0; i < CmwsVoice.Count; i++) if (!Files.Has(CmwsVoice.File(i))) return false; return true; }

        internal CmwsSpeaker(Aircraft a)
        {
            craft = a; eyes = new GroundEyes(a); at = new GameObject(Heli.Key + " warning voice"); at.transform.SetParent(a.transform, false);
            for (int i = 0; i < 2; i++) mouths[i] = Mouth("mouth");
            try { if (Files.Has(Three) && Files.Has(One)) { three = Sounds.Clip(Three); one = Sounds.Clip(One); nothing = AudioClip.Create(Heli.Key + " nothing", 64, 1, 48000, false); beeper = Mouth("beeper"); } }
            catch (System.Exception e) { beeper = null; Heli.Log.LogWarning($"{Heli.Key}: no beeps for missiles, the game's alarm stays: {e.Message}"); }
            craft.onRadarWarning += Swept;
        }

        private AudioSource Mouth(string name) { var o = new GameObject(name); o.transform.SetParent(at.transform, false); AudioSource s = o.AddComponent<AudioSource>(); o.AddComponent<Louder>(); s.playOnAwake = false; s.loop = false; s.spatialBlend = 0f; s.dopplerLevel = 0f; s.priority = 10; s.bypassReverbZones = true; return s; }

        /// <summary>The game's own missile alarm: silent while our beeps do its work, back as soon as they do not.</summary>
        private void Theirs(bool silent)
        {
            CombatHUD hud = SceneSingleton<CombatHUD>.i; ThreatList list = hud != null ? hud.threatList : null; if (silent && list != null && list.currentAircraft != craft) silent = false;
            if (list != null && list.alarmTypes != null) foreach (ThreatList.MissileAlarm a in list.alarmTypes)
            {
                if (a == null) continue; if (a.alarmSource != null && a.alarmSource.mute != silent) a.alarmSource.mute = silent;
                if (silent && !alerts.ContainsKey(a)) { alerts.Add(a, a.alertClip); a.alertClip = nothing; }
            }
            if (!silent && alerts.Count > 0) { foreach (KeyValuePair<ThreatList.MissileAlarm, AudioClip> a in alerts) a.Key.alertClip = a.Value; alerts.Clear(); }
        }

        internal void Close()
        {
            try { Theirs(false); } catch (System.Exception e) { Heli.Log.LogWarning($"{Heli.Key}: the game's missile alarm: {e.Message}"); }
            if (craft != null) craft.onRadarWarning -= Swept; if (at != null) Object.Destroy(at); at = null;
            foreach (AudioClip c in clips) if (c != null) Object.Destroy(c); foreach (AudioClip c in new[] { three, one, nothing }) if (c != null) Object.Destroy(c);
        }

        /// <summary>Degrees from the nose, right positive.</summary>
        private float Ahead(Unit u) { Vector3 v = craft.cockpit.transform.InverseTransformDirection(u.transform.position - craft.cockpit.transform.position); return Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg; }

        private void Swept(Aircraft.OnRadarWarning w)
        {
            Unit u = w.emitter; if (!Others || !w.detected || u == null || u.disabled || u is Missile || u.NetworkHQ == craft.NetworkHQ || craft.cockpit == null) return;      // a missile's own radar: called as a launch once the game warns of the missile
            // The game's own warnings listen to the same event: a fault of ours must not reach them.
            try { voice.Ping(u.persistentID.Id, Ahead(u), w.isTarget || RadarLock.On(u, craft)); if (!radars.Contains(u)) radars.Add(u); } catch (System.Exception e) { craft.onRadarWarning -= Swept; Heli.Log.LogWarning($"{Heli.Key}: the warning voice no longer hears radars: {e}"); }
        }

        internal void Step(bool on)
        {
            on &= Loud > 0f; if (on && loaded < (Others ? clips.Length : CmwsVoice.Laser)) { clips[loaded] = Sounds.Clip(CmwsVoice.File(loaded)); loaded++; }      // one a frame, missiles first; nothing else is called before all are there
            on &= loaded >= CmwsVoice.Laser; bool all = Others && loaded == clips.Length; AudioSource s = mouths[mouth], old = mouths[1 - mouth]; bool still = Time.timeScale <= 0f;
            if (still != held) { held = still; if (still) { s.Pause(); old.Pause(); if (beeper != null) beeper.Pause(); } else { s.UnPause(); old.UnPause(); if (beeper != null) beeper.UnPause(); } }
            if (still) return; Fade(1 - mouth); if (!on) Fade(mouth); else if (s.isPlaying) s.volume = began[mouth] = Loud;

            voice.Begin(Time.timeSinceLevelLoad, on, s.isPlaying, all, beeper != null, beeper != null && beeper.isPlaying); bool other = false;
            List<Missile> known = craft.GetMissileWarningSystem()?.knownMissiles;      // the game's own list; the same missiles as on the display (CmwsFeed)
            if (known != null) for (int i = 0; i < known.Count; i++) { Missile m = known[i]; if (m == null || m.disabled || m.targetID != craft.persistentID) continue; if (m.GetTotalBurnTime() <= 0f) { other = true; continue; } string by = m.GetSeekerType(); voice.See(m.persistentID.Id, Ahead(m), all && (by == "ARH" || by == "SARH")); }
            for (int i = radars.Count - 1; i >= 0; i--) if (radars[i] == null || radars[i].disabled) radars.RemoveAt(i); else if (!voice.Aim(radars[i].persistentID.Id, Ahead(radars[i]))) radars.RemoveAt(i);
            if (all && (Time.timeSinceLevelLoad >= nextLook || nextLook > Time.timeSinceLevelLoad + Look))
            {
                nextLook = Time.timeSinceLevelLoad + Look; List<Aircraft> planes = UnitRegistry.allAircraft;
                for (int i = 0; i < planes.Count; i++) { Aircraft a = planes[i]; if (a == null || a == craft || a.disabled || a.NetworkHQ == craft.NetworkHQ) continue; LaserDesignator l = a.GetLaserDesignator(); if (l != null && l.IsLased(craft)) voice.Lase(a.persistentID.Id, Ahead(a)); }
                List<Unit> units = UnitRegistry.allUnits; for (int i = 0; i < units.Count; i++) if (units[i] is GroundVehicle g && eyes.On(g)) voice.Lase(g.persistentID.Id, Ahead(g), true);
            }
            if (beeper != null) Theirs(on && !other); int line = voice.Next(); Beeps(); if (voice.Lead && voice.Cut) mouth = 1 - mouth; if (line < 0 || clips[line] == null) return;
            if (voice.Cut) { mouth = 1 - mouth; s = mouths[mouth]; }      // the other one fades out
            SoundManager m0 = SoundManager.i; if (m0 != null) s.outputAudioMixerGroup = line < CmwsVoice.Laser ? m0.MissileAlertMixer : m0.RadarWarningMixer;
            s.Stop(); s.clip = clips[line]; s.volume = began[mouth] = Loud; s.Play();
        }

        private void Beeps()
        {
            if (beeper == null) return; if (Loud > 0f) beeper.volume = Loud; bool runs = beeper.isPlaying;
            if (voice.Lead) { beeper.Stop(); beeper.clip = three; beeper.loop = false; }
            else if (voice.Beep && !runs) { beeper.clip = one; beeper.loop = true; }
            else { if (runs && beeper.clip == one) beeper.loop = voice.Beep; return; }      // a beep once begun is finished: the loop ends with it
            SoundManager m = SoundManager.i; if (m != null) beeper.outputAudioMixerGroup = m.MissileAlertMixer; beeper.Play();
        }

        /// <summary>Quickly, not at once: that would click.</summary>
        private void Fade(int k) { AudioSource s = mouths[k]; if (!s.isPlaying) return; s.volume -= Hush * Time.unscaledDeltaTime * began[k]; if (s.volume <= 0f) s.Stop(); }
    }

    /// <summary>
    /// The game's warning channels hang under its interface channel: two sliders turn them down, the rotor's only one, and an AudioSource goes no higher than 1. Measured with the game's mixer that left the voice about 10 dB under the rotor in the cabin.
    /// This makes up for it before the channel; with the game's own slider settings nothing goes over the top.
    /// </summary>
    internal sealed class Louder : MonoBehaviour
    {
        private const float Gain = 3.3f;
        private void OnAudioFilterRead(float[] data, int channels) { for (int i = 0; i < data.Length; i++) data[i] *= Gain; }      // on the sound thread
    }
}
