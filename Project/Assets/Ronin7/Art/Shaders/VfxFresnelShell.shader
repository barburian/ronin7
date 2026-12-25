// VfxFresnelShell - P5-03 Unbroken proc. Additive fresnel shell (bright at grazing angles, clear face-on),
// double-sided, no depth write. Only the pooled shell object uses it and that object is inactive except for
// its 0.4 s of play, so it costs no SetPass the rest of the time. _Fade 1 -> 0 is driven via MaterialPropertyBlock.
Shader "Ronin7/VfxFresnelShell"
{
    Properties
    {
        [HDR] _Color("Color", Color) = (0.3, 0.9, 2.5, 1)
        _Power("Fresnel Power", Range(0.5, 6)) = 2.2
        _Fade("Fade", Range(0, 1)) = 1
        // N14: the player's shield: faint hexagons towards the rim (uv 0.5 = middle), half as strong from behind, where the player looks through. 0 = off.
        _Pattern("Rim Pattern", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }

        Pass
        {
            Name "ShellUnlit"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float  _Power;
                float  _Fade;
                float  _Pattern;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float3 viewDirWS  : TEXCOORD1;
                float2 uv         : TEXCOORD2;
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
                OUT.uv = IN.uv * 2.0 - 1.0;
                return OUT;
            }

            // Hexagon lines with a weak fill, 5.5 cells from the middle to the rim, fading in over the outer part.
            float RimPattern(float2 uv)
            {
                const float2 s = float2(1.0, 1.7320508);
                float2 p = uv * 5.5, a = (frac(p / s) - 0.5) * s, b = (frac(p / s + 0.5) - 0.5) * s;
                float2 g = abs(dot(a, a) < dot(b, b) ? a : b);
                float edge = 0.5 - max(g.x, dot(g, s * 0.5));
                float lines = 1.0 - smoothstep(0.025, 0.025 + max(fwidth(edge) * 1.5, 0.01), edge);
                return (0.15 + 0.85 * lines) * smoothstep(0.6, 0.95, length(uv));
            }

            half4 frag(Varyings IN, bool outside : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                float ndv = abs(dot(normalize(IN.normalWS), normalize(IN.viewDirWS)));
                float rim = pow(saturate(1.0 - ndv), _Power);
                return half4(_Color.rgb, rim * _Fade + RimPattern(IN.uv) * _Pattern * (outside ? 1.0 : 0.5));
            }
            ENDHLSL
        }
    }
}
