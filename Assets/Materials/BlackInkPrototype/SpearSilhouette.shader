Shader "InkRunner/SpearSilhouette" {
Properties { [PerRendererData] _MainTex ("Sprite", 2D) = "white" {} _Color ("Color", Color) = (0.85,0.03,0.05,1) }
SubShader { Tags { "Queue"="Transparent" "RenderType"="Transparent" } Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
Pass { HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
sampler2D _MainTex; float4 _Color;
struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
v2f vert(appdata v) { v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.uv; o.color=v.color; return o; }
float4 frag(v2f i):SV_Target { return float4(_Color.rgb,tex2D(_MainTex,i.uv).a*_Color.a*i.color.a); }
ENDHLSL } } }
