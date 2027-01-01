#ifndef LAYER_LAB_BRDF
#define LAYER_LAB_BRDF

// 第 1 课。这里的 Slab 只处理不透明表面的反射。颜色均为线性 RGB。
// r 是美术使用的感知粗糙度。GGX 的 alpha = r²，公式中 alpha² = r⁴。
struct LabSlab
{
    float3 diffuse;
    float3 f0;
    float3 n;
    float  r;
    float  anisotropy;
    float  fuzz;
    float  coverage;
};

// 保留直接光与环境光两项。清漆对已知入射方向和半球积分需要不同的近似。
struct LabLight
{
    float3 direct;
    float3 indirect;
};

struct LabContext
{
    float3 N, T, B;
    float3 V, L, H;
    float3 key;
    float2 uv;
};

struct LabFields
{
    float4 pattern;      // R 图案，G 磨损，B 明暗变化，A 涂层区域
    float4 slopes;       // RG 底材斜率，BA 涂层斜率
};

float LabPow5(float x)
{
    float x2 = x * x;
    return x2 * x2 * x;
}

float3 LabFresnel(float3 f0, float cosine)
{
    return f0 + (1.0 - f0) * LabPow5(1.0 - saturate(cosine));
}

LabSlab LabSurface(LabContext c, LabFields f, float3 base, float metal, float roughness,
                   float normalScale, float variation, float anisotropy, float fuzz)
{
    LabSlab s;
    float detail = (f.pattern.b - 0.5) * variation;
    float3 color = saturate(base * (1.0 + 1.4 * detail));
    s.diffuse = color * (1.0 - metal);
    s.f0 = lerp(0.04.xxx, color, metal);
    s.r = clamp(roughness + _RoughnessShift - detail * 0.22, 0.075, 1.0);
    s.n = SafeNormalize(c.N + normalScale * (c.T * f.slopes.x + c.B * f.slopes.y));
    s.coverage = 1.0;
    s.anisotropy = anisotropy;
    s.fuzz = fuzz;
    return s;
}

// 与 MyD_GGX × MyV_SmithGGXCorrelated 对应。V 已含 1/(4 NoL NoV)。
float LabIsotropicDV(float NoH, float NoV, float NoL, float alpha)
{
    float alpha2 = alpha * alpha;
    float d = NoH * NoH * (alpha2 - 1.0) + 1.0;
    float D = alpha2 / (PI * d * d);
    float gv = NoL * sqrt(NoV * NoV * (1.0 - alpha2) + alpha2);
    float gl = NoV * sqrt(NoL * NoL * (1.0 - alpha2) + alpha2);
    return D * (0.5 / max(gv + gl, 1e-6));
}

// 把半矢量投到椭圆分布，在两个切线方向分别指定 GGX 宽度。
// anisotropy=0 时退回等向形式。方向符号决定长轴落在哪条切线上。
float LabAnisotropicDV(LabSlab s, LabContext c, float NoH, float NoV, float NoL, float alpha)
{
    float3 t = SafeNormalize(c.T - s.n * dot(s.n, c.T));
    float3 b = cross(s.n, t);
    float aspect = sqrt(1.0 - 0.88 * abs(s.anisotropy));
    float2 a = max(float2(alpha / aspect, alpha * aspect), 0.003.xx);
    if (s.anisotropy < 0.0) a = a.yx;
    float3 h = float3(dot(t, c.H) / a.x, dot(b, c.H) / a.y, NoH);
    float h2 = dot(h, h);
    float D = rcp(max(PI * a.x * a.y * h2 * h2, 1e-9));
    float3 v = float3(a.x * dot(t,c.V), a.y * dot(b,c.V), NoV);
    float3 l = float3(a.x * dot(t,c.L), a.y * dot(b,c.L), NoL);
    return D * (0.5 / max(NoL * length(v) + NoV * length(l), 1e-6));
}

// 移动端常用的 split-sum 解析拟合。返回 A、B，视角方向反射率约等于 F0*A+B。
float2 LabDFG(float NoV, float r)
{
    float4 v = r * float4(-1.0, -0.0275, -0.572, 0.022) + float4(1.0, 0.0425, 1.04, -0.04);
    float fit = min(v.x * v.x, exp2(-9.28 * NoV)) * v.x + v.y;
    return float2(-1.04, 1.04) * fit + v.zw;
}

float3 LabPrefiltered(float3 R, float roughness)
{
    // 自制研究棚的 Cubemap 在生成时按 mip/7 分配感知粗糙度。
    float2 cs = _EnvRotation.xy;
    R.xz = float2(dot(R.xz, float2(cs.x,-cs.y)),dot(R.xz,cs.yx));
    return SAMPLE_TEXTURECUBE_LOD(_Studio, sampler_Studio, R, 7.0 * roughness).rgb;
}

LabLight LabShade(LabSlab s, LabContext c)
{
    float NoV = max(saturate(dot(s.n,c.V)), 0.001);
    float NoL = saturate(dot(s.n,c.L));
    float NoH = saturate(dot(s.n,c.H));
    float alpha = s.r * s.r;
    float2 dfg = LabDFG(NoV, s.r);
    float3 compensation = 1.0 + s.f0 * (rcp(max(0.08, dfg.x + dfg.y)) - 1.0);
    float3 F = LabFresnel(s.f0, dot(c.V,c.H));
    float DV;
#if defined(LL_LOW) && !defined(LL_INSPECT)
    DV = LabIsotropicDV(NoH, NoV, NoL, alpha);
#else
    if (abs(s.anisotropy) > 0.001)
        DV = LabAnisotropicDV(s, c, NoH, NoV, NoL, alpha);
    else
        DV = LabIsotropicDV(NoH, NoV, NoL, alpha);
#endif

    LabLight light;
    float3 directSpecular = DV * F * compensation;
    float3 diffuse = s.diffuse * (1.0 - F) * INV_PI;
    light.direct = (directSpecular + diffuse) * c.key * NoL;

    // 只对直接高光做各向异性求值，预滤波环境仍是等向近似。
    float3 reflection = LabPrefiltered(reflect(-c.V, s.n), s.r);
    float3 envBRDF = saturate((s.f0 * dfg.x + dfg.y) * compensation);
    float3 irradiance = lerp(float3(.085,.063,.059),float3(.46,.54,.69),saturate(s.n.y*.5+.5));
    light.indirect = (reflection * envBRDF + irradiance * s.diffuse * (1.0 - envBRDF)) * _Environment;
#if !defined(LL_LOW) || defined(LL_INSPECT)
    // 教学用绒光近似。只作为掠射角附加项，并非经过能量归一化的纤维模型。
    float grazing = s.fuzz * pow(max(1e-5,1.0 - NoV), 3.2);
    light.indirect += grazing * sqrt(max(s.diffuse,0.0)) * irradiance * _Environment;
#endif
    light.direct *= s.coverage;
    light.indirect *= s.coverage;
    return light;
}
#endif
