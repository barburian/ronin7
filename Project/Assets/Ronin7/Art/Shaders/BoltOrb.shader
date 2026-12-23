// BoltOrb - enemy bolt. One transparent sphere at the bolt's full hit size: white-hot core, thin glow, bright edge
// so the size you must hit stays readable. All from the view angle, so one draw per bolt and no texture.
Shader "Ronin7/BoltOrb"
{
    Properties
    {
        [MainColor] _BaseColor("Color (MPB)", Color) = (1, 0.75, 0.2, 1)
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }

        Pass
        {
            Name "Orb"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float3 viewDirWS  : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceViewDir(posWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                float ndv = saturate(dot(normalize(IN.normalWS), normalize(IN.viewDirWS)));
                float r = sqrt(1.0 - ndv * ndv); // 0 centre .. 1 silhouette
                float core = smoothstep(0.5, 0.25, r);
                float glow = 0.75 * saturate(1.0 - r);
                float edge = 0.6 * smoothstep(0.88, 0.99, r);
                float3 rgb = lerp(_BaseColor.rgb * 1.2, float3(1.8, 1.6, 1.2), core);
                return half4(rgb, saturate(core + glow + edge + 0.12));
            }
            ENDHLSL
        }
    }
}
