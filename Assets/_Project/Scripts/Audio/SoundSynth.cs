using System;
using System.Collections.Generic;
using UnityEngine;

namespace FlightSimulator.Audio
{
    /// <summary>
    /// Builds every sound of the game from code, out of noise, sine waves and envelopes, the way
    /// an analogue synthesizer would, so the project needs no audio files or licences.
    ///
    /// Each clip is made the first time it is asked for and then reused (and kept when a scene
    /// unloads); <see cref="PrepareMatchSounds"/> asks for the ones of a match while it loads.
    /// The random generators use fixed seeds, so the game sounds the same on every machine. Loops are
    /// cut so their end runs straight into their start, without a click.
    /// </summary>
    public static class SoundSynth
    {
        public const int SampleRate = 44100;

        private static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();

        // Engines

        /// <summary>Loop: high turbine whine. Its pitch follows the engine's speed.</summary>
        public static AudioClip TurbineWhine => Get(nameof(TurbineWhine), BuildTurbineWhine);

        /// <summary>Loop: deep roar of the exhaust.</summary>
        public static AudioClip EngineRumble => Get(nameof(EngineRumble), BuildEngineRumble);

        /// <summary>Loop: air rushing past the airframe. Louder and brighter with speed.</summary>
        public static AudioClip Wind => Get(nameof(Wind), BuildWind);

        // Weapons

        /// <summary>One round of the cannon: a sharp crack with a punch under it.</summary>
        public static AudioClip GunShot => Get(nameof(GunShot), BuildGunShot);

        /// <summary>Rounds striking an airframe: a metallic clang.</summary>
        public static AudioClip BulletHit => Get(nameof(BulletHit), BuildBulletHit);

        /// <summary>A missile leaving the rail: a thump and a whoosh that fades away.</summary>
        public static AudioClip MissileLaunch => Get(nameof(MissileLaunch), BuildMissileLaunch);

        /// <summary>Loop: a rocket motor burning, rough and crackling.</summary>
        public static AudioClip RocketMotor => Get(nameof(RocketMotor), BuildRocketMotor);

        /// <summary>A flare popping out of its dispenser and starting to burn.</summary>
        public static AudioClip FlarePop => Get(nameof(FlarePop), BuildFlarePop);

        // World

        /// <summary>A blast: crack, fireball, deep boom and crackling debris.</summary>
        public static AudioClip Explosion => Get(nameof(Explosion), BuildExplosion);

        /// <summary>A building coming down: a long rumble with concrete breaking inside it.</summary>
        public static AudioClip Collapse => Get(nameof(Collapse), BuildCollapse);

        // Cockpit

        /// <summary>Loop: the missile seeker's growl while it is locking on.</summary>
        public static AudioClip SeekerGrowl => Get(nameof(SeekerGrowl), BuildSeekerGrowl);

        /// <summary>Loop: the steady high tone of a locked seeker.</summary>
        public static AudioClip LockTone => Get(nameof(LockTone), BuildLockTone);

        /// <summary>Loop: a pulsing horn that warns of a stall.</summary>
        public static AudioClip StallHorn => Get(nameof(StallHorn), BuildStallHorn);

        /// <summary>
        /// Makes now the sounds that are first heard in the middle of a match. The long ones take
        /// a good part of a second on a slow computer, and the game would stop for that time at the
        /// first explosion. Call it while the scene loads.
        /// </summary>
        public static void PrepareMatchSounds()
        {
            _ = BulletHit;
            _ = MissileLaunch;
            _ = RocketMotor;
            _ = FlarePop;
            _ = Explosion;
            _ = Collapse;
        }

        private static AudioClip Get(string name, Func<float[]> build)
        {
            if (cache.TryGetValue(name, out AudioClip cached) && cached != null)
            {
                return cached;
            }

            float[] samples = build();
            Normalize(samples, 0.9f);

            AudioClip clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            // Clips made in code have no asset behind them: without this, loading the next scene
            // would unload them while the cache still points at them.
            clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
            cache[name] = clip;
            return clip;
        }

        // ---------------------------------------------------------------- engines

        private static float[] BuildTurbineWhine()
        {
            // Exactly one second, with whole numbers of cycles for every tone, so it loops cleanly.
            int length = SampleRate;
            float[] hiss = Loop(HighPass(WhiteNoise(Seconds(1.1f), new System.Random(11)), 2500f), length);
            var samples = new float[length];
            for (int i = 0; i < length; i++)
            {
                float t = (float)i / SampleRate;
                float wobble = 1f + 0.08f * Sine(6f, t);
                float tone = 0.50f * Sine(440f, t)
                           + 0.28f * Sine(880f, t)
                           + 0.16f * Sine(1327f, t)
                           + 0.10f * Sine(2213f, t)
                           + 0.06f * Sine(3541f, t);
                samples[i] = tone * wobble + 0.18f * hiss[i];
            }

            return samples;
        }

