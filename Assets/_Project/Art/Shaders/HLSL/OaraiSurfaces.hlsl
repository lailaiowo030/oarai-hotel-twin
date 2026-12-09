// Surface functions used by the Oarai Shader Graphs (Custom Function nodes, File mode).
// One look for inside and outside: painted detail at real-world scale (biplanar), soft colour variation,
// physically based roughness, and the same weather response (wet, snow) on every exposed surface.
#ifndef OARAI_SURFACES_INCLUDED
#define OARAI_SURFACES_INCLUDED

#include "Assets/_Project/Art/Shaders/HLSL/OaraiCommon.hlsl"

// Shared weather response: wet surfaces get darker and glossier, snow settles on surfaces facing up.
void OaraiApplyWeather(float3 positionWS, float3 n, float exposure, float porosity,
                       inout float3 albedo, inout float smoothness, inout float3 normalOut)
{
    float up = saturate(n.y);
    float wet = saturate(_OaraiWeather.x) * exposure;
    float wetMask = wet * lerp(0.55, 1.0, up);
    albedo *= lerp(1.0, lerp(0.85, 0.55, porosity), wetMask);
    smoothness = lerp(smoothness, max(smoothness, 0.86), wetMask);

    float snow = saturate(_OaraiWeather.y) * exposure;
    float drift = OaraiValueNoise(positionWS.xz * 1.7) * 0.35 + 0.65;
    float snowMask = saturate(smoothstep(0.35, 0.85, up) * snow * 1.4 * drift);
    albedo = lerp(albedo, float3(0.86, 0.89, 0.93), snowMask);
    smoothness = lerp(smoothness, 0.32, snowMask);
    normalOut = normalize(lerp(normalOut, float3(0, 1, 0), snowMask * 0.6));
}

// ---- Stylized Surface ---------------------------------------------------------------------------------------------
void OaraiStylizedSurface_float(
    float3 PositionWS, float3 NormalWS, float4 UV, float UseUV, float4 VertexColor, float UseVertexColor,
    UnityTexture2D BaseMap, UnityTexture2D NormalMap,
    float4 BaseColor, float Tiling, float NormalStrength, float Smoothness, float Metallic,
    float Variation, float WeatherExposure, float Porosity, float4 EmissionColor, float Highlight,
    out float3 Albedo, out float3 NormalOut, out float MetallicOut, out float SmoothnessOut,
    out float Occlusion, out float3 Emission)
{
    float3 n = normalize(NormalWS);
    float3 p = PositionWS * max(Tiling, 0.001);
    OaraiBiplanar b = OaraiBiplanarSetup(p, n, 8.0);
    float4 detail = OaraiBiplanarSample(BaseMap, b);
    NormalOut = OaraiBiplanarNormal(NormalMap, b, n, NormalStrength);
    float3 albedo;
    if (UseUV > 0.5)
    {
        // Patterned finishes from the original model (carpets, tiles, wallpaper) keep their own pattern on the
        // mesh UVs; the library normal map still adds the stylised surface relief.
        float4 pattern = SAMPLE_TEXTURE2D(BaseMap.tex, BaseMap.samplerstate, UV.xy);
        albedo = BaseColor.rgb * pattern.rgb;
        detail = float4(0.5, 0.5, 0.5, 0.5);
    }
    else
    {
        // Detail textures are painted around mid grey: the material colour (the original furniture and wall colour)
        // stays the average colour, the texture only adds grain, weave or veins.
        albedo = BaseColor.rgb * detail.rgb * 2.0;
    }
    // Imported plants, pots and stones carry their own colour per vertex (one material for many colours).
    albedo *= lerp(float3(1, 1, 1), VertexColor.rgb, saturate(UseVertexColor));

    // Large-scale colour variation (a few metres), like natural material and light ageing.
    float macro = OaraiValueNoise3(PositionWS * 0.23) * 0.65 + OaraiValueNoise3(PositionWS * 1.1) * 0.35;
    albedo *= lerp(1.0, lerp(0.88, 1.1, macro), Variation);
    albedo = OaraiSaturation(albedo, lerp(1.0, lerp(0.92, 1.08, macro), Variation));

    float smooth = Smoothness * lerp(0.72, 1.18, detail.a);
    OaraiApplyWeather(PositionWS, n, WeatherExposure, Porosity, albedo, smooth, NormalOut);

    Albedo = saturate(albedo);
    MetallicOut = Metallic;
    SmoothnessOut = saturate(smooth);
    Occlusion = lerp(0.82, 1.0, detail.a);

    // Gentle warm rim when the player looks at something they can use.
    float3 v = OaraiViewDir(PositionWS);
    float rim = pow(1.0 - saturate(dot(NormalOut, v)), 2.0);
    float pulse = 0.75 + 0.25 * sin(OaraiTime() * 4.0);
    Emission = EmissionColor.rgb + float3(1.0, 0.78, 0.45) * (0.08 + rim * 0.35) * Highlight * pulse;
}

