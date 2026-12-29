using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FlightSimulator.Settings
{
    /// <summary>
    /// Applies the <see cref="GameSettings.GraphicsQuality"/> to the render pipeline, when the game starts and
    /// every time it changes. High is the pipeline asset as it is in the project. The levels below it draw fewer
    /// pixels, smooth fewer edges and keep the shadows closer to the camera. The HUD and the menus always
    /// have the full resolution of the screen.
    /// </summary>
    public static class GraphicsDetail
    {
        private readonly struct Level
        {
            public readonly float RenderScale;
            public readonly int EdgeSamples;
            public readonly float ShadowDistance;
            public readonly int ShadowCascades;
            public readonly int ShadowMapSize;

            public Level(float renderScale, int edgeSamples, float shadowDistance, int shadowCascades, int shadowMapSize)
            {
                RenderScale = renderScale;
                EdgeSamples = edgeSamples;
                ShadowDistance = shadowDistance;
                ShadowCascades = shadowCascades;
                ShadowMapSize = shadowMapSize;
            }
        }

        // Never fewer than 2 cascades: builds leave out the shaders for a single one.
        private static readonly Level Low = new Level(0.65f, 1, 400f, 2, 1024);
        private static readonly Level Medium = new Level(0.85f, 2, 800f, 3, 2048);

        private static UniversalRenderPipelineAsset pipeline;
        private static Level high;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Start()
        {
            pipeline = UniversalRenderPipeline.asset;
            if (pipeline == null)
            {
                return;
            }

            high = new Level(pipeline.renderScale, pipeline.msaaSampleCount, pipeline.shadowDistance,
                             pipeline.shadowCascadeCount, pipeline.mainLightShadowmapResolution);
            GameSettings.Changed += ApplyQuality;
            Application.quitting += Restore;
            ApplyQuality();
        }

        private static void ApplyQuality()
        {
            Apply(GameSettings.GraphicsQuality switch
            {
                GraphicsQuality.Low => Low,
                GraphicsQuality.Medium => Medium,
                _ => high,
            });
        }

        /// <summary>In the editor the asset outlives the game, so it goes back to how it was.</summary>
        private static void Restore()
        {
            GameSettings.Changed -= ApplyQuality;
            Application.quitting -= Restore;
            Apply(high);
        }

        private static void Apply(Level level)
        {
            pipeline.renderScale = level.RenderScale;
            pipeline.msaaSampleCount = level.EdgeSamples;
            pipeline.shadowDistance = level.ShadowDistance;
            pipeline.shadowCascadeCount = level.ShadowCascades;
            pipeline.mainLightShadowmapResolution = level.ShadowMapSize;
        }
    }
}