        private static float[] BuildEngineRumble()
        {
            float[] roar = LowPass(BrownNoise(Seconds(2.3f), new System.Random(12)), 220f);
            float[] grit = LowPass(WhiteNoise(roar.Length, new System.Random(13)), 900f);
            for (int i = 0; i < roar.Length; i++)
            {
                roar[i] = roar[i] * 3f + grit[i] * 0.35f;
            }

            return Loop(roar, Seconds(2f));
        }

        private static float[] BuildWind()
        {
            float[] air = HighPass(LowPass(WhiteNoise(Seconds(2.4f), new System.Random(14)), 1100f), 140f);
            return Loop(air, Seconds(2f));
        }

        // ---------------------------------------------------------------- weapons

        private static float[] BuildGunShot()
        {
            int length = Seconds(0.14f);
            var random = new System.Random(21);
            float[] noise = WhiteNoise(length, random);
            float[] body = LowPass(WhiteNoise(length, random), 2400f);
            var samples = new float[length];
            float phase = 0f;
            for (int i = 0; i < length; i++)
            {
                float t = (float)i / SampleRate;
                phase += Mathf.Lerp(150f, 55f, t / 0.14f) / SampleRate;
                float crack = noise[i] * Decay(t, 0.006f);
                float punch = body[i] * Decay(t, 0.03f);
                float thump = Mathf.Sin(2f * Mathf.PI * phase) * Decay(t, 0.035f);
                samples[i] = SoftClip(1.8f * (0.7f * crack + 0.9f * punch + 1.0f * thump)) * Attack(t, 0.0008f);
            }

            return samples;
        }

        private static float[] BuildBulletHit()
        {
            int length = Seconds(0.35f);
            var random = new System.Random(22);
            float[] noise = WhiteNoise(length, random);
            float[] thud = LowPass(WhiteNoise(length, random), 600f);
            var samples = new float[length];
            for (int i = 0; i < length; i++)
            {
                float t = (float)i / SampleRate;
                float ring = 0.60f * Sine(640f, t) * Decay(t, 0.07f)
                           + 0.40f * Sine(1510f, t) * Decay(t, 0.045f)
                           + 0.30f * Sine(2870f, t) * Decay(t, 0.025f);
                float click = noise[i] * Decay(t, 0.004f);
                samples[i] = ring + 0.9f * click + 1.6f * thud[i] * Decay(t, 0.05f);
            }

            return samples;
        }

        private static float[] BuildMissileLaunch()
        {
            int length = Seconds(1.6f);
            var random = new System.Random(23);
            float[] noise = WhiteNoise(length, random);

            // The whoosh starts bright and gets darker as the missile pulls away.
            Func<int, float> sweep = i => Mathf.Lerp(5000f, 400f, Mathf.Sqrt((float)i / length));
            float[] whoosh = LowPass(LowPass(noise, sweep), sweep);
            var samples = new float[length];
            float phase = 0f;
            for (int i = 0; i < length; i++)
            {
                float t = (float)i / SampleRate;
                phase += Mathf.Lerp(85f, 35f, Mathf.Clamp01(t / 0.3f)) / SampleRate;
                float thump = Mathf.Sin(2f * Mathf.PI * phase) * Decay(t, 0.12f);
                samples[i] = SoftClip(1.2f * (whoosh[i] * 3f * Attack(t, 0.015f) * Decay(t, 0.5f) + thump));
            }

            return samples;
        }

        private static float[] BuildRocketMotor()
        {
            int length = Seconds(1.25f);
            var random = new System.Random(24);
            float[] roar = LowPass(WhiteNoise(length, random), 2600f);
            float[] rumble = LowPass(BrownNoise(length, random), 300f);
            float[] crackle = Crackle(length, random, _ => 0.004f, 40);
            for (int i = 0; i < length; i++)
            {
                roar[i] = roar[i] * 1.6f + rumble[i] * 2.5f + crackle[i] * 0.5f;
            }

            return Loop(roar, Seconds(1f));
        }

        private static float[] BuildFlarePop()
        {
            int length = Seconds(0.9f);
            var random = new System.Random(25);
            float[] noise = WhiteNoise(length, random);
            float[] hiss = HighPass(WhiteNoise(length, random), 3000f);
            var samples = new float[length];
            float phase = 0f;
            for (int i = 0; i < length; i++)
            {
                float t = (float)i / SampleRate;
                phase += Mathf.Lerp(320f, 110f, Mathf.Clamp01(t / 0.05f)) / SampleRate;
                float pop = noise[i] * Decay(t, 0.006f) + Mathf.Sin(2f * Mathf.PI * phase) * Decay(t, 0.03f);
                float burn = hiss[i] * Attack(t, 0.02f) * Decay(t, 0.3f) * 0.6f;
                samples[i] = pop + burn;
            }

            return samples;
        }

