// The monster's cel shader with glowing eyes, for the dark house.
//
// Based on the look of the Stylized3DMonster package's "PVFX_URP_Low_CelShader1.0"
// (ShaderMaster/MonsterCelShaderOption): stepped toon shading, a rim light and a black outline.
// Rewritten on URP's own lighting so that:
//   - the body is lit by the scene's lights (the player's headlight, lamps, the ambient light) and goes
//     dark when they're off, instead of always drawing at full brightness
//   - the eyes (white in the glow mask) glow whatever the lighting and show through the fog, so in the dark
//     you only see two red eyes
//   - it draws in both eyes on Quest (single-pass instanced / multiview) and works with Forward and Forward+
Shader "CrawlAway/Monster Cel Glow Eyes"
{
    Properties
    {
        [MainTexture] _MainTex ("Base Texture", 2D) = "white" {}
        [MainColor] _Color ("Main Color", Color) = (1,1,1,1)

        _OutlineColor ("Outline Color", Color) = (0,0,0,1)
        _OutlineWidth ("Outline Width", Float) = 0.005

        _ShadeThreshold ("Shade Threshold", Range(0,1)) = 0.35
        _ShadeColor ("Shade Color (side facing away from the light)", Color) = (0.35,0.35,0.42,1)

        _RimColor ("Rim Color", Color) = (1,1,1,1)
        _RimPower ("Rim Power", Range(0.5,10)) = 3
        _RimIntensity ("Rim Intensity (only where lit)", Range(0,3)) = 1

        [Header(Glowing Eyes)]
        [NoScaleOffset] _GlowMask ("Glow Mask (white = glow)", 2D) = "black" {}
        [HDR] _GlowColor ("Glow Color (multiplies the texture)", Color) = (1,0.55,0.45,1)
        _GlowIntensity ("Glow Intensity", Range(0,8)) = 2.5
        _GlowFog ("How much fog hides the glow", Range(0,1)) = 0.3
        _GlowPulseSpeed ("Pulse Speed", Range(0,5)) = 0.8
        _GlowPulseAmount ("Pulse Amount", Range(0,1)) = 0.25
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        LOD 200

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            half4 _Color;
            half4 _OutlineColor;
            float _OutlineWidth;
            half _ShadeThreshold;
            half4 _ShadeColor;
            half4 _RimColor;
            half _RimPower;
            half _RimIntensity;
            half4 _GlowColor;
            half _GlowIntensity;
            half _GlowFog;
            half _GlowPulseSpeed;
            half _GlowPulseAmount;
        CBUFFER_END
        ENDHLSL

        // === Base pass: toon lighting, rim, glowing eyes ===
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_GlowMask); SAMPLER(sampler_GlowMask);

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
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            // Stepped (toon) diffuse for one light.
            half3 ToonLight(Light light, half3 normal)
            {
                half ndl = saturate(dot(normal, light.direction));
                half lit = smoothstep(_ShadeThreshold - 0.04h, _ShadeThreshold + 0.04h, ndl);
                half3 energy = light.color * light.distanceAttenuation * light.shadowAttenuation;
                return energy * lerp(_ShadeColor.rgb, 1.0h, lit);
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                half4 baseCol = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * _Color;
                half3 normal = normalize(i.normalWS);
                half3 viewDir = GetWorldSpaceNormalizeViewDir(i.positionWS);

                // Light reaching this point: ambient + main light + every additional light (the headlight, lamps).
                half3 light = SampleSH(normal);
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                light += ToonLight(GetMainLight(shadowCoord), normal);

                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.positionWS;
                    inputData.normalWS = normal;
                    inputData.viewDirectionWS = viewDir;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    uint lightCount = GetAdditionalLightsCount();
                    #if USE_CLUSTER_LIGHT_LOOP
                    UNITY_LOOP for (uint li = 0; li < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); li++)
                    {
                        light += ToonLight(GetAdditionalLight(li, i.positionWS, half4(1,1,1,1)), normal);
                    }
                    #endif
                    LIGHT_LOOP_BEGIN(lightCount)
                        light += ToonLight(GetAdditionalLight(lightIndex, i.positionWS, half4(1,1,1,1)), normal);
                    LIGHT_LOOP_END
                #endif

                half3 body = baseCol.rgb * light;

                // Rim light, only as strong as the light falling on the monster, so it doesn't outline it in the dark.
                half lightAmount = saturate(dot(light, half3(0.3h, 0.59h, 0.11h)) * 2.0h);
                half rim = pow(1.0h - saturate(dot(viewDir, normal)), _RimPower) * _RimIntensity * lightAmount;
                body += _RimColor.rgb * rim;
                body = MixFog(body, i.fogFactor);

                // Glowing eyes: a bright version of the texture where the mask is white, mostly ignoring the fog.
                half mask = SAMPLE_TEXTURE2D(_GlowMask, sampler_GlowMask, i.uv).r;
                half pulse = 1.0h - _GlowPulseAmount * (0.5h + 0.5h * sin(_Time.y * _GlowPulseSpeed * 6.2831853h));
                half3 glow = baseCol.rgb * _GlowColor.rgb * _GlowIntensity * pulse;
                glow = MixFog(glow, i.fogFactor * _GlowFog);

                return half4(lerp(body, glow, mask), 1.0h);
            }
            ENDHLSL
        }

        // === Outline: the mesh pushed out along its normals, drawn inside out in the outline colour ===
        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half fogFactor : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = v.positionOS.xyz + normalize(v.normalOS) * _OutlineWidth;
                o.positionCS = TransformObjectToHClip(p);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                return half4(MixFog(_OutlineColor.rgb, i.fogFactor), 1.0h);
            }
            ENDHLSL
        }

        // === Depth only, for the depth prepass / depth texture ===
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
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

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }

            half frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
