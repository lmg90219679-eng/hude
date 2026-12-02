// 창밖 풍경용 단순 셰이더: 조명과 안개를 받지 않고(실내 안개가 바깥을 까맣게 지우지 않게), 멀어질수록 하늘빛으로 옅어진다.
Shader "Escape/OutdoorUnlit"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Color", Color) = (1,1,1,1)
        _Haze ("Haze Color", Color) = (0.05, 0.09, 0.17, 1)
        _HazeStart ("Haze Start", Float) = 40
        _HazeEnd ("Haze End", Float) = 300
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "Unlit"
            Cull Off
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _Haze;
                float _HazeStart;
                float _HazeEnd;
            CBUFFER_END

            struct Attr { float4 pos : POSITION; float2 uv : TEXCOORD0; half4 col : COLOR; };
            struct Vary { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 col : COLOR; float dist : TEXCOORD1; };

            Vary vert(Attr i)
            {
                Vary o;
                float3 wp = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(wp);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.col = i.col;
                o.dist = distance(wp, _WorldSpaceCameraPos);
                return o;
            }

            half4 frag(Vary i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half3 c = t.rgb * _BaseColor.rgb * i.col.rgb;
                float h = saturate((i.dist - _HazeStart) / max(1.0, _HazeEnd - _HazeStart));
                c = lerp(c, _Haze.rgb, h * h);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
