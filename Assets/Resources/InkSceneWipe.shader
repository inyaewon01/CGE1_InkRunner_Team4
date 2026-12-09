Shader "InkRunner/Scene Wash"
{
    Properties
    {
        [PerRendererData] _MainTex ("Scene impression", 2D) = "white" {}
        _Progress ("Progress", Range(0,1)) = 0
        _Cover ("Downward ink", Float) = 0
        _FromInk ("Reveal from ink", Float) = 0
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
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Progress, _Cover, _FromInk;

            float hash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7))) * 43758.5453); }
            float noise(float2 p)
            {
                float2 i=floor(p), f=frac(p);
                f=f*f*(3.0-2.0*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                            lerp(hash(i+float2(0,1)),hash(i+1.0),f.x),f.y);
            }
            half3 pigment(half3 c)
            {
                #ifndef UNITY_COLORSPACE_GAMMA
                return GammaToLinearSpace(c);
                #else
                return c;
                #endif
            }
            float luma(float2 uv)
            {
                half3 c=tex2D(_MainTex,saturate(uv)).rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                c=LinearToGammaSpace(c);
                #endif
                return dot(c,half3(.28,.57,.15));
            }
            // Measure both silhouette and pigment along the same curved flow path.
            void addStream(inout float streams, inout float wash, float2 uv, float aspect,
                           float p, float front, float x, float start, float finish,
                           float reach, float width, float bend)
            {
                float down=1-uv.y;
                float t=saturate((p-start)/(finish-start));
                float tip=lerp(-.07,reach,t*(.6+.4*t));
                float dx=(uv.x-x)*aspect-bend*(down+.32*sin(down*5.1+x*13));
                float through=saturate((tip-front)/.21);
                float below=max(0,down-front);
                // A flared shoulder follows the moving pool and narrows into the free stream.
                float shoulder=exp2(-below/(.035+width*1.35));
                float neck=width*(.82+.12*sin(down*9+x*31));
                float head=width*.40*(1-smoothstep(0,width*4.2,abs(tip-down)));
                float radius=neck+head+through*shoulder*(.039+width*1.5);
                float strand=radius-length(float2(dx,max(0,down-tip)));
                streams=max(streams,strand);

                // Carry a broken wash down one side of the same bend, including above the join.
                float pooled=smoothstep(0,.34,front-down);
                float bandWidth=width*(1+pooled*3.2);
                float band=1-smoothstep(bandWidth*.06,bandWidth*.93,abs(dx+.30*width));
                float strength=(.36+.22*sin(down*5.5+x*21))*lerp(1,.16,pooled);
                wash=max(wash,band*strength);
            }

            half3 pooledInk(float2 xy, float coarse, float wash)
            {
                half3 body=half3(34,31,36)/255.0;
                half3 lightInk=half3(67,60,66)/255.0;
                float bend=noise(xy*float2(2.8,2.2));
                float stain=noise(float2(xy.x*7+bend*.7,xy.y*1.8));
                float density=max(wash,.42*smoothstep(.61,.85,stain));
                return pigment(lerp(body,lightInk,density)+(coarse-.5)*(3.0/255.0));
            }
            half4 frag(v2f_img i) : SV_Target
            {
                float2 uv=i.uv;
                float p=saturate(_Progress);
                float aspect=_ScreenParams.x/_ScreenParams.y;
                float2 xy=float2(uv.x*aspect,uv.y);
                float coarse=noise(xy*6.1);
                float fine=noise(xy*29.0);
                half3 dark=0;
                if(_Cover>.5 || _FromInk>.5)
                {
                    float progress=_Cover>.5 ? p : 1;
                    float sheetTime=saturate((progress-.22)/.78);
                    float bulge=noise(float2(xy.x*3.1,1.4));
                    float fold=noise(float2(xy.x*7.7,8.9));
                    float front=lerp(-.035,1.13,smoothstep(0,1,sheetTime))
                        +sin(3.141593*sheetTime)*(.17*(bulge-.5)+.045*(fold-.5));
                    float streams=-10, wash=0;
                    addStream(streams,wash,uv,aspect,progress,front,.172,.014,.33,1.06,.011,.011);
                    addStream(streams,wash,uv,aspect,progress,front,.566,.055,.42,1.07,.016,-.014);
                    addStream(streams,wash,uv,aspect,progress,front,.844,.116,.51,1.05,.009,.007);
                    addStream(streams,wash,uv,aspect,progress,front,.059,.15,.57,.47,.018,-.009);
                    addStream(streams,wash,uv,aspect,progress,front,.335,.094,.62,.79,.024,.015);
                    addStream(streams,wash,uv,aspect,progress,front,.406,.24,.61,.38,.012,-.008);
                    addStream(streams,wash,uv,aspect,progress,front,.709,.19,.68,.62,.018,.010);
                    addStream(streams,wash,uv,aspect,progress,front,.958,.27,.72,.50,.022,-.012);
                    dark=pooledInk(xy,coarse,wash);
                    if(_Cover>.5)
                    {
                        if(p<=0) return 0;
                        if(p>=1) return half4(dark,1);
                        float sheet=front-(1-uv.y);
                        float join=saturate(1-abs(sheet-streams)/.075);
                        float d=max(sheet,streams)+(.075*.25)*join*join+(fine-.5)*.002;
                        float edge=max(fwidth(d),.0009);
                        return half4(dark,smoothstep(-edge,edge,d));
                    }
                }
                half3 paper=pigment(half3(.921,.894,.846)+(coarse-.5)*.012+(fine-.5)*.006);
                if(p<=0) return half4(lerp(paper,dark,_FromInk),1);
                if(p>=1) return 0;
                float2 v=(uv-float2(.50,.515))*float2(aspect,.93);
                float radius=length(v)/length(float2(aspect*.5,.49));
                float field=radius+(.15*(coarse-.5)+.043*(fine-.5))*smoothstep(0,.23,radius);
                float advance=lerp(-.025,1.43,p);
                float arrival=advance-field;
                float outlines=smoothstep(-.018,.033,arrival);
                float wash=smoothstep(.015,.135,arrival);
                float live=smoothstep(.155,.29,arrival);
                float2 px=abs(_MainTex_TexelSize.xy)*1.6;
                float value=luma(uv);
                float contrast=max(abs(luma(uv+float2(px.x,0))-luma(uv-float2(px.x,0))),
                                   abs(luma(uv+float2(0,px.y))-luma(uv-float2(0,px.y))));
                float stroke=smoothstep(.045,.27,contrast);
                float tone=lerp(value,floor(value*6+.5)/6,.28);
                half3 charcoal=pigment(half3(.185,.17,.185));
                half3 image=lerp(paper,charcoal,.80*(1-tone)*wash);
                image=lerp(image,charcoal,stroke*outlines*.85);
                float page=smoothstep(-.11,-.015,arrival);
                image=lerp(dark,image,lerp(1,page,_FromInk));
                return half4(image,1-live);
            }
            ENDCG
        }
    }
}