// ---- Wet Surface (terraces, paving, roads, pool deck) ---------------------------------------------------------------
void OaraiWetSurface_float(
    float3 PositionWS, float3 NormalWS,
    UnityTexture2D BaseMap, UnityTexture2D NormalMap,
    float4 BaseColor, float Tiling, float NormalStrength, float Smoothness, float Metallic,
    float Variation, float WeatherExposure, float Porosity, float PuddleAmount, float PuddleScale,
    out float3 Albedo, out float3 NormalOut, out float MetallicOut, out float SmoothnessOut,
    out float Occlusion, out float3 Emission)
{
    OaraiStylizedSurface_float(PositionWS, NormalWS, float4(0, 0, 0, 0), 0.0, float4(1, 1, 1, 1), 0.0, BaseMap, NormalMap, BaseColor, Tiling, NormalStrength, Smoothness,
        Metallic, Variation, WeatherExposure, Porosity, float4(0, 0, 0, 0), 0.0,
        Albedo, NormalOut, MetallicOut, SmoothnessOut, Occlusion, Emission);

    float3 n = normalize(NormalWS);
    float up = smoothstep(0.85, 0.98, n.y);
    float wet = saturate(_OaraiWeather.x) * WeatherExposure;
    float field = OaraiFbm(PositionWS.xz * max(PuddleScale, 0.01), 4);
    float puddle = smoothstep(0.62 - PuddleAmount * 0.25, 0.70 - PuddleAmount * 0.25, field + wet * 0.25) * wet * up;

    float2 ripple = OaraiRipples(PositionWS.xz, saturate(_OaraiWeather.z), OaraiTime());
    float3 puddleNormal = normalize(float3(ripple.x, 1.0, ripple.y));
    NormalOut = normalize(lerp(NormalOut, puddleNormal, puddle));
    Albedo *= lerp(1.0, 0.62, puddle);
    SmoothnessOut = lerp(SmoothnessOut, 0.97, puddle);
    Occlusion = lerp(Occlusion, 1.0, puddle);
}

// ---- Foliage ------------------------------------------------------------------------------------------------------
// Vertex: sway with the real wind (direction and strength from the weather), stronger towards the top.
void OaraiFoliageVertex_float(float3 PositionOS, float4 VertexColor, float Sway, float Stiffness, float SwayFromVertex, out float3 PositionOut)
{
    #if defined(SHADERGRAPH_PREVIEW)
        PositionOut = PositionOS;
    #else
        float3 positionWS = TransformObjectToWorld(PositionOS);
        float3 pivotWS = TransformObjectToWorld(float3(0, 0, 0));
        float height = max(0.0, positionWS.y - pivotWS.y);
        float bend = pow(saturate(height / max(Stiffness, 0.1)), 1.6);
        // Imported plants store how far each vertex may move in the vertex alpha (0 at the stem, 1 at the tip).
        bend = lerp(bend, VertexColor.a * VertexColor.a, saturate(SwayFromVertex));
        float t = _TimeParameters.x;
        float3 wind = _OaraiWind.xyz;
        float strength = length(wind) + 0.15;
        float phase = dot(pivotWS.xz, float2(0.37, 0.21));
        float gust = 0.6 + 0.4 * sin(t * 0.7 + phase) * (0.5 + _OaraiWind.w);
        float flutter = sin(t * 3.1 + dot(positionWS, float3(1.7, 2.3, 1.1))) * 0.25 * VertexColor.r;
        float3 dir = strength > 0.2 ? normalize(wind + 1e-4) : float3(0.6, 0, 0.8);
        float3 offset = dir * (Sway * strength * 0.06 * gust * bend) + float3(0, 1, 0) * flutter * Sway * 0.02 * bend;
        offset += dir * sin(t * 1.9 + phase) * Sway * 0.015 * bend;
        PositionOut = TransformWorldToObject(positionWS + offset);
    #endif
}

