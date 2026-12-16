using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;
#if UNITY_EDITOR || UNITY_STANDALONE_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_WSA
using UnityEngine.InputSystem.DualShock;
using UnityEngine.InputSystem.HID;
#endif

namespace FlightSimulator.Haptics
{
    /// <summary>
    /// Writes the DualSense's output report ourselves: both rumble motors, the adaptive triggers,
    /// the lightbar and the five player LEDs, in one message, over USB or Bluetooth.
    ///
    /// The Input System can already set the rumble and the lightbar, but only over USB (its Bluetooth
    /// report is sent without the checksum the controller asks for, so it is ignored) and it has no
    /// adaptive triggers. The layout of the report follows the one documented by the Linux
    /// hid-playstation driver: a report id, on Bluetooth a sequence number and a tag, then 47 bytes
    /// of settings and, on Bluetooth, a CRC-32 at the end.
    /// </summary>
    public sealed class DualSenseOutput
    {
        private const int UsbReportSize = 48;
        private const int BluetoothReportSize = 78;
        private const byte UsbReportId = 0x02;
        private const byte BluetoothReportId = 0x31;
        private const byte BluetoothTag = 0x10;
        private const int BluetoothChecksumAt = BluetoothReportSize - 4;

        // Offsets inside the 47 bytes of settings, and the bits that say which settings to apply.
        private const int Flags0 = 0;
        private const int Flags1 = 1;
        private const int HighMotor = 2;
        private const int LowMotor = 3;
        private const int RightTrigger = 10;
        private const int LeftTrigger = 21;
        private const int Flags2 = 38;
        private const int LightbarSetup = 41;
        private const int PlayerLeds = 43;
        private const int Red = 44;

        private const byte RumbleBits = 0x01 | 0x02;
        private const byte RightTriggerBit = 0x04;
        private const byte LeftTriggerBit = 0x08;
        private const byte LightbarBit = 0x04;
        private const byte PlayerLedsBit = 0x10;
        private const byte LightbarSetupBit = 0x02;
        private const byte LightbarSetupLightOut = 0x02;

        private readonly InputDevice device;
        private readonly bool bluetooth;
        private readonly int reportSize;
        private readonly byte[] report = new byte[HidOutputCommand.Capacity];

        private byte sequence;
        private bool lightbarTaken;
        private TriggerEffect sentRight = TriggerEffect.Off;
        private TriggerEffect sentLeft = TriggerEffect.Off;
        private bool triggersSent;
        private bool failureLogged;

        private DualSenseOutput(InputDevice device, int descriptorReportSize)
        {
            this.device = device;

            // A DualSense on USB has a 48-byte output report; on Bluetooth the reports are longer.
            bluetooth = descriptorReportSize > UsbReportSize;
            reportSize = descriptorReportSize > 0 ? descriptorReportSize : UsbReportSize;
            if (reportSize > HidOutputCommand.Capacity)
            {
                reportSize = bluetooth ? BluetoothReportSize : UsbReportSize;
            }
        }

        /// <summary>True when the controller is connected by Bluetooth, false on USB.</summary>
        public bool IsBluetooth => bluetooth;

        /// <summary>
        /// Returns an output for <paramref name="gamepad"/> when it is a DualSense on a platform where
        /// the Input System reads it as a HID device (Windows, macOS, Linux), or null otherwise.
        /// </summary>
        public static DualSenseOutput For(Gamepad gamepad)
        {
#if UNITY_EDITOR || UNITY_STANDALONE_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_WSA
            if (gamepad is DualSenseGamepadHID)
            {
                int size = 0;
                try
                {
                    size = HID.HIDDeviceDescriptor.FromJson(gamepad.description.capabilities).outputReportSize;
                }
                catch (Exception)
                {
                    // No descriptor: assume USB, like the Input System does.
                }

                return new DualSenseOutput(gamepad, size);
            }
#endif
            return null;
        }

