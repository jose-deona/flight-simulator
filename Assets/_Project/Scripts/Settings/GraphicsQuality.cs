namespace FlightSimulator.Settings
{
    /// <summary>
    /// How much detail the game is drawn with. It changes only the looks: every level shows the same
    /// planes, clouds and buildings, so nobody sees less in an online match. See <see cref="GraphicsDetail"/>.
    /// </summary>
    public enum GraphicsQuality
    {
        Low = 0,
        Medium = 1,
        High = 2,
    }
}
