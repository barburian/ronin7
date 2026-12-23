// GateSurface - exit gate doorway. Opaque and unlit: slow mist in the next room's colour over near-black, brighter at
// the frame and the floor. _BaseColor comes from the gate poll (MPB), which dims it as the player walks up.
Shader "Ronin7/GateSurface"
{
    Properties
    {
        [MainColor] _BaseColor("Color (MPB)", Color) = (1, 1, 1, 1)
        _Size("Doorway size (m)", Vector) = (1.6, 2.6, 0, 0)
        _Flow("Flow speed (m/s)", Float) = 0.18
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _Size;
                float  _Flow;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 door       : TEXCOORD0; // -0.5..0.5 across the doorway
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.door = IN.positionOS.xy;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                float2 p = IN.door * _Size.xy + 50.0; // metres; the offset keeps the hash off zero
                float t = _Time.y * _Flow;
                float warp = Noise(p * 1.3 + float2(t, 0.0));
                float mist = 0.65 * Noise(p * 2.0 + float2(warp * 1.5, -t * 2.0)) + 0.35 * Noise(p * 4.5 + float2(-t, warp * 2.0 - t * 3.0));
                mist = smoothstep(0.35, 0.85, mist);

                float2 toFrame = (0.5 - abs(IN.door)) * _Size.xy; // metres to the nearest side and top or bottom
                float frame = exp(-min(toFrame.x, toFrame.y) * 9.0);
                float ground = exp(-(IN.door.y + 0.5) * _Size.y * 1.6);
                float light = 0.05 + 0.42 * mist + 0.45 * frame + 0.25 * ground;
                return half4(_BaseColor.rgb * light, 1);
            }
            ENDHLSL
        }
    }
}
