Shader "InkRunner/Native Line Brush"
{
    Properties
    {
        _MainTex ("Brush atlas", 2D) = "white" {}
        [HideInInspector] _BrushSurfaceWidth ("Surface width in world units", Float) = 0
        [Toggle] _WhiteBleed ("White ink bleed", Float) = 0
        [HideInInspector] _BrushLayout ("Length, tail, head start and body span", Vector) = (1,.3,.7,1)
        [HideInInspector] _BrushVariants ("Tail, body offset, body step and head", Vector) = (0,0,1,0)
        [HideInInspector] _InkBleed ("Spread, opacity, stroke age, unused", Vector) = (.075,.31,0,0)
        [HideInInspector] _InkTipHistory0 ("Current tip and three earlier lengths", Vector) = (0,0,0,0)
        [HideInInspector] _InkTipHistory1 ("Four older tip lengths", Vector) = (0,0,0,0)
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex;
    float4 _MainTex_ST;
    half _WhiteBleed;
    float _BrushSurfaceWidth, _TextureScale, _ArcOffset;
    float4 _BrushLayout, _BrushVariants;
    float4 _InkBleed, _InkTipHistory0, _InkTipHistory1;
    struct InputVertex { float4 position : POSITION; float2 uv : TEXCOORD0; };
    struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };

    Varyings vert(InputVertex input)
    {
        Varyings output;
        output.position = UnityObjectToClipPos(input.position);
        output.uv = input.uv;
        return output;
    }
    half4 samplePart(float slot, float along, float across)
    {
        float2 cell = float2(fmod(slot, 4), 2 - floor(slot / 4));
        // Sample inside the matching edge texels, including on a cropped tile.
        float2 pixel = cell * float2(256,96) + 0.5 + saturate(float2(along,across)) * float2(255,95);
        float2 sheetUV = pixel / float2(1024,288);
        return tex2D(_MainTex, TRANSFORM_TEX(sheetUV, _MainTex));
    }
    // A full interval counts once the tip has passed s, including an interval spent
    // at rest on s. Linear interpolation estimates the deposition time between samples.
    float ageInterval(float s, float newer, float older)
    {
        float distance = newer - older;
        return distance > 0.00001 ? saturate((newer - s) / distance) : step(s, newer + 0.000001);
    }
    float wetAge(float s)
    {
        float4 a = _InkTipHistory0, b = _InkTipHistory1;
        float age = ageInterval(s, a.x,a.y) + ageInterval(s, a.y,a.z) +
                    ageInterval(s, a.z,a.w) + ageInterval(s, a.w,b.x) +
                    ageInterval(s, b.x,b.y) + ageInterval(s, b.y,b.z) + ageInterval(s, b.z,b.w);
        return min(saturate(_InkBleed.z), age / 7.0);
    }
    // x = atlas cell, y = local U, z = amount of texture at the cropped body/head join.
    float3 brushCoord(float s)
    {
        if (s < _BrushLayout.y)
            return float3(_BrushVariants.x, s / max(0.00001,_BrushLayout.y), 1);
        if (s >= _BrushLayout.z)
            return float3(9 + _BrushVariants.w, (s - _BrushLayout.z) /
                          max(0.00001,_BrushLayout.x - _BrushLayout.z), 1);
        float at = (s - _BrushLayout.y) / max(_BrushLayout.w, 0.00001);
        float slot = 3 + fmod(_BrushVariants.y + floor(at) * _BrushVariants.z, 6);
        return float3(slot, frac(at), smoothstep(0, _BrushLayout.w * 0.055, _BrushLayout.z - s));
    }
    half4 brushPixel(float3 source, float v)
    {
        half4 ink = samplePart(source.x, source.y, v);
        if (source.z < 0.9999) ink = lerp(samplePart(source.x, 1, v), ink, source.z);
        return ink;
    }
    float hashPaper(float2 p)
    {
        float3 h = frac(p.xyx * float3(0.1031,0.11369,0.13787));
        h += dot(h, h.yzx + 19.19);
        return frac((h.x + h.y) * h.z);
    }
    float paper(float2 p)
    {
        float2 i = floor(p), f = frac(p);
        f = f * f * (3.0 - 2.0 * f);
        return lerp(lerp(hashPaper(i),hashPaper(i + float2(1,0)),f.x),
                    lerp(hashPaper(i + float2(0,1)),hashPaper(i + 1.0),f.x), f.y);
    }
    half4 frag(Varyings input) : SV_Target
    {
        float s = input.uv.x;
        float across = input.uv.y - 0.5;
        if (_BrushSurfaceWidth > 0)
        {
            // Surface UVs use distance from the sorted path start and depth from the collision edge.
            float pad = _BrushSurfaceWidth * 0.18;
            s = s * _TextureScale + pad;
            if (_ArcOffset < 0) s = _BrushLayout.x - s;
            across = (0.5 - input.uv.y) * (42.0 / 96.0);
        }
        s = clamp(s, 0.0, _BrushLayout.x);
        float progress = smoothstep(0, 1, s / max(_BrushLayout.x, 0.00001));
        float pressure = lerp(1.055, 0.94, progress);
        float tipSpan = max(0.00001, _BrushLayout.x - _BrushLayout.z);
        float lift = smoothstep(_BrushLayout.x - tipSpan * 0.46, _BrushLayout.x, s);
        float v = 0.5 + across / (pressure * lerp(1.0, 0.80, lift));
        float3 source = brushCoord(s);
        half4 ink = brushPixel(source, v);
        // The loaded heel is dense; the lift retains a readable core in either palette.
        half3 dryPigment = lerp(half3(0.31h, 0.27h, 0.29h), half3(0.96h, 0.94h, 0.91h), _WhiteBleed);
        #ifndef UNITY_COLORSPACE_GAMMA
        dryPigment = GammaToLinearSpace(dryPigment);
        #endif
        ink.rgb = lerp(ink.rgb, dryPigment, progress * lerp(0.34h, 0.22h, _WhiteBleed));
        ink.a *= lerp(1.0h, 0.90h, progress);
        if (ink.a > 0.997 || _InkBleed.x <= 0 || _InkBleed.y <= 0) return ink;

        float age = wetAge(s);
        if (age <= 0) return ink;
        // Paper fibers remain fixed in stroke coordinates, even while the mouse moves.
        float along = s / max(_BrushLayout.w, 0.00001);
        float grain = paper(float2(along * 21.0 + 7.2, v * 7.0));
        float fibers = paper(float2(along * 56.0, v * 13.0 + 3.1));
        float reach = min(_InkBleed.x, 0.026) * (1.0 - (1.0-age)*(1.0-age)) *
                      (0.48 + 0.37 * grain + 0.15 * fibers);
        float towardCenter = (v < 0.5 ? 1.0 : -1.0) * reach;
        // Four taps integrate ink from the actual silhouette. Keeping the same U
        // makes both free ends shrink with the original broken brush marks.
        half nearInk = brushPixel(source, v + towardCenter * 0.22).a;
        half middleInk = brushPixel(source, v + towardCenter * 0.47).a;
        half farInk = brushPixel(source, v + towardCenter * 0.76).a;
        half lastInk = brushPixel(source, v + towardCenter).a;
        half density = nearInk * 0.33h + middleInk * 0.31h + farInk * 0.24h + lastInk * 0.12h;
        half rim = saturate(lastInk - middleInk) * smoothstep(0.55, 1.0, age);
        float falloff = smoothstep(0, 0.025, min(v, 1.0 - v));
        half wash = min(saturate(_InkBleed.y), 0.14h) * (density + 0.08h * rim) * (0.62 + 0.38 * grain)
                    * smoothstep(0, 0.35, age) * falloff;
        half3 washColor = lerp(half3(0.52h,0.51h,0.50h), half3(0.39h,0.38h,0.38h), rim);
        washColor = lerp(washColor, lerp(half3(0.95h,0.95h,0.96h), half3(0.79h,0.80h,0.82h), rim), _WhiteBleed);
        #ifndef UNITY_COLORSPACE_GAMMA
        washColor = GammaToLinearSpace(washColor);
        #endif
        half under = wash * (1.0h - ink.a);
        half alpha = ink.a + under;
        return half4((ink.rgb * ink.a + washColor * under) / max(alpha, 0.0001h), alpha);
    }
    ENDCG
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Name "URP 2D"
            Tags { "LightMode"="Universal2D" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            ENDCG
        }
        Pass
        {
            Name "URP 3D"
            Tags { "LightMode"="UniversalForward" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            ENDCG
        }
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            ENDCG
        }
    }
}
