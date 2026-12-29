using System;
using System.Collections.Generic;
using UnityEngine;

namespace FlightSimulator.Sky
{
    /// <summary>
    /// One cumulus cloud: a dome with a flat base, as wide as <see cref="Radius"/> in every
    /// direction and <see cref="Height"/> tall. <see cref="Base"/> is the middle of its base.
    /// </summary>
    public readonly struct Cloud
    {
        public readonly Vector3 Base;
        public readonly float Radius;
        public readonly float Height;

        public Cloud(Vector3 cloudBase, float radius, float height)
        {
            Base = cloudBase;
            Radius = radius;
            Height = height;
        }
    }

    /// <summary>
    /// One soft puff of a cloud, drawn as a billboard <see cref="Size"/> metres across.
    /// <see cref="Height01"/> is how high it sits in its cloud (0 at the base, 1 at the top) and
    /// <see cref="SunSide"/> how much it faces the sun (-1 away, 1 towards), for its shading.
    /// </summary>
    public struct Puff
    {
        public Vector3 Position;
        public float Size;
        public float Height01;
        public float SunSide;
    }

    /// <summary>
    /// Lays out the clouds of the sky and the puffs each one is drawn with, and tells how deep a
    /// point is inside a cloud. Plain maths on a seeded <see cref="System.Random"/>, with no scene
    /// access, so the same seed always gives the same sky and it can be checked without Unity.
    /// </summary>
    public static class CloudShape
    {
        /// <summary>Fraction of a cloud's puffs laid along its base, which keeps the base flat.</summary>
        private const float BaseLayer = 0.35f;

        /// <summary>One of the heaps a cloud is made of. The foot is from the middle of its base.</summary>
        private struct Tower
        {
            public Vector3 Foot;
            public float Height;
            public float Radius;
        }

        /// <summary>
        /// Scatters <paramref name="count"/> clouds over a square <paramref name="area"/> metres wide,
        /// centred on the origin, with their bases between the two heights of
        /// <paramref name="baseAltitude"/> and their radii between those of <paramref name="radius"/>.
        /// Clouds keep a little apart where there is room, so they do not merge into one blanket.
        /// </summary>
        public static List<Cloud> Scatter(int seed, int count, float area, Vector2 baseAltitude, Vector2 radius)
        {
            var rng = new System.Random(seed);
            var clouds = new List<Cloud>(Math.Max(count, 0));
            float half = area * 0.5f;

            for (int i = 0; i < count; i++)
            {
                float r = Lerp(radius.x, radius.y, (float)Math.Pow(rng.NextDouble(), 1.5));
                float height = r * Lerp(0.55f, 1f, (float)rng.NextDouble());
                float y = Lerp(baseAltitude.x, baseAltitude.y, (float)rng.NextDouble());

                // Up to a few tries for a spot clear of the clouds already placed; the last try stays.
                Vector3 spot = default;
                for (int attempt = 0; attempt < 12; attempt++)
                {
                    spot = new Vector3(Lerp(-half, half, (float)rng.NextDouble()), y, Lerp(-half, half, (float)rng.NextDouble()));
                    if (IsClear(spot, r, clouds))
                    {
                        break;
                    }
                }

                clouds.Add(new Cloud(spot, r, height));
            }

            return clouds;
        }

