Shader "InkRunner/Run sprite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        [HideInInspector] _Pose ("Uniform scale and local offset", Vector) = (1,0,0,0)
        [HideInInspector] _Pair ("Partner UV, gain and dark fabric gain", Vector) = (0,0,0,0)
        [HideInInspector] _Region ("Hair bounds and waist UV", Vector) = (1,1,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "DisableBatching"="True" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex RunVert
            #pragma fragment RunFrag
            #pragma target 3.0
            #include "UnitySprites.cginc"

            float4 _Pose;
            float4 _Pair;
            float4 _Region;
            float4 _MainTex_TexelSize;

            v2f RunVert(appdata_t v)
            {
                // Only adjust the rendered quad. The transform, collider and animation stay intact.
                v.vertex.xy = v.vertex.xy * _Pose.x + _Pose.yz;
                return SpriteVert(v);
            }

            half4 SampleRun(float2 uv)
            {
                half4 c = SampleSpriteTexture(uv);
                // Corresponding black/white slices share geometry. Their luminance
                // difference isolates the hair without tinting the face or ribbon.
                half other = tex2D(_MainTex, uv + _Pair.xy).g;
                half difference = abs(c.g - other);
                half hair = smoothstep(0.035h, 0.18h, difference)
                          * step(_Region.x, uv.x) * step(_Region.y, uv.y);

                // Only the neutral, dark midtones under the belt. Protect the black
                // outline, red lining, pale buttons and the two forms' coat motifs.
                half leg = 1.0h - smoothstep(_Region.z, _Region.w, uv.y);
                leg *= smoothstep(.005h, .018h, c.g) * (1.0h - smoothstep(.045h, .075h, c.g));
                leg *= 1.0h - smoothstep(.017h, .04h, abs(c.r - c.g));
                leg *= 1.0h - smoothstep(.01h, .05h, difference);
                c.rgb += (_Pair.z * hair + _Pair.w * leg) * c.rgb * (1.0h - c.rgb);
                c.rgb *= c.a;
                return c;
            }

            half4 RunFrag(v2f i) : SV_Target
            {
                // Thin ink lines alias when the atlas is drawn near half resolution.
                float2 u = ddx(i.texcoord), v = ddy(i.texcoord);
                float footprint = max(length(u * _MainTex_TexelSize.zw), length(v * _MainTex_TexelSize.zw));
                float radius = 0.25 * saturate(footprint - 1.0);
                float2 a = (u+v) * radius, b = (u-v) * radius;
                half4 c = (SampleRun(i.texcoord + a) + SampleRun(i.texcoord - a)
                         + SampleRun(i.texcoord + b) + SampleRun(i.texcoord - b)) * 0.25h;
                return c * half4(i.color.rgb * i.color.a, i.color.a);
            }
            ENDCG
        }
    }
}
