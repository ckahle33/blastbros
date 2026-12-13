// Unlit two-tone puff for explosions and smoke: a flat palette color with a darker rim,
// and an ink outline, so effects match the cel-shaded world.
Shader "BlastBros/FlatPuff"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1, 0.82, 0.25, 1)
        _RimColor ("Rim Color", Color) = (1, 0.24, 0.5, 1)
        _OutlineColor ("Outline Color", Color) = (0.10, 0.06, 0.19, 1)
        _OutlineWidth ("Outline Width", Range(0, 0.02)) = 0.004
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _RimColor;
            half4 _OutlineColor;
            float _OutlineWidth;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "PuffForward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                half facing = saturate(dot(normalize(i.normalWS), viewDir));
                half rim = 1.0 - smoothstep(0.32, 0.36, facing);
                return half4(lerp(_BaseColor.rgb, _RimColor.rgb, rim), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };

            float4 vert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 centerWS = TransformObjectToWorld(float3(0, 0, 0));
                float3 dir = posWS - centerWS;
                float len = length(dir);
                dir = len > 1e-4 ? dir / len : float3(0, 1, 0);
                // Thin the ink as the puff shrinks, or vanishing puffs leave black specks behind.
                float radiusWS = len;
                float dist = distance(posWS, GetCameraPositionWS());
                float pxSize = radiusWS / max(dist, 0.01);           // puff radius in view-angle units
                float thin = saturate(pxSize / (_OutlineWidth * 6.0));
                posWS += dir * _OutlineWidth * dist * thin;
                return TransformWorldToHClip(posWS);
            }

            half4 frag() : SV_Target { return _OutlineColor; }
            ENDHLSL
        }
    }
    FallBack Off
}
