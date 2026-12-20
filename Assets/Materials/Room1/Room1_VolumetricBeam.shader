Shader "Room1/VolumetricBeam"
{
    Properties
    {
        _Color ("Beam Color", Color) = (1.0, 0.94, 0.84, 1.0)
        _Intensity ("Beam Intensity", Range(0.0, 1.5)) = 0.28
        _EdgePower ("Edge Softness (Fresnel)", Range(0.5, 6.0)) = 2.0
        _AxialPower ("Length Falloff", Range(0.5, 5.0)) = 2.1
        _CoreBoost ("Near-Lens Core Boost", Range(0.0, 2.0)) = 0.65
        _NearFade ("Near Ramp Distance", Range(0.001, 0.15)) = 0.025
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VolumetricBeamAdditive"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity;
                half _EdgePower;
                half _AxialPower;
                half _CoreBoost;
                half _NearFade;
            CBUFFER_END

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
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 N = normalize(input.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(input.positionWS));
                float ndotv = saturate(abs(dot(N, V)));

                // Soft silhouette falloff so cone edges vanish seamlessly
                float edgeFade = pow(ndotv, (float)_EdgePower);

                // Smooth ramp-in right at the bezel and natural decay down the shaft
                float v = saturate(input.uv.y);
                float nearIn = smoothstep(0.0, max(0.001, (float)_NearFade), v);
                float axial = pow(saturate(1.0 - v), (float)_AxialPower);

                // Brighter dense core right under the spotlight lens
                float core = pow(ndotv, (float)_EdgePower * 1.9) *
                             pow(saturate(1.0 - v), (float)_AxialPower * 2.2) *
                             (float)_CoreBoost;

                float alpha = saturate(nearIn * (edgeFade * axial + core) * (float)_Intensity);
                return half4(_Color.rgb, (half)alpha);
            }
            ENDHLSL
        }
    }
}
