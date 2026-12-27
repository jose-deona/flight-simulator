// Draws the menus and the HUD on the screen that a VR headset shows in front of the player (VrScreen).
//
// The screen can be far away, so that both eyes see its marks where the planes are, and still be
// hidden only by the cockpit: _DepthScale says at what part of its real distance it counts as being.
// Bringing a point towards the eye does not move it in the view, only in depth, and each eye does it
// on its own.
Shader "FlightSimulator/HeadsetScreen"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Panel", 2D) = "black" {}
        _DepthScale ("Depth, as a part of the distance", Range(0.001, 1)) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+200"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "HeadsetScreen"

            // The panel comes with its colour already multiplied by its opacity.
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float _DepthScale;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 fromEye = TransformWorldToView(TransformObjectToWorld(input.positionOS.xyz));
                output.positionCS = TransformWViewToHClip(fromEye * _DepthScale);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // Not on the minimap, whose camera looks straight down.
                if (unity_OrthoParams.w > 0.5)
                {
                    discard;
                }

                // A little sharper than it would come out by itself: it is almost all letters and thin lines.
                return SAMPLE_TEXTURE2D_BIAS(_MainTex, sampler_MainTex, input.uv, -0.5);
            }
            ENDHLSL
        }
    }
}
