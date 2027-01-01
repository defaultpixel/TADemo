# 演武场 · Motion Atlas

打开同目录的 `AnimationGallery.unity`，切到 **Game** 视图并按 **Play**。先点角色脚下的名牌，看到它变成金色后，再点左下角的 **动作库**。选中一个动作，另两人会接着播放自己的动作。

| 位置 | 角色 | 初始动作 | 源片段 |
| --- | --- | --- | --- |
| 左 | 旅剑士 Rowan | 普通三连击 | `Sword_Regular_Combo` |
| 中 | 游侠 Rhea | 持盾警戒 | `Idle_Shield_Loop` |
| 右 | 兜帽守卫 Cairn | 提灯待机 | `Idle_Lantern_Loop` |

[查看 Unity Game 视图实录](Preview~/Trio.webp)

## 怎样对比一个动作

1. 点击旅剑士的名牌，按空格暂停。拖动进度条或用逗号、句号逐帧查看挥剑、命中和收招。
2. 切到 **同步**，三个人会从选中角色的当前帧开始做同一招。切回 **独立**，原来的三个动作和各自进度都会恢复。
3. 选择「突进斩」，打开 **根运动**。镜头会先让你看清角色离开地面标记，再跟随角色。右下角的米数是相对起点的位移长度。独立模式下只跟随一个人，回到同屏时恢复原地播放。若想三人一起移动，先切到同步。
4. 选「移动」下的「滑铲」或「战斗」下的「重剑连击」，拖动角色横向旋转，观察侧面步幅。双击舞台空白处可还原视角。

## 操作

| 操作 | 按键或手势 |
| --- | --- |
| 打开或关闭动作库 | Tab |
| 选人、单人查看 | 独立模式下单击名牌选中，双击进入单人。同步模式下单击即可进入单人 |
| 单人、同屏 | 1、2、3 查看指定角色，0 回到同屏 |
| 独立 / 同步 | G |
| 上一个 / 下一个动作 | ← / → |
| 全部暂停 / 播放 | 空格 |
| 定位当前动作 | 拖动进度条，或用逗号、句号退进一帧。定位会暂停播放 |
| 原地 / 根运动 | R |
| 循环、倍速 | L 开关循环，S 轮换 0.25×、0.5×、1×、1.5× 和 2× |
| 观察视角 | 横拖旋转，滚轮缩放，Home 复位 |
| 隐藏 / 显示控制面板 | H 或右上角眼睛按钮 |
| 返回 | Esc 关闭动作库、恢复界面、退出单人或重置视角 |

先点一下 Game 视图再用快捷键。小窗口下可以将鼠标移到 Game 视图后按 Shift + 空格放大。选动作、切换视图和拖动进度条也可用屏幕按钮完成。运行时的临时选择会在退出 Play 后还原。

## 从哪里读代码

- `Runtime/MotionGallery.cs` 里的 `Performer.Bind` 把一个 Humanoid 片段接到一个 Animator。每个演员都有独立的 PlayableGraph。独立模式推进三个时钟，同步模式只推进一个共用时钟。查找 `Advance`、`Pick` 和 `SetIndependent` 即可看到切换流程。
- `MotionConsole.cs` 更新动作库、时间轴和名牌。`MotionPad.cs` 接收点击与拖动，`AtlasMark.cs` 绘制图标。
- 场景的 `01   Motion Atlas` 上保存着动作对照表。想改启动动作，在不运行时修改各个 `Cast → Track → Index`，索引等于动作库编号减一。初始时间在同一项下的 `Seconds`。下次按 Play 时生效。
- 42 个动作包括战斗 16、移动 10、交互 13、僵尸 3。另有一对 `A_TPose` 参考姿势，从动作库右上角打开，不参与前后切换。原地和根运动分别引用 `UAL2_Standard.fbx` 和 `UAL2_Standard_RM.fbx`。待机等片段在根运动模式下仍可能没有明显位移。
- 道具按动作自动切换，包括剑、盾、斧和灯。开宝箱、攀爬等交互只展示人体动作，场景没有为每个片段摆放交互对象，也没有额外的 IK 或命中判定。

## 素材

角色位于 `Assets/Import/Animations/Characters`。三个 FBX 由 Quaternius 的 [Universal Base Characters](https://quaternius.itch.io/universal-base-characters) 男女基础模型和 [Modular Character Outfits – Fantasy](https://quaternius.itch.io/modular-character-outfits-fantasy) 免费服饰组合而成。旅剑士和守卫使用相同的男性基础体型，服装、配色和头部装扮不同。原始授权见 `Characters/Credits`。角色、服饰和原项目中的 Universal Animation Library 2 标准版动画均为 CC0。

场地、武器、控制面板和 URP 材质为本场景制作。远山背景为生成的静态图像。界面使用 [Noto Sans SC](https://fonts.google.com/noto/specimen/Noto+Sans+SC) 的精简子集 Cloudsea Sans 和 [Barlow Condensed](https://fonts.google.com/specimen/Barlow+Condensed)，授权文本位于 `Art/Fonts`。需要新增中文时，留意子集是否包含相应字形。

