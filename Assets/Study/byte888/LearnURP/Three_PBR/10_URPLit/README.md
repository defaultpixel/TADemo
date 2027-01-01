# 第 10 章 · 可修改的 URP Lit

Unity 6000.7.1f1（6.7 LTS） · URP 17.7.0 · [打开 Lit.shader](Lit.shader) · [打开配套教程](../../../../../../Docs/urp-c10-unity6.7.html)

**在材质面板里选 `Study/URP/Lit`，就能用这里的代码。** 保留一个使用 `Universal Render Pipeline/Lit` 的材质当对照。改这个文件夹里的 HLSL，所有用学习版的材质都会跟着变，官方 Lit 不受影响。

## 先用一个球验证

1. 准备一个球和一盏方向光。新建官方 Lit 材质，把 Base Map 设成浅灰色，Metallic 设成 0，Smoothness 设成 0.65，保持 Specular Highlights 开启。转动灯光，找到球面上那块亮斑。
2. 在 Project 窗口选中该材质，按 **Ctrl+D** 复制，给副本选择 `Study/URP/Lit`。在同一个球上来回换这两个材质，先确认画面一致。用同一个球可以排除观察角度和反射探针位置的影响。
3. 打开 [BRDF.hlsl](ShaderLibrary/BRDF.hlsl)，搜 `DirectBRDFSpecular`。在函数末尾把 `return specularTerm;` 改成 `return 0.0h;`（初始第 241 行）。保存，切回 Unity 等待编译。
4. 换成学习版，灯光产生的亮斑会消失，受光面的底色还在。换回官方版，亮斑还在。**环境反射也可能形成亮斑**，可以在两份材质上同时关闭 Environment Reflections 再看。做完撤销刚才那一行，保存。

> **改了没变化？** 在 Frame Debugger 里找到球的绘制事件，核对 Shader 名和 Pass。这个实验适合在 Forward 或 Forward+ 下看 `ForwardLit`。如果不透明球走的是 `GBuffer`，它先把材质信息写入缓冲，后面的直接光由 URP 的延迟光照 Shader 计算。此时可以先在 [LitInput.hlsl](Shaders/LitInput.hlsl) 的 `InitializeStandardLitSurfaceData` 末尾临时写一行 `outSurfaceData.albedo = half3(1, 0, 0);`，验证本地代码生效后再撤销。

## 顺着一个像素读

先看 [Lit.shader](Lit.shader) 里的 `ForwardLit`，找到 `#pragma fragment LitPassFragment`。跳到 [LitForwardPass.hlsl](Shaders/LitForwardPass.hlsl) 的 `LitPassFragment`，从这里跟着函数调用读。下图省略了条件分支和部分参数。

```text
LitPassFragment
├─ InitializeStandardLitSurfaceData    贴图和滑块决定表面是什么材质 → SurfaceData
├─ InitializeInputData                 像素在哪，朝哪看，法线朝哪 → InputData
├─ InitializeBakedGIData               填入烘焙光照、探针等数据
├─ UniversalFragmentPBR                汇总这个像素的光照
│  ├─ InitializeBRDFData               算出漫反射色、镜面反射色和粗糙度
│  ├─ GlobalIllumination               处理间接漫反射和环境反射
│  ├─ LightingPhysicallyBased          逐个计算主光和逐像素附加光的贡献
│  │  └─ DirectBRDFSpecular            计算上面实验里关掉的高光强度
│  └─ CalculateFinalColor              汇总各项和自发光
└─ 曝光、雾与透明度处理                 写出颜色
```

**怎么辨认这三个结构体？** [SurfaceData](ShaderLibrary/SurfaceData.hlsl) 里的 `normalTS` 是切线空间法线。[InputData](ShaderLibrary/Input.hlsl) 里的 `normalWS` 已经转到了世界空间。[BRDFData](ShaderLibrary/BRDFData.hlsl) 里的 `specular` 是镜面反射颜色，它会乘上刚才改掉的高光强度。把这三个值分清，读光照函数会容易很多。

## 配合教程查源码

左栏跳到[本项目的第 10 章](../../../../../../Docs/urp-c10-unity6.7.html)，右栏打开本地副本。行号对应刚复制时的版本，改过以后用函数名搜索更可靠。

