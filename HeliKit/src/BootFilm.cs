using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Video;

namespace HeliKit
{
    /// <summary>
    /// The film on the left screen while the cockpit starts up: the helicopter's own (UH60\blender\film) in place of its base's. The base's screen is copied and the copy plays our file; without the file it keeps the base's film.
    /// Unity plays a film of ours only from a file on the disk, so it lies in the game's own temporary folder for as long as this build is there.
    /// </summary>
    internal static class BootFilm
    {
        internal const string Film = "boot_film.webm";
        private static string file;

        private static string Start => Heli.Key + "_film_";

        internal static void Fit(Aircraft craft, AircraftDefinition basis, AircraftDefinition d, Encyclopedia e)
        {
            Sweep();
            if (!Files.Has(Film)) { Heli.Log.LogWarning($"{Heli.Key}: no {Film}, the cockpit starts with the base aircraft's film."); return; }
            Cockpit cockpit = craft.GetComponentInChildren<Cockpit>(true) ?? (craft.cockpit != null ? craft.cockpit.GetComponentInChildren<Cockpit>(true) : null);
            GameObject was = cockpit != null ? cockpit.tacScreenUIPrefab : null; if (was == null || was.GetComponentInChildren<BootHandler>(true) == null) throw new Exception("the base aircraft has no start-up film");
            if (file == null || !File.Exists(file))
            {
                string to = Path.Combine(Application.temporaryCachePath, $"{Start}{Process.GetCurrentProcess().Id}_{Guid.NewGuid():N}.webm");
                Directory.CreateDirectory(Application.temporaryCachePath); File.WriteAllBytes(to, Files.Read(Film)); if (file == null) Application.quitting += Delete; file = to;
            }
            // Under the switched-off holder, next to the prefab; it goes with it.
            GameObject mine = UnityEngine.Object.Instantiate(was, craft.transform.root); mine.name = was.name;
            try
            {
                BootHandler h = mine.GetComponentInChildren<BootHandler>(true); VideoPlayer p = h.bootVideoPlayer;
                p.source = VideoSource.Url; p.url = file; p.audioOutputMode = VideoAudioOutputMode.None;
                BootFilmPace pace = p.gameObject.AddComponent<BootFilmPace>(); pace.Player = p; pace.Handler = h;
            }
            catch { UnityEngine.Object.DestroyImmediate(mine); throw; }
            cockpit.tacScreenUIPrefab = mine;
        }

        /// <summary>Once no helicopter of this build is left.</summary>
        internal static void Free()
        {
            if (file == null) return;
            Application.quitting -= Delete; Delete(); file = null;
        }

        private static void Delete() => Delete(file);
        private static bool Delete(string f) { try { File.Delete(f); return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }      // still being read: the next start of the game takes it away

        /// <summary>Films left by a game that ended badly. Those of this game belong to another build, which may still need them.</summary>
        private static void Sweep()
        {
            if (!Directory.Exists(Application.temporaryCachePath)) return; var running = new Lazy<int[]>(() => Process.GetProcesses().Select(p => { using (p) return p.Id; }).ToArray());
            foreach (string f in Directory.GetFiles(Application.temporaryCachePath, Start + "*.webm"))
                if (int.TryParse(Path.GetFileName(f).Substring(Start.Length).Split('_')[0], out int id) && !running.Value.Contains(id)) Delete(f);
        }
    }

    /// <summary>The game works out the film's speed before it plays, from its length. That of a file is known only once it is open: until then the game gets 0, and the film would stand still.</summary>
    internal sealed class BootFilmPace : MonoBehaviour
    {
        public VideoPlayer Player; public BootHandler Handler;

        private void OnEnable() { Player.prepareCompleted += Ready; Player.errorReceived += Broken; }
        private void OnDisable() { Player.prepareCompleted -= Ready; Player.errorReceived -= Broken; }

        // Only the 0: a speed set meanwhile is the game's own, for slow motion.
        private void Ready(VideoPlayer p) { if (p.playbackSpeed == 0f) p.playbackSpeed = (float)p.length / Mathf.Min(Handler.bootVideoTime, Handler.bootSequenceTime); }

        /// <summary>This computer cannot play it: the base's film, which the player still holds.</summary>
        private void Broken(VideoPlayer p, string why)
        {
            Heli.Log.LogWarning($"{Heli.Key}: the start-up film does not play ({why}), the base aircraft's instead."); if (p.source == VideoSource.VideoClip || p.clip == null) return;
            p.source = VideoSource.VideoClip; p.playbackSpeed = 0f; p.Play();
        }
    }
}
