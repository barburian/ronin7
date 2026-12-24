// BoltOrb - enemy bolt. One transparent sphere at the bolt's full hit size: white-hot core, thin glow, bright edge
// so the size you must hit stays readable. All from the view angle, so one draw per bolt and no texture.
// The weapons' own bullets (BulletModels.cs) share this one material: the vertex alpha picks the shading of each part
// (1 orb, 0.75 soft glow facing the camera, 0.5 solid with a rim, 0.25 flat light) and UV1 its roll, tumble and blink.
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
            ZWrite On // a solid bullet has several parts; the trails sort before the bullets

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; float2 corner : TEXCOORD0; float3 spin : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float3 viewDirWS  : TEXCOORD1;
                half4 color       : COLOR;
                float2 glow       : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float2 Turn(float2 p, float turns)
            {
                float s, c;
                sincos(frac(turns) * 6.2831853, s, c);
                return float2(p.x * c - p.y * s, p.x * s + p.y * c);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.color = IN.color;
                if (IN.color.a < 0.9) // never for the plain sphere: its UVs are not ours
                {
                    IN.positionOS.xy = Turn(IN.positionOS.xy, IN.spin.x * _Time.y);
                    IN.normalOS.xy = Turn(IN.normalOS.xy, IN.spin.x * _Time.y);
                    IN.positionOS.yz = Turn(IN.positionOS.yz, IN.spin.y * _Time.y);
                    IN.normalOS.yz = Turn(IN.normalOS.yz, IN.spin.y * _Time.y);
                    OUT.color.rgb *= frac(IN.spin.z * _Time.y) < 0.5 ? 1.0 : 0.15;
                }
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                if (IN.color.a > 0.6 && IN.color.a < 0.9)
                {
                    float size = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
                    posWS += (UNITY_MATRIX_V[0].xyz * IN.corner.x + UNITY_MATRIX_V[1].xyz * IN.corner.y) * size;
                    OUT.glow = sign(IN.corner);
                }
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceViewDir(posWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                if (IN.color.a > 0.6 && IN.color.a < 0.9)
                {
                    float fade = saturate(1.0 - length(IN.glow));
                    clip(fade - 0.03);
                    return half4(_BaseColor.rgb * 1.2, 0.6 * fade * fade);
                }
                if (IN.color.a < 0.4) return half4(_BaseColor.rgb * IN.color.rgb, 1.0);
                float ndv = saturate(dot(normalize(IN.normalWS), normalize(IN.viewDirWS)));
                if (IN.color.a < 0.6)
                {
                    float up = 0.5 + 0.5 * normalize(IN.normalWS).y;
                    float rim = (1.0 - ndv) * (1.0 - ndv);
                    return half4(IN.color.rgb * (0.35 + 0.45 * ndv + 0.4 * up) + _BaseColor.rgb * (0.1 + 0.8 * rim), 1.0);
                }
                float r = sqrt(1.0 - ndv * ndv); // 0 centre .. 1 silhouette
                float core = smoothstep(0.5, 0.25, r);
                float glow = 0.75 * saturate(1.0 - r);
                float edge = 0.6 * smoothstep(0.88, 0.99, r);
                float3 rgb = lerp(_BaseColor.rgb * 1.2, 1.05 + 0.75 * _BaseColor.rgb, core) /* near white, warm for gold, cool for blue */;
                return half4(rgb, saturate(core + glow + edge + 0.12));
            }
            ENDHLSL
        }
    }
}
