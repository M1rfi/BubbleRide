Shader "BubbleRide/Menu/Fountain Water"
{
    Properties
    {
        [MainTexture] _BaseMap ("Surface detail", 2D) = "white" {}
        [MainColor] _BaseColor ("Water tint", Color) = (0.035, 0.52, 0.72, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
            CBUFFER_END
            float _BubbleMenuClock;

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 localXZ : TEXCOORD0;
                half fog : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.localXZ = TransformObjectToWorld(input.positionOS.xyz).xz - float2(2048, 0);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 p = input.localXZ;
                float time = _BubbleMenuClock;
                float2 drift = float2(0.035, -0.021) * time;
                half detail = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p * 0.22 + drift).r;
                float a = sin(p.x * 2.7 + sin(p.y * 1.35 - time * 1.4) * 1.55 + time * 0.65);
                float b = sin(p.y * 2.2 - sin(p.x * 1.15 + time) * 1.35 - time * 0.9);
                half highlights = smoothstep(0.73, 0.97, a * b * 0.5 + 0.5);
                half3 water = _BaseColor.rgb * (0.64 + detail * 0.26 + (a + b) * 0.045);
                water += half3(0.21, 0.36, 0.36) * highlights;
                return half4(MixFog(water, input.fog), 1);
            }
            ENDHLSL
        }
    }
}
