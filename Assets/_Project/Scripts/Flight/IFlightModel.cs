namespace FlightSimulator.Flight
{
    /// <summary>
    /// How a plane flies: turns the pilot's commands into forces and rotations on the Rigidbody.
    /// <see cref="PlaneController"/> picks one from its <see cref="PlaneStats"/> (Strategy pattern), so the same
    /// plane and the same pilots can fly the simple arcade model or the aerodynamic one.
    /// </summary>
    public interface IFlightModel
    {
        /// <summary>Slowest speed, in m/s, at which the wings hold the plane up in level flight.</summary>
        float StallSpeed { get; }

        /// <summary>True while the wings are not holding the plane up.</summary>
        bool IsStalled { get; }

        /// <summary>Applies one physics step of forces and rotation. Called from FixedUpdate.</summary>
        void Fly(float deltaTime);

        /// <summary>Forgets anything kept between steps, for a plane that respawns.</summary>
        void Reset();
    }
}
