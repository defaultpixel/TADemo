# 赤兜守夜人 · Red Vigil

打开 [RedVigil.unity](RedVigil.unity) 后在 Game 视图查看。按 Play 进入交互展示。场景保留简单的暗色背景、地面和照明，没有角色选择界面。

| 操作 | 功能 |
| --- | --- |
| 鼠标左键拖动 | 水平转动展台，竖向调整俯仰 |
| 滚轮、右键或中键上下拖动 | 缩放、上下移镜 |
| 空格 | 开始或暂停自动转动 |
| 1、2、3、4 | 正面、叠片肩甲一侧、背面、小肩甲一侧。Home 也可复位 |
| 5、6、7 | 面甲、战袍与腰饰、披风与背锤 |
| 触屏 | 单指拖动旋转，双指缩放或上下平移 |

## 模型和源文件

- [预制体](Prefabs/RedVigil.prefab) 只含角色。整体以脚底为原点，高约 1.95 米，朝本地负 Z。拖进其他场景可单独用。
- [FBX](Models/RedVigil.fbx) 包含 29 个可分别显隐的网格，共 586,600 个三角形。按序号区分内衬、衣片、甲胄和武器。L 和 R 以角色自身为准。背锤由 21、22 两件组成。
- [Blender 源文件](Source~/RedVigil.blend) 使用 Blender 5.2.3 LTS 保存，含分组、内嵌贴图、Principled 材质和独立灯光。Source~ 目录由 Unity 忽略，可在文件管理器中打开。若修改后重新导出，只选角色集合中的网格，并保留网格名称、材质槽名、两套 UV、自定义法线和顶点色。Blender 灯光和着色与 Unity 有差异，展示效果以 Unity 为准。
- 本静态高模按用户提供的正面、背面和两个侧向截图重建。藏在兜帽内的面部和盔甲内的人体未制作。披风折返、锤具固定、不可见接缝等按外观推断。没有绑定、动画、布料解算、碰撞器或游戏用 LOD。

## 材质与着色

[表面着色](Shaders/VigilSurface.hlsl) 与 [ShaderLab](Shaders/VigilSurface.shader) 在 URP 下工作。角色的 32 个材质共用一套着色器。主要使用方向光、GGX 高光、程序化灯箱反射及顶点遮蔽。把预制体移到其它环境时可减小 Window reflections，再根据场景主光调整。

| 数据 | 含义 |
| --- | --- |
| UV0 / Surface | 按表面尺度平铺金属、锁环、织物、皮革、绗缝等微结构 |
| UV1 / Heraldry | 独立定位每块衣片上的图案。重导入时关闭 Generate Lightmap UVs，以免覆盖 |
| 顶点色 Visibility | R 是整体装配时烘焙的环境可见度，G 是局部缝隙可见度。移除相邻装备时可以降低 Baked occlusion |
| Surface 贴图 | RG 为切线空间法线的 XY 分量，B 为明暗变化，A 为粗糙度变化 |
| Applique 贴图 | RG 为针脚法线 XY，B 为纱线明暗，A 为绣线覆盖率 |
| Wear 贴图 | 低频斑驳、微小斑点、氧化和磨亮区域 |

这些贴图使用线性采样，请保持 sRGB 关闭并保留 Alpha。想单独观察刺绣，可将 [双狮](Materials/Azure.mat)、[枝纹](Materials/Cloak.mat)、[胸前绗缝](Materials/Kersey.mat) 或 [兜帽织带](Materials/Braid.mat) 的 Embroidery amount 在 0 和 1 间切换。锁环来自 [锁甲](Materials/Mail.mat) 的法线和明暗结构，面甲卷纹、铆钉和甲片边缘属于实体网格。

## 展示设置

[镜头控制](Runtime/RedVigilViewer.cs) 位于场景中的 Portrait 相机。[局部超采样](Runtime/PortraitSampling.cs) 在桌面播放时按两倍宽高渲染到临时目标，以四个样本合成一个屏幕像素。可以关掉该组件节省显存。默认在移动设备和临时目标超过一千万像素时使用直接渲染。独立角色预制体不包含镜头、灯光、渲染目标和控制脚本。