        // ---------------------------------------------------------------- world

        private static float[] BuildExplosion()
        {
            int length = Seconds(4.5f);
            var random = new System.Random(31);
            float[] noise = WhiteNoise(length, random);

            // The fireball: deep noise whose brightness dies away quickly.
            Func<int, float> darkening = i => 150f + 4000f * Decay((float)i / SampleRate, 0.25f);
            float[] fireball = LowPass(LowPass(BrownNoise(length, random), darkening), darkening);
            float[] tail = LowPass(BrownNoise(length, random), 120f);
            float[] debris = LowPass(Crackle(length, random, t => 0.003f * Decay(t, 0.7f), 70), 3500f);

            var samples = new float[length];
            float phase = 0f;
            for (int i = 0; i < length; i++)
            {
                float t = (float)i / SampleRate;
                phase += (28f + 40f * Decay(t, 0.3f)) / SampleRate;
                float crack = noise[i] * Decay(t, 0.01f);
                float body = fireball[i] * 1.6f * Attack(t, 0.004f) * Decay(t, 0.6f);
                float boom = Mathf.Sin(2f * Mathf.PI * phase) * 1.1f * Attack(t, 0.006f) * Decay(t, 0.6f);
                float rumble = tail[i] * 1.2f * Decay(t, 1.4f);
                samples[i] = SoftClip(1.1f * (0.8f * crack + body + boom + rumble + debris[i]));
            }

            return samples;
        }

        private static float[] BuildCollapse()
        {
            int length = Seconds(6.5f);
            var random = new System.Random(32);
            float[] rumble = LowPass(BrownNoise(length, random), 260f);
            // Slow swings in loudness, so the rumble tumbles instead of pouring like a waterfall.
            float[] tumble = LowPass(LowPass(WhiteNoise(length, random), 3f), 3f);
            Normalize(tumble, 1f);
            float[] crumble = LowPass(Crackle(length, random, t => 0.0025f * Swell(t, 0.4f, 3f, 6.5f), 90), 1600f);
            var samples = new float[length];

            // A few heavy floors hitting the ground.
            var impacts = new float[7];
            for (int k = 0; k < impacts.Length; k++)
            {
                impacts[k] = 0.2f + (float)random.NextDouble() * 3.5f;
            }

            for (int i = 0; i < length; i++)
            {
                float t = (float)i / SampleRate;
                float thuds = 0f;
                foreach (float start in impacts)
                {
                    if (t >= start)
                    {
                        float since = t - start;
                        thuds += Sine(48f, since) * Decay(since, 0.18f);
                    }
                }

                float body = rumble[i] * 1.4f * Swell(t, 0.4f, 3f, 6.5f) * (0.55f + 0.45f * tumble[i]);
                samples[i] = SoftClip(body + crumble[i] * 1.2f + thuds * 0.8f);
            }

            return samples;
        }

        // ---------------------------------------------------------------- cockpit

        private static float[] BuildSeekerGrowl()
        {
            // A tone chopped roughly 30 times a second: the growl of a heat seeker looking at a target.
            int length = SampleRate;
            var samples = new float[length];
            for (int i = 0; i < length; i++)
            {
                float t = (float)i / SampleRate;
                float chop = 0.55f + 0.45f * Mathf.Clamp(Sine(30f, t) * 3f, -1f, 1f);
                samples[i] = (Sine(400f, t) + 0.35f * Sine(800f, t) + 0.15f * Sine(1200f, t)) * chop;
            }

            return samples;
        }

        private static float[] BuildLockTone()
        {
            int length = SampleRate;
            var samples = new float[length];
            for (int i = 0; i < length; i++)
            {
                float t = (float)i / SampleRate;
                samples[i] = Sine(1000f, t) + 0.2f * Sine(3000f, t);
            }

            return samples;
        }

        private static float[] BuildStallHorn()
        {
            // A buzzing horn switched on and off four times a second.
            int length = SampleRate;
            var samples = new float[length];
            for (int i = 0; i < length; i++)
            {
                float t = (float)i / SampleRate;
                float cycle = t * 4f % 1f;
                float gate = Mathf.Clamp01(cycle / 0.01f) * Mathf.Clamp01((0.6f - cycle) / 0.01f);
                samples[i] = SoftClip(3f * Sine(520f, t)) * gate;
            }

            return samples;
        }

        // ---------------------------------------------------------------- building blocks

        private static int Seconds(float seconds) => Mathf.RoundToInt(seconds * SampleRate);

