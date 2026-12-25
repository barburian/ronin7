// EnemyCut - N4: one piece of a body cut apart by the killing blow (BodyCut). uv1.x = metres to the cut: everything on the
// other side is clipped. The skin is hollow; where the eye looks through the cut at its inside, the point ON the cut plane
// is worked out and painted as glowing metal, so the cut reads as solid.
Shader "Ronin7/EnemyCut"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Base Tint", Color) = (1,1,1,1)
        [HDR] _HotColor("Molten", Color) = (3.2,0.85,0.12,1)
        _CrustColor("Crust", Color) = (0.35,0.05,0.015,1)
        _Dissolve("Dissolve", Range(0,1)) = 0
        _Heat("Heat", Range(0,1)) = 1
        _PlaneP("Point on the cut (MPB)", Vector) = (0,0,0,0)
        _PlaneN("Cut normal, away from this piece (MPB)", Vector) = (0,1,0,0)
    }

    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float4 _HotColor;
                float4 _CrustColor;
                float4 _PlaneP;
                float4 _PlaneN;
                float  _Dissolve;
                float  _Heat;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float2 cut        : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uvCut      : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash(float3 p) { return frac(sin(dot(p, float3(127.1, 311.7, 74.7))) * 43758.5453); }

            float Noise(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float4 a = float4(Hash(i), Hash(i + float3(1,0,0)), Hash(i + float3(0,1,0)), Hash(i + float3(1,1,0)));
                float4 b = float4(Hash(i + float3(0,0,1)), Hash(i + float3(1,0,1)), Hash(i + float3(0,1,1)), Hash(i + float3(1,1,1)));
                float4 z = lerp(a, b, f.z);
                float2 y = lerp(z.xz, z.yw, f.x);
                return lerp(y.x, y.y, f.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uvCut = float3(TRANSFORM_TEX(IN.uv, _BaseMap), IN.cut.x);
                return OUT;
            }

            half4 frag(Varyings IN, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                clip(IN.uvCut.z);

                float3 eye = GetCameraPositionWS(), ray = IN.positionWS - eye;
                // As EnemyDissolve: a piece at the player's face thins out from 1.1 m and is gone at 0.45 m.
                clip(smoothstep(0.45, 1.1, length(ray)) - InterleavedGradientNoise(IN.positionCS.xy, 0) - 0.001);

                // The hollow inside, seen through the cut?
                float down = dot(ray, _PlaneN.xyz), t = dot(_PlaneP.xyz - eye, _PlaneN.xyz) / (abs(down) > 1e-4 ? down : 1e-4);
                bool cap = !front && down < 0.0 && t > 0.0 && t < 1.0;
                float3 at = cap ? eye + ray * t : IN.positionWS;
                float n = 0.65 * Noise(at * 22.0) + 0.35 * Noise(at * 61.0);
                clip(n * 0.98 + 0.02 - _Dissolve * 1.05);
                float burn = saturate(1.0 - (n - _Dissolve * 1.05) / 0.12) * step(0.001, _Dissolve);

                if (cap)
                {
                    float hot = smoothstep(0.28, 0.72, n + (_Heat - 0.55) * 0.6);
                    return half4(lerp(_CrustColor.rgb, _HotColor.rgb, hot * (0.35 + 0.65 * _Heat)), 1);
                }

                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uvCut.xy) * _BaseColor;
                Light l = GetMainLight();
                half3 nrm = SafeNormalize(IN.normalWS) * (front ? 1.0 : -1.0);
                half3 lit = albedo.rgb * (l.color * saturate(dot(nrm, l.direction)) + SampleSH(nrm) + 1.0); // as EnemyDissolve: no extra lights here
                float rim = saturate(1.0 - IN.uvCut.z / 0.03);
                return half4(lit + _HotColor.rgb * (rim * rim * _Heat + burn * burn * burn), 1);
            }
            ENDHLSL
        }
    }
}
