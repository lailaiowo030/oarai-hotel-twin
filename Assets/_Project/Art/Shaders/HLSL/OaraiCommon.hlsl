// Shared helpers for the Oarai Shader Graphs (included by the Custom Function nodes).
// Global values are set every frame by the Environment module (SkyController, WeatherRenderer).
#ifndef OARAI_COMMON_INCLUDED
#define OARAI_COMMON_INCLUDED

float4 _OaraiSunDir;      // xyz direction to the sun, w daylight 0-1
float4 _OaraiSunColor;    // rgb colour, a intensity
float4 _OaraiMoonDir;     // xyz, w illuminated fraction
float4 _OaraiSkyTop;
float4 _OaraiSkyHorizon;
float4 _OaraiSkyGround;
float4 _OaraiCloud;       // x cover, y density, z darkening, w drift
float4 _OaraiWeather;     // x wetness, y snow cover, z rain, w fog
float4 _OaraiWind;        // xyz direction * strength, w gust
float4 _OaraiNight;       // x night, y stars, z lightning, w moon phase

float OaraiHash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float OaraiHash31(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.zyx + 31.32);
    return frac((p.x + p.y) * p.z);
}

float OaraiValueNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float a = OaraiHash21(i);
    float b = OaraiHash21(i + float2(1, 0));
    float c = OaraiHash21(i + float2(0, 1));
    float d = OaraiHash21(i + float2(1, 1));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

float OaraiValueNoise3(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    float3 u = f * f * (3.0 - 2.0 * f);
    float n000 = OaraiHash31(i), n100 = OaraiHash31(i + float3(1, 0, 0));
    float n010 = OaraiHash31(i + float3(0, 1, 0)), n110 = OaraiHash31(i + float3(1, 1, 0));
    float n001 = OaraiHash31(i + float3(0, 0, 1)), n101 = OaraiHash31(i + float3(1, 0, 1));
    float n011 = OaraiHash31(i + float3(0, 1, 1)), n111 = OaraiHash31(i + float3(1, 1, 1));
    float x00 = lerp(n000, n100, u.x), x10 = lerp(n010, n110, u.x);
    float x01 = lerp(n001, n101, u.x), x11 = lerp(n011, n111, u.x);
    return lerp(lerp(x00, x10, u.y), lerp(x01, x11, u.y), u.z);
}

float OaraiFbm(float2 p, int octaves)
{
    float s = 0.0, a = 0.5;
    [unroll(6)] for (int i = 0; i < octaves; i++)
    {
        s += a * OaraiValueNoise(p);
        p = p * 2.03 + float2(17.1, 9.2);
        a *= 0.5;
    }
    return s;
}

float3 OaraiUnpackNormal(float4 packed, float strength)
{
    // Works for DXT5nm (AG) and BC5 / RGB normal maps.
    float3 n;
    #if defined(UNITY_NO_DXT5nm)
        n = packed.rgb * 2.0 - 1.0;
    #else
        packed.x *= packed.w;
        n.xy = packed.xy * 2.0 - 1.0;
        n.z = sqrt(1.0 - saturate(dot(n.xy, n.xy)));
    #endif
    n.xy *= strength;
    return normalize(n);
}

// Biplanar mapping (two projections chosen from the normal): world-scale texturing for any mesh,
// with the same texel density on walls, floors and furniture.
struct OaraiBiplanar
{
    float2 uv0, uv1;
    float2 dx0, dy0, dx1, dy1;
    int3 a0, a1;
    float2 w;
};

float3 OaraiAxis(int i) { return float3(i == 0, i == 1, i == 2); }
float OaraiPick(float3 v, int i) { return dot(v, OaraiAxis(i)); }

