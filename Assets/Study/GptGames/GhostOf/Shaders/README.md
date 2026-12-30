# 阵羽织和甲片怎样共用一个着色器

打开 [GhostOf.unity](../GhostOf.unity)，选择 **Tools → 吾作的铠甲 → 服装预览**。进入 Play Mode，先在 Game 窗口按 **3**，在 Inspector 选「实时光照」。观察蓝色纹样、底布褶皱和金色编绳。按 **J** 可以隐藏阵羽织查看内甲，再按一次显示，按 **1** 复位。

**从 [Armour.shader 的 Fragment](Armour.shader#L309) 开始。** 先看同一块布料如何生成颜色、法线和粗糙度，再读它们怎样影响高光。原帧的阵羽织使用延迟着色，像素着色器写入六个颜色目标。这里用 URP 前向绘制重建展示效果，保留了原始贴图与分区，灯光和曝光处理是本项目的实现。

## 在 Inspector 里验证

「材质试调」先选部件，再勾选「临时覆盖材质」。每次只动一个参数，比较两个状态后点「清除试调」。调节量通过 [ApplyFabric](../Runtime/GosakuStudio.cs) 的 MaterialPropertyBlock 写给选中的渲染器。

| 操作 | 预期变化 | 对应代码 |
| --- | --- | --- |
| 按 **3** 选「阵羽织」，把「织纹强度」从 1 调到 0 | 「世界法线」中微小纹理变平，褶皱仍在。底色和「表面参数」不随它变化 | [LayerNormal](Armour.shader#L174) 与 `_WeaveStrength` |
| 恢复后把「织纹对比」从 1 调到 0 | 「底色」中由织线明暗带来的细节消退，底图原有图案仍保留，世界法线不变 | [OverlayWeave](Armour.shader#L127) 与 `_Pattern` |
| 按 **4** 选「甲片与黄铜」，把「粗糙度偏移」从 0 调到 +0.2 | 「表面参数」的绿色分量变亮，再看「实时光照」里的亮带如何展宽 | [DirectSpecular](Armour.shader#L227) 与 [StudioStrips](Armour.shader#L241) |
| 选「花纹衣袖」，把「纹样着色」从白色改成橙色，切换「织物分区」和「底色」 | 「底色」局部变色，分区图不变。RGB 对应 A、B、C 三个原始遮罩。A 区的染色还受底图 R 通道影响 | [BuildArmourSurface](Armour.shader#L181) 中的 `motifWeight` |

「表面参数」对衣料和甲片显示金属响应、粗糙度、局部可见度。毛发则显示覆盖、流向扰动和环境可见度。切换到「环境遮挡」看到的是顶点色 R，越亮表示越少被遮挡。

## 读懂一层织纹

先在 [资源索引](../CaptureIndex.csv) 按部件查材质，再到 Inspector 观察贴图槽。以三个真实材质为例。

| 材质 | 绘制编号 | 织纹设置 |
| --- | --- | --- |
| [IndigoJinbaori](../Materials/Cloth/IndigoJinbaori.mat) | 134 | 三层，A、B、C 按主 UV 分别平铺 6、10、6 次 |
| [BrocadeSleeves](../Materials/Cloth/BrocadeSleeves.mat) | 99 | 三层，C 的矩阵将 (u, v) 变成 (−16v, 16u)，图案旋转了 90° |
| [Hakama](../Materials/Cloth/Hakama.mat) | 101 | 两层，跳过 C |

[SampleYarn](Armour.shader#L154) 先从主 UV 读取区域遮罩，再用 [Tile](Armour.shader#L121) 计算重复纹理的坐标。以 A 层为例，`_RegionA.r` 决定覆盖范围，`_WeaveA.rgb` 的平均值控制明暗，`_NormalA.rg` 控制微表面倾斜，`_FinishA.r` 调节粗糙度。

[BlendYarn](Armour.shader#L136) 依次把 A、B、C 混入中性初值，后面的层可以覆盖前面的层。假设 A 遮罩为 0.8，B 为 0.5，C 为 0，最终明暗由 10% 中性值、40% 的 A 和 50% 的 B 组成。这里不能简单地把遮罩归一化后加权。

**手算一次粗糙度。** 阵羽织的材质基值为 0.39。假设该像素 `finish = 0.7`、`yarn.finish = 0.6`，得到 `0.39 + (0.7 − 0.5) × 0.43 + (0.6 − 0.5) × 0.16 = 0.492`。滑块先偏移材质基值，片元着色器再叠加两项纹理细节，最终限制在 0.13 至 0.93。

## 法线为什么要单独解码

`BC5` 描述两个通道怎样压缩。还原向量时，还要知道作者用什么方式把方向写入这两个通道。对照 [UnpackRelief](GosakuStudio.hlsl#L85) 与 [射雕的 DecodeNormalRG](../../ShediaoLogin/Shaders/PortraitLighting.hlsl#L52)，取相同的 RG = (0.75, 0.5)，法线强度取 1。

| 步骤 | 吾作的铠甲 | 瑞鹤仙 |
| --- | --- | --- |
| 映射到 −1 至 1 | (0.5, 0) | (0.5, 0) |
| 恢复 XY | 带符号平方得到 (0.25, 0)，再取半和与半差，得到 (0.125, 0.125) | 直接用 (0.5, 0) |
| 恢复 Z | 1 − 0.125 − 0.125 = 0.75 | √(1 − 0.5²) ≈ 0.866 |
| 后续处理 | 织线取 XY/Z，斜率为 (1/6, 1/6)。主法线则在合成时归一化 | 单位向量与绣线法线合成 |

为什么平铺图案转过 90° 后还要转斜率？贴图坐标决定去哪里采样，向量方向决定光往哪里反射。衣袖 C 层先旋转采样坐标，再把斜率转回底布的切线坐标系。否则看起来花纹已经转向，反光却仍沿原方向走。

## 怎样区分高光、绒光和曝光

在 [阵羽织材质](../Materials/Cloth/IndigoJinbaori.mat) 中，`_Glint` 为 0.72，`_Sheen` 为 0.27。面板里的「镜面反射」和「掠射角光泽」是倍率。设为 1 会沿用材质的原始数值，设为 0 才会关闭对应项。「粗糙度偏移」采用加法，因此复位值为 0。

- 选择「实时光照」，单独把「镜面反射」调到 0。主光高光和两条模拟柔光箱反射一起消退，绒光仍在。
- 恢复镜面反射，把「掠射角光泽」调到 0，转动人物观察轮廓。代码中的 `fuzz` 同时受纤维方向与观察角度影响。
- 切换「原机位」和「实时光照」时保持相同的角度与曝光补偿。背面几乎看不到两者的区别，因为参考曝光会随转身衰减。按 **1** 回到初始构图最容易比较。

## 从表面到屏幕

`LightMode` 标为 `SRPDefaultUnlit` 是为了选择 URP 的绘制通道。这个 Pass 自己执行光照计算，主光参数由 [GosakuStudio.BeginView](../Runtime/GosakuStudio.cs) 传入。

1. [FrameNormal](GosakuStudio.hlsl#L94) 用网格的切线、法线和切线符号构造世界空间基底。甲片与布料的光照都使用这里的世界法线。
2. [StudioLight](Armour.shader#L255) 将编码底色转到线性空间，分别计算漫反射、主光高光、两条模拟柔光箱的反射和纤维绒光。顶点色 RG 表示环境与近场可见度，B 偏向天空，A 偏向烘焙时的主光方向。转动灯光不会重新烘焙这些通道。
3. [StudioGainStops](Armour.shader#L299) 根据部件编号和世界法线查询方向响应。左、右两格分别用于非金属和金属，`_Environment` 控制增益强度。转身时依然有效。
4. [FinishSurface](GosakuStudio.hlsl#L135) 选择最终输出。只有「原机位」会运行 [Reproject](GosakuStudio.hlsl#L110)，用参考坐标、深度和观察角度筛选曝光增益。「实时光照」会跳过这一步，仍保留上一步的方向响应。
5. [Inventory](Inventory.shader#L44) 在摄影棚缓冲中混合预乘 UI，[Resolve](Resolve.shader#L29) 累积子像素样本，[Display](Display.shader#L43) 在最后的 Canvas 中处理显示转换。材质通道预览会绕过 Rec.709 曲线。

想继续看不同材质，可以按 **5** 对照 [Horsehair 的双重高光](Horsehair.shader#L43)，再按 **6**、**M** 对照 [Maples 的叶片光照](Maples.shader#L40) 和 [AutumnStudio 的原机位背景](AutumnStudio.shader#L45)。最后回到 [瑞鹤仙的刺绣分层](../../ShediaoLogin/Shaders/README.md)，比较两种做法如何保持大褶皱与细织纹。
