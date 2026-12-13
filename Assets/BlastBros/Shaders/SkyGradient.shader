// Palette gradient sky for Blast Bros: top, horizon and bottom colors, plus a soft sun disc.
Shader "BlastBros/SkyGradient"
{
    Properties
    {
        _TopColor ("Top", Color) = (0.36, 0.78, 1, 1)
        _HorizonColor ("Horizon", Color) = (0.81, 0.96, 1, 1)
        _BottomColor ("Bottom", Color) = (1, 0.91, 0.72, 1)
        _SunColor ("Sun", Color) = (1, 0.97, 0.85, 1)
        _SunSize ("Sun Size", Range(0.9, 0.9999)) = 0.9975
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _HorizonColor;
                half4 _BottomColor;
                half4 _SunColor;
                float _SunSize;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                half3 col = d.y >= 0
                    ? lerp(_HorizonColor.rgb, _TopColor.rgb, pow(saturate(d.y), 0.6))
                    : lerp(_HorizonColor.rgb, _BottomColor.rgb, pow(saturate(-d.y), 0.5));
                Light sun = GetMainLight();
                half s = smoothstep(_SunSize, _SunSize + 0.0008, dot(d, sun.direction));
                col = lerp(col, _SunColor.rgb, s);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
