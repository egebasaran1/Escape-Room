Shader "Room2/EnergyLiquid"
{
    Properties
    {
        _BaseMap ("Energy Texture", 2D) = "white" {}
        _DeepColor ("Deep Color (Troughs)", Color) = (0.35, 0.06, 0.01, 1)
        _MidColor ("Mid Energy Color", Color) = (1.0, 0.35, 0.02, 1)
        _CrestColor ("Crest Glow Color (Peaks)", Color) = (1.0, 0.82, 0.25, 1)
        _EmissionStrength ("Emission Strength", Range(0.5, 4.0)) = 1.8

        [Header(3D Wave Motion)]
        _WaveAmplitude ("Wave Height", Range(0.0, 0.5)) = 0.08
        _WaveFrequency ("Wave Frequency", Range(0.2, 5.0)) = 1.4
        _WaveSpeed ("Wave Speed", Range(0.0, 4.0)) = 1.3

        [Header(Surface Flow and Swirl)]
        _FlowScale1 ("Layer 1 Tiling", Range(0.05, 2.0)) = 0.22
        _FlowScale2 ("Layer 2 Tiling", Range(0.05, 2.0)) = 0.35
        _FlowSpeed ("Flow Speed", Range(0.0, 1.5)) = 0.14
        _DistortionStrength ("Ripple Distortion", Range(0.0, 0.2)) = 0.045
        _PulseSpeed ("Glow Pulse Speed", Range(0.0, 5.0)) = 1.6
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _DeepColor;
                half4 _MidColor;
                half4 _CrestColor;
                half _EmissionStrength;
                float _WaveAmplitude;
                float _WaveFrequency;
                float _WaveSpeed;
                float _FlowScale1;
                float _FlowScale2;
                float _FlowSpeed;
                float _DistortionStrength;
                float _PulseSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float waveHeight : TEXCOORD1;
                float fogFactor : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float ComputeWave(float2 xz, float t)
            {
                float w1 = sin(xz.x * _WaveFrequency + t * _WaveSpeed);
                float w2 = cos(xz.y * (_WaveFrequency * 1.27) - t * (_WaveSpeed * 0.85));
                float w3 = sin((xz.x * 0.7 + xz.y * 0.7) * (_WaveFrequency * 1.8) + t * (_WaveSpeed * 1.35));
                return (w1 * 0.45 + w2 * 0.35 + w3 * 0.20);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float t = _Time.y;

                float wave = ComputeWave(posWS.xz, t);
                posWS.y += wave * _WaveAmplitude;

                output.positionWS = posWS;
                output.waveHeight = wave; // roughly -1 to 1
                output.positionHCS = TransformWorldToHClip(posWS);
                output.fogFactor = ComputeFogFactor(output.positionHCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float t = _Time.y;
                float2 worldXZ = input.positionWS.xz;

                // Subtle organic UV ripple distortion so the liquid churns instead of sliding rigidly
                float2 rippleOffset;
                rippleOffset.x = sin(worldXZ.y * 1.9 + t * 1.4) * _DistortionStrength;
                rippleOffset.y = cos(worldXZ.x * 1.7 - t * 1.2) * _DistortionStrength;

                // Two counter-scrolling layers at different scales
                float2 uv1 = worldXZ * _FlowScale1 + float2(t * _FlowSpeed, t * _FlowSpeed * 0.65) + rippleOffset;
                float2 uv2 = worldXZ * _FlowScale2 + float2(-t * _FlowSpeed * 0.75, t * _FlowSpeed * 0.5) - rippleOffset * 0.8;

                half3 tex1 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv1).rgb;
                half3 tex2 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv2).rgb;

                // Extract luminance/energy intensity from both overlapping layers
                half energy1 = dot(tex1, half3(0.299h, 0.587h, 0.114h));
                half energy2 = dot(tex2, half3(0.299h, 0.587h, 0.114h));
                half combined = saturate(energy1 * 0.6h + energy2 * 0.65h);

                // Boost brightness on 3D wave crests
                half crestFactor = saturate(input.waveHeight * 0.5h + 0.5h);
                half energy = saturate(combined * 0.85h + crestFactor * 0.30h);

                // Smooth 3-stop energy gradient: Deep -> Mid -> Crest
                half3 col = lerp(_DeepColor.rgb, _MidColor.rgb, smoothstep(0.15h, 0.62h, energy));
                col = lerp(col, _CrestColor.rgb, smoothstep(0.62h, 0.95h, energy));

                // Gentle breathing glow pulse
                half pulse = 1.0h + sin(t * _PulseSpeed + worldXZ.x * 0.4 + worldXZ.y * 0.4) * 0.08h;
                col *= (_EmissionStrength * pulse);

                col = MixFog(col, input.fogFactor);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }
    }
}
