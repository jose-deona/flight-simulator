// Draws the symbols of the head-up display as a real, collimated HUD shows them: at infinity,
// and only where the pilot sees them through the glass.
//
// The symbols are a texture on a large quad far ahead of the plane, so each one lies in a fixed
// direction from the cockpit (the horizon line lies on the real horizon, the target box on the
// target), whichever way the head moves. Each pixel is kept only if the line from the eye to it
// crosses the glass, so the glass is a window onto the symbols, as on the real thing. It works for
// each eye on its own, so it is the same in VR.
//
// The glass is given in the object space of the quad, which is the plane's: both are parts of the
// plane, so the numbers never change while it flies.
Shader "FlightSimulator/HudProjection"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Symbols", 2D) = "black" {}
        [HDR] _Tint ("Tint", Color) = (0.5, 1.8, 0.85, 1)
        _Backing ("Darkening behind the symbols", Range(0, 1)) = 0.6
        _GlassCentre ("Glass centre (object space)", Vector) = (0, 0, 0, 0)
        _GlassRight ("Glass half width (object space)", Vector) = (1, 0, 0, 0)
        _GlassUp ("Glass half height (object space)", Vector) = (0, 1, 0, 0)
        _EdgeFade ("Edge fade", Range(0.001, 0.5)) = 0.03
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+100"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "HudProjection"

            // Light added on top of the view, with a little darkening behind it, so the symbols stay
            // readable against a bright sky. Drawn over everything: a projected symbol is never
            // hidden by a building that happens to be closer than the quad.
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Backing;
                float4 _GlassCentre;
                float4 _GlassRight;
                float4 _GlassUp;
                half _EdgeFade;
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
                float3 positionOS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.positionOS = input.positionOS.xyz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // Only an eye looks through the glass: the top-down minimap camera never draws it.
                if (unity_OrthoParams.w > 0.5)
                {
                    discard;
                }

                // Where the line from this eye to the pixel crosses the plane of the glass. It must
                // cross it between the two, inside the pane.
                float3 eye = TransformWorldToObject(GetCameraPositionWS());
                float3 toPixel = input.positionOS - eye;
                float3 normal = cross(_GlassRight.xyz, _GlassUp.xyz);
                float facing = dot(toPixel, normal);
                if (abs(facing) < 1e-6)
                {
                    discard;
                }

                float along = dot(_GlassCentre.xyz - eye, normal) / facing;
                if (along <= 0.0 || along >= 1.0)
                {
                    discard;
                }

                float3 onGlass = eye + toPixel * along - _GlassCentre.xyz;
                float u = dot(onGlass, _GlassRight.xyz) / dot(_GlassRight.xyz, _GlassRight.xyz);
                float v = dot(onGlass, _GlassUp.xyz) / dot(_GlassUp.xyz, _GlassUp.xyz);
                float inside = 1.0 - max(abs(u), abs(v));
                if (inside <= 0.0)
                {
                    discard;
                }

                // The symbols are drawn white on black; the tint gives them the HUD's green.
                half4 symbols = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half ink = max(symbols.r, max(symbols.g, symbols.b));
                half fade = saturate(inside / _EdgeFade);
                return half4(symbols.rgb * _Tint.rgb, ink * _Backing) * fade;
            }
            ENDHLSL
        }
    }
}