void OaraiFoliage_float(
    float3 PositionWS, float3 NormalWS, float4 UV,
    UnityTexture2D BaseMap, UnityTexture2D NormalMap,
    float4 BaseColor, float4 TipColor, float Tiling, float NormalStrength, float Smoothness,
    float Translucency, float Variation, float UseUV, float4 VertexColor, float UseVertexColor,
    out float3 Albedo, out float3 NormalOut, out float SmoothnessOut, out float Occlusion, out float3 Emission, out float Alpha)
{
    float3 n = normalize(NormalWS);
    float4 detail;
    if (UseUV > 0.5)
    {
        detail = SAMPLE_TEXTURE2D(BaseMap.tex, BaseMap.samplerstate, UV.xy);
        float3 tn = OaraiUnpackNormal(SAMPLE_TEXTURE2D(NormalMap.tex, NormalMap.samplerstate, UV.xy), NormalStrength);
        NormalOut = normalize(n + float3(tn.x, 0, tn.y) * 0.5);
    }
    else
    {
        OaraiBiplanar b = OaraiBiplanarSetup(PositionWS * Tiling, n, 6.0);
        detail = OaraiBiplanarSample(BaseMap, b);
        NormalOut = OaraiBiplanarNormal(NormalMap, b, n, NormalStrength);
    }
    // Lighter, warmer leaf tips on the sunny side; darker inside the crown.
    float tip = saturate(n.y * 0.5 + 0.5) * 0.7 + OaraiValueNoise3(PositionWS * 0.9) * 0.3;
    float3 tint = lerp(BaseColor.rgb, TipColor.rgb, tip);
    tint = lerp(tint, VertexColor.rgb * lerp(0.92, 1.08, tip), saturate(UseVertexColor));
    float3 albedo = tint * detail.rgb * 2.0;
    float patch = OaraiValueNoise3(PositionWS * 0.15);
    albedo *= lerp(1.0, lerp(0.82, 1.12, patch), Variation);
    float smooth = Smoothness;
    float3 nOut = NormalOut;
    OaraiApplyWeather(PositionWS, n, 1.0, 0.3, albedo, smooth, nOut);
    NormalOut = nOut;
    Albedo = saturate(albedo);
    SmoothnessOut = smooth;
    Occlusion = lerp(0.65, 1.0, tip);
    Alpha = detail.a;

    // Light through the leaves when looking towards the sun.
    float3 v = OaraiViewDir(PositionWS);
    float3 l = normalize(_OaraiSunDir.xyz + float3(0, 1e-4, 0));
    float back = pow(saturate(dot(-v, l)), 4.0) * saturate(_OaraiSunDir.w);
    Emission = Albedo * _OaraiSunColor.rgb * back * Translucency * 0.6;
}

