using System;
using UnityEngine;

namespace FlightSimulator.Haptics
{
    /// <summary>
    /// What one adaptive trigger of a DualSense does: nothing, push back with a given strength from
    /// some point of its travel, or shake. The trigger's travel is split into 10 zones, from 0
    /// (released) to 9 (fully pressed). <see cref="Write"/> turns it into the 11 bytes the controller
    /// expects for each trigger.
    /// </summary>
    public readonly struct TriggerEffect : IEquatable<TriggerEffect>
    {
        private enum Kind : byte
        {
            Off = 0x05,
            Resistance = 0x21,
            Vibration = 0x26,
        }

        /// <summary>Size of one trigger's effect in the controller's output report.</summary>
        public const int Size = 11;

        private const int Zones = 10;

        private readonly Kind kind;
        private readonly byte start;
        private readonly byte strength;
        private readonly byte frequency;

        private TriggerEffect(Kind kind, int start, int strength, int frequency)
        {
            this.kind = kind;
            this.start = (byte)Mathf.Clamp(start, 0, Zones - 1);
            this.strength = (byte)Mathf.Clamp(strength, 1, 8);
            this.frequency = (byte)Mathf.Clamp(frequency, 1, 255);
        }

        /// <summary>The trigger moves freely, as with no effect at all.</summary>
        public static TriggerEffect Off => new TriggerEffect(Kind.Off, 0, 1, 1);

        /// <summary>
        /// The trigger pushes back from zone <paramref name="start"/> (0 to 9) to the end, with a
        /// <paramref name="strength"/> from 1 (light) to 8 (hard).
        /// </summary>
        public static TriggerEffect Resistance(int start, int strength)
        {
            return new TriggerEffect(Kind.Resistance, start, strength, 1);
        }

        /// <summary>
        /// The trigger shakes from zone <paramref name="start"/> (0 to 9) to the end, with an
        /// <paramref name="amplitude"/> from 1 to 8 and a <paramref name="frequency"/> in Hz (1 to 255).
        /// </summary>
        public static TriggerEffect Vibration(int start, int amplitude, int frequency)
        {
            return new TriggerEffect(Kind.Vibration, start, amplitude, frequency);
        }

        /// <summary>Writes the 11 bytes of the effect into <paramref name="report"/> at <paramref name="offset"/>.</summary>
        public void Write(byte[] report, int offset)
        {
            Array.Clear(report, offset, Size);
            report[offset] = (byte)(kind == 0 ? Kind.Off : kind);
            if (kind != Kind.Resistance && kind != Kind.Vibration)
            {
                return;
            }

            // Each zone from the start on is switched on in a 10-bit mask, and gets the strength
            // (minus one, in 3 bits) in a 30-bit field.
            int activeZones = 0;
            uint strengthZones = 0;
            uint value = (uint)(strength - 1) & 0x07;
            for (int zone = start; zone < Zones; zone++)
            {
                activeZones |= 1 << zone;
                strengthZones |= value << (3 * zone);
            }

            report[offset + 1] = (byte)(activeZones & 0xff);
            report[offset + 2] = (byte)((activeZones >> 8) & 0xff);
            report[offset + 3] = (byte)(strengthZones & 0xff);
            report[offset + 4] = (byte)((strengthZones >> 8) & 0xff);
            report[offset + 5] = (byte)((strengthZones >> 16) & 0xff);
            report[offset + 6] = (byte)((strengthZones >> 24) & 0xff);
            if (kind == Kind.Vibration)
            {
                report[offset + 9] = frequency;
            }
        }

        public bool Equals(TriggerEffect other)
        {
            return kind == other.kind && start == other.start && strength == other.strength && frequency == other.frequency;
        }

        public override bool Equals(object obj)
        {
            return obj is TriggerEffect other && Equals(other);
        }

        public override int GetHashCode()
        {
            return ((int)kind << 24) | (start << 16) | (strength << 8) | frequency;
        }

        public static bool operator ==(TriggerEffect a, TriggerEffect b) => a.Equals(b);

        public static bool operator !=(TriggerEffect a, TriggerEffect b) => !a.Equals(b);
    }
}
