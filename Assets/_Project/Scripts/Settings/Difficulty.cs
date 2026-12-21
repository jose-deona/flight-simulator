namespace FlightSimulator.Settings
{
    /// <summary>
    /// How good the enemy pilots are. Each level flies a brain taken from a different point of the
    /// training (see <c>EnemyBrains</c>), from a pilot that has just learnt to fly to the one that won
    /// the self-play duels.
    /// </summary>
    public enum Difficulty
    {
        Easy = 0,
        Normal = 1,
        Hard = 2,
    }
}
