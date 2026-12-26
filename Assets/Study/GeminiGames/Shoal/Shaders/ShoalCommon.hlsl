#ifndef SHOAL_COMMON_INCLUDED
#define SHOAL_COMMON_INCLUDED

// =============================================================================
// Evening_Shoal (汐见湾站 · 18:15) · 公共坐标变换与海洋全局参数
// UE5 (LH, Z-up, cm) <-> Unity (LH, Y-up, m):
//   实测验证（SM_Buoys / SM_Tower）行列式为 +1 的纯左手旋转：
//     Unity.xyz = (-UE.x,  UE.z,  UE.y)
//     UE.xyz    = (-Unity.x, Unity.z, Unity.y)
// =============================================================================

float _ShoalWaveHeight;
float _ShoalSeaSpeed;
float _ShoalRippleStrength;
float _ShoalFoamAmount;
float _ShoalTime;

float3 UnityToUEMeters(float3 posWS)
{
    return float3(-posWS.x, posWS.z, posWS.y);
}

float3 UEToUnityMeters(float3 posUE)
{
    return float3(-posUE.x, posUE.z, posUE.y);
}

float3 UnityDirToUE(float3 dirWS)
{
    return float3(-dirWS.x, dirWS.z, dirWS.y);
}

// -----------------------------------------------------------------------------
// noise.ush 原样移植
// -----------------------------------------------------------------------------
float ShoalHash(float2 p)
{
    float3 a = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
    a += dot(a, a.yzx + 33.33);
    return frac((a.x + a.y) * a.z);
}

float ShoalValueNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(
        lerp(ShoalHash(i), ShoalHash(i + float2(1.0, 0.0)), f.x),
        lerp(ShoalHash(i + float2(0.0, 1.0)), ShoalHash(i + 1.0), f.x),
        f.y);
}

float ShoalFbm(float2 p)
{
    float f = 0.0;
    float w = 0.52;
    [unroll]
    for (int i = 0; i < 6; i++)
    {
        f += ShoalValueNoise(p) * w;
        p = mul(float2x2(1.72, -1.17, 1.17, 1.72), p) + 7.89;
        w *= 0.5;
    }
    return f;
}

// -----------------------------------------------------------------------------
// waves.ush 原样移植（坐标单位：米，UE XY）
// -----------------------------------------------------------------------------
void ShoalWaveComponent(float2 p, float t, float2 dir, float wavelength, float height,
                        float phase, float steepness,
                        inout float3 d, inout float2 grad, inout float curl)
{
    float k = 6.2831853 / wavelength;
    dir = normalize(dir);
    float theta = k * dot(dir, p) - sqrt(9.81 * k) * t + phase;
    float s, c;
    sincos(theta, s, c);
    d += float3(dir * (steepness * height * c), height * s);
    grad += dir * (height * k * c);
    curl += steepness * k * height * s;
}

float3 ShoalSampleSea(float2 p, float t, float strength, out float2 grad, out float curl)
{
    float3 d = 0.0;
    grad = 0.0;
    curl = 0.0;
    ShoalWaveComponent(p, t, float2(-0.38, -0.93), 16.80, 0.174, 1.75, 0.72, d, grad, curl);
    ShoalWaveComponent(p, t, float2( 0.44, -0.90), 10.20, 0.102, 4.39, 0.74, d, grad, curl);
    ShoalWaveComponent(p, t, float2(-0.79, -0.61),  6.35, 0.069, 2.73, 0.78, d, grad, curl);
    ShoalWaveComponent(p, t, float2( 0.10, -0.99),  4.41, 0.052, 0.75, 0.81, d, grad, curl);
    ShoalWaveComponent(p, t, float2(-0.51, -0.86),  2.84, 0.033, 3.72, 0.77, d, grad, curl);
    ShoalWaveComponent(p, t, float2( 0.91, -0.41),  2.01, 0.020, 5.11, 0.73, d, grad, curl);
    ShoalWaveComponent(p, t, float2(-0.18,  0.98),  3.75, 0.034, 2.47, 0.69, d, grad, curl);
    ShoalWaveComponent(p, t, float2(-0.71, -0.70),  1.32, 0.013, 0.19, 0.64, d, grad, curl);
    float shelter = lerp(0.65, 1.0, smoothstep(-34.0, -21.0, p.y));
    float gain = strength * shelter;
    grad *= gain;
    curl *= gain;
    return d * gain;
}

float ShoalHeightAt(float2 p, float t, float strength)
{
    float2 grad;
    float curl;
    return ShoalSampleSea(p, t, strength, grad, curl).z;
}

