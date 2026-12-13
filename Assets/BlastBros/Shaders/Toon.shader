// Blast Bros toon shader (URP): two hard light bands (lit / violet shade), cast shadows
// in the same shade, a crisp rim, and an ink outline pass. The outline follows smoothed
// normals baked into UV3 by MeshUtil.Smoothed (so hard-edged boxes outline without gaps)
// and is sized in screen pixels, so every line in the game has the same weight.
Shader "BlastBros/Toon"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _ShadowTint ("Shadow Tint", Color) = (0.36, 0.29, 0.54, 1)
        _OutlineColor ("Outline Color", Color) = (0.10, 0.06, 0.19, 1)
        _OutlineWidth ("Outline Width", Range(0, 0.02)) = 0.0045
        [ToggleUI] _Checker ("Tiled Top", Float) = 0
        _TileLight ("Light Tile", Color) = (1, 0.96, 0.87, 1)
        _TileDark ("Dark Tile", Color) = (1, 0.89, 0.70, 1)
        _CheckerScale ("Checker Size (m)", Float) = 3
        _RimStrength ("Rim Strength", Range(0, 1)) = 0.25
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _TileLight, _TileDark;
            half4 _ShadowTint;
            half4 _OutlineColor;
            float _OutlineWidth;
            half _Checker;
            float _CheckerScale;
            half _RimStrength;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ToonForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogFactor : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalWS);
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light light = GetMainLight(shadowCoord);

                half ndl = saturate(dot(n, light.direction));
                half lit = ndl * light.shadowAttenuation;
                // Two hard bands: shade or lit. A narrow smoothstep keeps the edge crisp but antialiased.
                half band = smoothstep(0.17, 0.2, lit);

                half3 baseCol = _BaseColor.rgb;
                if (_Checker > 0.5 && n.y > 0.90)
                {
                    // Filter the grid across a pixel footprint to avoid shimmering in the distance.
                    float2 uv = i.positionWS.xz / max(_CheckerScale, 0.01);
                    float2 footprint = max(fwidth(uv), 0.0001);
                    float2 a = abs(frac((uv - 0.5 * footprint) * 0.5) - 0.5);
                    float2 b = abs(frac((uv + 0.5 * footprint) * 0.5) - 0.5);
                    float2 grid = 2.0 * (a - b) / footprint;
                    baseCol = lerp(_TileDark.rgb, _TileLight.rgb, saturate(0.5 + 0.5 * grid.x * grid.y));
                }

                half3 shade = baseCol * lerp(_ShadowTint.rgb, half3(0.56, 0.56, 0.68), 0.58);
                half3 col = lerp(shade, baseCol, band) * lerp(half3(1, 1, 1), saturate(light.color), 0.18);

                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                half rim = smoothstep(0.62, 0.66, 1.0 - saturate(dot(n, viewDir))) * band;
                col += rim * _RimStrength * baseCol * (1.0 - baseCol);

                col = MixFog(col, i.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 smoothOS : TEXCOORD3;   // smoothed normal from MeshUtil.Smoothed; zero if absent
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float fogFactor : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 dirWS;
                if (dot(v.smoothOS, v.smoothOS) > 0.01)
                    dirWS = TransformObjectToWorldNormal(v.smoothOS);
                else
                {
                    // Fallback for meshes without baked normals: push out from the object's center.
                    dirWS = posWS - TransformObjectToWorld(float3(0, 0, 0));
                    dirWS = dot(dirWS, dirWS) > 1e-8 ? normalize(dirWS) : float3(0, 1, 0);
                }
                float4 posCS = TransformWorldToHClip(posWS);
                float2 nCS = mul((float3x3)UNITY_MATRIX_VP, dirWS).xy;
                float l = length(nCS);
                nCS = l > 1e-5 ? nCS / l : float2(0, 0);
                // Width in pixels (0.0045 -> ~5px at 1080p, never under ~3px), thinning past
                // 10m so far-away things don't turn into ink blobs.
                float px = _OutlineWidth * 1100.0 * max(_ScreenParams.y / 1080.0, 0.7) * lerp(1.0, 0.5, saturate((posCS.w - 10.0) / 50.0));
                posCS.xy += nCS * px * 2.0 / _ScreenParams.xy * posCS.w;
                o.positionCS = posCS;
                o.fogFactor = ComputeFogFactor(posCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                if (_OutlineWidth <= 0) discard;
                return half4(MixFog(_OutlineColor.rgb, i.fogFactor), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 vert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(v.normalOS);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, nWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return positionCS;
            }

            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 vert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                return TransformObjectToHClip(v.positionOS.xyz);
            }

            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                return half4(normalize(i.normalWS), 0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
