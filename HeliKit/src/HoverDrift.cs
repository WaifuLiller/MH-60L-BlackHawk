using System;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// What a pilot's hands leave over in a hover: the helicopter wanders a little about its spot and never stands quite still. Real ones filmed in a steady hover lean to and fro by 1 to 2 degrees.
    /// It is a path to be flown, not a push: speed and acceleration belong together, so that it leans for it as it would for any other, and comes back by itself. Waves of lengths that never fall together again.
    /// </summary>
    internal sealed class HoverDrift
    {
        private static readonly float[] Long = { 15.1f, 8.3f, 4.7f };       // s for a wave
        private static readonly float[] Wide = { 0.24f, 0.09f, 0.038f };    // m to each side
        private readonly float[] start = new float[16]; private float t, much;

        /// <summary>m/s over ground; climb; rad/s of the nose to the right.</summary>
        internal Vector3 Speed { get; private set; }
        internal Vector3 Gain { get; private set; }      // m/s2
        internal float Turn { get; private set; }
        internal float Lever => Needs(Speed.y, Gain.y);           // of the lever for its own way up and down, so that the lever that holds the height stays clean

        /// <summary>Lever for a climb of so many m/s that grows by so many m/s2, measured in the simulation.</summary>
        internal static float Needs(float climb, float gain) => gain * 0.049f + climb * 0.029f;

        internal HoverDrift() { var r = new System.Random(); for (int i = 0; i < start.Length; i++) start[i] = (float)r.NextDouble() * 2f * Mathf.PI; }

        /// <summary>share: 0 where it has something else to do. It comes and goes slowly.</summary>
        internal void Step(Vector3 ahead, float share, float dt)
        {
            much = Mathf.MoveTowards(much, share * HoverSettings.Drift, (share > 0f ? 0.25f : 1f) * dt); t += dt;
            if (much <= 0f) { Speed = Gain = Vector3.zero; Turn = 0f; return; }
            float x = 0f, z = 0f, xx = 0f, zz = 0f;
            for (int i = 0; i < Long.Length; i++)
            {
                // Ahead and back it goes slower than to the sides: the body is long.
                Wave(Long[i], Wide[i], i, ref x, ref xx); Wave(Long[i] * 1.23f, Wide[i], i + 3, ref z, ref zz);
            }
            // Calmer for a while, then busier.
            float mood = much * (1f + 0.35f * Mathf.Sin(t * 0.131f + start[12])); Vector3 right = new Vector3(ahead.z, 0f, -ahead.x);
            float y = 0f, yy = 0f, none = 0f, turn = 0f; Wave(9.7f, 0.10f, 6, ref y, ref yy); Wave(5.9f, 0.04f, 7, ref y, ref yy); Wave(12.3f, 0.016f, 8, ref turn, ref none); Wave(6.7f, 0.007f, 9, ref turn, ref none);
            Speed = (right * x + ahead * z + Vector3.up * y) * mood; Gain = (right * xx + ahead * zz + Vector3.up * yy) * mood; Turn = turn * mood;
        }

        private void Wave(float length, float wide, int n, ref float speed, ref float gain) { float w = 2f * Mathf.PI / length, at = t * w + start[n]; speed += wide * w * Mathf.Cos(at); gain -= wide * w * w * Mathf.Sin(at); }
    }
}
