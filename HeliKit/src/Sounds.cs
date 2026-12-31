using System;
using System.Collections.Generic;
using UnityEngine;

namespace HeliKit
{
    /// <summary>A mod's own sounds: 16 bit WAV files among its files. The game drops them by itself once nothing plays or holds them, so guns still flying after a hot reload keep theirs.</summary>
    internal static class Sounds
    {
        /// <summary>A gun's three sounds, snd_(name)_start, _loop and _end.wav. False, and all null, unless all three can be read: a gun must not start with one gun's sound and end with another's.</summary>
        internal static bool Gun(string name, out AudioClip start, out AudioClip loop, out AudioClip end)
        {
            start = loop = end = null; if (string.IsNullOrEmpty(name)) return false;
            if (guns.TryGetValue(name, out var had) && had.a != null && had.b != null && had.c != null) { (start, loop, end) = had; return true; }      // both sides, turned and locked guns share them
            try { AudioClip a = Clip($"snd_{name}_start.wav"), b = Clip($"snd_{name}_loop.wav"), c = Clip($"snd_{name}_end.wav"); start = a; loop = b; end = c; guns[name] = (a, b, c); Heli.Log.LogInfo($"{Heli.Key}: own sound for {name}, loop {b.length:0.00} s."); return true; }
            catch (Exception x) { Heli.Log.LogWarning($"{Heli.Key}: no own sound for {name}, the game's stays: {x.Message}"); return false; }
        }

        private static readonly Dictionary<string, (AudioClip a, AudioClip b, AudioClip c)> guns = new Dictionary<string, (AudioClip, AudioClip, AudioClip)>();
        /// <summary>After the guns are made: held any longer here, the old build's sounds would stay for good after a hot reload.</summary>
        internal static void Forget() => guns.Clear();

        internal static AudioClip Clip(string file)
        {
            byte[] d = Files.Read(file); if (d.Length < 44 || Tag(d, 0) != "RIFF" || Tag(d, 8) != "WAVE") throw new FormatException(file + " is not a WAV file");
            int channels = 0, rate = 0, at = -1, bytes = 0;
            for (int p = 12; p + 8 <= d.Length;)
            {
                int n = BitConverter.ToInt32(d, p + 4); if (n < 0 || n > d.Length - p - 8) throw new FormatException(file + " is cut short");
                string tag = Tag(d, p);
                if (tag == "fmt ") { if (BitConverter.ToInt16(d, p + 8) != 1 || BitConverter.ToInt16(d, p + 22) != 16) throw new FormatException(file + " is not plain 16 bit"); channels = BitConverter.ToInt16(d, p + 10); rate = BitConverter.ToInt32(d, p + 12); }
                else if (tag == "data") { at = p + 8; bytes = n; }
                p += 8 + n + (n & 1);
            }
            if (channels < 1 || rate < 1 || at < 0 || bytes < 2 * channels) throw new FormatException(file + " has no sound in it");
            int frames = bytes / (2 * channels); var f = new float[frames * channels]; for (int i = 0; i < f.Length; i++) f[i] = BitConverter.ToInt16(d, at + 2 * i) / 32768f;
            AudioClip c = AudioClip.Create(Heli.Key + " " + file, frames, channels, rate, false); if (!c.SetData(f, 0)) throw new InvalidOperationException(file + " was not taken"); return c;
        }

        private static string Tag(byte[] d, int at) => System.Text.Encoding.ASCII.GetString(d, at, 4);
    }
}
