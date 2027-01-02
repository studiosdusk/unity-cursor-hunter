Shader "CursorHunter/ThunderBolt"
{
    Properties
    {
        [MainTexture] _MainTex("Bolt sheet", 2D) = "white" {}
        _CoreColor("Core", Color) = (1,1,1,1)
        _EdgeColor("Edge", Color) = (0.04,0.68,1,1)
        [PerRendererData] _ImpactFraction("Impact fraction", Float) = 0.22222
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_TexelSize;
                half4 _CoreColor, _EdgeColor;
                float _ImpactFraction;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 uvAge : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 tileUV : TEXCOORD0;
                float2 offset : TEXCOORD1;
                half opacity : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                // Electricity Cycle 2 has six horizontal arcs on a 4 x 2 sheet.
                // Grow the first arc down to the target, then play only the occupied cells.
                float age = input.uvAge.z;
                float descent = _ImpactFraction > 0 ? saturate(age / max(0.0001, _ImpactFraction)) : 1;
                float elapsed = saturate((age - _ImpactFraction) / max(0.0001, 1 - _ImpactFraction));
                float frame = min(5, floor(elapsed * 6));
                output.tileUV = float2((1 - input.uvAge.y) / max(0.001, descent), input.uvAge.x);
                output.offset = float2(fmod(frame, 4), 1 - floor(frame * 0.25));
                output.opacity = 1 - smoothstep(0.66, 1, elapsed);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                clip(1 - input.tileUV.x);
                float2 inset = 0.5 * _MainTex_TexelSize.xy * float2(4, 2);
                float2 uv = (input.offset + clamp(input.tileUV, inset, 1 - inset)) * float2(0.25, 0.5);
                half4 arc = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                // The source alternates magenta and cyan. Both have a white core and a soft glow.
                half4 edge = _EdgeColor;
                edge.rgb *= lerp(0.35h, 1.0h, max(arc.r, arc.g));
                half4 color = lerp(edge, _CoreColor, min(arc.r, arc.g));
                color.a *= arc.a * input.opacity;
                return color;
            }
            ENDHLSL
        }
    }
}