| 教程 | 想看什么 | 从哪里读 |
| --- | --- | --- |
| [10.1](../../../../../../Docs/urp-c10-unity6.7.html#s1) | 从材质找到入口 | [Lit.shader](Lit.shader) → [LitForwardPass.hlsl](Shaders/LitForwardPass.hlsl) |
| [10.2](../../../../../../Docs/urp-c10-unity6.7.html#s2) | 面板、渲染状态和关键字 | [Lit.shader](Lit.shader) 的 `Properties` 和第 101 行 `ForwardLit` |
| [10.3](../../../../../../Docs/urp-c10-unity6.7.html#s3) | 贴图通道和滑块 | [LitInput.hlsl](Shaders/LitInput.hlsl) 第 173 行 → [MetallicSpecGloss.hlsl](Shaders/Utils/MetallicSpecGloss.hlsl) |
| [10.4](../../../../../../Docs/urp-c10-unity6.7.html#s4) | 顶点给片元传了什么 | [LitForwardPass.hlsl](Shaders/LitForwardPass.hlsl) 第 179 行 `LitPassVertex`、第 262 行 `LitPassFragment` |
| [10.5](../../../../../../Docs/urp-c10-unity6.7.html#s5) | 光照计算的顺序 | [Lighting.hlsl](ShaderLibrary/Lighting.hlsl) 第 249 行 `UniversalFragmentPBR` |
| [10.6](../../../../../../Docs/urp-c10-unity6.7.html#s6) | 金属度、光滑度如何换算 | [BRDF.hlsl](ShaderLibrary/BRDF.hlsl) 第 63 行 `InitializeBRDFData`，再看第 37 行 |
| [10.7](../../../../../../Docs/urp-c10-unity6.7.html#s7) | 直射高光的近似公式 | [BRDF.hlsl](ShaderLibrary/BRDF.hlsl) 第 170 行 `DirectBRDFSpecular` |
| [10.8](../../../../../../Docs/urp-c10-unity6.7.html#s8) | 如何结合灯光、衰减、阴影和 N·L | [Lighting.hlsl](ShaderLibrary/Lighting.hlsl) 第 55 行 `LightingPhysicallyBased`，取灯看 [RealtimeLights.hlsl](ShaderLibrary/RealtimeLights.hlsl) |
| [10.9](../../../../../../Docs/urp-c10-unity6.7.html#s9) | 探针、光照贴图和环境反射 | [GlobalIllumination.hlsl](ShaderLibrary/GlobalIllumination.hlsl) 第 650 行，反射采样看第 543 行 |
| [10.10](../../../../../../Docs/urp-c10-unity6.7.html#s10) | 金属度怎样影响漫反射 | [BRDF.hlsl](ShaderLibrary/BRDF.hlsl) 第 20 行 `OneMinusReflectivityMetallic` |
| [10.11](../../../../../../Docs/urp-c10-unity6.7.html#s11) | 对照 Simple Lit | [Lighting.hlsl](ShaderLibrary/Lighting.hlsl) 第 347 行 `UniversalFragmentBlinnPhong`，标准 Lit 默认走另一条路径 |
| [10.12](../../../../../../Docs/urp-c10-unity6.7.html#s12) | 阴影、深度等 Pass | 看下表，先从 [ShadowCasterPass.hlsl](Shaders/ShadowCasterPass.hlsl) 开始 |
| [10.13](../../../../../../Docs/urp-c10-unity6.7.html#s13) | 手机上的灯光、阴影和精度 | [RealtimeLights.hlsl](ShaderLibrary/RealtimeLights.hlsl)、[Shadows.hlsl](ShaderLibrary/Shadows.hlsl)、[BRDF.hlsl](ShaderLibrary/BRDF.hlsl) |
| [10.14](../../../../../../Docs/urp-c10-unity6.7.html#s14) | 标准 Lit 和清漆的关系 | [ClearCoat.hlsl](Shaders/Utils/ClearCoat.hlsl) 与 [BRDF.hlsl](ShaderLibrary/BRDF.hlsl) 有共享代码。标准 Lit 没有启用 Complex Lit 的清漆变体 |

教程案例可直接跳转到 [最小 Lit](../../../../../../Docs/urp-c10-unity6.7.html#case101)、[对比 GGX](../../../../../../Docs/urp-c10-unity6.7.html#case102)、[白炉测试](../../../../../../Docs/urp-c10-unity6.7.html#case103)、[拆分光照](../../../../../../Docs/urp-c10-unity6.7.html#case104)、[Simple Lit 对比](../../../../../../Docs/urp-c10-unity6.7.html#case105) 和 [材质矩阵](../../../../../../Docs/urp-c10-unity6.7.html#case106)。

## 9 个 Pass 分别什么时候用

| [Lit.shader](Lit.shader) 中的 Pass | 用途 | 主要实现 |
| --- | --- | --- |
| ForwardLit · 101 | 前向路径下计算表面颜色 | [LitForwardPass](Shaders/LitForwardPass.hlsl) |
| ShadowCaster · 202 | 从灯光方向写入阴影贴图 | [ShadowCasterPass](Shaders/ShadowCasterPass.hlsl) |
| GBuffer · 254 | 延迟路径下写入材质、法线等数据 | [LitGBufferPass](Shaders/LitGBufferPass.hlsl) |
| DepthOnly · 344 | 写深度 | [DepthOnlyPass](Shaders/DepthOnlyPass.hlsl) |
| DepthNormals · 389 | 写深度和法线 | [LitDepthNormalsPass](Shaders/LitDepthNormalsPass.hlsl) |
| Meta · 443 | 给烘焙器提供反照率和自发光 | [LitMetaPass](Shaders/LitMetaPass.hlsl) |
| Universal2D · 485 | 2D 渲染器使用的绘制路径 | [Universal2D](Shaders/Utils/Universal2D.hlsl) |
| MotionVectors · 521 | 写物体运动矢量 | [ObjectMotionVectors](Shaders/Utils/ObjectMotionVectors.hlsl) |
| XRMotionVectors · 537 | XR 的运动矢量路径 | [ObjectMotionVectors](Shaders/Utils/ObjectMotionVectors.hlsl) |

改颜色或高光，先看前向光照就够了。改顶点位置或透明裁剪时，也要检查阴影、深度、法线和运动矢量，否则可能出现物体动了，影子留在原地的情况。

## 同名函数会打架吗？

**可以保留原函数名。** Unity 分开编译官方 Shader 和学习版。这里的 `LightingPhysicallyBased` 与包里的同名函数分属各自的编译单元。两个 Shader 的菜单名不同，材质也能明确选中其中一个。

在同一个 Pass 内，有些头文件会通过多条路径被引用。原有的 `#ifndef` / `#define` 和 `#pragma once` 都保留了。例如 [BRDF.hlsl](ShaderLibrary/BRDF.hlsl) 用 `UNIVERSAL_BRDF_INCLUDED` 防止内容被重复展开。

- **只引用一套。** 在副本里沿用相对路径。比如从 [Lighting.hlsl](ShaderLibrary/Lighting.hlsl) 引入同目录的 `BRDF.hlsl`，直接写 `#include "BRDF.hlsl"`。如果同时引入包里的同名文件，相同的保护宏可能让后引入的那份被跳过。即使没有报错，也可能改了没效果。
- **别批量改保护宏。** 如果让同一组定义在同一编译单元里展开两次，反而容易出现 `redefinition`。想对比两种算法，可以只给自己新写的函数起个新名字，在原调用处切换。
- **需要查看官方原文时**，从 Project 窗口的 Packages 找 `com.unity.render-pipelines.universal/Shaders/Lit.shader`。在 Rider 跳到定义后，看一下路径是否位于 `10_URPLit`，避免改到包缓存。

## 复制了哪些文件

这是一份固定在 **17.7.0** 的源码副本。只调整了入口的 Shader 菜单名和文件间的引用路径。保留了原注释、属性、函数签名、关键字、编译指令和 Pass。如果以后移动整个文件夹，请一起保留子目录结构，并更新本文指向项目 `Docs` 目录的相对链接。

| 本地路径 | 对应的原始位置 | 源文件数 |
| --- | --- | ---: |
| [Lit.shader](Lit.shader)、[Shaders](Shaders)、[ShaderLibrary](ShaderLibrary) | `com.unity.render-pipelines.universal`，其中 `Shaders/Lit.shader` 提到本目录根部 | 87 |
| [Core](Core) | `com.unity.render-pipelines.core` | 47 |
| [UniversalConfig](UniversalConfig) | `com.unity.render-pipelines.universal-config` | 1 |
| [VFX](VFX) | `com.unity.visualeffectgraph` 的条件引用，取自同版编辑器内置包 | 1 |

共 **1 个 Shader 和 135 个 HLSL**，源码约 1.11 MiB。顺着 `#include` 和 `#include_with_pragmas` 递归检查了包括条件分支在内的 351 处本地引用。其中 349 处由包路径改为相对路径，另外 2 处原本就是相对路径。Unity 对不同关键字和平台只会启用其中一部分。

### 仍然由 Unity 提供的部分

- 继续使用项目的 URP 渲染管线、引擎内置变量、官方 Lit 材质面板 `UnityEditor.Rendering.Universal.ShaderGUI.LitShader` 和错误回退 `Hidden/Universal Render Pipeline/FallbackError`。教程里的 Simple Lit、Complex Lit、Shader Graph 和延迟光照各有自己的入口，这里只复制标准 Lit 的源码依赖。
- [Common.hlsl](Core/ShaderLibrary/Common.hlsl) 保留 GameCore、PS4 和 PS5 的 3 处平台引用，[FoveatedRendering.hlsl](Core/ShaderLibrary/FoveatedRendering.hlsl) 保留 PS5 的 1 处引用。这 4 个 `UnityPlatforms/…` 文件随对应平台模块提供，本机未安装。Windows 和 Android 不走这些分支。
- Unity 为副本生成独立的 `.meta`。**不要用官方包里的 `.meta` 覆盖它们**，否则会把资源标识也复制过来。后续升级 URP 时，这份代码不会自动跟着升级。建议先把现在的副本和 `.meta` 一起纳入版本管理，方便逐个文件还原实验改动。
- 原包的许可和第三方声明放在 [Notices](Notices) 目录，包含 [URP](Notices/URP-LICENSE.md)、[Core](Notices/Core-LICENSE.md)、[Universal Config](Notices/UniversalConfig-LICENSE.md) 和 [VFX](Notices/VFX-LICENSE.md) 的许可。分发前请查看相关条款。

### 初始版本的验证记录

在独立工程中用 Unity 6000.7.1f1 对照了官方版和本副本。两边的 53 个属性、9 个 Pass 和材质面板一致，都通过了 SRP Batcher 兼容性检查。

- **画面对比**　分别用 D3D11 的 Forward 和 D3D12 的 Forward+ 渲染同一个球。Metallic 取 0 和 1，Smoothness 为 0.65。在每组 256 × 256 的浮点图像中，官方版与本副本的最大逐通道差值均为 0。
- **修改实验**　另建一份测试副本，将 `DirectBRDFSpecular` 的返回值改成 0，两种材质的画面都变了。随后只改该副本的 `BRDF.hlsl`，分别恢复和再次关掉高光。每次刷新资源后，测试副本都呈现了预期的变化，官方版和原学习版的画面保持不变。

按顶点和片元阶段分别抽查默认 Pass 及部分前向关键字组合。Windows D3D 通过 28 组，Android Vulkan 通过 28 组，Android OpenGL ES 3 通过 26 组。原版 GBuffer 显式排除了 OpenGL ES 3。检查范围限于这些组合，手机端做了交叉编译，未在真机上测画面或性能。

## 附录 · 按文件追踪引用

平时只看前面的章节表即可。遇到某个函数不知道从哪里进来时，展开下方目录或直接搜索文件名。最后一列列出这个文件直接引入的本地文件，重复的引用只列一次。带 **⁺** 表示用过 `#include_with_pragmas`，该文件中的 Unity 编译指令也会被引入。表中包含条件分支。

<details>
<summary>入口与材质各个 Pass（10 个文件，10.1 – 10.4、10.12）</summary>

| 文件 | 做什么 | 直接引用 |
| --- | --- | --- |
| [Lit.shader](Lit.shader) | 定义材质面板属性、9 个 Pass、渲染状态和关键字。 | [FoveatedRenderingKeywords](Core/ShaderLibrary/FoveatedRenderingKeywords.hlsl)**⁺**、[RenderingLayers](ShaderLibrary/RenderingLayers.hlsl)**⁺**、[Fog](ShaderLibrary/Fog.hlsl)**⁺**、[ProbeVolumeVariants](ShaderLibrary/ProbeVolumeVariants.hlsl)**⁺**、[DOTS](ShaderLibrary/DOTS.hlsl)**⁺**、[LitInput](Shaders/LitInput.hlsl)、[LitForwardPass](Shaders/LitForwardPass.hlsl)、[ShadowCasterPass](Shaders/ShadowCasterPass.hlsl)、[LitGBufferPass](Shaders/LitGBufferPass.hlsl)、[GBufferOutputFormat](ShaderLibrary/GBufferOutputFormat.hlsl)**⁺**、[DepthOnlyPass](Shaders/DepthOnlyPass.hlsl)、[LitDepthNormalsPass](Shaders/LitDepthNormalsPass.hlsl)、[LitMetaPass](Shaders/LitMetaPass.hlsl)、[Universal2D](Shaders/Utils/Universal2D.hlsl)、[ObjectMotionVectors](Shaders/Utils/ObjectMotionVectors.hlsl)**⁺** |
| [DepthOnlyPass.hlsl](Shaders/DepthOnlyPass.hlsl) | 计算深度预通道所需的顶点位置和裁剪。 | [Core](ShaderLibrary/Core.hlsl)、[LODCrossFade](ShaderLibrary/LODCrossFade.hlsl)、[MetallicSpecGloss](Shaders/Utils/MetallicSpecGloss.hlsl)、[SpecGloss](Shaders/Utils/SpecGloss.hlsl) |
| [LitDepthNormalsPass.hlsl](Shaders/LitDepthNormalsPass.hlsl) | 为相机的深度和法线纹理输出几何信息。 | [NormalMap](Shaders/Utils/NormalMap.hlsl)、[DetailMap](Shaders/Utils/DetailMap.hlsl)、[ParallaxMap](Shaders/Utils/ParallaxMap.hlsl)、[LitFeatures](Shaders/LitFeatures.hlsl)、[Lighting](ShaderLibrary/Lighting.hlsl)、[LODCrossFade](ShaderLibrary/LODCrossFade.hlsl)、[PackNormalsTexture](ShaderLibrary/PackNormalsTexture.hlsl) |
| [LitFeatures.hlsl](Shaders/LitFeatures.hlsl) | 汇集材质功能开关，供 Lit 系列的 Pass 查询。 | [Emission](Shaders/Utils/Emission.hlsl)、[AlphaBlend](Shaders/Utils/AlphaBlend.hlsl)、[MetallicSpecGloss](Shaders/Utils/MetallicSpecGloss.hlsl)、[SpecularHighlights](Shaders/Utils/SpecularHighlights.hlsl)、[EnvironmentReflections](Shaders/Utils/EnvironmentReflections.hlsl)、[OcclusionMap](Shaders/Utils/OcclusionMap.hlsl)、[ClearCoat](Shaders/Utils/ClearCoat.hlsl)、[SpecGloss](Shaders/Utils/SpecGloss.hlsl)、[ReceiveShadows](Shaders/Utils/ReceiveShadows.hlsl) |
| [LitForwardPass.hlsl](Shaders/LitForwardPass.hlsl) | 前向渲染的顶点和片元入口，在这里跟进光照计算。 | [LitInput](Shaders/LitInput.hlsl)、[LitFeatures](Shaders/LitFeatures.hlsl)、[Lighting](ShaderLibrary/Lighting.hlsl)、[DistanceFog](ShaderLibrary/DistanceFog.hlsl)、[LODCrossFade](ShaderLibrary/LODCrossFade.hlsl) |
| [LitGBufferPass.hlsl](Shaders/LitGBufferPass.hlsl) | 延迟渲染的顶点和片元入口，打包材质数据。 | [NormalMap](Shaders/Utils/NormalMap.hlsl)、[DetailMap](Shaders/Utils/DetailMap.hlsl)、[ParallaxMap](Shaders/Utils/ParallaxMap.hlsl)、[LitFeatures](Shaders/LitFeatures.hlsl)、[Lighting](ShaderLibrary/Lighting.hlsl)、[GBufferOutput](ShaderLibrary/GBufferOutput.hlsl)、[LODCrossFade](ShaderLibrary/LODCrossFade.hlsl) |
| [LitInput.deprecated.hlsl](Shaders/LitInput.deprecated.hlsl) | 保留旧版 Lit 输入函数，供老接口调用。 | [SurfaceInputFunctions.deprecated](ShaderLibrary/SurfaceInputFunctions.deprecated.hlsl) |
| [LitInput.hlsl](Shaders/LitInput.hlsl) | 声明材质常量与纹理，把采样结果填到 SurfaceData。 | [Core](ShaderLibrary/Core.hlsl)、[CommonMaterial](Core/ShaderLibrary/CommonMaterial.hlsl)、[SurfaceData](ShaderLibrary/SurfaceData.hlsl)、[DebugMipmapStreamingMacros](Core/ShaderLibrary/DebugMipmapStreamingMacros.hlsl)、[NormalMap](Shaders/Utils/NormalMap.hlsl)、[DetailMap](Shaders/Utils/DetailMap.hlsl)、[ParallaxMap](Shaders/Utils/ParallaxMap.hlsl)、[MetallicSpecGloss](Shaders/Utils/MetallicSpecGloss.hlsl)、[AlphaBlend](Shaders/Utils/AlphaBlend.hlsl)、[OcclusionMap](Shaders/Utils/OcclusionMap.hlsl)、[ClearCoat](Shaders/Utils/ClearCoat.hlsl)、[Emission](Shaders/Utils/Emission.hlsl)、[ParallaxMapping](Core/ShaderLibrary/ParallaxMapping.hlsl)、[DBuffer](ShaderLibrary/DBuffer.hlsl)、[SurfaceType](Shaders/Utils/SurfaceType.hlsl)、[Macros](Core/ShaderLibrary/Macros.hlsl)、[LitInput.deprecated](Shaders/LitInput.deprecated.hlsl) |
| [LitMetaPass.hlsl](Shaders/LitMetaPass.hlsl) | 给烘焙器输出 Lit 的反照率和自发光。 | [LitFeatures](Shaders/LitFeatures.hlsl)、[UniversalMetaPass](ShaderLibrary/UniversalMetaPass.hlsl) |
| [ShadowCasterPass.hlsl](Shaders/ShadowCasterPass.hlsl) | 将顶点变换到灯光视角，处理偏移和透明裁剪。 | [Core](ShaderLibrary/Core.hlsl)、[Shadows](ShaderLibrary/Shadows.hlsl)、[LODCrossFade](ShaderLibrary/LODCrossFade.hlsl)、[MetallicSpecGloss](Shaders/Utils/MetallicSpecGloss.hlsl)、[SpecGloss](Shaders/Utils/SpecGloss.hlsl) |

</details>

<details>
<summary>材质选项与采样工具（15 个文件，10.3、10.12、10.14）</summary>

| 文件 | 做什么 | 直接引用 |
| --- | --- | --- |
| [AlphaBlend.hlsl](Shaders/Utils/AlphaBlend.hlsl) | 判断是否启用了预乘透明或颜色调制。 | [Macros](Core/ShaderLibrary/Macros.hlsl) |
| [ClearCoat.hlsl](Shaders/Utils/ClearCoat.hlsl) | 读取清漆开关、遮罩和光滑度，供支持清漆的路径调用。 | [Macros](Core/ShaderLibrary/Macros.hlsl) |
| [DetailMap.hlsl](Shaders/Utils/DetailMap.hlsl) | 把细节颜色与细节法线叠加到主贴图上。 | [Macros](Core/ShaderLibrary/Macros.hlsl)、[Packing](Core/ShaderLibrary/Packing.hlsl)、[CommonMaterial](Core/ShaderLibrary/CommonMaterial.hlsl) |
| [Emission.hlsl](Shaders/Utils/Emission.hlsl) | 结合自发光贴图、颜色和功能开关。 | [Macros](Core/ShaderLibrary/Macros.hlsl) |
| [EnvironmentReflections.hlsl](Shaders/Utils/EnvironmentReflections.hlsl) | 判断材质是否允许环境反射。 | [Macros](Core/ShaderLibrary/Macros.hlsl) |
| [MetallicSpecGloss.hlsl](Shaders/Utils/MetallicSpecGloss.hlsl) | 在金属度与镜面反射工作流间选择，读取光滑度对应的通道。 | [Macros](Core/ShaderLibrary/Macros.hlsl) |
| [NormalMap.hlsl](Shaders/Utils/NormalMap.hlsl) | 采样并解码切线空间法线，应用强度。 | [Macros](Core/ShaderLibrary/Macros.hlsl)、[Packing](Core/ShaderLibrary/Packing.hlsl) |
| [ObjectMotionVectors.hlsl](Shaders/Utils/ObjectMotionVectors.hlsl) | 比较前后两帧的裁剪空间位置，输出运动矢量。 | [DOTS](ShaderLibrary/DOTS.hlsl)**⁺**、[FoveatedRenderingKeywords](Core/ShaderLibrary/FoveatedRenderingKeywords.hlsl)**⁺**、[Core](ShaderLibrary/Core.hlsl)、[UnityInput](ShaderLibrary/UnityInput.hlsl)、[LODCrossFade](ShaderLibrary/LODCrossFade.hlsl)、[MotionVectorsCommon](ShaderLibrary/MotionVectorsCommon.hlsl)、[MetallicSpecGloss](Shaders/Utils/MetallicSpecGloss.hlsl)、[SpecGloss](Shaders/Utils/SpecGloss.hlsl) |
| [OcclusionMap.hlsl](Shaders/Utils/OcclusionMap.hlsl) | 采样遮蔽贴图并根据强度调整结果。 | [Macros](Core/ShaderLibrary/Macros.hlsl)、[CommonMaterial](Core/ShaderLibrary/CommonMaterial.hlsl) |
| [ParallaxMap.hlsl](Shaders/Utils/ParallaxMap.hlsl) | 依据高度图和切线空间视线偏移 UV。 | [Macros](Core/ShaderLibrary/Macros.hlsl)、[ParallaxMapping](Core/ShaderLibrary/ParallaxMapping.hlsl) |
| [ReceiveShadows.hlsl](Shaders/Utils/ReceiveShadows.hlsl) | 判断材质是否接收阴影。 | [Macros](Core/ShaderLibrary/Macros.hlsl) |
| [SpecGloss.hlsl](Shaders/Utils/SpecGloss.hlsl) | 查询镜面贴图、镜面颜色和光滑度来源的开关。 | [Macros](Core/ShaderLibrary/Macros.hlsl) |
| [SpecularHighlights.hlsl](Shaders/Utils/SpecularHighlights.hlsl) | 判断是否计算直接光的镜面高光。 | [Macros](Core/ShaderLibrary/Macros.hlsl) |
| [SurfaceType.hlsl](Shaders/Utils/SurfaceType.hlsl) | 区分透明表面与不透明表面。 | [Macros](Core/ShaderLibrary/Macros.hlsl) |
| [Universal2D.hlsl](Shaders/Utils/Universal2D.hlsl) | 提供 Universal2D Pass 的顶点和片元入口。 | [AlphaBlend](Shaders/Utils/AlphaBlend.hlsl) |

</details>

<details>
<summary>光照、输入和渲染功能（48 个文件，10.4 – 10.13）</summary>

| 文件 | 做什么 | 直接引用 |
| --- | --- | --- |
| [AmbientOcclusion.hlsl](ShaderLibrary/AmbientOcclusion.hlsl) | 读取屏幕空间遮蔽，结合材质遮蔽计算光照因子。 | [Core](ShaderLibrary/Core.hlsl)、[SurfaceData](ShaderLibrary/SurfaceData.hlsl)、[Macros](Core/ShaderLibrary/Macros.hlsl)、[AmbientOcclusionFactor](ShaderLibrary/AmbientOcclusionFactor.hlsl)、[AmbientOcclusion.deprecated](ShaderLibrary/AmbientOcclusion.deprecated.hlsl) |
| [AmbientOcclusionFactor.hlsl](ShaderLibrary/AmbientOcclusionFactor.hlsl) | 分别记录直接光和间接光的遮蔽因子。 | — |
| [BRDF.hlsl](ShaderLibrary/BRDF.hlsl) | 把材质转成 BRDF 参数，计算直接高光和环境 BRDF 响应。 | [BSDF](Core/ShaderLibrary/BSDF.hlsl)、[CommonMaterial](Core/ShaderLibrary/CommonMaterial.hlsl)、[Deprecated](ShaderLibrary/Deprecated.hlsl)、[SurfaceData](ShaderLibrary/SurfaceData.hlsl)、[ExposureFunctions](ShaderLibrary/ExposureFunctions.hlsl)、[Macros](Core/ShaderLibrary/Macros.hlsl)、[BRDFData](ShaderLibrary/BRDFData.hlsl)、[BRDF.deprecated](ShaderLibrary/BRDF.deprecated.hlsl) |
| [BRDFData.hlsl](ShaderLibrary/BRDFData.hlsl) | 存放漫反射色、镜面反射色、粗糙度和派生项。 | — |
| [Clustering.hlsl](ShaderLibrary/Clustering.hlsl) | 在分簇光照路径中查找当前像素需要遍历的灯光和探针。 | [Input](ShaderLibrary/Input.hlsl)、[FoveatedRendering](Core/ShaderLibrary/FoveatedRendering.hlsl) |
| [Core.hlsl](ShaderLibrary/Core.hlsl) | 汇集 URP 基础宏、公共库、输入和坐标变换。 | [ForwardPlusKeyword.deprecated](ShaderLibrary/ForwardPlusKeyword.deprecated.hlsl)、[Common](Core/ShaderLibrary/Common.hlsl)、[Packing](Core/ShaderLibrary/Packing.hlsl)、[Version](Core/ShaderLibrary/Version.hlsl)、[GlobalSamplers](Core/ShaderLibrary/GlobalSamplers.hlsl)、[Input](ShaderLibrary/Input.hlsl)、[ShaderVariablesFunctions](ShaderLibrary/ShaderVariablesFunctions.hlsl)、[Deprecated](ShaderLibrary/Deprecated.hlsl) |
| [DBuffer.hlsl](ShaderLibrary/DBuffer.hlsl) | 读取贴花缓冲，将贴花叠加到材质颜色、法线等数据上。 | [Core](ShaderLibrary/Core.hlsl)、[SurfaceData](ShaderLibrary/SurfaceData.hlsl)、[Input](ShaderLibrary/Input.hlsl)、[CommonMaterial](Core/ShaderLibrary/CommonMaterial.hlsl)、[DecalInput](ShaderLibrary/DecalInput.hlsl)、[Macros](Core/ShaderLibrary/Macros.hlsl)、[DBuffer.deprecated](ShaderLibrary/DBuffer.deprecated.hlsl) |
| [DOTS.hlsl](ShaderLibrary/DOTS.hlsl) | 声明 DOTS 实例化需要的编译选项。 | — |
| [DebugViewEnums.cs.hlsl](ShaderLibrary/Debug/DebugViewEnums.cs.hlsl) | 由 C# 生成的调试显示模式枚举。 | — |
| [Debugging3D.hlsl](ShaderLibrary/Debug/Debugging3D.hlsl) | 在 3D 调试视图下查看或覆盖材质、光照数据。 | [DebuggingCommon](ShaderLibrary/Debug/DebuggingCommon.hlsl)、[Macros](Core/ShaderLibrary/Macros.hlsl)、[Debugging3D.deprecated](ShaderLibrary/Debug/Debugging3D.deprecated.hlsl)、[BRDF](ShaderLibrary/BRDF.hlsl)、[GlobalIllumination](ShaderLibrary/GlobalIllumination.hlsl)、[RealtimeLights](ShaderLibrary/RealtimeLights.hlsl)、[Shadows](ShaderLibrary/Shadows.hlsl)、[SurfaceData](ShaderLibrary/SurfaceData.hlsl)、[DeclareExposureTexture](ShaderLibrary/DeclareExposureTexture.hlsl) |
| [DebuggingCommon.hlsl](ShaderLibrary/Debug/DebuggingCommon.hlsl) | 定义调试显示共用的参数与辅助函数。 | [DebugViewEnums.cs](ShaderLibrary/Debug/DebugViewEnums.cs.hlsl)、[Color](Core/ShaderLibrary/Color.hlsl)、[DebugMipmapStreaming](Core/ShaderLibrary/DebugMipmapStreaming.hlsl)、[Debug](Core/ShaderLibrary/Debug.hlsl) |
| [DecalInput.hlsl](ShaderLibrary/DecalInput.hlsl) | 定义贴花带来的表面数据。 | — |
| [DeclareExposureTexture.hlsl](ShaderLibrary/DeclareExposureTexture.hlsl) | 声明并读取曝光纹理。 | [Common](Core/ShaderLibrary/Common.hlsl)、[ExposureFunctions](ShaderLibrary/ExposureFunctions.hlsl) |
| [DistanceFog.hlsl](ShaderLibrary/DistanceFog.hlsl) | 计算距离雾的强度和颜色混合。 | [Macros](Core/ShaderLibrary/Macros.hlsl)、[UnityInput](ShaderLibrary/UnityInput.hlsl)、[DebuggingCommon](ShaderLibrary/Debug/DebuggingCommon.hlsl)、[ShaderVariablesFunctions](ShaderLibrary/ShaderVariablesFunctions.hlsl)、[ExposureFunctions](ShaderLibrary/ExposureFunctions.hlsl) |
| [ExposureFunctions.hlsl](ShaderLibrary/ExposureFunctions.hlsl) | 处理曝光倍率和曝光后的数值范围。 | [Common](Core/ShaderLibrary/Common.hlsl) |
| [Fog.hlsl](ShaderLibrary/Fog.hlsl) | 声明雾的编译选项或动态分支。 | [ShaderConfig.cs](UniversalConfig/Runtime/ShaderConfig.cs.hlsl) |
| [GBufferCommon.hlsl](ShaderLibrary/GBufferCommon.hlsl) | 定义 GBuffer 的通道约定、材质标志和编解码工具。 | [Core](ShaderLibrary/Core.hlsl)、[PackNormalsTexture](ShaderLibrary/PackNormalsTexture.hlsl) |
| [GBufferFragOutput.hlsl](ShaderLibrary/GBufferFragOutput.hlsl) | 描述 GBuffer 片元着色器要输出的多个渲染目标。 | [GBufferCommon](ShaderLibrary/GBufferCommon.hlsl) |
| [GBufferOutput.hlsl](ShaderLibrary/GBufferOutput.hlsl) | 把 SurfaceData 或 BRDFData 打包进 GBuffer。 | [GBufferCommon](ShaderLibrary/GBufferCommon.hlsl)、[SurfaceData](ShaderLibrary/SurfaceData.hlsl)、[Lighting](ShaderLibrary/Lighting.hlsl)、[Shadows](ShaderLibrary/Shadows.hlsl)、[Macros](Core/ShaderLibrary/Macros.hlsl)、[GBufferFragOutput](ShaderLibrary/GBufferFragOutput.hlsl)、[GBufferOutput.deprecated](ShaderLibrary/GBufferOutput.deprecated.hlsl) |
| [GBufferOutputFormat.hlsl](ShaderLibrary/GBufferOutputFormat.hlsl) | 为 GBuffer 指定渲染目标格式提示。 | [GBufferCommon](ShaderLibrary/GBufferCommon.hlsl) |
| [GlobalIllumination.hlsl](ShaderLibrary/GlobalIllumination.hlsl) | 处理间接光采样、反射探针混合与实时光和烘焙光的衔接。 | [EntityLighting](Core/ShaderLibrary/EntityLighting.hlsl)、[ImageBasedLighting](Core/ShaderLibrary/ImageBasedLighting.hlsl)、[RealtimeLights](ShaderLibrary/RealtimeLights.hlsl)、[Lightmaps](ShaderLibrary/Lightmaps.hlsl)、[SampleScreenSpaceReflection](ShaderLibrary/SampleScreenSpaceReflection.hlsl)、[DeclareExposureTexture](ShaderLibrary/DeclareExposureTexture.hlsl)、[BRDFData](ShaderLibrary/BRDFData.hlsl)、[GlobalIllumination.deprecated](ShaderLibrary/GlobalIllumination.deprecated.hlsl)、[AmbientProbe](Core/ShaderLibrary/AmbientProbe.hlsl)、[ProbeVolume](Core/Runtime/Lighting/ProbeVolume/ProbeVolume.hlsl)、[Packing](Core/ShaderLibrary/Packing.hlsl)、[Macros](Core/ShaderLibrary/Macros.hlsl) |
| [GlobalShaderVariables.hlsl](ShaderLibrary/GlobalShaderVariables.hlsl) | 声明 URP 全局常量与全局着色器变量。 | — |
| [Input.hlsl](ShaderLibrary/Input.hlsl) | 定义 InputData，组织 URP 的相机、灯光等输入。 | [ShaderConfig.cs](UniversalConfig/Runtime/ShaderConfig.cs.hlsl)、[ShaderTypes.cs](ShaderLibrary/ShaderTypes.cs.hlsl)、[Deprecated](ShaderLibrary/Deprecated.hlsl)、[ExposureFunctions](ShaderLibrary/ExposureFunctions.hlsl)、[GlobalShaderVariables](ShaderLibrary/GlobalShaderVariables.hlsl)、[UnityInput](ShaderLibrary/UnityInput.hlsl)、[UnityInstancing](Core/ShaderLibrary/UnityInstancing.hlsl)、[UniversalDOTSInstancing](ShaderLibrary/UniversalDOTSInstancing.hlsl)、[VFXMatricesOverride](VFX/Shaders/VFXMatricesOverride.hlsl)、[SpaceTransforms](Core/ShaderLibrary/SpaceTransforms.hlsl) |
| [LODCrossFade.hlsl](ShaderLibrary/LODCrossFade.hlsl) | 用抖动裁剪实现相邻 LOD 之间的过渡。 | [GlobalSamplers](Core/ShaderLibrary/GlobalSamplers.hlsl)、[Macros](Core/ShaderLibrary/Macros.hlsl)、[GlobalShaderVariables](ShaderLibrary/GlobalShaderVariables.hlsl) |
| [Light.hlsl](ShaderLibrary/Light.hlsl) | 定义着色时使用的 Light，包括方向、颜色和衰减。 | — |
| [LightCookie.hlsl](ShaderLibrary/LightCookie/LightCookie.hlsl) | 将灯光投影到 Cookie 纹理上并采样。 | [Common](Core/ShaderLibrary/Common.hlsl)、[Input](ShaderLibrary/Input.hlsl)、[LightCookieInput](ShaderLibrary/LightCookie/LightCookieInput.hlsl)、[Macros](Core/ShaderLibrary/Macros.hlsl) |
| [LightCookieInput.hlsl](ShaderLibrary/LightCookie/LightCookieInput.hlsl) | 提供主光、附加光 Cookie 所需的参数和纹理访问。 | [GlobalSamplers](Core/ShaderLibrary/GlobalSamplers.hlsl)、[LightCookieTypes](ShaderLibrary/LightCookie/LightCookieTypes.hlsl) |
| [LightCookieTypes.hlsl](ShaderLibrary/LightCookie/LightCookieTypes.hlsl) | 定义灯光 Cookie 的纹理格式等常量。 | [UnityTypes](ShaderLibrary/UnityTypes.hlsl) |
| [Lighting.hlsl](ShaderLibrary/Lighting.hlsl) | 汇总 PBR、Blinn-Phong、烘焙光照等片元入口和逐灯计算。 | [BRDF](ShaderLibrary/BRDF.hlsl)、[DistanceFog](ShaderLibrary/DistanceFog.hlsl)、[Debugging3D](ShaderLibrary/Debug/Debugging3D.hlsl)、[GlobalIllumination](ShaderLibrary/GlobalIllumination.hlsl)、[RealtimeLights](ShaderLibrary/RealtimeLights.hlsl)、[AmbientOcclusion](ShaderLibrary/AmbientOcclusion.hlsl)、[DBuffer](ShaderLibrary/DBuffer.hlsl)、[Macros](Core/ShaderLibrary/Macros.hlsl)、[Lighting.deprecated](ShaderLibrary/Lighting.deprecated.hlsl) |
| [Lightmaps.hlsl](ShaderLibrary/Lightmaps.hlsl) | 处理光照贴图 UV、采样和方向性光照贴图。 | [EntityLighting](Core/ShaderLibrary/EntityLighting.hlsl)、[Macros](Core/ShaderLibrary/Macros.hlsl) |
| [MetaInput.hlsl](ShaderLibrary/MetaInput.hlsl) | 把 URP 的 Meta 接口接到 Core 的烘焙实现。 | [MetaPass](Core/ShaderLibrary/MetaPass.hlsl)、[Lighting](ShaderLibrary/Lighting.hlsl)、[Color](Core/ShaderLibrary/Color.hlsl) |
| [MotionVectorsCommon.hlsl](ShaderLibrary/MotionVectorsCommon.hlsl) | 从前后帧的位置计算运动矢量，含 XR 相关处理。 | [FoveatedRendering](Core/ShaderLibrary/FoveatedRendering.hlsl) |
| [PackNormalsTexture.hlsl](ShaderLibrary/PackNormalsTexture.hlsl) | 按法线纹理格式打包法线，包含八面体编码路径。 | [Packing](Core/ShaderLibrary/Packing.hlsl)、[Macros](Core/ShaderLibrary/Macros.hlsl) |
| [ProbeVolumeVariants.hlsl](ShaderLibrary/ProbeVolumeVariants.hlsl) | 声明自适应探针体积的编译变体。 | — |
| [RealtimeLights.hlsl](ShaderLibrary/RealtimeLights.hlsl) | 获取主光与附加光，计算距离和聚光衰减。 | [AmbientOcclusion](ShaderLibrary/AmbientOcclusion.hlsl)、[Input](ShaderLibrary/Input.hlsl)、[Shadows](ShaderLibrary/Shadows.hlsl)、[Lightmaps](ShaderLibrary/Lightmaps.hlsl)、[LightCookie](ShaderLibrary/LightCookie/LightCookie.hlsl)、[Clustering](ShaderLibrary/Clustering.hlsl)、[DeclareExposureTexture](ShaderLibrary/DeclareExposureTexture.hlsl)、[VolumetricFog](ShaderLibrary/VolumetricFog.hlsl)、[Macros](Core/ShaderLibrary/Macros.hlsl)、[Light](ShaderLibrary/Light.hlsl)、[RealtimeLights.deprecated](ShaderLibrary/RealtimeLights.deprecated.hlsl) |
| [RenderingLayers.hlsl](ShaderLibrary/RenderingLayers.hlsl) | 为写渲染层数据的变体提供编译设置。 | — |
| [SampleScreenSpaceReflection.hlsl](ShaderLibrary/SampleScreenSpaceReflection.hlsl) | 在当前屏幕位置取得屏幕空间反射结果。 | [ScreenSpaceReflectionCommon](ShaderLibrary/ScreenSpaceReflectionCommon.hlsl) |
| [ScreenSpaceReflectionCommon.hlsl](ShaderLibrary/ScreenSpaceReflectionCommon.hlsl) | 声明屏幕空间反射用的纹理和参数。 | [ImageBasedLighting](Core/ShaderLibrary/ImageBasedLighting.hlsl)、[Core](ShaderLibrary/Core.hlsl) |
| [ShaderTypes.cs.hlsl](ShaderLibrary/ShaderTypes.cs.hlsl) | 从 C# 生成的 HLSL 数据布局，包含 LightData。 | — |
| [ShaderVariablesFunctions.hlsl](ShaderLibrary/ShaderVariablesFunctions.hlsl) | 从引擎变量计算位置、法线、视线和屏幕坐标等。 | [ShaderVariablesFunctions.deprecated](ShaderLibrary/ShaderVariablesFunctions.deprecated.hlsl)、[DebuggingCommon](ShaderLibrary/Debug/DebuggingCommon.hlsl)、[DeclareExposureTexture](ShaderLibrary/DeclareExposureTexture.hlsl)、[Macros](Core/ShaderLibrary/Macros.hlsl)、[Fog.deprecated](ShaderLibrary/Fog.deprecated.hlsl) |
| [ShadowSamplingData.hlsl](ShaderLibrary/ShadowSamplingData.hlsl) | 存储阴影采样偏移、纹理尺寸和软阴影质量。 | — |
| [Shadows.hlsl](ShaderLibrary/Shadows.hlsl) | 计算阴影坐标，采样主光及附加光阴影，处理级联和软阴影。 | [Core](ShaderLibrary/Core.hlsl)、[Common](Core/ShaderLibrary/Common.hlsl)、[ShadowSamplingTent](Core/ShaderLibrary/Shadow/ShadowSamplingTent.hlsl)、[GlobalSamplers](Core/ShaderLibrary/GlobalSamplers.hlsl)、[CommonMaterial](Core/ShaderLibrary/CommonMaterial.hlsl)、[Lightmaps](ShaderLibrary/Lightmaps.hlsl)、[Macros](Core/ShaderLibrary/Macros.hlsl)、[ShadowSamplingData](ShaderLibrary/ShadowSamplingData.hlsl)、[Shadows.deprecated](ShaderLibrary/Shadows.deprecated.hlsl) |
| [SurfaceData.hlsl](ShaderLibrary/SurfaceData.hlsl) | 定义贴图与材质面板共同提供的表面数据。 | — |
| [UnityInput.hlsl](ShaderLibrary/UnityInput.hlsl) | 声明引擎传给 Shader 的矩阵、相机参数和逐物体数据。 | [Common](Core/ShaderLibrary/Common.hlsl)、[GlobalShaderVariables](ShaderLibrary/GlobalShaderVariables.hlsl) |
| [UnityTypes.hlsl](ShaderLibrary/UnityTypes.hlsl) | 定义与 Unity 枚举对应的常量，例如纹理寻址模式。 | — |
| [UniversalDOTSInstancing.hlsl](ShaderLibrary/UniversalDOTSInstancing.hlsl) | 把 URP 内置矩阵和逐物体数据接到 DOTS 实例数据上。 | — |
| [UniversalMetaPass.hlsl](ShaderLibrary/UniversalMetaPass.hlsl) | 提供 URP 烘焙通道共用的顶点和片元处理。 | [MetaInput](ShaderLibrary/MetaInput.hlsl) |
| [VolumetricFog.hlsl](ShaderLibrary/VolumetricFog.hlsl) | 读取并混合体积雾，处理透明表面的雾效。 | [VolumeRendering](Core/ShaderLibrary/VolumeRendering.hlsl)、[Macros](Core/ShaderLibrary/Macros.hlsl)、[GlobalSamplers](Core/ShaderLibrary/GlobalSamplers.hlsl)、[Filtering](Core/ShaderLibrary/Filtering.hlsl)、[DeclareExposureTexture](ShaderLibrary/DeclareExposureTexture.hlsl) |

</details>

<details>
<summary>URP 旧接口兼容文件（14 个文件，需要核对旧教程时再看）</summary>

| 文件 | 做什么 | 直接引用 |
| --- | --- | --- |
| [AmbientOcclusion.deprecated.hlsl](ShaderLibrary/AmbientOcclusion.deprecated.hlsl) | 兼容旧版环境遮蔽接口。 | [Macros](Core/ShaderLibrary/Macros.hlsl)、[Input](ShaderLibrary/Input.hlsl)、[SurfaceData](ShaderLibrary/SurfaceData.hlsl)、[AmbientOcclusionFactor](ShaderLibrary/AmbientOcclusionFactor.hlsl) |
| [BRDF.deprecated.hlsl](ShaderLibrary/BRDF.deprecated.hlsl) | 兼容旧版BRDF 初始化及计算接口。 | [Macros](Core/ShaderLibrary/Macros.hlsl)、[SurfaceData](ShaderLibrary/SurfaceData.hlsl)、[BRDFData](ShaderLibrary/BRDFData.hlsl) |
| [DBuffer.deprecated.hlsl](ShaderLibrary/DBuffer.deprecated.hlsl) | 兼容旧版贴花接口。 | [Macros](Core/ShaderLibrary/Macros.hlsl)、[Input](ShaderLibrary/Input.hlsl)、[SurfaceData](ShaderLibrary/SurfaceData.hlsl) |
| [Debugging3D.deprecated.hlsl](ShaderLibrary/Debug/Debugging3D.deprecated.hlsl) | 兼容旧版3D 调试接口。 | [Macros](Core/ShaderLibrary/Macros.hlsl)、[Input](ShaderLibrary/Input.hlsl)、[SurfaceData](ShaderLibrary/SurfaceData.hlsl) |
| [Deprecated.hlsl](ShaderLibrary/Deprecated.hlsl) | 提供旧版 URP 名称、宏与接口的兼容定义。 | — |
| [Fog.deprecated.hlsl](ShaderLibrary/Fog.deprecated.hlsl) | 兼容旧版雾效接口。 | — |
| [ForwardPlusKeyword.deprecated.hlsl](ShaderLibrary/ForwardPlusKeyword.deprecated.hlsl) | 兼容旧版 Forward+ 关键字与当前的分簇光照开关。 | — |
| [GBufferOutput.deprecated.hlsl](ShaderLibrary/GBufferOutput.deprecated.hlsl) | 兼容旧版GBuffer 输出接口。 | [Macros](Core/ShaderLibrary/Macros.hlsl)、[Input](ShaderLibrary/Input.hlsl)、[SurfaceData](ShaderLibrary/SurfaceData.hlsl)、[BRDFData](ShaderLibrary/BRDFData.hlsl)、[GBufferFragOutput](ShaderLibrary/GBufferFragOutput.hlsl) |
| [GlobalIllumination.deprecated.hlsl](ShaderLibrary/GlobalIllumination.deprecated.hlsl) | 兼容旧版间接光和反射接口。 | [Core](ShaderLibrary/Core.hlsl)、[Macros](Core/ShaderLibrary/Macros.hlsl)、[BRDFData](ShaderLibrary/BRDFData.hlsl)、[Light](ShaderLibrary/Light.hlsl)、[ExposureFunctions](ShaderLibrary/ExposureFunctions.hlsl) |
| [Lighting.deprecated.hlsl](ShaderLibrary/Lighting.deprecated.hlsl) | 兼容旧版光照接口。 | [Core](ShaderLibrary/Core.hlsl)、[Macros](Core/ShaderLibrary/Macros.hlsl)、[Input](ShaderLibrary/Input.hlsl)、[SurfaceData](ShaderLibrary/SurfaceData.hlsl)、[BRDFData](ShaderLibrary/BRDFData.hlsl)、[Light](ShaderLibrary/Light.hlsl)、[ExposureFunctions](ShaderLibrary/ExposureFunctions.hlsl) |
| [RealtimeLights.deprecated.hlsl](ShaderLibrary/RealtimeLights.deprecated.hlsl) | 兼容旧版实时光源接口。 | [Macros](Core/ShaderLibrary/Macros.hlsl)、[Input](ShaderLibrary/Input.hlsl)、[AmbientOcclusionFactor](ShaderLibrary/AmbientOcclusionFactor.hlsl)、[Light](ShaderLibrary/Light.hlsl) |
| [ShaderVariablesFunctions.deprecated.hlsl](ShaderLibrary/ShaderVariablesFunctions.deprecated.hlsl) | 兼容旧版着色器变量接口。 | [Input](ShaderLibrary/Input.hlsl)、[Macros](Core/ShaderLibrary/Macros.hlsl) |
| [Shadows.deprecated.hlsl](ShaderLibrary/Shadows.deprecated.hlsl) | 兼容旧版阴影接口。 | [Core](ShaderLibrary/Core.hlsl)、[Macros](Core/ShaderLibrary/Macros.hlsl)、[ShadowSamplingData](ShaderLibrary/ShadowSamplingData.hlsl) |
| [SurfaceInputFunctions.deprecated.hlsl](ShaderLibrary/SurfaceInputFunctions.deprecated.hlsl) | 兼容旧版表面采样函数。 | [Core](ShaderLibrary/Core.hlsl)、[Packing](Core/ShaderLibrary/Packing.hlsl)、[CommonMaterial](Core/ShaderLibrary/CommonMaterial.hlsl)、[Macros](Core/ShaderLibrary/Macros.hlsl) |

</details>

<details>
<summary>Core 公共函数与探针数据（37 个文件，10.4、10.6 – 10.9）</summary>

| 文件 | 做什么 | 直接引用 |
| --- | --- | --- |
| [DecodeSH.hlsl](Core/Runtime/Lighting/ProbeVolume/DecodeSH.hlsl) | 编码和解码探针体积中的球谐系数。 | — |
| [ProbeVolume.hlsl](Core/Runtime/Lighting/ProbeVolume/ProbeVolume.hlsl) | 索引并插值自适应探针体积中的照明数据。 | [ShaderVariablesProbeVolumes.cs](Core/Runtime/Lighting/ProbeVolume/ShaderVariablesProbeVolumes.cs.hlsl)、[VectorLogic](Core/Runtime/Lighting/SurfaceCache/VectorLogic.hlsl)、[SphericalHarmonics](Core/ShaderLibrary/SphericalHarmonics.hlsl)、[Color](Core/ShaderLibrary/Color.hlsl)、[DecodeSH](Core/Runtime/Lighting/ProbeVolume/DecodeSH.hlsl) |
| [ShaderVariablesProbeVolumes.cs.hlsl](Core/Runtime/Lighting/ProbeVolume/ShaderVariablesProbeVolumes.cs.hlsl) | 为自适应探针体积提供与 C# 对齐的参数布局。 | — |
| [VectorLogic.hlsl](Core/Runtime/Lighting/SurfaceCache/VectorLogic.hlsl) | 适配不同 HLSL 版本的向量逻辑运算。 | — |
| [Hammersley.cs.hlsl](Core/Runtime/ShaderLibrary/Sampling/Hammersley.cs.hlsl) | 由 C# 生成的 Hammersley 采样序列常量。 | — |
| [ACES.hlsl](Core/ShaderLibrary/ACES.hlsl) | 提供 ACES 色彩空间与色调映射相关函数。 | [Common](Core/ShaderLibrary/Common.hlsl) |
| [AmbientProbe.hlsl](Core/ShaderLibrary/AmbientProbe.hlsl) | 用环境探针的球谐系数估算法线方向上的照明。 | [SphericalHarmonics](Core/ShaderLibrary/SphericalHarmonics.hlsl) |
| [BSDF.hlsl](Core/ShaderLibrary/BSDF.hlsl) | 提供菲涅耳、法线分布、可见性等通用散射函数。 | [Color](Core/ShaderLibrary/Color.hlsl) |
| [Color.hlsl](Core/ShaderLibrary/Color.hlsl) | 提供线性与 sRGB 转换等颜色运算。 | [ACES](Core/ShaderLibrary/ACES.hlsl) |
| [Common.hlsl](Core/ShaderLibrary/Common.hlsl) | 根据当前平台选择图形 API 头文件，并提供常用数学工具。 | [D3D11](Core/ShaderLibrary/API/D3D11.hlsl)、[Metal](Core/ShaderLibrary/API/Metal.hlsl)、[Vulkan](Core/ShaderLibrary/API/Vulkan.hlsl)、[Switch](Core/ShaderLibrary/API/Switch.hlsl)、[Switch2](Core/ShaderLibrary/API/Switch2.hlsl)、[GLCore](Core/ShaderLibrary/API/GLCore.hlsl)、[GLES3](Core/ShaderLibrary/API/GLES3.hlsl)、[WebGPU](Core/ShaderLibrary/API/WebGPU.hlsl)、[Validate](Core/ShaderLibrary/API/Validate.hlsl)、[Macros](Core/ShaderLibrary/Macros.hlsl)、[Random](Core/ShaderLibrary/Random.hlsl)、[CommonDeprecated](Core/ShaderLibrary/CommonDeprecated.hlsl) |
| [CommonDeprecated.hlsl](Core/ShaderLibrary/CommonDeprecated.hlsl) | 保留 Core 的旧数学和渲染函数入口。 | — |
| [CommonLighting.hlsl](Core/ShaderLibrary/CommonLighting.hlsl) | 提供角度、距离衰减和照明计算的通用函数。 | — |
| [CommonMaterial.hlsl](Core/ShaderLibrary/CommonMaterial.hlsl) | 提供光滑度、感知粗糙度与粗糙度等材质参数的换算。 | — |
| [Debug.hlsl](Core/ShaderLibrary/Debug.hlsl) | 提供调试视图通用的数值与颜色显示工具。 | [Color](Core/ShaderLibrary/Color.hlsl)、[GlobalSamplers](Core/ShaderLibrary/GlobalSamplers.hlsl) |
| [DebugMipmapStreaming.hlsl](Core/ShaderLibrary/DebugMipmapStreaming.hlsl) | 可视化纹理 Mip 层级与流送状态。 | [Debug](Core/ShaderLibrary/Debug.hlsl) |
| [DebugMipmapStreamingMacros.hlsl](Core/ShaderLibrary/DebugMipmapStreamingMacros.hlsl) | 声明纹理流送调试所需的宏和属性。 | — |
| [EntityLighting.hlsl](Core/ShaderLibrary/EntityLighting.hlsl) | 解码光照贴图、环境贴图及相关烘焙数据。 | [Common](Core/ShaderLibrary/Common.hlsl)、[Color](Core/ShaderLibrary/Color.hlsl)、[SphericalHarmonics](Core/ShaderLibrary/SphericalHarmonics.hlsl)、[Filtering](Core/ShaderLibrary/Filtering.hlsl) |
| [Filtering.hlsl](Core/ShaderLibrary/Filtering.hlsl) | 提供通用纹理过滤和插值方法。 | — |
| [FoveatedRendering.hlsl](Core/ShaderLibrary/FoveatedRendering.hlsl) | 处理注视点渲染下的屏幕坐标重映射。 | [FoveatedRendering_Metal](Core/ShaderLibrary/API/FoveatedRendering_Metal.hlsl) |
| [FoveatedRenderingKeywords.hlsl](Core/ShaderLibrary/FoveatedRenderingKeywords.hlsl) | 控制注视点渲染的平台关键字。 | — |
| [GlobalSamplers.hlsl](Core/ShaderLibrary/GlobalSamplers.hlsl) | 声明跨材质复用的采样器状态。 | — |
| [ImageBasedLighting.hlsl](Core/ShaderLibrary/ImageBasedLighting.hlsl) | 提供环境光采样、反射方向和粗糙度到 Mip 等计算。 | [CommonLighting](Core/ShaderLibrary/CommonLighting.hlsl)、[CommonMaterial](Core/ShaderLibrary/CommonMaterial.hlsl)、[BSDF](Core/ShaderLibrary/BSDF.hlsl)、[Random](Core/ShaderLibrary/Random.hlsl)、[Sampling](Core/ShaderLibrary/Sampling/Sampling.hlsl) |
| [Macros.hlsl](Core/ShaderLibrary/Macros.hlsl) | 提供数学常量、宏展开和通用数值操作。 | — |
| [MetaPass.hlsl](Core/ShaderLibrary/MetaPass.hlsl) | 定义 Unity 烘焙通道使用的输入、坐标及输出。 | [Color](Core/ShaderLibrary/Color.hlsl)、[EntityLighting](Core/ShaderLibrary/EntityLighting.hlsl) |
| [Packing.hlsl](Core/ShaderLibrary/Packing.hlsl) | 在有限位数中编码和解码法线、颜色等数据。 | — |
| [ParallaxMapping.hlsl](Core/ShaderLibrary/ParallaxMapping.hlsl) | 依据高度和切线空间视线计算视差偏移。 | — |
| [Random.hlsl](Core/ShaderLibrary/Random.hlsl) | 生成伪随机数与噪声，供采样和抖动使用。 | — |
| [Fibonacci.hlsl](Core/ShaderLibrary/Sampling/Fibonacci.hlsl) | 用斐波那契序列生成分布均匀的采样点。 | [Common](Core/ShaderLibrary/Common.hlsl) |
| [Hammersley.hlsl](Core/ShaderLibrary/Sampling/Hammersley.hlsl) | 生成 Hammersley 低差异采样序列。 | [Hammersley.cs](Core/Runtime/ShaderLibrary/Sampling/Hammersley.cs.hlsl) |
| [Sampling.hlsl](Core/ShaderLibrary/Sampling/Sampling.hlsl) | 提供球面、半球、圆盘等区域的采样方法。 | [Fibonacci](Core/ShaderLibrary/Sampling/Fibonacci.hlsl)、[Hammersley](Core/ShaderLibrary/Sampling/Hammersley.hlsl) |
| [ShadowSamplingTent.hlsl](Core/ShaderLibrary/Shadow/ShadowSamplingTent.hlsl) | 计算帐篷滤波的阴影采样位置与权重。 | — |
| [SpaceTransforms.hlsl](Core/ShaderLibrary/SpaceTransforms.hlsl) | 在物体、世界、观察、裁剪和切线空间之间转换。 | — |
| [SphericalHarmonics.hlsl](Core/ShaderLibrary/SphericalHarmonics.hlsl) | 计算球谐基函数和球谐光照。 | [Color](Core/ShaderLibrary/Color.hlsl) |
| [UnityDOTSInstancing.hlsl](Core/ShaderLibrary/UnityDOTSInstancing.hlsl) | 按实例读取 DOTS 元数据和属性。 | — |
| [UnityInstancing.hlsl](Core/ShaderLibrary/UnityInstancing.hlsl) | 定义 GPU 实例 ID、每实例属性和立体渲染相关宏。 | [UnityDOTSInstancing](Core/ShaderLibrary/UnityDOTSInstancing.hlsl) |
| [Version.hlsl](Core/ShaderLibrary/Version.hlsl) | 提供着色器库的版本判断宏。 | — |
| [VolumeRendering.hlsl](Core/ShaderLibrary/VolumeRendering.hlsl) | 提供体积介质的透射、散射等数学工具。 | [CommonLighting](Core/ShaderLibrary/CommonLighting.hlsl) |

</details>

<details>
<summary>图形 API、管线配置和 VFX（12 个文件，10.13 及平台分支）</summary>

| 文件 | 做什么 | 直接引用 |
| --- | --- | --- |
| [D3D11.hlsl](Core/ShaderLibrary/API/D3D11.hlsl) | 适配 D3D11 上的纹理声明、采样和平台宏。 | — |
| [FoveatedRendering_Metal.hlsl](Core/ShaderLibrary/API/FoveatedRendering_Metal.hlsl) | 为 Metal 提供注视点渲染的坐标变换。 | — |
| [GLCore.hlsl](Core/ShaderLibrary/API/GLCore.hlsl) | 适配 桌面 OpenGL 上的纹理声明、采样和平台宏。 | — |
| [GLES3.hlsl](Core/ShaderLibrary/API/GLES3.hlsl) | 适配 OpenGL ES 3 上的纹理声明、采样和平台宏。 | — |
| [Metal.hlsl](Core/ShaderLibrary/API/Metal.hlsl) | 适配 Metal 上的纹理声明、采样和平台宏。 | — |
| [Switch.hlsl](Core/ShaderLibrary/API/Switch.hlsl) | 适配 Switch 上的纹理声明、采样和平台宏。 | — |
| [Switch2.hlsl](Core/ShaderLibrary/API/Switch2.hlsl) | 适配 Switch 2 上的纹理声明、采样和平台宏。 | — |
| [Validate.hlsl](Core/ShaderLibrary/API/Validate.hlsl) | 检查平台头文件是否提供了必需的 API 宏。 | — |
| [Vulkan.hlsl](Core/ShaderLibrary/API/Vulkan.hlsl) | 适配 Vulkan 上的纹理声明、采样和平台宏。 | — |
| [WebGPU.hlsl](Core/ShaderLibrary/API/WebGPU.hlsl) | 适配 WebGPU 上的纹理声明、采样和平台宏。 | — |
| [ShaderConfig.cs.hlsl](UniversalConfig/Runtime/ShaderConfig.cs.hlsl) | 由管线配置生成的 HLSL 宏，包含移动端可见灯光上限等。 | — |
| [VFXMatricesOverride.hlsl](VFX/Shaders/VFXMatricesOverride.hlsl) | 在 VFX 特定分支中替换物体变换矩阵。 | — |

</details>
