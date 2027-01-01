








// MyPBR 的 UniversalForward Pass：顶点变换 + 准备 InputData + 调用 MyComputeLighting
#ifndef COOKBOOK_MYPBR_FORWARD_PASS_INCLUDED
#define COOKBOOK_MYPBR_FORWARD_PASS_INCLUDED


#include "../ShaderLibs/MyPBR_Lighting.hlsl"

struct Attributes
{
    float4 positionOS       : POSITION;
    float3 normalOS         : NORMAL;
    float4 tangentOS        : TANGENT;
    float2 texcoord         : TEXCOORD0;
    float2 staticLightmapUV : TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float4 positionCS       : SV_POSITION;
    float2 uv               : TEXCOORD0;
    float3 positionWS       : TEXCOORD1;
    half3  normalWS         : TEXCOORD2;
#if defined(_NORMALMAP)
    half4  tangentWS        : TEXCOORD3; // xyz切线, w副切线符号
#endif
#if defined(_ADDITIONAL_LIGHTS_VERTEX)
    half3  vertexLight      : TEXCOORD4;
#endif
#if USE_LIGHTMAP_UV_INTERPOLATOR
    float2 staticLightmapUV : LIGHTMAPUV; // 有光照贴图时存在
#endif
#if USE_VERTEX_SH_INTERPOLATOR
    half3  vertexSH : VERTEXSH;             // 否则是逐顶点 SH
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

// 顶点函数
Varyings MyPBRVert(Attributes input)
{
    Varyings o = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

    VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
    VertexNormalInputs   nrm = GetVertexNormalInputs(input.normalOS, input.tangentOS);

    o.positionCS = pos.positionCS;
    o.positionWS  = pos.positionWS;
    o.uv          = TRANSFORM_TEX(input.texcoord, _BaseMap);
    o.normalWS    = nrm.normalWS;

#if defined(_NORMALMAP)
    // 模型变换翻转坐标系时，用 GetOddNegativeScale 修正副切线符号
    o.tangentWS = half4(nrm.tangentWS, input.tangentOS.w * GetOddNegativeScale());
#endif

#if defined(_ADDITIONAL_LIGHTS_VERTEX)
    // 逐顶点附加光只累加漫反射所需的 color × attenuation × NoL。
    half3 vl = 0;
    uint n = GetAdditionalLightsCount();
    uint layers = GetMeshRenderingLayer();
    for (uint i = 0u; i < n; ++i)
    {
        Light l = GetAdditionalLight(i, pos.positionWS);
        if (IsMatchingLightLayer(l, layers))
            vl += l.color * l.distanceAttenuation * saturate(dot(nrm.normalWS, l.direction));
    }
    o.vertexLight = vl;
#endif

#if USE_LIGHTMAP_UV_INTERPOLATOR
    o.staticLightmapUV = LightmapAvailable() ? TransformLightmapUV(input.staticLightmapUV.xy, unity_LightmapST) : float2(0, 0);
#endif
#if USE_VERTEX_SH_INTERPOLATOR
    if (!LightmapAvailable())
        o.vertexSH = SampleProbeSHVertex(pos.positionWS, o.normalWS.xyz, GetWorldSpaceNormalizeViewDir(pos.positionWS));
    else
        o.vertexSH = half3(0, 0, 0);
#endif

    return o;
}

// 组装 InputData
// 填 URP 的 InputData：它只是“像素的几何与环境数据”的容器，
// 填好它，阴影、SSAO、Forward+ / Cluster 的分簇循环、Rendering Debugger 都能直接用
InputData MyInitInputData(Varyings i, half3 normalTS)
{
    InputData d = (InputData)0;
    d.positionWS = i.positionWS;
    d.positionCS = i.positionCS;
    #if defined(_NORMALMAP)
    float  sgn = i.tangentWS.w;
    float3 bitangent = sgn * cross(i.normalWS, i.tangentWS.xyz);
    half3x3 tbn = half3x3(i.tangentWS.xyz, bitangent, i.normalWS);
    d.tangentToWorld = tbn;
    d.normalWS = TransformTangentToWorld(normalTS, tbn);
    #else
    d.normalWS = i.normalWS;
    #endif
    #if defined(_NORMALMAP)
    d.normalWS = NormalizeNormalPerPixel(d.normalWS, true);    // 插值后长度不为 1，必须重新归一化
    #else
    d.normalWS = NormalizeNormalPerPixel(d.normalWS, false);
    #endif
    d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
    d.shadowCoord = MainLightShadowsAvailable()
        ? TransformWorldToShadowCoord(i.positionWS, false)     // 逐像素算级联索引，级联 / 屏幕空间阴影都适用
        : float4(0, 0, 0, 0);
    #if defined(_ADDITIONAL_LIGHTS_VERTEX)
    d.vertexLighting = i.vertexLight;
    #endif
    d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
    d.preExposureMultiplier = GetPreExposureMultiplier();

    // 烘焙 GI 与 ShadowMask：URP 17.7 统一走 GIParams + InitializeBakedGI
    GIParams gi = (GIParams)0;
    #if USE_LIGHTMAP_UV_INTERPOLATOR
    gi.staticLightmapUV = i.staticLightmapUV;
    #endif
    #if USE_VERTEX_SH_INTERPOLATOR
    gi.vertexSH = i.vertexSH;
    #endif
    gi.positionWS = d.positionWS;
    gi.normalWS = d.normalWS;
    gi.viewDirWS = d.viewDirectionWS;
    gi.positionSS = i.positionCS.xy;
    gi.isSurfaceTypeTransparent = false;
    InitializeBakedGI(gi, d.bakedGI, d.shadowMask);   // 本例编译了静态光照贴图与 SH 的分支

    #if defined(DEBUG_DISPLAY)
    #if USE_LIGHTMAP_UV_INTERPOLATOR
    d.staticLightmapUV = i.staticLightmapUV;
    #endif
    #if USE_VERTEX_SH_INTERPOLATOR
    d.vertexSH = i.vertexSH;
    #endif
    #endif
    return d;
}

// 片元函数
half4 MyPBRFrag(Varyings i
#if defined(_WRITE_RENDERING_LAYERS)
    , out uint outRenderingLayers : SV_Target1
#endif
    ) : SV_Target0
{
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

    MySurface s  = MySampleSurface(i.uv);
    InputData id = MyInitInputData(i, s.normalTS);
    MyMaterial m = MyInitMaterial(s.albedo, s.metallic, s.perceptualRoughness);

    #if defined(_WRITE_RENDERING_LAYERS)
    outRenderingLayers = EncodeMeshRenderingLayer();  // 调试视图提前返回时也要写入
    #endif
    #if defined(DEBUG_DISPLAY)
    // 让 Rendering Debugger 的材质视图 / 材质校验也能作用于 MyPBR：
    // 把我们的表面参数翻译成 URP 的 SurfaceData，交给它的调试函数
    SurfaceData sd = (SurfaceData)0;
    sd.albedo = s.albedo;  sd.metallic = s.metallic;  sd.specular = m.f0;
    sd.smoothness = 1.0h - s.perceptualRoughness;     sd.normalTS = s.normalTS;
    sd.emission = s.emission;  sd.occlusion = s.occlusion;  sd.alpha = s.alpha;
    id.brdfDiffuse = m.diffuseColor;  id.brdfSpecular = m.f0;
    float4 debugColor = 0;
    if (CanDebugOverrideOutputColor(id, sd, debugColor))
        return debugColor;
    #endif

    MyLightingTerms t = MyComputeLighting(s, m, id);
    float3 color = t.directDiffuse + t.directSpecular + t.indirectDiffuse + t.indirectSpecular + t.emission;
    color = ClampExposed(id.preExposureMultiplier * BlendDistanceFog(color, i.positionCS));

    return half4(color, 1.0);
}

#endif // COOKBOOK_MYPBR_FORWARD_PASS_INCLUDED
