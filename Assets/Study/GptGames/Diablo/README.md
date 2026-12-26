# 灰烬圣所 · Ashen Vault

Unity 6000.7.1f1，URP 17.7，Linear 色彩空间，Input System。此目录的资源可在 TADemo 中直接运行。请双击 AshenVault.unity 后点击 Play。若当前 Scene 视图停在远处，可在层级面板中选中 07  Encounter 并按 F，或直接查看 Game 视图。

## 操作

- WASD 移动，鼠标瞄准，滚轮拉近或拉远镜头。移动或攻击开始战斗。
- 按住左键或 J 连续横扫和回扫。盾兵正面格挡会减少横扫伤害。
- 右键或 Q 施放先祖之锤，前摇 0.48 秒，冷却 3.2 秒。落点在身前 1.69 米处，击退并打断普通敌人。
- 空格闪避。R 重开当前挑战，无需重新载入场景。
- 横屏触控可用左侧方向区移动，右侧攻击、重锤和闪避。触屏会自动朝向最近的存活敌人。
- 4 个盾兵和 2 名弓手全灭后恢复 75 点生命并重置重锤冷却。随后恶魔首领进场，半血后加速。红圈为近身或范围攻击预警，蓝线是弓手的瞄准线。

## 战斗表现更新

- 24 个动作片段按每秒 60 个采样点重新烘焙。调整了挥锤加速、落点与回收阶段的速度曲线，处理了跑步循环接缝。普攻命中沿挥动方向推进，重锤伤害在落地后 0.115 秒内扩展至半径 1.64 米。普通攻击、重锤、闪避分别保留 120、180、160 毫秒的输入。
- 10 个战斗音效用本项目已有的 Kenney 音频重新剪辑和混音。横扫挥空只有挥动声，格挡和命中分别触发。重锤的近距离冲击和低频尾音合为一段，碎石层延后 88 毫秒。脚步与跑步相位同步。
- VaultImpact.cs 将锤迹、尘浪、火星、地裂和首领预警写入一张动态网格。Trail 材质使用 Impact.shader 和线性遮罩 Fracture.png。R 是裂隙，G 是热晕，B/A 是两组扰动数据。地裂余烬持续约 2.55 秒。Cinders.shader 负责火盆、余炭和蓄力锤头的半透明外层。

## 编辑

场景中的 Ashen Vault 对象保存角色、镜头、特效材质和音频引用。07  Encounter 下的顺序是野蛮人、四名盾兵、两名弓手、恶魔。第 8 个角色在开局隐藏。调节角色出生点可以直接移动实例。拱廊、石地、祭坛、火盆、灯光都已保存进场景。场景不会替换工程的默认启动场景、渲染管线或构建列表。

四套角色骨架、蒙皮数据和 24 段动画已转换为原生 Mesh、Prefab 和 AnimationClip。动画使用 Unity Animation 组件，通过代码控制片段时间和权重。这些片段绑定各自的自定义骨架。战锤挂在野蛮人 root/haft 子节点。双手的握点已烘焙进动画。弓身和弓弦为一体网格。

PBR 目录的 Mask 贴图 R 为金属度、G 为环境遮蔽、A 为光滑度。Materials 使用 URP Lit。Lighting 保存教堂 HDRI 和后处理配置。场景特效均为 Unity URP 实现。

## 资源来源

- Mint 免费模型库，CC0。https://mint.gg/free-cc0-3d-models
  barbarian-warrior-character、armored-skeleton-knight、skeleton-archer、armored-demon-lord、war-hammer。模型经清理、添加蒙皮和骨骼后转换。
- Kay Lousberg 的 KayKit Adventurers 1.0，CC0。https://github.com/KayKit-Game-Assets/KayKit-Character-Pack-Adventures-1.0
  原文件 Characters/gltf/Barbarian.glb，版本 672074b73ba276876a19e8816ecdc5241817ab47。双手挥砍、跑步、闪避、受击、格挡、施法和倒地动作按四种角色重新定向。
- Poly Haven，CC0。https://polyhaven.com/license
  monastery_stone_floor、medieval_blocks_02、rocky_gravel、gothic_statue、rock_07、namaqualand_stones_01、kite_shield、ornate_medieval_mace、ornate_war_hammer、sepulchral_chapel_basement。
- Kenney Impact Sounds、RPG Audio、Sci-Fi Sounds，CC0。15 个音效以 48 kHz 单声道 WAV 保存。来源索引 https://github.com/Mcamento8/open-game-sfx-index/blob/main/SOURCES.md