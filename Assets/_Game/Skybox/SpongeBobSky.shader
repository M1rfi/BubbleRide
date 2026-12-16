Shader "Bubble Ride/SpongeBob Sky"
{
    Properties
    {
        [NoScaleOffset] _Tex ("Sky Cubemap", Cube) = "grey" {}
        _Tint ("Tint", Color) = (.5,.5,.5,.5)
        _Exposure ("Exposure", Range(0,8)) = 1
        _Rotation ("Rotation", Range(0,360)) = 0
        _PatternScale ("Flower Repetitions", Range(1,4)) = 3
        _VerticalScale ("Flower Vertical Scale", Range(1,6)) = 4
        _HorizonBlend ("Horizon Blue Blend", Range(0,1)) = .55
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            samplerCUBE _Tex;
            half4 _Tint;
            half _Exposure;
            float _Rotation;
            float _PatternScale;
            float _VerticalScale;
            half _HorizonBlend;
            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 position : SV_POSITION; float3 direction : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float angle = _Rotation * UNITY_PI / 180;
                float s, c;
                sincos(angle, s, c);
                float3 direction = float3(c*v.vertex.x+s*v.vertex.z, v.vertex.y, -s*v.vertex.x+c*v.vertex.z);
                o.position = UnityObjectToClipPos(float4(direction,1));
                o.direction = v.vertex.xyz;
                return o;
            }
            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 direction = normalize(i.direction);
                // Repeat around the full horizon an integer number of times
                // so the wrap stays seamless. Compress the upper dome by the
                // same amount, retaining the flower shapes rather than only
                // making them narrower. The clear dome apex fills the zenith.
                float repetitions = max(1, floor(_PatternScale + .5));
                float azimuth = atan2(direction.z, direction.x) * repetitions;
                float elevation = asin(saturate(direction.y)) * _VerticalScale;
                float zenithBlend = smoothstep(1.15, 1.5, elevation);
                elevation = clamp(elevation, .025, 1.4);
                float radius = cos(elevation);
                direction = float3(cos(azimuth) * radius, sin(elevation), sin(azimuth) * radius);
                // The downloaded sky is an upper dome. Continue its actual
                // horizon colour downwards, including between cubemap faces.
                direction.y = max(direction.y, .002);
                half3 colour = texCUBE(_Tex, direction).rgb;
                half3 zenith = texCUBE(_Tex, float3(0, .985, .174)).rgb;
                colour = lerp(colour, zenith, zenithBlend);
                colour = lerp(colour, zenith, _HorizonBlend * (1 - smoothstep(0, .6, elevation)));
                return half4(colour * _Tint.rgb * unity_ColorSpaceDouble.rgb * _Exposure, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
