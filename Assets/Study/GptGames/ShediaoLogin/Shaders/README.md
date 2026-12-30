# 一朵绣花为什么会在光下浮起来

打开 [ShediaoLogin.unity](../ShediaoLogin.unity)，用 **Tools → 射雕登录界面 → 服装预览** 选中控制器。进入 Play Mode，点击 Game 窗口，按 **4** 看胸前花纹和腰带。在 Inspector 里勾选「临时调整材质」，先把「原机位光照校准」调到 0。这样能直接看到材质对光线的响应。按 **1** 可以复位。

**先读 [Brocade.shader 的 Frag](Brocade.shader#L217)**。沿着 `stitch` 找到它影响的四项结果，再回头读每个函数。这里的前向着色器针对截帧重建。原版主衣在一次绘制中写入七个颜色目标，当前实现直接输出着色后的颜色和覆盖率。

## 先做三个小实验

每轮只改一个值，观察完把它调回原值。切换通道可用面板或 Tab，回到「着色」能看到最终合成。

| 操作 | 先看哪里 | 再查哪段代码 |
| --- | --- | --- |
| 在机位 4，把「刺绣覆盖」从 1 降到 0 | 「刺绣遮罩」变黑。对照「底色」和「世界法线」，绣线的颜色与凸起一起消失 | [Frag](Brocade.shader#L217) 中的 `stitch` 和 [BuildSilkNormalTS](Brocade.shader#L107) |
| 恢复刺绣，把「织纹法线」从 1 降到 0 | 底布的微小起伏减弱，绣线起伏仍在。「粗糙度」中的纹样也会保留 | 对照 [BuildSilkNormalTS](Brocade.shader#L107) 与 [EvaluateSilkRoughness](Brocade.shader#L141) |
| 按 **5**，把「薄纱与披帛透明度」从 1 降到 0.3 | 看袖口、披帛的边缘和交叠处，主衣仍然不透明 | `Frag` 开头的裁剪与结尾的覆盖率，另看 [薄纱内面](../Materials/Silk/Gauze_Inside.mat) 和 [外面](../Materials/Silk/Gauze_Outside.mat) 的渲染状态 |

颜色、法线和粗糙度都能产生花纹。判断它来自哪里时，先用通道把这三种贡献拆开。数值通道跳过了泛光和调色，但薄纱仍会与背景混合。

**为什么调法线时，「底色」里的薄纱边缘也会变？** 看 `Frag` 末尾的 `_Grazing × (1 − NdotV)²`。法线变化会改变观察角度项，继而改变覆盖率。用同一个机位复测时，只显示不透明主衣，或者在薄纱上把 `_Grazing` 临时设为 0，切换织纹法线前后的底色和粗糙度图就会一致。初学时可以直接挑主衣上没有薄纱遮挡的区域观察。

## 沿一条绣线追踪数据

[主衣材质](../Materials/Silk/Brocade.mat) 对应 [索引](../CaptureIndex.csv) 的事件 3986。顶点程序 [Vert](PortraitLighting.hlsl#L33) 将 UV0 和 UV1 合进同一个 `float4`，于是同一个像素可以分别采样底布和绣花。UV2 另存原机位投影信息。

| 来源 | 读取内容 | 用途 |
| --- | --- | --- |
| UV0 · `_Silk`、`_SilkNormal` | 底色 RGB、覆盖率 A、法线 RG | 布料的轮廓、底色和大褶皱 |
| UV0 · `_Surface`、`_Specular` | 前者 R 为粗糙度、B 为底布反射遮罩，后者 RGB 为 F0 | F0 表示正视表面时的镜面反射率 |
| UV1 · `_Embroidery`、`_ThreadNormal` | 绣线 RGB、覆盖率 A、法线 RG | `stitch = _Embroidery.a × _EmbroideryWeight`，同一权重也用于下面的镜面参数 |
| UV1 · `_ThreadSpec` | RGB 为绣线 F0，A 为绣线粗糙度 | 让高光沿花纹变化 |
| UV0 · `_Regions` | R、G、B、1−A | 控制四个织纹区域，反转 A 后再参与运算 |
| UV2 · `_Irradiance` | RGB 为对数光照增益，A 为参考深度 | 仅用于原机位校准 |

**手算一个像素。** 假设绣花贴图 A 为 0.8，覆盖滑块为 0.75，得到 `stitch = 0.6`。若底布粗糙度取 0.7，绣线取 0.3，第一次混合得到 `0.7 × 0.4 + 0.3 × 0.6 = 0.46`。这还只是中间值。随后织纹的影响会乘 `1 − stitch`，最后再加粗糙度偏移并限制在 0.04 至 1。

在这个例子里，如果底布 A 为 0.2，薄纱裁剪前的覆盖率会升到 0.68。主衣仍使用原来的 0.2，低于 0.3333 时会被裁掉。两种面料共享同一个函数，区别来自材质的 `_Sheer` 分支。

## 怎样读织纹法线

1. [DecodeNormalRG](PortraitLighting.hlsl#L52) 把 RG 从 0 至 1 映射到 −1 至 1，再按单位球恢复 Z。RG 为 (0.5, 0.5) 时得到平坦法线 (0, 0, 1)。
2. [BlendSilkNormalsTS](Brocade.shader#L84) 合成底布与绣线的切线法线。TS、WS、OS 分别表示切线、世界、模型空间。只有将法线和光线放进同一空间，点积才有意义。
3. [SeparateRegions](Brocade.shader#L91) 按优先级扣除重叠。假设采样值是 (0.8, 0.3, 0, 1)，反转 A 后是 (0.8, 0.3, 0, 0)，分区显示的权重就是 (0.5, 0.3, 0, 0)。法线方向使用顺序混合，法线强度还要考虑每张织纹图的 A。
4. [ToWorldNormal](PortraitLighting.hlsl#L59) 以切线 T、副切线 B、法线 N 为基向量合成世界法线。内外两面最后乘不同的方向符号。

`_Fabrics` 是从原数组选出的 12 张切片。改平铺密度前，先确认修改的是哪一组。

| 当前切片 | 原数组层号 | 用途 |
| --- | --- | --- |
| 0–3 | 144、138、145、166 | 织纹法线 RG 和强度 A |
| 4–7 | 146、141、142、143 | 主衣粗糙度纹样 A |
| 8–10 | 137、136、140 | 薄纱粗糙度纹样 A，G 区与 B 区共用第 9 层 |
| 11 | 178 | 摄影棚 RGBM 反射，A 为亮度乘数 |

## 顺着高光看一次点积

在 [ShadeSilk](Brocade.shader#L175) 中，N 是世界法线，L 是指向主光的方向，V 是指向相机的方向，H 是 L 与 V 相加后归一化的半程向量。把这些量放在同一个空间再看下面三个问题。

| 想解释的现象 | 对应量 | 在画面上怎么找 |
| --- | --- | --- |
| 哪一侧朝向主光 | N·L | 看左右袖上大范围的明暗变化 |
| 直接高光可能落在哪里 | N·H 和粗糙度 | 找朝向 H 的绣线，降低粗糙度会让峰值更集中 |
| 哪些地方接近侧视 | N·V | 越接近 0，纱边越容易被掠射覆盖项加厚 |

## 从光照读到屏幕

- [ShadeSilk](Brocade.shader#L175) 把漫反射、直接高光和两次摄影棚反射相加。直接高光在 [EvaluateDirectSpecular](PortraitLighting.hlsl#L69) 内已乘过 N·L。环境反射按观察空间法线查图，粗糙度控制采样的 mip 层级。
- [ApplyStudioLighting](PortraitLighting.hlsl#L86) 在实时光照之后校准曝光。深度不匹配或人物转向时会衰减。对比原构图和人物机位时，[控制器](../Runtime/ShediaoStudy.cs) 还会切换主衣上的双鹤投影。
- [InspectSilk](Brocade.shader#L197) 选择调试输出。面板的刺绣、粗糙度、织纹分区对应 `_Probe` 的 5、6、7。3 和 4 留给校准使用。
- [Portrait](Portrait.shader#L110) 与服装共用法线和直接高光，另处理皮肤、眼睛和鹤羽。[SilkStage](SilkStage.shader#L50) 还原纸面和云月等背景层。
- [ShediaoSampling](../Runtime/ShediaoSampling.cs) 和 [SampleResolve](SampleResolve.shader#L29) 累积不同采样位置的 HDR 颜色。[Presentation](Presentation.shader#L55) 复用 mip 链做锐化和泛光，[StudioDisplay](StudioGrade.hlsl#L11) 查 32³ 调色表，[Interface](Interface.shader#L70) 再画字形和图标。

接下来可以对照 [GhostOf 的法线与分层](../../GhostOf/Shaders/README.md)。尝试用同一个 RG 值代入两套法线公式，看看为什么它们不能互换。
