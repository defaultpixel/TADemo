#ifndef GOSAKU_STUDIO_INCLUDED
#define GOSAKU_STUDIO_INCLUDED

// Armour、Horsehair、Maples 的顶点输入与法线工具。AutumnStudio 只复用显示约定和控制参数。
// 观察衣料建议从 UnpackRelief 开始。最后的 Reproject 是为单帧还原额外加入的曝光校准。
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

// GosakuStudio.BeginView 为服装相机设置这些值，EndView 退出预览状态。
float  _GosakuStudio;       // 专用相机内为 1，普通场景视图为 0
float4 _GosakuJitter;       // xy 是当前子像素偏移，单位为 NDC
float  _GosakuMode;         // 对应 GosakuStudio.View
float  _GosakuRegistration; // 机位、人物转角和面板滑块共同决定的校准权重
float  _GosakuRawMaples;
float4 _GosakuKey;          // xyz 为世界空间中指向主光的方向
float4 _GosakuKeyColour;
float4 _GosakuControl;      // x 为 exp2(曝光补偿 EV)

TEXTURE2D(_Response);
SAMPLER(sampler_Response);
TEXTURE2D(_BaseMap);
SAMPLER(sampler_BaseMap);

// 各层纹理共用底图的采样器，减少采样器槽占用。采样坐标仍可独立缩放和旋转。
#define READ(map, uv) SAMPLE_TEXTURE2D(map, sampler_BaseMap, uv)

struct VertexIn
{
    float3 positionOS : POSITION;
    half3 normalOS    : NORMAL;
    half4 tangentOS   : TANGENT;
    float2 uv         : TEXCOORD0;
    float4 capture    : TEXCOORD1; // xyz 保存原始裁剪坐标 X、Y、W，除以 W 后才是 NDC
    half4 occlusion   : COLOR;     // 预计算可见度。RGBA 依次为环境、近场、天空方向、参考主光方向
};

struct PixelIn
{
    float4 positionCS : SV_POSITION;
    float2 uv         : TEXCOORD0;
    float4 capture    : TEXCOORD1;
    float3 positionWS : TEXCOORD2;
    half3 normalWS    : TEXCOORD3;
    half4 tangentWS   : TEXCOORD4;
    half4 occlusion   : COLOR0;
};

PixelIn Vertex(VertexIn input)
{
    PixelIn output;
    output.positionWS = TransformObjectToWorld(input.positionOS);
    output.positionCS = TransformWorldToHClip(output.positionWS);

    // 裁剪坐标乘 w，透视除法后远处与近处就能偏移相同的屏幕距离。
    output.positionCS.xy += _GosakuJitter.xy * output.positionCS.w;
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
    output.tangentWS = half4(
        TransformObjectToWorldDir(input.tangentOS.xyz),
        input.tangentOS.w * GetOddNegativeScale());
    output.uv = input.uv;
    output.capture = input.capture;
    output.occlusion = input.occlusion;
    return output;
}

// 专用相机先保留显示编码值，与预乘 UI 一起合成。普通 Scene 视图直接输出线性颜色。
float3 Display(float3 encoded)
{
    return _GosakuStudio > 0.5 ? encoded : SRGBToLinear(saturate(encoded));
}

float3 LightDirection()
{
    return _GosakuStudio > 0.5 ? _GosakuKey.xyz : normalize(float3(-0.72, 0.5, -0.46));
}

float3 LampColour()
{
    return _GosakuStudio > 0.5 ? _GosakuKeyColour.rgb : 1.0;
}

// 这批贴图的 RG 采用特殊编码。BC5 只描述存储格式，解码公式取决于写入时的约定。
// 先用 x * abs(x) 还原带符号平方，再以和、差还原两轴，最后用 L1 约束恢复 Z。
// 返回未归一化的切线向量。主法线稍后归一化，织纹则直接用 XY / Z 计算斜率。
float3 UnpackRelief(float2 encodedRG, float strength)
{
    float2 signedRoot = encodedRG * 2 - 1;
    signedRoot *= abs(signedRoot);
    float2 xy = float2(signedRoot.x + signedRoot.y, signedRoot.x - signedRoot.y) * 0.5;
    return float3(strength * xy, max(0.001, 1 - abs(xy.x) - abs(xy.y)));
}

