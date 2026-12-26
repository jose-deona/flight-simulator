using FlightSimulator.Settings;
using UnityEngine;
using UnityEngine.XR.Management;

namespace FlightSimulator.XR
{
    /// <summary>What became of the headset the last time a match asked for it.</summary>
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
    /// </summary>
    public static class VrHeadset
    {
        public static VrStatus Status { get; private set; }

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

            Status = VrStatus.NotFound;
            XRManagerSettings manager = Manager;
            if (manager == null)
            {
                return false;
            }

            manager.InitializeLoaderSync();
            if (manager.activeLoader == null)
            {
                return false;
            }

            manager.StartSubsystems();
            Status = VrStatus.Running;
            return true;
        }

        /// <summary>Goes back to the screen. Does nothing when the headset is not running.</summary>
        public static void Stop()
        {
            if (Status != VrStatus.Running)
            {
                return;
            }

            Status = VrStatus.Off;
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
            Status = VrStatus.Off;
        }
    }
}