OaraiBiplanar OaraiBiplanarSetup(float3 p, float3 n, float sharpness)
{
    OaraiBiplanar b;
    float3 an = abs(n);
    int3 ma = (an.x > an.y && an.x > an.z) ? int3(0, 1, 2) : (an.y > an.z) ? int3(1, 2, 0) : int3(2, 0, 1);
    int3 mi = (an.x < an.y && an.x < an.z) ? int3(0, 1, 2) : (an.y < an.z) ? int3(1, 2, 0) : int3(2, 0, 1);
    int3 me = int3(3, 3, 3) - mi - ma;
    float3 dpdx = ddx(p), dpdy = ddy(p);
    b.a0 = ma; b.a1 = me;
    b.uv0 = float2(OaraiPick(p, ma.y), OaraiPick(p, ma.z));
    b.uv1 = float2(OaraiPick(p, me.y), OaraiPick(p, me.z));
    b.dx0 = float2(OaraiPick(dpdx, ma.y), OaraiPick(dpdx, ma.z)); b.dy0 = float2(OaraiPick(dpdy, ma.y), OaraiPick(dpdy, ma.z));
    b.dx1 = float2(OaraiPick(dpdx, me.y), OaraiPick(dpdx, me.z)); b.dy1 = float2(OaraiPick(dpdy, me.y), OaraiPick(dpdy, me.z));
    float2 w = float2(OaraiPick(an, ma.x), OaraiPick(an, me.x));
    w = saturate((w - 0.5773) / (1.0 - 0.5773));
    w = pow(max(w, 1e-4), sharpness);
    b.w = w / (w.x + w.y);
    return b;
}

float4 OaraiBiplanarSample(UnityTexture2D t, OaraiBiplanar b)
{
    float4 x = SAMPLE_TEXTURE2D_GRAD(t.tex, t.samplerstate, b.uv0, b.dx0, b.dy0);
    float4 y = SAMPLE_TEXTURE2D_GRAD(t.tex, t.samplerstate, b.uv1, b.dx1, b.dy1);
    return x * b.w.x + y * b.w.y;
}

// Normal map through the same two projections, blended onto the surface normal (UDN-style).
float3 OaraiBiplanarNormal(UnityTexture2D t, OaraiBiplanar b, float3 n, float strength)
{
    float3 t0 = OaraiUnpackNormal(SAMPLE_TEXTURE2D_GRAD(t.tex, t.samplerstate, b.uv0, b.dx0, b.dy0), strength);
    float3 t1 = OaraiUnpackNormal(SAMPLE_TEXTURE2D_GRAD(t.tex, t.samplerstate, b.uv1, b.dx1, b.dy1), strength);
    float s0 = OaraiPick(n, b.a0.x) >= 0 ? 1.0 : -1.0;
    float s1 = OaraiPick(n, b.a1.x) >= 0 ? 1.0 : -1.0;
    float3 o0 = OaraiAxis(b.a0.y) * (t0.x * s0) + OaraiAxis(b.a0.z) * t0.y;
    float3 o1 = OaraiAxis(b.a1.y) * (t1.x * s1) + OaraiAxis(b.a1.z) * t1.y;
    return normalize(n + o0 * b.w.x + o1 * b.w.y);
}

float3 OaraiSaturation(float3 c, float s)
{
    float l = dot(c, float3(0.2126, 0.7152, 0.0722));
    return lerp(l.xxx, c, s);
}

float3 OaraiViewDir(float3 positionWS)
{
    #if defined(SHADERGRAPH_PREVIEW)
        return float3(0, 0, -1);
    #else
        return normalize(_WorldSpaceCameraPos.xyz - positionWS);
    #endif
}

float OaraiTime()
{
    #if defined(SHADERGRAPH_PREVIEW)
        return 0.0;
    #else
        return _TimeParameters.x;
    #endif
}

// Rain ripples on puddles: expanding rings in a jittered grid.
float2 OaraiRipples(float2 p, float rain, float time)
{
    float2 grad = 0;
    [unroll] for (int layer = 0; layer < 2; layer++)
    {
        float2 q = p * (layer == 0 ? 2.3 : 3.7) + layer * 7.3;
        float2 cell = floor(q);
        float2 f = frac(q) - 0.5;
        float h = OaraiHash21(cell + layer * 13.1);
        float phase = frac(time * (0.9 + h * 0.6) + h);
        float2 c = (float2(OaraiHash21(cell + 3.1), OaraiHash21(cell + 5.7)) - 0.5) * 0.6;
        float2 d = f - c;
        float r = length(d);
        float ring = sin((r - phase * 0.45) * 60.0) * saturate(1.0 - abs(r - phase * 0.45) * 12.0) * (1.0 - phase);
        grad += normalize(d + 1e-4) * ring * step(h, rain * 0.9 + 0.1);
    }
    return grad * 0.35 * rain;
}

#endif