// ---- Water (sea and pool) -------------------------------------------------------------------------------------------
void OaraiWater_float(
    float3 PositionWS, float4 ScreenPosition, float SceneEyeDepth,
    float4 ShallowColor, float4 DeepColor, float4 FoamColor,
    float DepthFade, float WaveScale, float WaveSpeed, float WaveStrength, float Smoothness, float FoamAmount,
    out float3 Albedo, out float3 NormalOut, out float SmoothnessOut, out float3 Emission, out float Alpha)
{
    float t = OaraiTime() * WaveSpeed;
    float wind = 0.4 + length(_OaraiWind.xyz) * 0.08 + _OaraiWeather.z * 0.4;
    float2 p = PositionWS.xz * WaveScale;
    // Gradient of a few travelling noise layers gives the wave normal.
    float e = 0.05;
    float h0 = OaraiFbm(p + float2(t * 0.6, t * 0.35), 4) + OaraiFbm(p * 2.3 - float2(t * 0.4, t * 0.9), 3) * 0.5;
    float hx = OaraiFbm(p + float2(e, 0) + float2(t * 0.6, t * 0.35), 4) + OaraiFbm((p + float2(e, 0)) * 2.3 - float2(t * 0.4, t * 0.9), 3) * 0.5;
    float hz = OaraiFbm(p + float2(0, e) + float2(t * 0.6, t * 0.35), 4) + OaraiFbm((p + float2(0, e)) * 2.3 - float2(t * 0.4, t * 0.9), 3) * 0.5;
    float2 grad = float2(hx - h0, hz - h0) / e;
    NormalOut = normalize(float3(-grad.x * WaveStrength * wind, 1.0, -grad.y * WaveStrength * wind));

    float depthDiff = 10.0;
    #if !defined(SHADERGRAPH_PREVIEW)
        float fragmentEye = -TransformWorldToView(PositionWS).z;
        depthDiff = max(0.0, SceneEyeDepth - fragmentEye);
    #endif
    float deep = saturate(depthDiff / max(DepthFade, 0.01));
    float3 water = lerp(ShallowColor.rgb, DeepColor.rgb, deep);
    // Overcast and rain grey the sea; night darkens it.
    water = lerp(water, water * 0.55 + _OaraiSkyHorizon.rgb * 0.25, saturate(_OaraiCloud.x * 0.6 + _OaraiWeather.z * 0.4));
    float foamEdge = 1.0 - saturate(depthDiff / max(FoamAmount, 0.01));
    float foamNoise = OaraiFbm(PositionWS.xz * 1.8 + t * 0.3, 3);
    float foam = saturate(foamEdge * 1.6 - foamNoise * 0.8) * step(0.001, FoamAmount);
    Albedo = lerp(water, FoamColor.rgb, foam);
    SmoothnessOut = lerp(Smoothness, 0.5, foam);
    Alpha = saturate(lerp(ShallowColor.a, DeepColor.a, deep) + foam);
    Emission = 0;
}

// ---- Glass (windows, glass doors, shower screens) -------------------------------------------------------------------
void OaraiGlass_float(
    float3 PositionWS, float3 NormalWS, float4 Tint, float Opacity, float Smoothness,
    float NightGlow, float4 GlowColor, float WeatherExposure,
    out float3 Albedo, out float3 NormalOut, out float SmoothnessOut, out float3 Emission, out float Alpha)
{
    float3 n = normalize(NormalWS);
    float3 v = OaraiViewDir(PositionWS);
    float fresnel = pow(1.0 - saturate(abs(dot(n, v))), 5.0);

    // Rain running down outside glass.
    float rain = saturate(_OaraiWeather.x) * WeatherExposure;
    float2 sp = float2(dot(PositionWS.xz, float2(0.7, 0.7)) * 9.0, PositionWS.y * 2.0 + OaraiTime() * 1.3);
    float streak = smoothstep(0.75, 0.95, OaraiValueNoise(float2(sp.x, sp.y * 0.15))) * rain;
    NormalOut = normalize(n + float3(streak * 0.15, 0, streak * 0.15));

    Albedo = Tint.rgb;
    SmoothnessOut = lerp(Smoothness, 0.8, streak);
    Alpha = saturate(Opacity + fresnel * 0.55 + streak * 0.1);

    // Windows glow warm at night (rooms with their lights on), varying from window to window.
    float room = OaraiHash21(floor(PositionWS.xz * 0.35) + floor(PositionWS.y / 3.0));
    float lit = step(0.35, room) * saturate(_OaraiNight.x * 1.4 - 0.2);
    // Light falls off from the ceiling fittings towards the sill, and some rooms have their curtains drawn (dimmer, warmer):
    // lit windows read as rooms, not as uniform white bands.
    float yf = frac(PositionWS.y / 3.1);
    float fall = lerp(0.45, 1.0, smoothstep(0.05, 0.85, yf));
    float curtain = lerp(1.0, 0.45, step(room, 0.6));
    Emission = GlowColor.rgb * NightGlow * lit * fall * curtain * (1.0 - fresnel) * lerp(0.6, 1.1, room);
}