        /// <summary>
        /// Sends everything in one report. <paramref name="low"/> and <paramref name="high"/> are the
        /// heavy and light motors (0 to 1). <paramref name="playerLeds"/> has one bit for each of the
        /// five LEDs, from left (bit 0) to right (bit 4). A trigger effect is only sent when it changes,
        /// so the triggers do not restart their effect with every report.
        /// </summary>
        public bool Send(float low, float high, Color color, TriggerEffect right, TriggerEffect left, int playerLeds)
        {
            if (!device.added)
            {
                return false;
            }

            Array.Clear(report, 0, report.Length);
            int settings;
            if (bluetooth)
            {
                report[0] = BluetoothReportId;
                report[1] = (byte)(sequence << 4);
                report[2] = BluetoothTag;
                sequence = (byte)((sequence + 1) & 0x0f);
                settings = 3;
            }
            else
            {
                report[0] = UsbReportId;
                settings = 1;
            }

            report[settings + Flags0] = RumbleBits;
            report[settings + HighMotor] = ToByte(high);
            report[settings + LowMotor] = ToByte(low);

            bool rightChanged = !triggersSent || right != sentRight;
            bool leftChanged = !triggersSent || left != sentLeft;
            if (rightChanged)
            {
                report[settings + Flags0] |= RightTriggerBit;
                right.Write(report, settings + RightTrigger);
            }

            if (leftChanged)
            {
                report[settings + Flags0] |= LeftTriggerBit;
                left.Write(report, settings + LeftTrigger);
            }

            if (lightbarTaken)
            {
                report[settings + Flags1] = LightbarBit | PlayerLedsBit;
                report[settings + PlayerLeds] = (byte)(playerLeds & 0x1f);
                report[settings + Red] = ToByte(color.r);
                report[settings + Red + 1] = ToByte(color.g);
                report[settings + Red + 2] = ToByte(color.b);
            }
            else
            {
                // The first report takes the lights over from the controller, which otherwise
                // keeps its own blue pairing glow; the colour follows in the next one.
                report[settings + Flags2] = LightbarSetupBit;
                report[settings + LightbarSetup] = LightbarSetupLightOut;
            }

            if (bluetooth)
            {
                uint crc = BluetoothChecksum(report, BluetoothChecksumAt);
                report[BluetoothChecksumAt] = (byte)crc;
                report[BluetoothChecksumAt + 1] = (byte)(crc >> 8);
                report[BluetoothChecksumAt + 2] = (byte)(crc >> 16);
                report[BluetoothChecksumAt + 3] = (byte)(crc >> 24);
            }

            HidOutputCommand command = HidOutputCommand.Create(report, reportSize);
            bool sent = device.ExecuteCommand(ref command) >= 0;
            if (sent)
            {
                lightbarTaken = true;
                sentRight = right;
                sentLeft = left;
                triggersSent = true;
            }
            else if (!failureLogged)
            {
                failureLogged = true;
                Debug.LogWarning($"DualSenseOutput: the controller did not take the output report ({(bluetooth ? "Bluetooth" : "USB")}, {reportSize} bytes).");
            }

            return sent;
        }

        private static byte ToByte(float value)
        {
            return (byte)Mathf.RoundToInt(Mathf.Clamp01(value) * 255f);
        }

        /// <summary>
        /// CRC-32 (the usual one, as in zip files) of the byte 0xA2, which marks an output report on
        /// Bluetooth, followed by the first <paramref name="length"/> bytes of the report.
        /// </summary>
        public static uint BluetoothChecksum(byte[] data, int length)
        {
            uint crc = Crc32Step(0xFFFFFFFFu, 0xA2);
            for (int i = 0; i < length; i++)
            {
                crc = Crc32Step(crc, data[i]);
            }

            return ~crc;
        }

        private static uint Crc32Step(uint crc, byte value)
        {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }

            return crc;
        }

        /// <summary>
        /// "Write this HID output report" command of the Input System. The report goes after the
        /// 8-byte command header; the struct is big enough for the longest report a DualSense uses.
        /// </summary>
        [StructLayout(LayoutKind.Explicit, Size = TotalSize)]
        private struct HidOutputCommand : IInputDeviceCommandInfo
        {
            public const int Capacity = 640;
            private const int TotalSize = InputDeviceCommand.BaseCommandSize + Capacity;

            [FieldOffset(0)] private InputDeviceCommand baseCommand;

#pragma warning disable 0169 // Never read: it only makes sure the struct really has its full size.
            [FieldOffset(TotalSize - 8)] private ulong end;
#pragma warning restore 0169

            public FourCC typeStatic => new FourCC('H', 'I', 'D', 'O');

            public static HidOutputCommand Create(byte[] report, int length)
            {
                var command = new HidOutputCommand();
                command.baseCommand = new InputDeviceCommand(command.typeStatic, InputDeviceCommand.BaseCommandSize + length);
                Span<byte> bytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref command, 1));
                report.AsSpan(0, length).CopyTo(bytes.Slice(InputDeviceCommand.BaseCommandSize));
                return command;
            }
        }
    }
}
