Shader "InkRunner/Stage Brush Wipe"
{
    Properties
    {
        [PerRendererData] _MainTex ("Canvas", 2D) = "white" {}
        _Progress ("Ink coverage", Range(0,1)) = 0
        _Seed ("Brush arrangement", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float _Progress, _Seed;

            float hash(float x) { return frac(sin(x * 127.1 + 41.7) * 4375.59); }
            float noise1(float x)
            {
                float i = floor(x), f = frac(x);
                return lerp(hash(i), hash(i+1), f*f*(3-2*f));
            }
            // Shared edges give neighbouring brushes different widths without leaving gaps.
            float boundary(float lane, float x)
            {
                return lane + .32*(hash(lane+_Seed)-.5) + .023*(noise1(x*22+lane*31)-.5);
            }

            half4 frag(v2f_img i) : SV_Target
            {
                const float rows = 7;
                float2 uv = i.uv;
                float y = uv.y*rows;
                float lane = min(floor(y), rows-1);
                float alpha = 0, sheen = 0;
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float aa = 1.1 / _ScreenParams.x;
                [unroll] for(int k=-1;k<=1;k++)
                {
                    float id=lane+k;
                    if(id<0 || id>=rows) continue;
                    float key=_Seed+id*13.71;
                    float lo=id==0 ? -.1 : boundary(id,uv.x);
                    float hi=id==rows-1 ? rows+.1 : boundary(id+1,uv.x);
                    float v=(y-lo)/(hi-lo);
                    float edge=saturate((min(v,1-v)+.025)*_ScreenParams.y/rows);
                    // Stagger neighbouring starts. Stroke speed is independent of its height.
                    float lag=.21*frac(id*.618034+hash(_Seed))+.06*hash(key+3);
                    float t=saturate((_Progress-lag)/(.64+.08*hash(key+6)));
                    float travel=t*t*(3-2*t);
                    float bristle=v*70+key+.8*noise1(uv.x*13+key);
                    float fringe=.60*noise1(v*13+key)+.28*noise1(bristle)+.12*noise1(bristle*2.7);
                    float scale=min(.17,.23/max(1,aspect));
                    float brushTip=lerp(-scale,1+scale,travel)
                              +scale*(fringe-.53)-scale*.46*pow(saturate(abs(2*v-1)),3);
                    float dist=brushTip-uv.x;
                    float paint=edge*smoothstep(-aa,aa,dist);
                    // Dry channels break the tip into sparse tapered strands, then fill with ink.
                    float grain=noise1(bristle*1.8);
                    float dry=(1-smoothstep(.0,scale*.85,dist))*smoothstep(.61,.83,grain);
                    paint*=1-dry;
                    float glint=.48*smoothstep(.58,.8,noise1(bristle*.19))+
                                 .28*smoothstep(.56,.76,grain);
                    sheen=max(sheen,paint*glint*(1-smoothstep(.02,scale*1.9,dist)));
                    alpha=max(alpha,paint);
                }
                if(_Progress<=0) alpha=0;
                if(_Progress>=1) {alpha=1; sheen=0;}
                half3 color=lerp(half3(21,18,22),half3(66,52,57),sheen)/255.0;
                #ifndef UNITY_COLORSPACE_GAMMA
                    color=GammaToLinearSpace(color);
                #endif
                return half4(color,alpha);
            }
            ENDCG
        }
    }
}