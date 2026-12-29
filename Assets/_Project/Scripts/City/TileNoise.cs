using UnityEngine;

namespace FlightSimulator.City
{
    /// <summary>
    /// Smooth random values over a square that repeats without a seam, for the stains and the grain
    /// of the textures made from code.
    /// </summary>
    public sealed class TileNoise
    {
        private readonly float[] values;
        private readonly int cells;

        /// <param name="cells">Random values along each side of the square.</param>
        public TileNoise(System.Random random, int cells)
        {
            this.cells = cells;
            values = new float[cells * cells];
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = (float)random.NextDouble();
            }
        }

        /// <summary>Value from 0 to 1 at a point of the square, whose sides go from 0 to 1.</summary>
        public float At(float u, float v)
        {
            float x = u * cells;
            float y = v * cells;
            int left = (int)x;
            int bottom = (int)y;
            float fx = Smooth(x - left);
            float fy = Smooth(y - bottom);

            left %= cells;
            bottom %= cells;
            int right = (left + 1) % cells;
            int top = (bottom + 1) % cells;

            float low = Mathf.LerpUnclamped(values[bottom * cells + left], values[bottom * cells + right], fx);
            float high = Mathf.LerpUnclamped(values[top * cells + left], values[top * cells + right], fx);
            return Mathf.LerpUnclamped(low, high, fy);
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);
    }
}