// -----------------------------------------------------------------------------
// buoyancy.ush 原样移植：返回 UE 米制位移偏移
// -----------------------------------------------------------------------------
float3 ShoalBuoyancyOffsetUE(float3 restUE, float waveTime, float amplitude, float isBuoy)
{
    bool buoy = isBuoy > 0.5;
    bool farBoat = restUE.x > 75.0;
    float2 center = buoy
        ? (farBoat ? float2(109.6, -13.6) : float2(61.57, -17.73))
        : (farBoat ? float2(115.2, -12.8) : float2(32.20, -33.48));
    float2 span = buoy ? float2(0.30, 0.30) : float2(3.42, 1.08) * (farBoat ? 1.25 : 1.0);
    float2 a = float2(span.x, 0.0);
    float2 b = float2(0.0, span.y);
    float bow = ShoalHeightAt(center + a, waveTime, amplitude);
    float stern = ShoalHeightAt(center - a, waveTime, amplitude);
    float port = ShoalHeightAt(center + b, waveTime, amplitude);
    float starboard = ShoalHeightAt(center - b, waveTime, amplitude);
    float2 tilt = 0.5 * float2(bow - stern, port - starboard) / span;
    tilt *= buoy ? 0.87 : 0.64;
    float heave = lerp((bow + stern + port + starboard) * 0.25, ShoalHeightAt(center, waveTime, amplitude), buoy ? 0.8 : 0.14);
    float3 front = normalize(float3(1.0, 0.0, tilt.x));
    float3 upright = normalize(float3(-tilt, 1.0));
    float3 side = cross(upright, front);
    float3 local = float3(restUE.xy - center, restUE.z);
    float3 moved = front * local.x + side * local.y + upright * local.z + float3(0.0, 0.0, heave);
    return moved - local;
}

// -----------------------------------------------------------------------------
// paint.py 原样移植：砖石/木纹/锈蚀/暖窗/蓝调环境光/雾
// -----------------------------------------------------------------------------
float3 ShoalPatinaPigment(float3 tintSRGB, float kind, float3 posUE)
{
    float3 p = posUE;
    float2 st = float2(p.x + p.y * 0.93, p.z + 0.31 * p.x - 0.17 * p.y);
    float a = ShoalFbm(st * 1.4) - 0.5;
    float b = ShoalValueNoise(st * 26.0) - 0.5;
    float dirt = 1.0 + a * 1.14 + b * 0.56;
    float id = kind * 255.0;
    if (abs(id - 1.0) < 0.45)
    {
        float2 u = float2((p.x + p.y) * 3.4, p.z * 8.0);
        u.x += 0.5 * floor(u.y);
        float2 v = abs(frac(u) - 0.5);
        dirt *= 0.78 + 0.37 * ShoalHash(floor(u)) + 0.23 * smoothstep(0.425, 0.5, max(v.x, v.y));
    }
    if (abs(id - 2.0) < 0.45)
        dirt += 0.51 * (ShoalFbm(float2((p.x + p.y) * 6.0, p.z * 0.6)) - 0.5);
    if (id > 2.5)
        dirt = 1.0 + a * 0.26;
    if (abs(id - 2.0) < 0.5)
        dirt *= 0.87 + 0.28 * ShoalValueNoise(st * 12.0 + ShoalValueNoise(st * 37.0));
    if (abs(id - 3.0) < 0.5)
        dirt += 0.26 * (ShoalValueNoise(float2(p.x * 0.7, p.z * 17.0)) - 0.5);

    float shade = 1.0 - 0.675 * (1.0 - smoothstep(28.0, 36.0, p.x)) * smoothstep(28.0, 35.0, -p.y);
    shade *= 1.0 - 0.47 * smoothstep(40.0, 46.0, -p.y) * (1.0 - smoothstep(38.0, 53.0, p.x));
    shade *= lerp(0.56, 1.0, smoothstep(0.1, 2.3, p.z));
    if (p.z < 5.5 && id < 2.5) shade *= 0.497;
    if (abs(id - 1.0) < 0.45) shade *= 0.8;
    return pow(max(tintSRGB, 0.0), 2.2) * max(0.18, dirt) * lerp(shade, 1.0, step(9.0, id));
}

float3 ShoalPatinaEmissive(float3 pigment, float kind, float3 posUE)
{
    float id = kind * 255.0;
    float3 p = posUE;
    float3 c = pigment * float3(0.164, 0.233, 0.357);
    float inland = 1.0 - smoothstep(30.0, 37.0, p.x);
    c += float3(0.0051, 0.0091, 0.0138) * inland;
    if (p.z < 5.4 && p.x < 38.0) c += float3(0.0014, 0.0031, 0.0045);
    if (p.x > 84.0) c += float3(0.0027, 0.004, 0.0023);
    if (id >= 2.55 && id < 3.45) c += float3(0.004, 0.0063, 0.0083);
    if (id >= 9.5) c += pigment * (id - 9.0) * 0.096;
    if (id >= 9.5 && p.y < -40.0) c *= 0.7;
    return c;
}

float ShoalDistanceFog(float3 posUE)
{
    return 1.0 - exp(-max(0.0, distance(posUE, float3(0.0, 0.0, 8.6)) - 55.0) * 0.00135);
}

#endif // SHOAL_COMMON_INCLUDED
