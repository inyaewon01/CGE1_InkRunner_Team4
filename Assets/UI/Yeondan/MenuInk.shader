Shader "InkRunner/UI/Menu Ink"
{
    Properties
    {
        [PerRendererData] _MainTex ("Handwriting", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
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
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.5
            #pragma editor_sync_compilation
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct Vertex
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
                float2 local : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            float4 _ClipRect;

            Varyings vert(Vertex v)
            {
                Varyings result;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(result);
                result.position = UnityObjectToClipPos(v.position);
                result.uv = v.uv;
                result.color = v.color * _Color;
                result.local = v.position.xy;
                return result;
            }

            // The original labels have black ink on a white keyline. Keep the ink
            // as coverage and take its color from the Image and Button transition.
            fixed ink(float2 uv)
            {
                fixed4 texel = tex2D(_MainTex, uv);
                return texel.a * (1 - texel.r);
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                fixed4 color = input.color;
                // The original UI atlas has no smaller mip levels. Average a
                // small footprint to keep curved strokes readable in small views.
                float2 dx = ddx(input.uv) * 0.25;
                float2 dy = ddy(input.uv) * 0.25;
                half coverage = (ink(input.uv - dx - dy) + ink(input.uv - dx + dy)
                               + ink(input.uv + dx - dy) + ink(input.uv + dx + dy)) * 0.25;
                color.a *= saturate((coverage - 0.04) / 0.92);
                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(input.local, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif
                color.rgb *= color.a;
                return color;
            }
            ENDCG
        }
    }
}
