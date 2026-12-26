using UnityEngine;
using UnityEngine.InputSystem;

namespace FlightSimulator.Flight
{
    /// <summary>
    /// The player's controls, read from the actions asset: the "Flight" map, for the controller and the
    /// keyboard, and the "Aim" map, the mouse of the easy controls.
    /// </summary>
    public sealed class FlightActions
    {
        private const string FlightMapName = "Flight";
        private const string AimMapName = "Aim";

        private readonly InputActionMap flightMap;
        private readonly InputActionMap aimMap;
        private readonly InputAction pitch;
        private readonly InputAction roll;
        private readonly InputAction yaw;
        private readonly InputAction throttle;
        private readonly InputAction fireGun;
        private readonly InputAction fireMissile;
        private readonly InputAction dropFlares;
        private readonly InputAction point;
        private readonly InputAction pointerGun;
        private readonly InputAction pointerMissile;

        public FlightActions(InputActionAsset actions)
        {
            flightMap = actions.FindActionMap(FlightMapName, throwIfNotFound: true);
            pitch = flightMap.FindAction("Pitch", throwIfNotFound: true);
            roll = flightMap.FindAction("Roll", throwIfNotFound: true);
            yaw = flightMap.FindAction("Yaw", throwIfNotFound: true);
            throttle = flightMap.FindAction("Throttle", throwIfNotFound: true);
            fireGun = flightMap.FindAction("FireGun", throwIfNotFound: true);
            fireMissile = flightMap.FindAction("FireMissile", throwIfNotFound: true);
            dropFlares = flightMap.FindAction("Flares", throwIfNotFound: true);

            aimMap = actions.FindActionMap(AimMapName, throwIfNotFound: true);
            point = aimMap.FindAction("Point", throwIfNotFound: true);
            pointerGun = aimMap.FindAction("PointerGun", throwIfNotFound: true);
            pointerMissile = aimMap.FindAction("PointerMissile", throwIfNotFound: true);
        }

        /// <summary>The stick: 1 is pulled back (or S), -1 pushed forward (or W).</summary>
        public float Pitch => pitch.ReadValue<float>();

        public float Roll => roll.ReadValue<float>();

        public float Yaw => yaw.ReadValue<float>();

        /// <summary>1 with R2 fully pressed (or Shift), -1 with L2 (or Ctrl).</summary>
        public float Throttle => throttle.ReadValue<float>();

        public bool FireGun => fireGun.IsPressed() || pointerGun.IsPressed();

        public bool FireMissile => fireMissile.IsPressed() || pointerMissile.IsPressed();

        public bool DropFlares => dropFlares.IsPressed();

        /// <summary>Pixels the mouse has moved this frame, right and up.</summary>
        public Vector2 Point => point.ReadValue<Vector2>();

        /// <summary>Switches the controls on, the mouse only when <paramref name="withMouse"/> asks for it.</summary>
        public void Enable(bool withMouse)
        {
            flightMap.Enable();
            if (withMouse)
            {
                aimMap.Enable();
            }
            else
            {
                aimMap.Disable();
            }
        }

        public void Disable()
        {
            flightMap.Disable();
            aimMap.Disable();
        }
    }
}
