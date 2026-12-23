Shader "CursorHunter/UI/StarWipe"
{
    Properties
    {
        [PerRendererData] _MainTex ("Outgoing screen", 2D) = "black" {}
        [Toggle(SIMPLE_CASUAL)] _SimpleCasual ("Simple Casual", Float) = 0
        [NoScaleOffset] _StarTex ("Click star", 2D) = "black" {}
        [NoScaleOffset] _SparkleTex ("Sparkle", 2D) = "black" {}
        [NoScaleOffset] _RhombusTex ("Band pattern", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            // An async placeholder on this full-screen quad would hide both pages on the first click.
            #pragma editor_sync_compilation
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _ SIMPLE_CASUAL
            #include "UnityCG.cginc"

            sampler2D _MainTex;

            struct Attributes
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float4 wipe : TEXCOORD1;   // origin.xy, linear progress, aspect
                float2 capture : TEXCOORD2; // available, flip Y
            };

            struct Varyings
            {
                float4 vertex : SV_POSITION;
                float4 uvDelta : TEXCOORD0;
                float4 wave : TEXCOORD1;   // radius, trail width, fade, initial flash
                float hasCapture : TEXCOORD2;
            };

            float EaseOutCubic(float t)
            {
                float remaining = 1.0 - saturate(t);
                return 1.0 - remaining * remaining * remaining;
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                float2 origin = v.wipe.xy;
                float2 aspect = float2(v.wipe.w, 1.0);
                float t = v.wipe.z;
                o.uvDelta.xy = float2(v.uv.x, lerp(v.uv.y, 1.0 - v.uv.y, v.capture.y));
                o.uvDelta.zw = (v.uv - origin) * aspect;
                o.hasCapture = v.capture.x;

                // All distances are in screen heights. Even the farthest corner clears the feather.
                float reach = length(max(origin, 1.0 - origin) * aspect) + 0.012;
                #if defined(SIMPLE_CASUAL)
                float radius = (reach + 0.03) * t * (2.0 - t);
                o.wave = float4(radius, 0.023, 1.0 - smoothstep(0.72, 1.0, t),
                    1.0 - smoothstep(0.09, 0.34, t));
                #else
                float radius = reach * EaseOutCubic(t);
                float trail = radius - reach * EaseOutCubic(t - 0.22);
                o.wave = float4(radius, clamp(trail, 0.10, 0.44),
                    1.0 - smoothstep(0.65, 1.0, t), 1.0 - smoothstep(0.0, 0.36, t));
                #endif
                return o;
            }

            // Stable per-cell seed shared with the visual style of the space sky.
            float3 CellRandom(float2 cell)
            {
                float3 p = frac(cell.xyx * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yzz) * p.zyx);
            }

            #if defined(SIMPLE_CASUAL)
            sampler2D _StarTex, _SparkleTex, _RhombusTex;

            half4 CasualWave(Varyings i, half4 screen, float behind)
            {
                float2 delta = i.uvDelta.zw;
                float edge = abs(behind);
                float width = i.wave.y;
                float aa = max(0.5 / _ScreenParams.y, 0.00035);

                // Opaque, button-blue ribbon with a light lip and a thin ink outline.
                UNITY_BRANCH if (edge < width + aa)
                {
                    float2 tile = frac(delta * 20.0 + 0.5);
                    half pattern = tex2Dlod(_RhombusTex, float4(tile, 0, 0)).a;
                    half3 blue = lerp(half3(0.115, 0.32, 0.89), half3(0.20, 0.49, 1.0), pattern);
                    half3 ink = half3(0.024, 0.064, 0.16);
                    half3 lip = half3(0.76, 0.94, 1.0);
                    half3 band = lerp(blue, lip, smoothstep(width - 0.008 - aa, width - 0.008 + aa, edge));
                    band = lerp(band, ink, smoothstep(width - 0.003 - aa, width - 0.003 + aa, edge));
                    screen = lerp(screen, half4(band, 1), (1.0 - smoothstep(width - aa, width + aa, edge)) * i.wave.z);
                }

                // The gold star stays at the click, even if the cursor has moved on.
                UNITY_BRANCH if (i.wave.w > 0 && max(abs(delta.x), abs(delta.y)) < 0.04)
                {
                    float2 uv = delta / (0.045 + 0.035 * i.wave.w) + 0.5;
                    half4 star = tex2Dlod(_StarTex, float4(saturate(uv), 0, 0));
                    return lerp(screen, half4(star.rgb, 1), star.a * i.wave.w);
                }

                // Time each whole sprite by its centre so the wave never slices a sparkle in two.
                UNITY_BRANCH if (behind > -0.05 && behind < 0.30)
                {
                    float2 cell = floor(delta * 6.0 + 0.5);
                    float3 seed = CellRandom(cell);
                    float2 centre = (cell + (seed.xy - 0.5) * 0.50) / 6.0;
                    float age = i.wave.x - length(centre);
                    half pulse = smoothstep(-0.02, 0.04, age) * (1.0 - smoothstep(0.04, 0.26, age));
                    float size = (0.021 + 0.028 * seed.z) * (0.5 + 0.5 * pulse);
                    float2 uv = (delta - centre) / (size * float2(24.0 / 33.0, 1.0)) + 0.5;
                    UNITY_BRANCH if (all(uv >= 0.0) && all(uv <= 1.0))
                    {
                        half alpha = tex2Dlod(_SparkleTex, float4(uv, 0, 0)).a;
                        half3 tint = seed.z > 0.7 ? half3(1.0, 0.73, 0.20) : half3(1.0, 1.0, 1.0);
                        screen = lerp(screen, half4(tint, 1), alpha * pulse * i.wave.z);
                    }
                }
                return screen;
            }
            #else
            half Glint(float2 offset)
            {
                float2 d = abs(offset);
                float rays = saturate(1.0 - max(d.x, d.y) - min(d.x, d.y) * 5.0);
                float halo = saturate(1.0 - dot(d, d));
                return rays * 1.6 + halo * halo * 0.12;
            }
            #endif

            half4 frag(Varyings i) : SV_Target
            {
                float2 delta = i.uvDelta.zw;
                float distanceFromClick = length(delta);
                float behind = i.wave.x - distanceFromClick;
                half4 screen = 0;
                UNITY_BRANCH if (behind < 0.007)
                {
                    screen = i.hasCapture > 0.5
                        ? half4(tex2Dlod(_MainTex, float4(i.uvDelta.xy, 0, 0)).rgb, 1)
                        : half4(0.012, 0.048, 0.095, 0.32);
                    screen *= 1.0 - smoothstep(-0.007, 0.007, behind);
                }

                #if defined(SIMPLE_CASUAL)
                return CasualWave(i, screen, behind);
                #else
                // Keep the untouched areas of the quad out of the procedural star field.
                half flash = distanceFromClick < 0.04 ? i.wave.w * Glint(delta * 25.0) : 0;
                UNITY_BRANCH if (behind < -0.04 || behind > i.wave.y)
                    return screen + half4(half3(0.55, 0.88, 1.0) * flash, 0);

                float edge = abs(behind);
                half rim = 1.0 - smoothstep(0.0008, 0.0035, edge);
                half glow = saturate(1.0 - edge * 25.0);
                half3 light = half3(0.035, 0.23, 0.46) * glow * glow;
                light += half3(0.51, 0.88, 1.0) * (rim + flash);

                float2 grid = delta * 10.0 + 0.5;
                float3 seed = CellRandom(floor(grid));
                float2 sparkle = frac(grid) - 0.18 - 0.64 * seed.xy;
                half stars = Glint(sparkle / (0.07 + 0.10 * seed.z)) * (0.42 + seed.z);
                float2 dustGrid = grid * 2.3;
                float3 dustSeed = CellRandom(floor(dustGrid));
                float2 dust = frac(dustGrid) - 0.1 - dustSeed.xy * 0.8;
                half specks = saturate(1.0 - dot(dust, dust) * 360.0) * dustSeed.z * 0.65;
                half trail = smoothstep(-0.025, 0.0, behind) * (1.0 - smoothstep(0.0, i.wave.y, behind));
                light += half3(0.40, 0.78, 1.0) * (stars + specks) * trail;
                return screen + half4(light * i.wave.z, 0);
                #endif
            }
            ENDCG
        }
    }
}