// ---- Stylized Sky ---------------------------------------------------------------------------------------------------
void OaraiSky_float(float3 PositionOS, float SunSize, float CloudScale, float Exposure, out float3 Color)
{
    float3 d = normalize(PositionOS);
    float3 top = _OaraiSkyTop.rgb, horizon = _OaraiSkyHorizon.rgb, ground = _OaraiSkyGround.rgb;
    #if defined(SHADERGRAPH_PREVIEW)
        top = float3(0.25, 0.45, 0.8); horizon = float3(0.75, 0.82, 0.9); ground = float3(0.4, 0.4, 0.38);
    #endif
    float up = d.y;
    // Below the horizon the sky keeps the horizon (= fog) colour for a wide band, so the edge of the far land and sea,
    // which the fog has already turned that colour, never shows against it from a high viewpoint.
    float3 sky = up >= 0 ? lerp(horizon, top, pow(saturate(up), 0.45)) : lerp(horizon, ground, smoothstep(0.12, 0.6, -up));

    float3 sunDir = normalize(_OaraiSunDir.xyz + float3(0, 1e-5, 0));
    float sd = saturate(dot(d, sunDir));
    float daylight = saturate(_OaraiSunDir.w);
    float3 sunCol = _OaraiSunColor.rgb;
    // Warm glow around the sun, larger near the horizon (sunrise and sunset over the sea).
    float lowSun = 1.0 - saturate(sunDir.y * 3.0);
    sky += sunCol * pow(sd, 8.0) * (0.25 + lowSun * 0.6) * saturate(sunDir.y + 0.15);
    sky += sunCol * pow(sd, 64.0) * 0.6 * saturate(sunDir.y + 0.1);

    // Stars and moon at night.
    float night = saturate(_OaraiNight.x);
    // One possible star per cell of a 220³ grid, drawn as a small round point around the cell centre's direction
    // (the whole cell would give blocky shapes of random size where the sphere cuts it).
    float3 cell = floor(d * 220.0);
    float sh = OaraiHash31(cell);
    float sdist = length(d - normalize(cell + 0.5)) * 220.0;            // in cell widths
    float ssize = lerp(0.22, 0.42, frac(sh * 91.7));
    float star = step(0.9965, sh) * smoothstep(ssize, ssize * 0.3, sdist) * saturate(up * 4.0) * _OaraiNight.y;
    sky += star * float3(0.9, 0.92, 1.0) * (0.7 + 0.3 * sin(OaraiTime() * 2.0 + sh * 50.0)) * lerp(0.6, 1.4, frac(sh * 13.3));
    float3 moonDir = normalize(_OaraiMoonDir.xyz + float3(0, 1e-5, 0));
    float md = saturate(dot(d, moonDir));
    sky += float3(0.85, 0.88, 0.95) * (smoothstep(0.99955, 0.9997, md) * (0.4 + _OaraiMoonDir.w) + pow(md, 300.0) * 0.08) * night;

    // Painted clouds on a dome, drifting with the wind; their colour follows the sun.
    float cover = saturate(_OaraiCloud.x);
    if (up > 0.0)
    {
        float2 uv = d.xz / (up + 0.18) * CloudScale + _OaraiCloud.w * float2(0.012, 0.006) + OaraiTime() * float2(0.0035, 0.0018);
        float c = OaraiFbm(uv, 5);
        float shape = smoothstep(1.0 - cover * 0.75 - 0.15, 1.0 - cover * 0.45, c);
        float shade = OaraiFbm(uv * 1.7 + 3.1, 3);
        float3 lit = lerp(float3(1, 1, 1), sunCol / max(max(sunCol.r, sunCol.g), max(sunCol.b, 0.001)), 0.55) * lerp(0.35, 1.0, daylight);
        float3 dark = lerp(horizon * 0.6, float3(0.32, 0.34, 0.38), saturate(_OaraiCloud.z)) * lerp(0.25, 1.0, daylight);
        float3 cloud = lerp(dark, lit, saturate(shade * 1.2 + pow(sd, 6.0) * 0.4 - _OaraiCloud.z * 0.4));
        float fadeHorizon = saturate(up * 6.0);
        sky = lerp(sky, cloud, shape * fadeHorizon * saturate(_OaraiCloud.y + 0.2));
    }
    // Sun disc on top of the clouds when the sky is clear.
    float disc = smoothstep(1.0 - SunSize * 0.0002, 1.0 - SunSize * 0.00012, sd) * saturate(1.0 - cover * 1.2);
    sky += sunCol * disc * 6.0 * saturate(sunDir.y * 10.0 + 0.5);

    // Lightning flashes light the whole sky.
    sky += float3(0.7, 0.75, 0.9) * _OaraiNight.z * 1.5;
    Color = sky * Exposure;
}

#endif
