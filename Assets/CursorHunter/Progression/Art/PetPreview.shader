Shader "CursorHunter/UI/Pet Preview"
{
    Properties
    {
        [PerRendererData] _MainTex ("Spine Atlas", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment PetFragment
            #include "Assets/Spine/Runtime/spine-unity/Shaders/SkeletonGraphic/CGIncludes/Spine-SkeletonGraphic-NormalPass.cginc"

            float4 _MainTex_TexelSize;

            // Reconstruct the outline from a 4x4 cubic B-spline using four bilinear samples.
            float OutlineAlpha(float2 uv)
            {
                float2 p = uv * _MainTex_TexelSize.zw - 0.5;
                float2 f = frac(p);
                float2 g = 1.0 - f;
                float2 w0 = g * g * g / 6.0;
                float2 w1 = 2.0 / 3.0 - f * f * (1.0 - 0.5 * f);
                float2 w3 = f * f * f / 6.0;
                float2 left = w0 + w1;
                float2 center = floor(p) + 0.5;
                float2 lo = (center - w0 / left) * _MainTex_TexelSize.xy;
                float2 hi = (center + 1.0 + w3 / (1.0 - left)) * _MainTex_TexelSize.xy;
                float lower = lerp(tex2D(_MainTex, float2(hi.x, lo.y)).a, tex2D(_MainTex, lo).a, left.x);
                float upper = lerp(tex2D(_MainTex, hi).a, tex2D(_MainTex, float2(lo.x, hi.y)).a, left.x);
                return lerp(upper, lower, left.y);
            }

            half4 PetFragment(VertexOutput input) : SV_Target
            {
                float alpha = OutlineAlpha(input.texcoord);
                float feather = clamp(fwidth(alpha) * 0.9, 0.075, 0.45);
                float coverage = smoothstep(0.5 - feather, 0.5 + feather, alpha);

                // Keep interior details at the atlas' original sharpness. Spine stores premultiplied RGB.
                half4 color = tex2D(_MainTex, input.texcoord);
                color.rgb *= coverage / max(color.a, 0.001);
                color.a = coverage;
                return color * input.color * UnityGet2DClipping(input.worldPosition.xy, _ClipRect);
            }
            ENDCG
        }
    }
}
