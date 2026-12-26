# 子午线 07 · 冰原中继站

原创第一人称科幻射击练习，Unity 6000.7.1f1、URP 17.7、Input System。双击 Meridian.unity，按 Play，再单击游戏画面锁定鼠标。Windows 版运行 Meridian.exe，须保留旁边的 Data 和 DLL 文件。操作面向键鼠。

## 战斗目标

守住中继站，击退三轮共 16 台入侵机甲。首轮从空中和地面接敌，第二轮有多路增援，末轮出现重装首领与护卫。红色核心受到更高伤害。利用货箱躲开橙红色脉冲弹。脱离伤害 3.5 秒后开始恢复护盾和生命。

| 输入 | 功能 |
| --- | --- |
| WASD / 鼠标 | 行走 / 转向 |
| Shift + W / 空格 | 冲刺 / 跳跃 |
| 左键 / 右键 | 步枪按住连射，手炮单击发射 / 按住开镜 |
| 1 / 2 / 滚轮 | 1 选择 K–37「隼」步枪，2 选择 C–8「彗星」手炮，滚轮切换。两把枪分别保留弹量 |
| R | 换弹，打空自动装填。切枪可中断换弹。结算后按 R 重新部署 |
| Q | 向准星方向抛出电浆手雷。撞到敌人立即引爆，撞上掩体短暂反弹再爆炸。冷却 6 秒 |
| F | 风暴过载。开场满能量，持续 4 秒，期间减伤。每 0.25 秒自动锁定周围 32 米内最近的至多 3 名无遮挡敌人，可以攻击身后目标。大招期间允许瞄准、开火、换弹、切枪和使用手雷。随时间和击破充能，首领出场时补满 |
| V | 全身装甲展示。按住左键拖动旋转，滚轮缩放。再按 V 或 Esc 返回。查看时战斗和技能倒计时暂停 |
| Esc | 暂停并释放鼠标，再按或单击画面继续 |

## 武器

- K–37「隼」自动步枪。每匣 32 发，命中机身造成 31 点伤害，核心 59 点。换弹 1.46 秒。
- C–8「彗星」半自动手炮。每轮 8 发，命中机身造成 108 点伤害，核心 228 点。每次单击发射一次，最短间隔 0.34 秒。换弹 1.68 秒。枪尾琥珀灯显示剩余弹药。
- 白色和金色数字分别代表普通命中和核心命中。紫色数字来自自动电弧。大招激活时，左下角出现剩余时长。

## 目录

- Meridian.unity 保存地形、天空、光照、后处理、碰撞、武器和开局敌人。进入 Play 后由 Meridian 脚本实例化敌人。
- Resources/Meridian07/Comet.prefab 是手炮预制体，进入 Play 时挂在玩家相机下。Storm.prefab 是风暴过载的悬浮发射器。CometReport、CometSpin、CometLock 分别为射击、转轮、闭锁音效。
- Scripts 包含输入、弹道、命中、敌人行为、动态网格、HUD 和音频控制。Inspector 中的 Sensitivity 可调整鼠标灵敏度。
- Kestrel 和 Cell 是脉冲步枪及电池。进入战斗时，Suit.cs 会隐藏旧 Gauntlet，挂上 Forearm、Palm 和 Capsule。Vanguard 是装甲展示使用的全身模型。第一人称战斗显示持枪手和护臂。
- Prefabs 下的 Hunter、Warden、Bastion 分别是侦察机、四足机甲、重装首领，使用 Blender 制作的新网格。Sentinel.cs 控制翼片、头部跟踪、蓄力、开火、受击和倒地。地面单位采用两段式腿部逆向运动学，在世界坐标中记录足端落点。
- Models/Sable 系列使用每个部件独立的关节和刚性蒙皮。Foundry 材质共用一组带金属度、光滑度、法线和自发光的装甲贴图。Blender 源文件另附，运行无需安装 Blender。
- Cinders.cs 和 Shaders/Cinder 处理枪口焰、命中碎片、爆炸烟尘和落地冲击环。IonEffects.cs 将同帧的电弧、弹道和蓄力光束合成一张动态网格。
- Shaders/Horizon 负责行星、环带、太阳和大气。Shaders/Ion 用于电弧、能量脉冲、冲击波和雪粒。PBR 材质使用 URP/Lit，遮罩图的 R 为金属度、G 为环境遮蔽、A 为光滑度。
- 资源直接保存在当前目录，不需要导入其他示例工程。未改变原工程的启动场景或 Project Settings。

## 美术与声音来源

- Mint CC0 模型，经过坐标、法线、材质转换和局部改装。https://mint.gg/free-3d-models/collection/robots-and-mechs 及 https://mint.gg/free-3d-models/collection/sci-fi-and-space
  - Ray / [Sci-Fi Energy Blaster Pistol](https://mint.gg/free-3d-models/sci-fi-energy-blaster-pistol)，手炮基础模型与贴图。另制转轮、瞄具、枪尾弹量指示器和护手。
  - 以下三个条目对应保留的旧版敌方模型资源。当前预制体改用 Sable 系列。
  - Hunter / sci-fi-hover-drone
  - Warden / spider-tank-mech
  - Bastion / heavy-combat-mech
  - 场景道具包括以下资源。
  - Pillar / sci-fi-tech-pillar
  - Helix / sci-fi-reactor-core
  - Barrel / sci-fi-fuel-barrel
  - Dish / sci-fi-antenna-dish
  - Casket / sci-fi-cargo-crate
  - Landing / sci-fi-landing-pad
  - Ferry / sci-fi-fighter-spacecraft
  - Generator / sci-fi-power-generator
  - Relic / alien-crystal-cluster
- Poly Haven（CC0）提供 snowy_hillside_02、snow_04、aerial_rocks_04、metal_plate、corrugated_iron、rock_07。https://polyhaven.com/license
- Kenney（CC0）提供 Sci-Fi Sounds 与 Impact Sounds。使用原始音效片段剪辑和混音。https://kenney.nl/assets/sci-fi-sounds 及 https://kenney.nl/assets/impact-sounds 。素材索引 https://github.com/Mcamento8/open-game-sfx-index
