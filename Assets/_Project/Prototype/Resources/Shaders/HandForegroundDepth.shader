Shader "MoleHunt/HandForegroundDepth"
{
    Properties { _HandMask("Hand mask", 2D) = "black" {} }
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
                clip(SAMPLE_TEXTURE2D(_HandMask, sampler_HandMask, input.uv).r - .5);
                return 0;
            }
            ENDHLSL
        }
    }
}