        /// <summary>
        /// Adds the puffs that draw <paramref name="cloud"/> to <paramref name="puffs"/>: about one
        /// for every 5 m of radius. A third of them lie along the base, wide and low, so the cloud
        /// has the flat bottom of a cumulus. The rest pile up in a few towers of different heights, all
        /// inside the dome of the cloud, with smaller puffs towards their tops.
        /// <paramref name="towardSun"/> is the unit direction to the sun.
        /// </summary>
        public static void AddPuffs(Cloud cloud, System.Random rng, Vector3 towardSun, List<Puff> puffs)
        {
            int count = Mathf.Clamp(Mathf.RoundToInt(cloud.Radius / 5f), 24, 72);
            int baseCount = Mathf.RoundToInt(count * BaseLayer);
            Tower[] towers = MakeTowers(cloud, rng);

            for (int i = 0; i < count; i++)
            {
                float angle = (float)(rng.NextDouble() * Math.PI * 2.0);
                float spread = (float)Math.Sqrt(rng.NextDouble());
                var around = new Vector3((float)Math.Cos(angle), 0f, (float)Math.Sin(angle));
                float size;
                Vector3 offset;

                if (i < baseCount)
                {
                    size = cloud.Radius * Lerp(0.45f, 0.65f, (float)rng.NextDouble());
                    offset = around * (cloud.Radius * 0.75f * spread) + Vector3.up * (size * 0.3f);
                }
                else
                {
                    // The first towers are the biggest, and get the most puffs.
                    Tower tower = towers[(int)(towers.Length * Math.Pow(rng.NextDouble(), 1.4))];
                    float up = (float)Math.Pow(rng.NextDouble(), 0.7);
                    size = tower.Radius * Lerp(1.15f, 0.7f, up) * Lerp(0.8f, 1.15f, (float)rng.NextDouble());
                    float narrowing = (float)Math.Sqrt(1f - 0.8f * up * up);
                    offset = tower.Foot + around * (tower.Radius * 0.7f * spread * narrowing);
                    offset.y = Lerp(size * 0.3f, Math.Max(size * 0.3f, tower.Height - size * 0.25f), up);
                }

                // Seen from the middle of the cloud, a little above its base.
                Vector3 outward = offset - new Vector3(0f, cloud.Height * 0.4f, 0f);
                float sunSide = outward.sqrMagnitude > 1e-6f ? Vector3.Dot(outward.normalized, towardSun) : 0f;

                puffs.Add(new Puff
                {
                    Position = cloud.Base + offset,
                    Size = size,
                    Height01 = Mathf.Clamp01(offset.y / cloud.Height),
                    SunSide = sunSide,
                });
            }
        }

        /// <summary>The tallest near the middle and the others around it, as tall as the dome is there.</summary>
        private static Tower[] MakeTowers(Cloud cloud, System.Random rng)
        {
            var towers = new Tower[rng.Next(4, 8)];
            for (int i = 0; i < towers.Length; i++)
            {
                float angle = (float)(rng.NextDouble() * Math.PI * 2.0);
                float out01 = i == 0 ? 0.15f : Lerp(0.3f, 0.7f, (float)rng.NextDouble());
                float dome = cloud.Height * (float)Math.Sqrt(1f - out01 * out01);
                towers[i] = new Tower
                {
                    Foot = new Vector3((float)Math.Cos(angle), 0f, (float)Math.Sin(angle)) * (cloud.Radius * out01),
                    Height = dome * (i == 0 ? 1f : Lerp(0.5f, 1f, (float)rng.NextDouble())),
                    Radius = cloud.Radius * Lerp(0.52f, 0.36f, out01) * Lerp(0.85f, 1.15f, (float)rng.NextDouble()),
                };
            }

            return towers;
        }

        /// <summary>
        /// How deep <paramref name="point"/> is inside <paramref name="cloud"/>: 0 outside it,
        /// rising smoothly to 1 in its core. The base is soft for a few metres below it.
        /// </summary>
        public static float Inside(Vector3 point, Cloud cloud)
        {
            Vector3 d = point - cloud.Base;
            float up = d.y / cloud.Height;
            if (up < -0.08f || up > 1f)
            {
                return 0f;
            }

            float across = new Vector2(d.x, d.z).magnitude / cloud.Radius;
            float above = Math.Max(up, 0f);
            float q = across * across + above * above;
            if (q >= 1f)
            {
                return 0f;
            }

            // Thin at the edge, solid from half way in.
            float depth = Mathf.Clamp01((1f - q) * 2f);
            if (up < 0f)
            {
                depth *= 1f + up / 0.08f;
            }

            return depth * depth * (3f - 2f * depth);
        }

        /// <summary>The deepest <see cref="Inside"/> over all the clouds.</summary>
        public static float InsideAny(Vector3 point, IReadOnlyList<Cloud> clouds)
        {
            float deepest = 0f;
            for (int i = 0; i < clouds.Count; i++)
            {
                deepest = Math.Max(deepest, Inside(point, clouds[i]));
            }

            return deepest;
        }

        private static bool IsClear(Vector3 spot, float radius, List<Cloud> clouds)
        {
            foreach (Cloud other in clouds)
            {
                float gap = (radius + other.Radius) * 0.7f;
                float dx = spot.x - other.Base.x;
                float dz = spot.z - other.Base.z;
                if (dx * dx + dz * dz < gap * gap)
                {
                    return false;
                }
            }

            return true;
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
