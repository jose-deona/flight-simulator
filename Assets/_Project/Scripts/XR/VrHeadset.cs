using System;
using FlightSimulator.Settings;
using UnityEngine;
using UnityEngine.XR.Management;

namespace FlightSimulator.XR
{
    /// <summary>What became of the headset the last time the game asked for it.</summary>
    public enum VrStatus
    {
        /// <summary>Nobody has asked for it, or it has been let go.</summary>
        Off,

        /// <summary>The game is being drawn in it.</summary>
        Running,

        /// <summary>It was asked for and there is none ready.</summary>
        NotFound,
    }

    /// <summary>
    /// Turns the VR headset on and off. It goes through OpenXR, the standard that the programs of the
    /// different makers follow, so there is nothing here about any one headset.
    ///
    /// Unity does not start it by itself (Initialize XR on Startup is off in Project Settings, XR
    /// Plug-in Management): without <see cref="GameSettings.VirtualReality"/> the game never touches it.
    /// Once on, it stays on from the menu to the match and back.
    /// </summary>
    public static class VrHeadset
    {
        private static VrStatus status;

        public static VrStatus Status
        {
            get => status;
            private set
            {
                if (status != value)
                {
                    status = value;
                    StatusChanged?.Invoke();
                }
            }
        }

        public static event Action StatusChanged;

        /// <summary>
        /// Starts drawing in the headset. It holds the game for a moment, so call it while a scene loads.
        /// </summary>
        /// <returns>False when no headset is ready; the game goes on on the screen.</returns>
        public static bool TryStart()
        {
            if (Status == VrStatus.Running)
            {
                return true;
            }

            XRManagerSettings manager = Manager;
            if (manager != null)
            {
                manager.InitializeLoaderSync();
            }

            if (manager == null || manager.activeLoader == null)
            {
                Status = VrStatus.NotFound;
                return false;
            }

            manager.StartSubsystems();
            Application.quitting += Stop;
            Status = VrStatus.Running;
            return true;
        }

        /// <summary>Goes back to the screen, and forgets that no headset was found.</summary>
        public static void Stop()
        {
            bool running = Status == VrStatus.Running;
            Status = VrStatus.Off;
            if (!running)
            {
                return;
            }

            Application.quitting -= Stop;
            XRManagerSettings manager = Manager;
            if (manager != null && manager.isInitializationComplete)
            {
                manager.DeinitializeLoader();
            }
        }

        private static XRManagerSettings Manager => XRGeneralSettings.Instance != null ? XRGeneralSettings.Instance.Manager : null;

        // With domain reload turned off in the editor, statics survive between Play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget()
        {
            status = VrStatus.Off;
            StatusChanged = null;
        }
    }
}
