Shader "InkRunner/Foreground Crag Soft Focus"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Atlas", 2D) = "white" {}
        _FocusRadius ("Blur sigma at 1080p (px)", Range(0, 4)) = 2
        [PerRendererData] _SliceBounds ("Slice UV Bounds", Vector) = (0,0,1,1)
        [PerRendererData] _SpritePixelsPerUnit ("Sprite Pixels Per Unit", Float) = 100
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "DisableBatching"="True" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;
            CBUFFER_START(UnityPerMaterial)
                float4 _SliceBounds;
                float _SpritePixelsPerUnit;
                float _FocusRadius;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float4 origin = TransformObjectToHClip(v.positionOS);
                float4 xUnit = TransformObjectToHClip(v.positionOS + float3(1,0,0));
                float4 yUnit = TransformObjectToHClip(v.positionOS + float3(0,1,0));
                float2 refPixels = 540.0 * float2(_ScaledScreenParams.x / _ScaledScreenParams.y, 1.0);
                float2 basis = float2(length((xUnit.xy / xUnit.w - origin.xy / origin.w) * refPixels),
                                      length((yUnit.xy / yUnit.w - origin.xy / origin.w) * refPixels));
                // The five slices are tightly cropped full rectangles. Give the alpha falloff room outside each edge.
                float2 corner = sign(v.uv - 0.5 * (_SliceBounds.xy + _SliceBounds.zw));
                float2 pad = corner * (2.0 * _FocusRadius + 1.0) / max(basis, 0.0001);
                o.positionCS = TransformObjectToHClip(v.positionOS + float3(pad, 0));
                o.uv = v.uv + pad * _SpritePixelsPerUnit * _MainTex_TexelSize.xy;
                o.color = v.color * unity_SpriteColor;
                return o;
            }

            half4 SampleSlice(float2 uv)
            {
                float2 texel = _MainTex_TexelSize.xy;
                float2 edge = min(uv - _SliceBounds.xy, _SliceBounds.zw - uv);
                float2 coverage = saturate(edge / texel + 0.5);
                float2 safeUV = clamp(uv, _SliceBounds.xy + texel * 0.5, _SliceBounds.zw - texel * 0.5);
                half4 col = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, safeUV);
                col.a *= coverage.x * coverage.y;
                return half4(col.rgb * col.a, col.a);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float spacing = _FocusRadius * _ScaledScreenParams.y / 1080.0;
                float2 dx = ddx(i.uv) * spacing, dy = ddy(i.uv) * spacing;
                static const half weights[5] = {0.0625h, 0.25h, 0.375h, 0.25h, 0.0625h};
                half4 sum = 0;
                [unroll] for (int y = 0; y < 5; y++)
                {
                    [unroll] for (int x = 0; x < 5; x++)
                        sum += weights[x] * weights[y] * SampleSlice(i.uv + (x-2) * dx + (y-2) * dy);
                }
                return half4(sum.rgb * i.color.rgb * i.color.a, sum.a * i.color.a);
            }
            ENDHLSL
        }
    }
}
