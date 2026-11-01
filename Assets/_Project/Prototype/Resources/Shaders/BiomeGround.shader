Shader "MoleHunt/BiomeGround"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _Smoothness ("Smoothness", Range(0,1)) = 0.15
        _Feather ("Edge width / cell", Range(0.01,0.5)) = 0.15
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-5" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _BaseColor;
            float _Smoothness, _Feather;
            CBUFFER_END
            struct A { float4 positionOS:POSITION; float2 uv:TEXCOORD0; float4 edges:TEXCOORD1; float2 cell:TEXCOORD2; float4 cuts:TEXCOORD3; };
            struct V { float4 positionCS:SV_POSITION; float3 world:TEXCOORD0; float2 uv:TEXCOORD1; float4 edges:TEXCOORD2; float2 cell:TEXCOORD3; float3 normal:TEXCOORD4; float4 cuts:TEXCOORD5; };
            V vert(A a)
            {
                V v; v.world=TransformObjectToWorld(a.positionOS.xyz); v.positionCS=TransformWorldToHClip(v.world);
                v.normal=TransformObjectToWorldNormal(float3(0,1,0));
                v.uv=a.uv*_BaseMap_ST.xy+_BaseMap_ST.zw; v.edges=a.edges; v.cell=a.cell; v.cuts=a.cuts; return v;
            }
            half4 frag(V v):SV_Target
            {
                float4 distance=float4(v.cell.x,1-v.cell.x,v.cell.y,1-v.cell.y);
                distance=lerp(float4(1,1,1,1),distance,v.edges);
                float edgeDistance=min(min(distance.x,distance.y),min(distance.z,distance.w));
                // Feather the actual diagonal mesh boundary, in the same units as axis-aligned edges.
                float4 diagonal=float4(v.cell.x+v.cell.y,v.cell.x+1-v.cell.y,2-v.cell.x-v.cell.y,1-v.cell.x+v.cell.y);
                diagonal=lerp(float4(1,1,1,1),(diagonal-v.cuts)*.70710678,step(0,v.cuts));
                edgeDistance=min(edgeDistance,min(min(diagonal.x,diagonal.y),min(diagonal.z,diagonal.w)));
                half alpha=smoothstep(0,_Feather,edgeDistance);
                half3 albedo=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,v.uv).rgb*_BaseColor.rgb;
                // Broad, continuous variation: no per-cell seams or extra texture fetches.
                albedo *= 1 + .035*sin(v.uv.x*2.1+sin(v.uv.y*1.7));
                InputData input=(InputData)0;
                input.positionWS=v.world; input.normalWS=normalize(v.normal);
                input.viewDirectionWS=GetWorldSpaceNormalizeViewDir(v.world);
                input.shadowCoord=TransformWorldToShadowCoord(v.world);
                input.bakedGI=SampleSH(input.normalWS);
                input.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(v.positionCS);
                input.shadowMask=half4(1,1,1,1);
                SurfaceData surface=(SurfaceData)0;
                surface.albedo=albedo; surface.smoothness=_Smoothness; surface.occlusion=1; surface.alpha=1;
                half4 color=UniversalFragmentPBR(input,surface); color.a=alpha*_BaseColor.a; return color;
            }
            ENDHLSL
        }
    }
}
