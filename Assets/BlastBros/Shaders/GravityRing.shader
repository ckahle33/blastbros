Shader "BlastBros/GravityRing"
{
    Properties
    {
        _Opacity ("Opacity", Range(0, 1)) = 0.46
        _Fill ("Fill", Color) = (0.42, 0.72, 1, 1)
        _Edge ("Edge", Color) = (0.83, 0.94, 1, 1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Fill, _Edge;
                float _Opacity;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float2 radial : TEXCOORD0; };

            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.radial = positionOS.xy * 2.0;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float r = length(i.radial);
                float pixel = fwidth(r);
                float rim = smoothstep(0.87 - pixel, 0.965, r);
                float fade = 1.0 - smoothstep(0.965 - pixel, 1.0, r);
                float alpha = _Opacity * (0.13 + 0.87 * rim) * fade;
                return half4(lerp(_Fill.rgb, _Edge.rgb, rim), alpha);
            }
            ENDHLSL
        }
    }
}
