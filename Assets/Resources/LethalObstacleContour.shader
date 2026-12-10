Shader "InkRunner/Lethal obstacle contour"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _RimColor ("Warning red", Color) = (0.92,0.16,0.18,1)
        [HideInInspector] _Slice ("Sprite UV bounds", Vector) = (0,0,1,1)
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnitySprites.cginc"
            float4 _Slice;
            fixed4 _RimColor;
            float coverage(float2 uv)
            {
                if (any(uv < _Slice.xy) || any(uv > _Slice.zw)) return 0;
                return tex2D(_MainTex, uv).a;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.texcoord;
                float2 x = 2.1 * ddx(uv), y = 2.1 * ddy(uv);
                float edge = min(min(coverage(uv+x),coverage(uv-x)),min(coverage(uv+y),coverage(uv-y)));
                float2 a = .7071*(x+y), b = .7071*(x-y);
                edge = min(edge,min(min(coverage(uv+a),coverage(uv-a)),min(coverage(uv+b),coverage(uv-b))));
                return fixed4(_RimColor.rgb, saturate(coverage(uv)-edge) * i.color.a * _RimColor.a);
            }
            ENDCG
        }
    }
}