        private static float Sine(float hertz, float t) => Mathf.Sin(2f * Mathf.PI * hertz * t);

        /// <summary>Exponential fade: 1 at the start, about a third after <paramref name="timeConstant"/> seconds.</summary>
        private static float Decay(float t, float timeConstant) => Mathf.Exp(-t / timeConstant);

        /// <summary>Linear fade in over <paramref name="seconds"/>, so a sound never starts with a click.</summary>
        private static float Attack(float t, float seconds) => Mathf.Clamp01(t / seconds);

        /// <summary>Rises over <paramref name="rise"/> seconds, holds until <paramref name="hold"/>, then fades out by <paramref name="end"/>.</summary>
        private static float Swell(float t, float rise, float hold, float end)
        {
            if (t < rise)
            {
                return t / rise;
            }

            return t < hold ? 1f : Mathf.Clamp01(1f - (t - hold) / (end - hold));
        }

        private static float SoftClip(float x) => (float)Math.Tanh(x);

        private static float[] WhiteNoise(int length, System.Random random)
        {
            var samples = new float[length];
            for (int i = 0; i < length; i++)
            {
                samples[i] = (float)(random.NextDouble() * 2.0 - 1.0);
            }

            return samples;
        }

        /// <summary>Noise with most of its energy in the lows, like distant thunder.</summary>
        private static float[] BrownNoise(int length, System.Random random)
        {
            var samples = new float[length];
            float value = 0f;
            for (int i = 0; i < length; i++)
            {
                value = value * 0.998f + (float)(random.NextDouble() * 2.0 - 1.0) * 0.06f;
                samples[i] = value;
            }

            return samples;
        }

        /// <summary>Sparse random clicks, each ringing for a few samples: fire, debris, a rough motor.</summary>
        /// <param name="chance">Chance of a click on each sample, by time in seconds.</param>
        private static float[] Crackle(int length, System.Random random, Func<float, float> chance, int clickLength)
        {
            var samples = new float[length];
            for (int i = 0; i < length; i++)
            {
                if (random.NextDouble() >= chance((float)i / SampleRate))
                {
                    continue;
                }

                float strength = (float)(random.NextDouble() * 2.0 - 1.0);
                for (int k = 0; k < clickLength && i + k < length; k++)
                {
                    samples[i + k] += strength * (1f - (float)k / clickLength) * (k % 2 == 0 ? 1f : -1f);
                }
            }

            return samples;
        }

        /// <summary>One-pole low-pass filter with a fixed cutoff (Hz).</summary>
        private static float[] LowPass(float[] input, float cutoff)
        {
            var output = new float[input.Length];
            float alpha = LowPassAlpha(cutoff);
            float value = 0f;
            for (int i = 0; i < input.Length; i++)
            {
                value += alpha * (input[i] - value);
                output[i] = value;
            }

            return output;
        }

        /// <summary>One-pole low-pass filter whose cutoff (Hz) can change along the sound.</summary>
        private static float[] LowPass(float[] input, Func<int, float> cutoff)
        {
            var output = new float[input.Length];
            float value = 0f;
            for (int i = 0; i < input.Length; i++)
            {
                value += LowPassAlpha(cutoff(i)) * (input[i] - value);
                output[i] = value;
            }

            return output;
        }

        /// <summary>How much of the way to its input the filter moves on each sample.</summary>
        private static float LowPassAlpha(float cutoff) => 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / SampleRate);

        private static float[] HighPass(float[] input, float cutoff)
        {
            float[] low = LowPass(input, cutoff);
            for (int i = 0; i < input.Length; i++)
            {
                low[i] = input[i] - low[i];
            }

            return low;
        }

        /// <summary>
        /// Cuts a seamless loop of <paramref name="length"/> samples out of a longer sound: the extra
        /// tail is cross-faded into the start, so the last sample runs straight into the first.
        /// </summary>
        private static float[] Loop(float[] input, int length)
        {
            int fade = input.Length - length;
            var output = new float[length];
            Array.Copy(input, output, length);
            for (int i = 0; i < fade; i++)
            {
                // Equal-power cross-fade: the two noises are unrelated, so their powers add up.
                float t = (float)i / fade;
                output[i] = input[i] * Mathf.Sqrt(t) + input[length + i] * Mathf.Sqrt(1f - t);
            }

            return output;
        }

        private static void Normalize(float[] samples, float peak)
        {
            float max = 0f;
            foreach (float sample in samples)
            {
                max = Mathf.Max(max, Mathf.Abs(sample));
            }

            if (max <= 0f)
            {
                return;
            }

            float gain = peak / max;
            for (int i = 0; i < samples.Length; i++)
            {
                samples[i] *= gain;
            }
        }
    }
}
