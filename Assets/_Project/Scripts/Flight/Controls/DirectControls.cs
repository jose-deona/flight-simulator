using FlightSimulator.Settings;
using UnityEngine;

namespace FlightSimulator.Flight
{
    /// <summary>
    /// The controls of a real plane: the stick asks for pitch and roll, and the triggers move the
    /// throttle lever, with the air brake past its idle end.
    /// </summary>
    public sealed class DirectControls : IControlScheme
    {
        private readonly FlightActions actions;
        private readonly float throttleChangeRate;

        /// <param name="throttleChangeRate">Throttle units per second with a trigger fully pressed.</param>
        public DirectControls(FlightActions actions, float throttleChangeRate)
        {
            this.actions = actions;
            this.throttleChangeRate = throttleChangeRate;
        }

        public void Fly(PlaneInput input, float deltaTime)
        {
            input.Pitch = GameSettings.InvertPitch ? -actions.Pitch : actions.Pitch;
            input.Roll = actions.Roll;
            input.Yaw = actions.Yaw;

            // The triggers move the throttle lever instead of setting it, so it stays
            // where it was left when they are released (like the keyboard).
            input.Throttle += actions.Throttle * throttleChangeRate * deltaTime;
            input.AirBrake = input.Throttle <= 0f ? -actions.Throttle : 0f;

            input.FireGun = actions.FireGun;
            input.FireMissile = actions.FireMissile;
            input.DropFlares = actions.DropFlares;
        }

        public void Reset()
        {
        }
    }
}
