Shader "CursorHunter/Combat/Isometric Starfield"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [NoScaleOffset] _PlanetTex ("Ringed Planet", 2D) = "black" {}
        _Planet ("Planet Center XY / Size ZW (screen height)", Vector) = (0.135, 0.745, 0.21, 0.1990625)
        [PerRendererData] _SkyTime ("Combat Time", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex SkyVertex
            #pragma fragment SkyFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
            };
            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half3 tint : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"
            TEXTURE2D(_PlanetTex);
            SAMPLER(sampler_PlanetTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Planet;
                float _SkyTime;
            CBUFFER_END

            Varyings SkyVertex(Attributes input)
            {
                SetUpSpriteInstanceProperties();
                Varyings output = CommonUnlitVertex(input);
                output.tint = input.color.rgb * unity_SpriteColor.rgb;
                // Use viewport coordinates so the framing is independent of sprite overscan.
                output.uv = ComputeScreenPos(output.positionCS).xy / output.positionCS.w;
                return output;
            }

            float3 CellRandom(float2 cell)
            {
                float3 p = frac(cell.xyx * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yzz) * p.zyx);
            }

            // One point per cell, with a softly pulsing four-point glint on the brightest stars.
            half3 Stars(float2 grid, float pixelSize)
            {
                float3 seed = CellRandom(floor(grid));
                float2 d = abs(frac(grid) - 0.16 - seed.xy * 0.68);
                float r = length(d);
                float bright = smoothstep(0.86, 1.0, seed.z);
                float radius = 0.012 + seed.z * 0.009 + bright * 0.014;
                float core = 1.0 - smoothstep(radius - pixelSize, radius + pixelSize, r);
                float rays = saturate(1.0 - max(d.x, d.y) * 7.5 - min(d.x, d.y) * 60.0);
                float pulse = 0.78 + 0.22 * sin(_SkyTime * (1.2 + seed.x) + seed.y * 6.28);
                float halo = saturate(1.0 - r * 5.0);
                float light = core * (0.12 + 0.45 * seed.z) + bright * (rays + 0.18 * halo * halo * halo);
                return lerp(half3(0.36, 0.68, 1), half3(1, 0.78, 0.96), seed.x) * (light * pulse);
            }

            half4 SkyFragment(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float2 aspect = float2(_ScreenParams.x / _ScreenParams.y, 1.0);
                // Broad indigo and violet ribbons behind the arena.
                float band = uv.y - 0.48 - 0.29 * sin(uv.x * 5.4 + 0.75);
                float haze = saturate(1.0 - abs(band) * 2.7);
                float ribbon = saturate(1.0 - abs(band + 0.052 * sin(uv.x * 18.0)) * 7.5);
                half3 sky = input.tint * (0.35 + 0.45 * (1.0 - uv.y)) + half3(0.001, 0.003, 0.02);
                sky += lerp(half3(0.014, 0.038, 0.12), half3(0.09, 0.018, 0.13), uv.x)
                    * (haze * haze + 0.32 * ribbon * ribbon);
                float2 grid = uv * aspect * 14.0;
                sky += Stars(grid, 12.0 / _ScreenParams.y);
                float2 dust = grid * 2.1;
                float3 seed = CellRandom(floor(dust));
                float dotDistance = length(frac(dust) - 0.1 - seed.xy * 0.8);
                sky += half3(0.46, 0.66, 1) * seed.z * 0.32 * saturate(1.0 - dotDistance * 22.0);

                // A brief meteor in the open sky above the right edge, once per ten seconds.
                float phase = frac(_SkyTime * 0.1 + 0.06) * 8.0;
                if (phase < 1.0 && uv.x > 0.65)
                {
                    float2 delta = (uv - float2(0.98, 0.86)) * aspect + float2(0.42, 0.24) * phase;
                    float trail = saturate(1.0 - abs(delta.y - delta.x * 0.5714) * 400.0)
                        * saturate(1.0 - delta.x * 6.0) * step(0.0, delta.x);
                    float head = saturate(1.0 - length(delta) * 120.0);
                    sky += half3(0.46, 0.78, 1.0) * (head * head + 0.28 * trail * trail) * sin(phase * 3.14159);
                }

                float2 planet = (uv - _Planet.xy) * aspect / max(0.001, _Planet.zw);
                planet.y += 0.018 * sin(_SkyTime * 0.27);
                float2 planetUV = float2(-planet.x, planet.y) + 0.5;
                if (all(abs(planetUV - 0.5) < 0.5))
                {
                    half4 ringed = SAMPLE_TEXTURE2D(_PlanetTex, sampler_PlanetTex, planetUV);
                    // The source art is translucent. Keep background stars behind the planet.
                    half rim = smoothstep(0.27, 0.36, length(planet)) * saturate(planet.y - planet.x + 0.4);
                    half3 surface = ringed.rgb * (1.1 + planet.y * 0.65) + half3(0.07, 0.12, 0.28) * rim;
                    sky = lerp(sky, surface, saturate(ringed.a * 1.8));
                }
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
