using System.Linq;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// What the wipers sound like: snd_wiper_wet.wav and snd_wiper_dry.wav, the rubber gliding (loops), and snd_wiper_turn_a1 to a4.wav and _b1 to b4.wav, the blade tipping over at the far end of the stroke and back at the frame. snd_wiper_rain.wav is the water pushed along under the rubber, for heavy rain,
    /// and snd_wiper_squeak1 to 5.wav the rubber catching on the glass: now and then, seldom under much water, more often as the glass dries. Nothing here has a clock of its own: loudness and pitch of the glide
    /// come from how fast the blades move in this frame, the turn from the blades passing it, so sound and picture cannot drift apart. Standing blades, a stopped game and a lost helicopter are silent by themselves.
    /// </summary>
    internal sealed class WiperSound : MonoBehaviour
    {
        internal static float Loud;                         // 0: no sound
        private const float Lead = 0.06f;                   // s from the beginning of a turn's file to its knock
        private const float Glass = 900f, Outside = 0.625f;      // in the cockpit the windscreen is in between: Hz above which it swallows the sound; what is left is louder than outside, for the frame carries it
        private const float Placed = 0.7f, Near = 1.5f, Far = 40f;      // in the cockpit: how much stays at the windscreen; m
        private static readonly int wet = Shader.PropertyToID("_CanopyRainOnGlass");

        public Wipers Of; public Aircraft Craft; public AudioSource Wet, Dry, Rain, Turn; public AudioLowPassFilter Pane; public AudioClip[] Turns, Squeaks;
        private float was, damp, squeakAt = -1f; private int squeak; private bool inside, asked, running;

        /// <summary>On the prefab: every helicopter in the game is a copy of it. Without the files nothing is added.</summary>
        internal static void Fit(Aircraft craft, Wipers of, Transform at)
        {
            string[] turns = { "turn_a1", "turn_a2", "turn_a3", "turn_a4", "turn_b1", "turn_b2", "turn_b3", "turn_b4" };
            string[] squeaks = { "squeak1", "squeak2", "squeak3", "squeak4", "squeak5" };
            foreach (string f in new[] { "wet", "dry", "rain" }.Concat(turns).Concat(squeaks)) if (Loud <= 0f || !Files.Has($"snd_wiper_{f}.wav")) return;
            UnityEngine.Audio.AudioMixerGroup full = null; foreach (TurbineEngine t in craft.GetComponentsInChildren<TurbineEngine>(true)) if (t.startupAudio != null && t.startupAudio.outputAudioMixerGroup != null) full = t.startupAudio.outputAudioMixerGroup;
            var o = new GameObject(Heli.Key + " wiper sound"); o.transform.SetParent(at, false); o.transform.localPosition = new Vector3(0f, Wipers.Hinge.y + 0.3f, Wipers.Hinge.z - 0.3f);      // the middle of the windscreen
            AudioSource New(string name, bool loop)
            {
                AudioSource a = o.AddComponent<AudioSource>(); a.playOnAwake = false; a.loop = loop; if (loop) a.clip = Sounds.Clip($"snd_wiper_{name}.wav"); a.volume = loop ? 0f : 1f; a.outputAudioMixerGroup = full; a.spatialBlend = 1f; a.dopplerLevel = 0f;
                a.rolloffMode = AudioRolloffMode.Logarithmic; a.minDistance = Near; a.maxDistance = Far; a.priority = 100; return a;
            }
            var w = o.AddComponent<WiperSound>(); w.Of = of; w.Craft = craft; w.Wet = New("wet", true); w.Dry = New("dry", true); w.Rain = New("rain", true); w.Turn = New("turn", false); AudioClip[] Clips(string[] names) => names.Select(f => Sounds.Clip($"snd_wiper_{f}.wav")).ToArray(); w.Turns = Clips(turns); w.Squeaks = Clips(squeaks);
            w.Pane = o.AddComponent<AudioLowPassFilter>(); w.Pane.cutoffFrequency = 22000f; w.Pane.lowpassResonanceQ = 1f;      // after the sources: Unity refuses it on an object without one
        }

        private void Quiet() { if (!running) return; running = false; squeakAt = -1f; Wet.Stop(); Dry.Stop(); Rain.Stop(); }

        // Late: the camera has changed its view and the wipers (DefaultExecutionOrder) have moved.
        private void LateUpdate()
        {
            if (Of == null || Craft == null) { Quiet(); enabled = false; return; }
            float dt = Time.deltaTime; if (dt <= 0f) { Quiet(); Turn.Stop(); return; }
            CameraStateManager cam = SceneSingleton<CameraStateManager>.i; bool now = cam != null && cam.currentState == cam.cockpitState && cam.followingUnit == Craft;
            if (now != inside || !asked) { asked = true; inside = now; Wet.spatialBlend = Dry.spatialBlend = Rain.spatialBlend = Turn.spatialBlend = now ? Placed : 1f; Pane.cutoffFrequency = now ? Glass : 22000f; }

            float at = Mathf.Repeat(Of.At + Of.Rate * Lead, 1f), before = was; was = at; float speed = Of.Enabled ? Of.Speed : 0f;      // 1: the fastest place of a stroke at low speed
            if (speed < 0.02f && before == at || !inside && cam != null && !FastMath.InRange(cam.transform.position, transform.position, 3f * Far)) { Quiet(); return; }      // Unity never lets it fade to nothing by itself
            damp = Mathf.MoveTowards(running ? damp : Shader.GetGlobalFloat(wet), Shader.GetGlobalFloat(wet), dt * 0.3f);
            float full = Loud * (inside ? 1f : Outside), water = Mathf.Clamp01(damp / 0.15f), loud = full * Mathf.Clamp01(speed);
            Wet.volume = loud * Mathf.Sqrt(water); Dry.volume = loud * Mathf.Sqrt(1f - water); Rain.volume = loud * Mathf.Sqrt(Mathf.Clamp01((damp - 0.15f) / 0.35f));
            Wet.pitch = Dry.pitch = Rain.pitch = Mathf.Lerp(0.85f, 1.15f, speed / 1.7f);
            if (!running) { running = true; Wet.Play(); Dry.Play(); Rain.Play(); Rain.time = Random.Range(0f, Rain.clip.length * 0.9f); Wet.time = Random.Range(0f, Wet.clip.length * 0.9f); Dry.time = Random.Range(0f, Dry.clip.length * 0.9f); }
            // The blade tips over at both ends of the stroke: halfway through the cycle, and when it begins again.
            bool half = before < 0.5f && at >= 0.5f, home = before - at > 0.5f;
            if (half || home) Turn.PlayOneShot(Turns[Random.Range(0, 4) + (home ? 4 : 0)], full * Random.Range(0.85f, 1f));
            // Whether the stroke that begins now squeaks, and where in it: so that it is over before the next turn.
            float stroke = at < 0.5f ? at * 2f : at * 2f - 1f;
            if ((half || home) && Of.Rate > 0f)
            {
                squeakAt = -1f;
                if (Random.value < Mathf.Lerp(0.45f, 0.05f, damp / 0.5f)) { squeak = (squeak + Random.Range(1, Squeaks.Length)) % Squeaks.Length; squeakAt = Random.Range(0.08f, Mathf.Max(0.1f, 0.92f - Squeaks[squeak].length * Of.Rate * 2f)); }
            }
            else if (squeakAt >= 0f && stroke >= squeakAt) { squeakAt = -1f; Turn.PlayOneShot(Squeaks[squeak], full * Random.Range(0.4f, 1f)); }
        }

        private void OnDisable() { if (Wet != null && Dry != null && Rain != null) Quiet(); }
    }
}
