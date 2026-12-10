#ifndef TG_COMMON_INCLUDED
#define TG_COMMON_INCLUDED

// Shared world lighting for every TouchGrass shader. Set from TouchGrassGame.BuildSkyAndLight.
float3 _TGSunDir;      // unit vector towards the sun
float3 _TGSunCol;      // sun colour * intensity (linear)
float3 _TGSkyTop;      // zenith colour
float3 _TGSkyHor;      // horizon / haze colour
float3 _TGGroundAmb;   // bounce light from the lawn
float4 _TGFogP;        // x density, y height falloff, z base height, w max amount
float4 _TGWind;        // xy direction, z lean strength, w gust travel speed
float4 _TGPlayer;      // xyz feet position, w push radius
float4 _TGFogFar;      // x start distance, y 1 / ramp length, z max amount (0 = off): far ranges go blue
float3 _TGFogFarCol;   // the colour they fade to (the wallpaper's distant mountains)
float _TGWallpaper;
float4 _TGShade;       // centre and radii of the near cloud shadow in world XZ

float tgHash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float tgNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = tgHash(i), b = tgHash(i + float2(1, 0)), c = tgHash(i + float2(0, 1)), d = tgHash(i + float2(1, 1));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

float tgFbm(float2 p)
{
    return tgNoise(p) * 0.55 + tgNoise(p * 2.03 + 7.1) * 0.30 + tgNoise(p * 4.07 + 3.7) * 0.15;
}

// At the end of the drive the canopy reads as a meadow. Both the blades and the
// gaps between them pick up the same broad patches of sunlight.
float3 tgMeadow(float3 lit, float2 xz)
{
    if (_TGWallpaper <= 0.0) return lit;
    float2 offset = xz - _TGShade.xy;
    float patch = tgFbm(xz * float2(0.055, 0.10));
    float sun = smoothstep(_TGShade.z, _TGShade.w, length(offset) + (patch - 0.5) * 9.0);
    float slopeLight = 1.0 - 0.43 * smoothstep(25.0, 65.0, offset.x);
    float3 meadow = lerp(float3(0.047, 0.064, 0.024), float3(0.126, 0.183, 0.041), sun * slopeLight);
    meadow *= lerp(0.78, 1.16, patch);
    return lerp(lit, meadow, 0.94 * _TGWallpaper);
}

// Large soft cloud shadows drifting over the hills.
float tgCloudShadow(float2 xz)
{
    float2 p = xz * 0.011 + _Time.y * float2(0.012, 0.007);
    float n = tgFbm(p);
    return lerp(1.0, 0.5, smoothstep(0.5, 0.7, n));
}

// Sky colour in a direction (shared by the skybox and the haze).
float3 tgSky(float3 d)
{
    float y = d.y;
    float3 sky = lerp(_TGSkyHor, _TGSkyTop, pow(saturate(y), 0.5));
    sky = lerp(sky, _TGSkyHor * 1.04, exp(-max(y, 0.0) * 18.0) * 0.4);
    float mu = saturate(dot(d, _TGSunDir));
    sky += _TGSunCol * (pow(mu, 10.0) * 0.05 + pow(mu, 64.0) * 0.30);
    return sky;
}

// Height fog with sun-tinted in-scattering: distant hills fade into a bright blue haze.
float3 tgFog(float3 col, float3 wpos)
{
    float3 d = wpos - _WorldSpaceCameraPos;
    float dist = length(d);
    float3 v = d / max(dist, 1e-3);
    float k = _TGFogP.y;
    float h0 = _WorldSpaceCameraPos.y - _TGFogP.z;
    float dy = d.y;
    float t = abs(k * dy) > 1e-3 ? (1.0 - exp(-k * dy)) / (k * dy) : 1.0;
    float amount = _TGFogP.x * exp(-k * h0) * dist * t;
    float f = min(1.0 - exp(-amount), _TGFogP.w);
    float3 fc = tgSky(float3(v.x, max(v.y, 0.0) * 0.3, v.z));
    float3 c = lerp(col, fc, f);
    // aerial perspective for the far ranges only: near ground keeps its colour
    float ff = saturate((dist - _TGFogFar.x) * _TGFogFar.y);
    return lerp(c, _TGFogFarCol, ff * ff * (3.0 - 2.0 * ff) * _TGFogFar.z);
}

#endif
