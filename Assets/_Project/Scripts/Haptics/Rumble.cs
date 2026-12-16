using System.Collections.Generic;
using UnityEngine;

namespace FlightSimulator.Haptics
{
    /// <summary>
    /// Mixes what the two rumble motors of a gamepad should be doing. Steady effects (the engine, the
    /// buffeting of a stall) are set every frame with <see cref="SetSteady"/>; short ones (a cannon
    /// round, a hit, a crash) are added with <see cref="Kick"/> and fade out on their own. The low
    /// motor is the heavy one, felt as a thump; the high motor is the light one, felt as a buzz.
    ///
    /// It is a plain class with no Unity calls inside, so it can be tested without a controller.
    /// </summary>
    public sealed class Rumble
    {
        private struct Pulse
        {
            public float Start;
            public float Low;
            public float High;
            public float Decay;
        }

        /// <summary>A pulse weaker than this is no longer felt and is dropped.</summary>
        private const float Threshold = 0.01f;

        private readonly List<Pulse> pulses = new List<Pulse>();
        private float steadyLow;
        private float steadyHigh;

        /// <summary>Heavy motor, from 0 to 1, after the last <see cref="Step"/>.</summary>
        public float Low { get; private set; }

        /// <summary>Light motor, from 0 to 1, after the last <see cref="Step"/>.</summary>
        public float High { get; private set; }

        /// <summary>Sets the steady part of the rumble, which lasts until it is set again.</summary>
        public void SetSteady(float low, float high)
        {
            steadyLow = Mathf.Clamp01(low);
            steadyHigh = Mathf.Clamp01(high);
        }

        /// <summary>
        /// Adds a pulse that starts at <paramref name="time"/> + <paramref name="delay"/> at full
        /// strength and loses about two thirds of it every <paramref name="decay"/> seconds. The delay
        /// lets a far explosion be felt when its sound arrives.
        /// </summary>
        public void Kick(float time, float low, float high, float decay, float delay = 0f)
        {
            if (low <= Threshold && high <= Threshold)
            {
                return;
            }

            pulses.Add(new Pulse
            {
                Start = time + Mathf.Max(0f, delay),
                Low = Mathf.Clamp01(low),
                High = Mathf.Clamp01(high),
                Decay = Mathf.Max(0.01f, decay),
            });
        }

        /// <summary>Works out both motors at <paramref name="time"/> and forgets the pulses that are over.</summary>
        public void Step(float time)
        {
            // The strongest pulse wins instead of adding them up, so a burst of rounds buzzes
            // instead of saturating, and a crash is not lost under it.
            float low = 0f;
            float high = 0f;
            for (int i = pulses.Count - 1; i >= 0; i--)
            {
                Pulse pulse = pulses[i];
                float age = time - pulse.Start;
                if (age < 0f)
                {
                    continue;
                }

                float fade = Mathf.Exp(-age / pulse.Decay);
                if (Mathf.Max(pulse.Low, pulse.High) * fade < Threshold)
                {
                    pulses.RemoveAt(i);
                    continue;
                }

                low = Mathf.Max(low, pulse.Low * fade);
                high = Mathf.Max(high, pulse.High * fade);
            }

            Low = Mathf.Clamp01(steadyLow + low);
            High = Mathf.Clamp01(steadyHigh + high);
        }

        /// <summary>Stops everything at once, for a crash screen or the end of the match.</summary>
        public void Clear()
        {
            pulses.Clear();
            steadyLow = 0f;
            steadyHigh = 0f;
            Low = 0f;
            High = 0f;
        }
    }
}
