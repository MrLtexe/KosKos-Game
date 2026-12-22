Shader "KosKos/AnimeToon"
{
    Properties
    {
        [Header(Base Surface)]
        [MainTexture] _BaseMap ("Base Map (Albedo)", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Alpha Clipping", Float) = 0.0
        _Cutoff ("Alpha Cutoff", Range(0.0, 1.0)) = 0.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode", Float) = 2.0
        [Toggle(_NORMALMAP)] _UseNormalMap ("Use Normal Map", Float) = 0.0
        [NoScaleOffset] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0.0, 2.0)) = 1.0
        [NoScaleOffset] _OcclusionMap ("Occlusion Map (G)", 2D) = "white" {}
        _OcclusionStrength ("Occlusion Map Strength", Range(0.0, 1.0)) = 1.0

        [Header(Anime Shadow Layers)]
        _BandCount ("Shadow Band Count", Range(2.0, 6.0)) = 4.0
        _ShadowThreshold ("Shadow Threshold", Range(-1.0, 1.0)) = 0.1
        _ShadowSoftness ("Band Edge Softness", Range(0.0, 0.5)) = 0.02
        _LightWrap ("Half-Lambert Wrap", Range(0.0, 1.0)) = 1.0
        _MidShadowTint ("1st Shadow Tint (Mid)", Color) = (0.74, 0.72, 0.88, 1)
        _ShadowTint ("2nd Shadow Tint (Core)", Color) = (0.48, 0.43, 0.64, 1)
        _DeepShadowTint ("3rd Shadow Tint (Deep)", Color) = (0.24, 0.20, 0.38, 1)
        _ShadowSaturation ("Shadow Saturation Boost", Range(0.5, 1.5)) = 1.15
        [ToggleUI] _ReceiveShadows ("Receive Cast Shadows", Float) = 1.0
        _CastShadowStrength ("Cast Shadow Depth", Range(0.0, 1.0)) = 0.52
        _AOInfluence ("SSAO and Crevice Influence", Range(0.0, 1.5)) = 0.95
        _OverhangDarkening ("Underside Darkening", Range(0.0, 0.4)) = 0.14
        _AmbientInfluence ("Ambient GI Influence", Range(0.0, 1.0)) = 0.20

        [Header(Anime Rim Light)]
        [Toggle(_RIMLIGHT)] _UseRimLight ("Enable Rim Light", Float) = 1.0
        _RimColor ("Rim Color", Color) = (0.88, 0.92, 1.0, 1.0)
        _RimThreshold ("Rim Threshold", Range(0.5, 0.98)) = 0.82
        _RimSoftness ("Rim Edge Softness", Range(0.0, 0.2)) = 0.02
        _RimIntensity ("Rim Intensity", Range(0.0, 2.0)) = 0.35
        _RimLightAlign ("Rim Sun Alignment", Range(0.0, 1.0)) = 0.75

        [Header(Specular and Stylized Extras)]
        [Toggle(_SPECULAR)] _SPECULAR ("Enable Specular", Float) = 0.0
        _SpecColor ("Specular Color", Color) = (1, 1, 1, 1)
        _SpecularSize ("Specular Size", Range(0.8, 0.999)) = 0.96
        [Toggle(_HALFTONE)] _HALFTONE ("Enable Halftone Dots", Float) = 0.0
        _DotScale ("Halftone Dot Scale", Float) = 6.0
        _DotAngle ("Halftone Dot Angle", Float) = 45.0
        _HalftoneStrength ("Halftone Strength", Range(0.0, 2.0)) = 0.8
        _HalftoneSoftness ("Halftone Softness", Range(0.0, 1.0)) = 0.4
        [Toggle(_EMISSION)] _UseEmission ("Enable Emission", Float) = 0.0
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        [NoScaleOffset] _EmissionMap ("Emission Map", 2D) = "white" {}
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
            "IgnoreProjector" = "True"
        }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);        SAMPLER(sampler_BumpMap);
        TEXTURE2D(_OcclusionMap);   SAMPLER(sampler_OcclusionMap);
        TEXTURE2D(_EmissionMap);    SAMPLER(sampler_EmissionMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BaseColor;
            float4 _MidShadowTint;
            float4 _ShadowTint;
            float4 _DeepShadowTint;
            float4 _RimColor;
            float4 _SpecColor;
            float4 _EmissionColor;
            float _Cutoff;
            float _BumpScale;
            float _OcclusionStrength;
            float _BandCount;
            float _ShadowThreshold;
            float _ShadowSoftness;
            float _LightWrap;
            float _ShadowSaturation;
            float _ReceiveShadows;
            float _CastShadowStrength;
            float _AOInfluence;
            float _OverhangDarkening;
            float _AmbientInfluence;
            float _RimThreshold;
            float _RimSoftness;
            float _RimIntensity;
            float _RimLightAlign;
            float _SpecularSize;
            float _DotScale;
            float _DotAngle;
            float _HalftoneStrength;
            float _HalftoneSoftness;
        CBUFFER_END

        void ApplyAlphaClip(float2 uv)
        {
        #if defined(_ALPHATEST_ON)
            half alpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a * _BaseColor.a;
            clip(alpha - _Cutoff);
        #endif
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags
            {
                "LightMode" = "UniversalForward"
            }

            Cull [_Cull]
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex AnimeForwardVert
            #pragma fragment AnimeForwardFrag

            // Material Keywords
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _RIMLIGHT
            #pragma shader_feature_local_fragment _SPECULAR
            #pragma shader_feature_local_fragment _HALFTONE
            #pragma shader_feature_local_fragment _EMISSION

            // Universal Pipeline Keywords
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            // GPU Instancing
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
                float4 tangentOS    : TANGENT;
                float2 uv           : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float2 uv           : TEXCOORD0;
                float3 positionWS   : TEXCOORD1;
                float3 normalWS     : TEXCOORD2;
            #if defined(_NORMALMAP)
                float4 tangentWS    : TEXCOORD3;
            #endif
                float fogFactor     : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float3 BoostSaturation(float3 c, float sat)
            {
                float luma = dot(c, float3(0.2126, 0.7152, 0.0722));
                return max(0.0, lerp(luma.xxx, c, sat));
            }

            float QuantizeAnimeBands(float value, int bands, float softness)
            {
                int edges = max(1, bands - 1);
                float aa = fwidth(value) * 0.75;
                float feather = max(aa, softness * 0.25);
                feather = max(feather, 1e-4);

                float bandSum = 0.0;
                [loop]
                for (int i = 0; i < edges; i++)
                {
                    float edge = (edges == 1)
                        ? 0.50
                        : lerp(0.22, 0.74, (float)i / (float)(edges - 1));
                    bandSum += smoothstep(edge - feather, edge + feather, value);
                }
                return bandSum / (float)edges;
            }

            float QuantizeAdditionalLight(float value, int bands, float softness)
            {
                int edges = max(1, bands - 1);
                float aa = fwidth(value) * 0.75;
                float feather = max(aa, softness * 0.25);
                feather = max(feather, 1e-4);

                float bandSum = 0.0;
                [loop]
                for (int i = 0; i < edges; i++)
                {
                    float edge = (edges == 1)
                        ? 0.20
                        : lerp(0.08, 0.75, (float)i / (float)(edges - 1));
                    bandSum += smoothstep(edge - feather, edge + feather, value);
                }
                return bandSum / (float)edges;
            }

            float3 EvaluateAnimePalette(float3 albedo, float bandT, int bands)
            {
                float3 litCol  = albedo;
                float3 midCol  = BoostSaturation(albedo * _MidShadowTint.rgb, _ShadowSaturation);
                float3 coreCol = BoostSaturation(albedo * _ShadowTint.rgb, _ShadowSaturation);
                float3 deepCol = BoostSaturation(albedo * _DeepShadowTint.rgb, _ShadowSaturation);

                if (bands <= 2)
                {
                    return lerp(coreCol, litCol, bandT);
                }

                // 4-stop ramp: 0 -> deepCol, 1/3 -> coreCol, 2/3 -> midCol, 1 -> litCol
                float t = saturate(bandT);
                if (t < (1.0 / 3.0))
                {
                    return lerp(deepCol, coreCol, t * 3.0);
                }
                else if (t < (2.0 / 3.0))
                {
                    return lerp(coreCol, midCol, (t - (1.0 / 3.0)) * 3.0);
                }
                else
                {
                    return lerp(midCol, litCol, (t - (2.0 / 3.0)) * 3.0);
                }
            }

            float SampleSmoothedSSAO(float2 screenUV)
            {
            #if defined(_SCREEN_SPACE_OCCLUSION)
                float2 texel = 1.5 / max(_ScaledScreenParams.xy, float2(1.0, 1.0));
                float center = SampleAmbientOcclusion(screenUV);
                float s0 = SampleAmbientOcclusion(screenUV + float2( texel.x, 0.0));
                float s1 = SampleAmbientOcclusion(screenUV + float2(-texel.x, 0.0));
                float s2 = SampleAmbientOcclusion(screenUV + float2(0.0,  texel.y));
                float s3 = SampleAmbientOcclusion(screenUV + float2(0.0, -texel.y));
                float rawAO = (center * 2.0 + s0 + s1 + s2 + s3) / 6.0;
                return saturate(rawAO + (1.0 - _AmbientOcclusionParam.x));
            #else
                return 1.0;
            #endif
            }

            float ComputeHalftoneMask(float3 worldPos, float3 worldNormal, float lit)
            {
                float3 n = abs(normalize(worldNormal));
                float2 p;
                if (n.x >= n.y && n.x >= n.z) p = worldPos.zy;
                else if (n.y >= n.z) p = worldPos.xz;
                else p = worldPos.xy;

                float s, c;
                sincos(radians(_DotAngle), s, c);
                p = float2(c * p.x - s * p.y, s * p.x + c * p.y) * _DotScale;

                float d = length(frac(p) - 0.5);
                float radius = saturate(1.0 - lit) * _HalftoneStrength * 0.5;
                float aa = max(fwidth(d), 1e-4);
                return (1.0 - smoothstep(radius - aa, radius + aa, d)) * step(1e-4, radius);
            }

            Varyings AnimeForwardVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
            #if defined(_NORMALMAP)
                real sign = input.tangentOS.w * GetOddNegativeScale();
                output.tangentWS = float4(normInputs.tangentWS, sign);
            #endif
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 AnimeForwardFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.uv;
                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor;
                ApplyAlphaClip(uv);
                float3 albedo = baseSample.rgb;

                // 1) World-space Normal
                float3 normalWS = normalize(input.normalWS);
            #if defined(_NORMALMAP)
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv), _BumpScale);
                float3 bitangentWS = input.tangentWS.w * cross(normalWS, input.tangentWS.xyz);
                normalWS = normalize(TransformTangentToWorld(normalTS, half3x3(input.tangentWS.xyz, bitangentWS, normalWS)));
            #endif

                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);

                // 2) 5-Tap Smoothed SSAO + Texture AO
                float ssao = SampleSmoothedSSAO(screenUV);
                float texAO = lerp(1.0, SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, uv).g, _OcclusionStrength);
                float combinedAO = min(ssao, texAO);
                float aoFactor = saturate(lerp(1.0, combinedAO, _AOInfluence));

                // 3) Combined Darkness / Light Score
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord, input.positionWS, half4(1, 1, 1, 1));
                uint meshRenderingLayers = GetMeshRenderingLayer();
            #ifdef _LIGHT_LAYERS
                bool mainLightMatches = IsMatchingLightLayer(mainLight.layerMask, meshRenderingLayers);
                float3 mainLightColor = mainLightMatches ? mainLight.color : float3(0.0, 0.0, 0.0);
                float shadowAtten = (mainLightMatches && _ReceiveShadows > 0.5)
                    ? (mainLight.shadowAttenuation * mainLight.distanceAttenuation)
                    : (mainLightMatches ? 1.0 : 0.0);
            #else
                float3 mainLightColor = mainLight.color;
                float shadowAtten = (_ReceiveShadows > 0.5)
                    ? (mainLight.shadowAttenuation * mainLight.distanceAttenuation)
                    : 1.0;
            #endif

                float ndotl = dot(normalWS, mainLight.direction);
                float halfLambert = ndotl * 0.5 + 0.5;
                float wrappedAngle = lerp(saturate(ndotl), halfLambert, _LightWrap);
                float overhangPenalty = saturate(-normalWS.y) * _OverhangDarkening;
                float baseAngle = saturate(wrappedAngle - overhangPenalty);
                float shadowFactor = lerp(1.0 - _CastShadowStrength, 1.0, shadowAtten);
                float lightScore = saturate(baseAngle * shadowFactor * aoFactor);

                // 4) Crisp Anti-Aliased Multi-Band Quantization
                float shifted = lightScore - (_ShadowThreshold - 0.1) * 0.5;
                int bands = clamp((int)round(_BandCount), 2, 6);
                float bandT = QuantizeAnimeBands(shifted, bands, _ShadowSoftness);

                // 5) Anime Multi-Stop Palette Evaluation
                float3 shadedAlbedo = EvaluateAnimePalette(albedo, bandT, bands);

            #if defined(_HALFTONE)
                float htSoft = max(_HalftoneSoftness * 0.5, 1e-4);
                float htLit = smoothstep(0.5 - htSoft, 0.5 + htSoft, shifted);
                float htMask = ComputeHalftoneMask(input.positionWS, normalWS, htLit);
                float3 deepCol = BoostSaturation(albedo * _DeepShadowTint.rgb, _ShadowSaturation);
                shadedAlbedo = lerp(shadedAlbedo, deepCol, htMask);
            #endif

                float3 ambientGI = SampleSH(normalWS) * _AmbientInfluence;
                float3 color = shadedAlbedo * (mainLightColor + ambientGI);

                // 6) Crisp Anime Rim Light
            #if defined(_RIMLIGHT)
                float ndotv = saturate(dot(normalWS, viewDirWS));
                float fresnel = 1.0 - ndotv;
                float verticalMask = saturate(1.0 - abs(normalWS.y) * 0.75);
                float lightMask = lerp(1.0, saturate(ndotl + 0.35) * lerp(0.35, 1.0, shadowAtten), _RimLightAlign);
                float rimVal = fresnel * verticalMask * lightMask;
                float rimAA = max(fwidth(rimVal) * 0.75, _RimSoftness * 0.5);
                rimAA = max(rimAA, 1e-4);
                float rimMask = smoothstep(_RimThreshold - rimAA, _RimThreshold + rimAA, rimVal);
                color += rimMask * _RimIntensity * _RimColor.rgb * lerp(float3(1.0, 1.0, 1.0), albedo, 0.35) * mainLightColor;
            #endif

                // 7) Crisp Anime Specular
            #if defined(_SPECULAR)
                float3 halfVec = SafeNormalize(mainLight.direction + viewDirWS);
                float ndoth = saturate(dot(normalWS, halfVec));
                float specAA = max(fwidth(ndoth), 1e-4);
                float specMask = smoothstep(_SpecularSize - specAA, _SpecularSize + specAA, ndoth) * step(0.5, bandT) * shadowAtten;
                color += specMask * _SpecColor.rgb * mainLightColor;
            #endif

                // 8) Additional Lights (Forward & Forward+)
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = screenUV;

                uint pixelLightCount = GetAdditionalLightsCount();

                #if USE_CLUSTER_LIGHT_LOOP
                [loop] for (uint dirIndex = 0; dirIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); dirIndex++)
                {
                    Light addDirLight = GetAdditionalLight(dirIndex, input.positionWS, half4(1, 1, 1, 1));
                #ifdef _LIGHT_LAYERS
                    if (IsMatchingLightLayer(addDirLight.layerMask, meshRenderingLayers))
                #endif
                    {
                        float atten = addDirLight.distanceAttenuation * addDirLight.shadowAttenuation;
                        float addRaw = saturate(dot(normalWS, addDirLight.direction) * 0.5 + 0.5) * atten;
                        float steppedAdd = QuantizeAdditionalLight(addRaw, bands, _ShadowSoftness);
                        color += albedo * addDirLight.color * steppedAdd;
                    }
                }
                #endif

                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light addLight = GetAdditionalLight(lightIndex, input.positionWS, half4(1, 1, 1, 1));
                #ifdef _LIGHT_LAYERS
                    if (IsMatchingLightLayer(addLight.layerMask, meshRenderingLayers))
                #endif
                    {
                        float atten = addLight.distanceAttenuation * addLight.shadowAttenuation;
                        float addRaw = saturate(dot(normalWS, addLight.direction) * 0.5 + 0.5) * atten;
                        float steppedAdd = QuantizeAdditionalLight(addRaw, bands, _ShadowSoftness);
                        color += albedo * addLight.color * steppedAdd;
                    }
                LIGHT_LOOP_END
            #endif

                // 9) Emission & Fog
            #if defined(_EMISSION)
                color += SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, uv).rgb * _EmissionColor.rgb;
            #endif

                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags
            {
                "LightMode" = "ShadowCaster"
            }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag

            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
                float2 uv           : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float2 uv           : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                positionCS = ApplyShadowClamping(positionCS);

                output.positionCS = positionCS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(input);
                ApplyAlphaClip(input.uv);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags
            {
                "LightMode" = "DepthOnly"
            }

            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float2 uv           : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float2 uv           : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half DepthFrag(Varyings input) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                ApplyAlphaClip(input.uv);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags
            {
                "LightMode" = "DepthNormals"
            }

            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag

            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
                float4 tangentOS    : TANGENT;
                float2 uv           : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float2 uv           : TEXCOORD0;
                float3 normalWS     : TEXCOORD1;
            #if defined(_NORMALMAP)
                float4 tangentWS    : TEXCOORD2;
            #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthNormalsVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);

                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.normalWS = NormalizeNormalPerVertex(normInputs.normalWS);
            #if defined(_NORMALMAP)
                real sign = input.tangentOS.w * GetOddNegativeScale();
                output.tangentWS = float4(normInputs.tangentWS, sign);
            #endif
                return output;
            }

            void DepthNormalsFrag(
                Varyings input,
                out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                ApplyAlphaClip(input.uv);

                float3 normalWS = NormalizeNormalPerPixel(input.normalWS);
            #if defined(_NORMALMAP)
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                float3 bitangentWS = input.tangentWS.w * cross(normalWS, input.tangentWS.xyz);
                normalWS = normalize(TransformTangentToWorld(normalTS, half3x3(input.tangentWS.xyz, bitangentWS, normalWS)));
            #endif

            #if defined(_GBUFFER_NORMALS_OCT)
                float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                float2 remappedOctNormalWS = saturate(octNormalWS * 0.5 + 0.5);
                half3 packedNormalWS = PackFloat2To888(remappedOctNormalWS);
                outNormalWS = half4(packedNormalWS, 0.0);
            #else
                outNormalWS = half4(normalWS, 0.0);
            #endif

            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
