// CORDON — one shader for every model of the game (characters, props, pickups, decor).
// Albedo comes from the shared palette texture (T_Palette): RGB = color, A = 1 - emission mask.
// Vertex colors carry the AO / grime / flood mud baked in Blender (Tools/Blender/cordon_kit.py).
// Extras for the game: a hit flash, an extra glow (elites, Cristallisés), a cold rim that lifts
// silhouettes off the dark ground, and a faint wet sheen (Univers.md 9.5: everything is wet).
// Beauty pass (2026-11-27): the set's spots and other point/spot lights light the models too (the live stage's key,
// rims and beams), a soft "top light" reads the volumes from the top-down camera, and a thin screen-constant outline
// (pass "Outline", LightMode SRPDefaultUnlit) detaches each body from the crowd. Decor materials switch the outline
// pass off (Material.SetShaderPassEnabled("SRPDefaultUnlit", false)): only characters, weapons and pickups get it.
Shader "Cordon/Character"
{
    Properties
    {
        [MainTexture] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _EmissionStrength ("Emission (palette alpha)", Float) = 0.85
        _EmissionTint ("Emission Tint", Color) = (1, 1, 1, 1)
        _Glow ("Extra Glow", Color) = (0, 0, 0, 0)
        _GlowRim ("Glow on the rim only", Range(0, 1)) = 0.6
        _Flash ("Flash", Range(0, 1)) = 0
        _FlashColor ("Flash Color", Color) = (1, 1, 1, 1)
        _RimColor ("Rim (cold)", Color) = (0.32, 0.4, 0.5, 1)
        _RimPower ("Rim Power", Float) = 3.5
        _Ambient ("Ambient", Range(0, 2)) = 1
        _Wrap ("Light Wrap", Range(0, 1)) = 0.35
        _VertexAO ("Vertex AO", Range(0, 1)) = 1
        _Smoothness ("Wet Sheen", Range(0, 1)) = 0.25
        _TopLight ("Top Light (volumes seen from above)", Range(0, 1)) = 0.22
        _OutlineWidth ("Outline Width (px at 1080p)", Range(0, 4)) = 1.5
        _OutlineDark ("Outline Darkness", Range(0, 1)) = 0.82
        _OutlineColor ("Outline Tint", Color) = (0.03, 0.035, 0.05, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _EmissionStrength;
            half4 _EmissionTint;
            half4 _Glow;
            half _GlowRim;
            half _Flash;
            half4 _FlashColor;
            half4 _RimColor;
            half _RimPower;
            half _Ambient;
            half _Wrap;
            half _VertexAO;
            half _Smoothness;
            half _TopLight;
            half _OutlineWidth;
            half _OutlineDark;
            half4 _OutlineColor;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 color : TEXCOORD3;
                half fogFactor : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.color = v.color;
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half3 ao = lerp(half3(1, 1, 1), i.color.rgb, _VertexAO);
                half3 albedo = tex.rgb * _BaseColor.rgb * ao;
                half emissionMask = 1.0h - tex.a;

                half3 n = normalize(i.normalWS);
                half3 view = SafeNormalize(GetWorldSpaceViewDir(i.positionWS));

                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(i.positionWS));
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                #endif
                Light light = GetMainLight(shadowCoord);
                half atten = light.shadowAttenuation * light.distanceAttenuation;
                half ndl = saturate((dot(n, light.direction) + _Wrap) / (1.0h + _Wrap));
                half3 diffuse = light.color * (ndl * atten);
                half3 ambient = SampleSH(n) * _Ambient;

                half3 h = SafeNormalize(light.direction + view);
                half spec = pow(saturate(dot(n, h)), lerp(8.0h, 64.0h, _Smoothness)) * _Smoothness * atten;

                // The set's spots, the muzzle and fire point lights: same wrapped diffuse + sheen, no shadows.
                half3 extraSpec = 0;
                #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
                {
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    uint pixelLightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light al = GetAdditionalLight(lightIndex, i.positionWS);
                        half aAtt = al.distanceAttenuation * al.shadowAttenuation;
                        half aNdl = saturate((dot(n, al.direction) + _Wrap) / (1.0h + _Wrap));
                        diffuse += al.color * (aNdl * aAtt);
                        half3 ah = SafeNormalize(al.direction + view);
                        extraSpec += al.color * (pow(saturate(dot(n, ah)), lerp(8.0h, 64.0h, _Smoothness)) * _Smoothness * aAtt * 0.35h);
                    LIGHT_LOOP_END
                }
                #endif

                // Top light: the shoulders, heads and caps catch the sky, the undersides stay in shade.
                ambient *= 1.0h + _TopLight * (n.y * 1.6h - 0.3h);

                half rim = pow(1.0h - saturate(dot(n, view)), _RimPower);
                half3 color = albedo * (diffuse + ambient) + (light.color * spec * 0.35h + extraSpec) * ao;
                color += _RimColor.rgb * rim * (0.35h + 0.65h * ndl) * ao.g;
                color += tex.rgb * emissionMask * _EmissionStrength * _EmissionTint.rgb;
                color += _Glow.rgb * lerp(1.0h, rim * 2.0h, _GlowRim);
                color = lerp(color, _FlashColor.rgb * 1.6h, _Flash);

                color = MixFog(color, i.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        // Thin outline: the back faces pushed out along the normal by a constant number of SCREEN pixels (1.5 px at 1080 p,
        // scaled with the resolution), colored with the palette darkened toward _OutlineColor. Elites' amber glow tints it.
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex OutlineVert
            #pragma fragment OutlineFrag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half fogFactor : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings OutlineVert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                float4 pos = TransformObjectToHClip(v.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(v.normalOS);
                // the normal's direction on screen, in pixels (clip x spans the width, y the height)
                float2 nPx = mul((float3x3)GetWorldToHClipMatrix(), nWS).xy * _ScreenParams.xy;
                float len = length(nPx);
                float2 dirPx = len > 1e-4 ? nPx / len : float2(0, 0);
                float px = _OutlineWidth * (_ScreenParams.y / 1080.0);
                pos.xy += dirPx * (px * 2.0) / _ScreenParams.xy * pos.w;
                o.positionCS = pos;
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fogFactor = ComputeFogFactor(pos.z);
                return o;
            }

            half4 OutlineFrag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                half3 color = lerp(tex * 0.5h, _OutlineColor.rgb, _OutlineDark);
                color += _Glow.rgb * 0.9h;
                color = lerp(color, _FlashColor.rgb * 0.9h, _Flash * 0.6h);
                color = MixFog(color, i.fogFactor);
                return half4(color, 1);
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
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 ShadowVert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDir = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDir));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return positionCS;
            }

            half4 ShadowFrag() : SV_Target { return 0; }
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
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 DepthVert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                return TransformObjectToHClip(v.positionOS.xyz);
            }

            half DepthFrag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
