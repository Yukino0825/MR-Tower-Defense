Shader "Phanto/TurretPlacementPreview"
{
    Properties
    {
        _Color ("Color", Color) = (0, 1, 0.05, 1)
        _Alpha ("Opacity", Range(0, 1)) = 0.22
        _ValidPlacement ("Valid Placement", Float) = 1
        _EnvironmentDepthBias ("Environment Depth Bias", Float) = 0.06
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Cull Back
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ HARD_OCCLUSION SOFT_OCCLUSION

            #include "UnityCG.cginc"
            #include "Packages/com.meta.xr.sdk.core/Shaders/EnvironmentDepth/BiRP/EnvironmentOcclusionBiRP.cginc"

            struct Attributes
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                META_DEPTH_VERTEX_OUTPUT(0)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            half4 _Color;
            half _Alpha;
            half _ValidPlacement;
            float _EnvironmentDepthBias;

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_OUTPUT(Varyings, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.position = UnityObjectToClipPos(input.vertex);
                META_DEPTH_INITIALIZE_VERTEX_OUTPUT(output, input.vertex);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 tint = lerp(half3(1.0, 0.27, 0.08), _Color.rgb, saturate(_ValidPlacement));
                half alpha = _Alpha * _Color.a;
                half4 color = half4(tint * alpha, alpha);
                META_DEPTH_OCCLUDE_OUTPUT_PREMULTIPLY(input, color, _EnvironmentDepthBias);
                return color;
            }
            ENDCG
        }
    }
}