// 插值后的切线不一定垂直于法线，先做正交化。背面只翻转法线轴的分量。
float3 FrameNormal(PixelIn input, float3 normalTS, float faceSign)
{
    float3 normalWS = normalize(input.normalWS);
    float3 tangentWS = normalize(input.tangentWS.xyz - normalWS * dot(normalWS, input.tangentWS.xyz));
    float3 bitangentWS = cross(normalWS, tangentWS) * input.tangentWS.w;
    return normalize(tangentWS * normalTS.x + bitangentWS * normalTS.y + faceSign * normalWS * normalTS.z);
}

// NDC 映射到原帧 3840×2160 的左上角坐标系，中心偏移补偿了原采样点的 7/8 像素偏差。
float2 OriginalPixel(float4 capture)
{
    return capture.xy / capture.z * float2(1920, -1080) + float2(1920.875, 1079.125);
}

// _Response 只保存原机位下的 RGB 对数增益和参考深度。重投影使用网格携带的坐标。
// 若从背后看，或这里原本被另一片衣料遮挡，参考亮度不应继续影响实时光照。
float3 Reproject(float3 encodedColor, float4 capture, float amount)
{
    const float2 cropOrigin = float2(1264, 368);
    const float2 cropSize = float2(896, 1632);
    float2 uv = (OriginalPixel(capture) - cropOrigin) / cropSize;
    float2 pixel = uv * cropSize;

    // 每个屏幕像素跨过多少参考纹素。特写放大后偏向双线性，原尺寸附近偏向逐点读取。
    float footprint = max(length(ddx(pixel)), length(ddy(pixel)));
    float nearestWeight = smoothstep(0.67, 0.985, footprint);
    float4 filtered = SAMPLE_TEXTURE2D_LOD(_Response, sampler_Response, uv, 0);
    int2 texel = clamp(int2(floor(pixel)), int2(0, 0), int2(895, 1631));
    float4 nearest = LOAD_TEXTURE2D(_Response, texel);
    float4 correction = lerp(filtered, nearest, nearestWeight);

    float depthWeight = 1 - smoothstep(0.008, 0.035, abs(correction.w - capture.z));
    float influence = lerp(0.42, 1, smoothstep(0.18, 0.91, footprint))
                    * depthWeight * saturate(amount * _GosakuRegistration);
    influence *= all(uv >= 0) && all(uv <= 1) ? 1 : 0;

    // 增益为零档时 exp2(0) = 1。0.025 是生成增益图时为暗部加入的相同偏置。
    return max(0, (encodedColor + 0.025) * exp2(correction.rgb * influence) - 0.025);
}

// 输出语义和 GosakuStudio.View 一一对应。表面参数三通道的具体含义由调用者决定。
float4 FinishSurface(PixelIn input, float3 litSRGB, float3 albedoSRGB, float3 normalWS,
                     float3 surfaceChannels, float transfer, float partID)
{
    if (_GosakuStudio < 0.5)
        return float4(SRGBToLinear(saturate(litSRGB)), 1);

    if (_GosakuMode < 0.5) return float4(saturate(Reproject(litSRGB, input.capture, transfer)), 1);
    if (_GosakuMode < 1.5) return float4(saturate(litSRGB), 1);       // 实时光照，跳过原机位曝光校准
    if (_GosakuMode < 2.5) return float4(saturate(albedoSRGB), 1);
    if (_GosakuMode < 3.5) return float4(normalWS * 0.5 + 0.5, 1);     // [-1, 1] 映射到可显示的 [0, 1]
    if (_GosakuMode < 4.5) return float4(saturate(surfaceChannels), 1);
    if (_GosakuMode < 5.5) return float4(input.occlusion.rrr, 1);      // 仅显示顶点色 R
    if (_GosakuMode < 6.5) return float4(input.capture.z, partID, 0, 1); // 内部校准用的深度与部件编号
    if (_GosakuMode < 7.5) return float4(frac(input.uv), 0, 1);
    return float4(0.1, 0.12, 0.15, 1); // 织物分区由 Armour 单独输出，其他材质用深灰
}

#endif
