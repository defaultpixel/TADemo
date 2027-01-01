# Layer Lab · 从单层 PBR 到可简化的材质图

在 Unity 6000.7.1f1 的 URP 17.7 工程中打开 [LayerLab.unity](Scenes/LayerLab.unity)，按 Play。点击场景里的球体可以单独观察，点击第二次返回三栏。先试 [六次学习实验](StudyPlan.md)，再看 [实测与复现步骤](Experiments.md)。

## 五分钟入门

1. 选 **双粗糙度**。先把覆盖率拉到 0，再转到 1。两端只有一种表面。把覆盖率调回 0.7，按 E 观察高光宽度发生变化的位置。
2. 选 **掐丝珐琅**。从左到右看四组、两组、一组。把清漆权重从 1 拉到 0，留意球体边缘和灯箱的倒影，空格能让入射方向缓慢变化。
3. 选 **云锦**，按 F 或点“只合并”。右球仍然只算一组光照，但恢复了细节贴图、方向性高光和绒光代码。再按 E 比较。F 与 E 可以同时使用。

| 操作 | 用途 |
| --- | --- |
| 拖动球体或空白区 | 同步旋转所有样本，正交相机保持视线平行 |
| 点球或球下标签，键盘 1 / 2 / 3 | 单独观察对应档位 |
| 0、Esc 或再点一次球 | 三档对比 |
| Tab | 下一个样本 |
| E | 在正常着色与四倍绝对误差间切换 |
| F | 切换右球的低档和只合并参数对照 |
| A | 跟随画质或返回三栏。桌面编辑器默认三栏，移动端播放器默认跟随画质 |
| 空格、H、R | 转动主光与环境、隐藏界面、重置当前样本参数 |
| 遮罩 R / 法线 / 粗糙度 / F0 | 查看打包图 R 通道、根节点合并后的等效世界法线、感知粗糙度、正入射反射率 |

**读图方式**　字母代表图中的反射响应。相邻字母属于同一组，斜线分隔独立求值组。珐琅的 ABC / D 表示绀青、孔雀蓝、金线先合并，再与清漆独立着色。球下方“2 + 4 次采样”表示两次材质贴图读取和四次环境读取，统计普通着色路径。材质贴图数量相同不代表带宽一定相同，误差模式还会执行参考分支。

## 改出自己的材质

1. 打开菜单 **Tools → Layer Lab → Graph editor**，或双击 [珐琅图](Graphs/03_Enamel.asset)。先点“复制图”。副本会生成自己的 Shader 和材质。
2. 点节点编辑参数。“混合新表面”在选中节点的后面插入一组 Mix 与新 Slab。“透明涂层”增加介质界面。“覆盖权重”缩放子树贡献。操作可用 Undo 撤销。调整输入编号时要保持图为一棵树。
3. 切到“中档”，将预算从 2 改到 3。点“编译三档”后，用“查看代码”寻找 LabEvalBalanced。第三个名额会分给当前可以拆开的分叉，优先级越高越早拆开。修改节点参数后要重新编译，回到播放模式查看。
4. 在场景的 Layer Lab 组件中，把副本拖入 Examples 的一个位置，或给其他单材质网格添加 [LayerMaterial](Runtime/LayerMaterial.cs)，再把图拖到 Graph 字段。直接使用 [材质](Materials) 时默认完整档。LayerMaterial 在运行时克隆材质，支持按质量设置切档，停用后恢复原材质。
5. [画质映射](Runtime/LayerQuality.cs) 识别 Mobile / Low、Medium / Balanced、PC / High / Ultra。未知配置在移动端默认低档，其余默认中档。这里没有根据帧率自动升降档。手机间的细分可在项目自己的设备策略中选择 Tier。

## 代码阅读顺序

| 文件 | 核心问题 |
| --- | --- |
| [LabBRDF.hlsl](Shaders/LabBRDF.hlsl) | 一个 Slab 如何产生直接光与环境光 |
| [LabLayers.hlsl](Shaders/LabLayers.hlsl) | 覆盖、横向混合、涂层透射与合并近似 |
| [LayerGraph.cs](Runtime/LayerGraph.cs)、[LayerCompiler.cs](Editor/LayerCompiler.cs) | 从图结构和求值预算生成展开的 HLSL |
| [03_Enamel.shader](Generated/03_Enamel.shader) | 对照 Full、Balanced、Low、FoldOnly 的实际代码 |
| [LabOutput.hlsl](Shaders/LabOutput.hlsl)、[LabPass.hlsl](Shaders/LabPass.hlsl) | 选择变体、采样、等效参数和误差视图 |
| [PatternBake.cs](Editor/PatternBake.cs)、[StudioBake.cs](Editor/StudioBake.cs) | 从数值场生成纹理与八级 GGX 预滤波环境，菜单中的 Rebuild 可再生对应实验素材 |
| [LayerMeasurements.cs](Editor/LayerMeasurements.cs)、[LayerGpuStudy.cs](Editor/LayerGpuStudy.cs) | 相同机位逐像素比较与分轮 GPU 计时 |

**工程约定**　此目录可以独立学习，运行时使用工程内现成的 [高细分球](../../Import/Models/Sphere_HighPoly.fbx)。编辑器生成器和菜单使用固定目录 Assets/Study/LayerLab。生成文件首行记录图资产 GUID，手改 Generated 内代码会在下次编译时被覆盖。本实验的画面以 Play 模式为准，编辑模式预览使用默认珐琅材质。

## 研究边界

当前实现面向 URP 的不透明前向光照，使用一盏平行主光、受控棚拍环境、近似漫反射环境和可选显示曲线。没有改 URP 的 GBuffer。图上最多支持 8 个独立反射响应、31 个节点，不支持共享子树、任意 HLSL 图自动化简或每像素动态分配闭合数。预算按整张图分配，局部遮罩取 0 也不会自动移除该像素上的所有相关运算。

清漆只模拟顶层反射和底层透射。折射角用于吸收路程，底层高光方向没有重新折射。各向异性只作用于直接高光，绒光为教学近似。未实现体散射、真实透射、完整多层多次反射、额外灯光或阴影接收。低档只减少采样和计算，同一播放器依然打包高档资源，不会自动释放贴图显存。

## 参考资料

- [Filament 的物理渲染设计](https://google.github.io/filament/main/filament.html) 对照微表面模型、能量补偿、清漆与 IBL。
- [Epic Substrate 的 Slab、运算符与材质简化](https://dev.epicgames.com/documentation/zh-cn/unreal-engine/overview-of-substrate-materials-in-unreal-engine) 用来区分物理分层与参数混合。
- [Unity Shader 变体](https://docs.unity.com/en-us/engine/6000.7/manual/materials-and-shaders/shaders/shader-troubleshooting/shader-reducing/shader-variants/shader-variants) 说明编译和运行时选择。
- [Unity GPU 计时器](https://docs.unity.com/en-us/engine/6000.7/script-reference/unityengine/profiling/recorder) 说明采样有效性和帧延迟。
