Shader "MoleHunt/HandForegroundDepth"
{
    Properties
    {
        _HandMask("Hand mask (r: hand, g: share of hand around the pixel)", 2D) = "black" {}
        _HandOffset("Mask offset (uv)", Vector) = (0,0,0,0)
        _HandRefine("Decide the edge from the camera colour", Float) = 0
        _HandChroma("Hand chroma range (a min, a max, b min, b max)", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry-100" }
        Pass
        {
            Name "HandForeground"
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZTest Always ZWrite On ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_HandMask); SAMPLER(sampler_HandMask);
            // The live camera picture, copied right after the AR background (HandCameraCopyPass).
            TEXTURE2D(_HandCameraColor);
            // How far the hand has moved since the mask's frame, in mask uv (top-down): the mask is read from where the hand was.
            CBUFFER_START(UnityPerMaterial)
            float4 _HandOffset;
            float4 _HandChroma;
            float _HandRefine;
            CBUFFER_END
            // CIELab a and b of a linear colour: the same measure the mask's chroma range was taken in.
            float2 Chroma(float3 linearColor)
            {
                float3 xyz = float3(dot(linearColor, float3(.4124564, .3575761, .1804375)) / .95047,
                    dot(linearColor, float3(.2126729, .7151522, .072175)),
                    dot(linearColor, float3(.0193339, .119192, .9503041)) / 1.08883);
                // (lerp over step, not a vector conditional: every mobile shader compiler takes it the same way)
                float3 f = lerp(7.787 * xyz + 16.0 / 116.0, pow(max(xyz, 1e-6), 1.0 / 3.0), step(.008856, xyz));
                return float2(500 * (f.x - f.y), 200 * (f.y - f.z));
            }
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = float4(input.positionOS.xy, UNITY_NEAR_CLIP_VALUE, 1);
                o.positionCS.y *= _ProjectionParams.x;
                o.uv = float2(input.uv.x, 1-input.uv.y);
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv - _HandOffset.xy;
                clip(min(min(uv.x, uv.y), min(1 - uv.x, 1 - uv.y)));
                float2 mask = SAMPLE_TEXTURE2D(_HandMask, sampler_HandMask, uv).rg;
                if (_HandRefine < .5) { clip(mask.r - .5); return 0; }
                // Deep inside the hand: hand, whatever its colour there (a nail, a ring, a highlight).
                // With no hand near: not hand. In the band between, the camera's own colour at this very pixel
                // decides, so the edge is the hand's real one at the screen's resolution, in this frame.
                if (mask.g >= .8) return 0;
                clip(mask.g - .04);
                float3 seen = SAMPLE_TEXTURE2D_LOD(_HandCameraColor, sampler_LinearClamp, GetNormalizedScreenSpaceUV(input.positionCS), 0).rgb;
                #ifdef UNITY_COLORSPACE_GAMMA
                seen = SRGBToLinear(seen);
                #endif
                float2 chroma = Chroma(seen);
                clip(min(min(chroma.x - _HandChroma.x, _HandChroma.y - chroma.x), min(chroma.y - _HandChroma.z, _HandChroma.w - chroma.y)));
                return 0;
            }
            ENDHLSL
        }
    }
}
