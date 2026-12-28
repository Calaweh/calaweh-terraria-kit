# 其他模组的技术研究：特效与独特设计

依据：直接阅读公开源代码（2026 年 8 月到 10 月的版本），没有下载图片，也没有在游戏里运行它们。标“推断”的是我的判断，其余都能在代码里找到。

| 模组 | 看什么 | 许可证 | 我们能做什么 |
|---|---|---|---|
| 星光之河 Starlight River | 渲染、场景、Boss 演出 | GPL-3 | 学做法。抄代码的话，我们的模组也必须用 GPL 开源 |
| Calamity | 大量特效的管理、数值、地图 | 专有 | **只学思路，代码和素材都不能用** |
| Luminance（前置库） | 特效工具箱、状态机 | MIT | 可以直接用或引用，保留版权声明 |
| Infernum | Boss 编排、多人同步 | MIT | 同上 |

## 一、先看结论

1. **它们好看，主要不是因为图多，而是有一条合成流水线：** 先画到看不见的画布，缩小成像素，再描边、上色、打光，最后贴回屏幕。
2. **两个模组独立做出了同样的四件基础工具：** 像素化画布、拖尾网格、融合球、粒子管理。这四件就是我们缺的地基。
3. **独特感来自“一个区域或 Boss 配一套专属规则”，** 不是数值更大。
4. **我们现在只有原版粉尘、残影和逐帧图。** 着色器已验证可行：我自己写的一个小着色器，用 Windows 自带的编译库就编译成功，不用装东西；还没有放进游戏运行。

## 二、特效是怎么做的

### 1. 像素化画布（最值得先做）
- 问题：旋转、缩放和着色器会产生细碎的小像素，和 2×2 的像素画不搭。
- 做法：把特效先画到半尺寸的画布，再放大 2 倍，用最近邻采样。
- 星光之河分 6 个层次（物块下、怪物下、弹幕下、玩家上等），还能把颜色**限制在一个调色板里**，所以特效和手绘图像同一套颜色。
- Calamity 分 9 个层次，物体实现一个接口就会自动进入正确的层。
- 来源：[星光之河](https://github.com/ProjectStarlight/StarlightRiver/blob/d367416/Core/Systems/PixelationSystem/PixelationSystem.cs)、[Calamity](https://github.com/CalamityTeam/CalamityModPublic/blob/1a8cebd/Graphics/Primitives/PrimitivePixelationSystem.cs)

### 2. 拖尾网格
- 记录最近的位置，用平滑曲线连起来，展开成一条带子，再贴上会流动的噪声图。
- 每条拖尾只需要三样：**宽度怎么变、颜色怎么变、用哪个着色器。** Calamity 有 122 个文件用同一个函数，星光之河有 88 个。
- Calamity 所有拖尾共用一个缓冲区，注释提醒不要超过 100 个点。
- 来源：[Calamity](https://github.com/CalamityTeam/CalamityModPublic/blob/1a8cebd/Graphics/Primitives/PrimitiveRenderer.cs)、[星光之河](https://github.com/ProjectStarlight/StarlightRiver/blob/d367416/Core/PrimitiveDrawing.cs)

### 3. 融合球（液体、血、烟、虚空）
- 把很多圆形画到同一张画布，再给**整体**描边和填纹理，圆就融成一团，看起来像液体。
- 没有东西要画时，整套跳过，不耗性能。
- 来源：[星光之河](https://github.com/ProjectStarlight/StarlightRiver/blob/d367416/Core/Systems/MetaballSystem/MetaballActor.cs)、[Calamity](https://github.com/CalamityTeam/CalamityModPublic/blob/1a8cebd/Graphics/Metaballs/MetaballManager.cs)

### 4. 粒子管理
- Calamity 约有 118 个粒子文件，代码里约 2,500 处生成粒子，全部经过一个管理器。
- 关键规则：**有总数上限，玩家可以调；** 满了就丢掉普通粒子，只保留标为“重要”的（例如攻击预警）。
- 按混合方式分批画，减少切换。
- 来源：[粒子管理器](https://github.com/CalamityTeam/CalamityModPublic/blob/1a8cebd/Particles/GeneralParticleHandler.cs)

### 5. 平滑光照
- 原版光照每格一个颜色，大图会有方块感。星光之河把每格光照写进一张小图，在显卡上放大并平滑，再乘到大图上。
- 刷新频率可以在设置里调低。
- 适合我们的巨贝、雕像和拱门。
- 来源：[LightingBuffer](https://github.com/ProjectStarlight/StarlightRiver/blob/d367416/Core/Systems/LightingSystem/LightingBuffer.cs)

### 6. 黑暗
- Calamity 画一张全黑的画布，在光源处加亮，再盖到屏幕上。深渊越深越黑，同时调整水的透光，让该看见的东西仍然看得见。
- 来源：[EnhancedDarknessSystem](https://github.com/CalamityTeam/CalamityModPublic/blob/1a8cebd/Graphics/EnhancedDarknessSystem.cs)

### 7. 动作的“重量感”
- **分段缓动：** Exoblade 的一次挥砍分三段：慢起、猛挥、收尾。中段的角度变化最大。
- **压扁：** 挥动时按角度把剑压扁，平面图就有了立体弧线。
- **绳索物理：** 星光之河的玻璃 Boss，身体是 9 节物理链条，每节贴一张图，所以会自然甩动，不用画很多帧。
- **震屏和运镜：** 重击才震屏；开场时镜头移到 Boss。
- 来源：[ExobladeProj](https://github.com/CalamityTeam/CalamityModPublic/blob/1a8cebd/Projectiles/Melee/ExobladeProj.cs)、[BodyHandler](https://github.com/ProjectStarlight/StarlightRiver/blob/d367416/Content/Bosses/VitricBoss/Misc.BodyHandler.cs)、[CameraSystem](https://github.com/ProjectStarlight/StarlightRiver/blob/d367416/Core/Systems/CameraSystem/CameraSystem.cs)

## 三、独特的设计

### 星光之河：每个区域是一个完整的场景
- **极光水：** 不是原版液体，而是附加在每格上的 1 个字节，再用融合球画出边缘，配流动的极光纹理。水因此成了区域的标志。
- **剖面遮罩：** 建筑外面盖一张大图，玩家走进去才淡出，露出内部。
- **前景层：** 暗角、飘灰、枝叶画在最前面，有纵深感。
- **能力推动探索：** 冲刺、鞭子、提示等能力既用来战斗，也用来解谜。解谜区域禁止挖掘和放置，防止跳过。
- **屏障：** 生命之外的另一层保护。默认吸收一半伤害，5 秒没受伤后开始恢复，每秒 10 点。它有自己的外观和破裂特效。
- **擦弹：** 弹幕从身边擦过会触发效果，奖励冒险。
- **场地就是 Boss 的一部分：** 鱿鱼 Boss 会打乱 4 个平台的顺序，碰到 Boss 本体不受伤，伤害只来自看得懂的攻击。
- 来源：[极光水](https://github.com/ProjectStarlight/StarlightRiver/blob/d367416/Core/Systems/AuroraWaterSystem/AuroraWaterSystem.cs)、[剖面遮罩](https://github.com/ProjectStarlight/StarlightRiver/blob/d367416/Core/Systems/CutawaySystem/Cutaway.cs)、[屏障](https://github.com/ProjectStarlight/StarlightRiver/blob/d367416/Core/Systems/BarrierSystem/BarrierPlayer.cs)、[擦弹](https://github.com/ProjectStarlight/StarlightRiver/blob/d367416/Core/GrazePlayer.cs)、[鱿鱼 Boss](https://github.com/ProjectStarlight/StarlightRiver/blob/d367416/Content/Bosses/SquidBoss/NPCs.SquidBoss.Attacks.cs)

### Calamity：规模大，但有统一的规则
- **怒气和肾上腺素：** 怒气默认持续 9 秒，伤害 +35%。肾上腺素充满需 30 秒，用出后持续 5 秒，伤害 +150%。玩家有自己的爆发节奏。
- **难度改变行为，不只加血：** 有 206 个怪物相关文件会判断“复仇”或“死亡”难度。
- **弹幕阶段：** 至尊灾厄有 5 段弹幕，每段 15 秒，场地有边界，每段开始时 Boss 回到中央。
- **深渊：** 越深越黑，氧气消耗越快，装备决定能下多深。
- **物块融合：** 专门的系统把不同物块的边缘混在一起，减少直线接缝。
- 来源：[数值](https://github.com/CalamityTeam/CalamityModPublic/blob/1a8cebd/Balancing/BalancingConstants.cs)、[至尊灾厄](https://github.com/CalamityTeam/CalamityModPublic/blob/1a8cebd/NPCs/SupremeCalamitas/SupremeCalamitas.cs)、[物块融合](https://github.com/CalamityTeam/CalamityModPublic/blob/1a8cebd/Systems/TileMerging/TileBlendMergeSystem.cs)

### 预警的画法（两边通用）
- Calamity 有 57 个 Boss 或怪物文件带预警，常常是独立的弹幕，伤害为 0。
- 鱿鱼 Boss 的触手预警显示 1 秒；挤压预警显示 3 秒，用红光、边线和流动的箭头同时说明**哪里危险、往哪边推**。

### 多个怪物一起打（和我们的战术直接相关）
- Infernum 的双子魔眼共用一个“攻击同步器”：只有服务器发送，内容是目标、状态、计时和当前攻击，4 个整数共 16 字节。
- 我们的命令是每只怪 3 字节，思路相同，数据更少。
- Luminance 的状态机把“什么时候换状态”和“状态里做什么”分开写，新攻击更容易加。
- 来源：[同步包](https://github.com/InfernumTeam/InfernumMode/blob/399342f/Core/Netcode/Packets/TwinsAttackSynchronizerPacket.cs)、[状态机](https://github.com/LucilleKarma/Luminance/blob/b2468df/Common/StateMachines/PushdownAutomata.cs)

## 四、我们的差距和建议顺序

| 顺序 | 做什么 | 用在哪里 | 效果 | 难度 |
|---|---|---|---|---|
| 1 | 像素化画布 + 拖尾 | 咒术弹、滑翔者俯冲 | 很明显 | 中 |
| 2 | 统一的预警组件 | 法师夹击、小队突袭 | 看得懂、更公平 | 低 |
| 3 | 粒子管理（有上限） | 所有攻击 | 明显，保护帧数 | 低 |
| 4 | 前景层和神殿的黑暗、光束 | 海底神殿、洞穴 | 很明显 | 中 |
| 5 | 平滑光照 | 巨贝、雕像、拱门 | 中 | 高 |
| 6 | 融合球液体 | 气泡门、发光海水 | 区域标志 | 中 |
| 7 | 屏障、擦弹等玩法 | 以后的 Boss | 玩法独特 | 中 |

**建议先做 1 和 2，用“双生法师”做样板：** 咒术弹带流动的紫色拖尾，两侧先出现预警线，再同时发射。改动小，而且一眼能看出差别。

### 自己写还是用 Luminance？
建议**自己写一个小的特效模块**：我们只需要两三样功能，朋友也不用多装一个模组。Luminance 自己也写明，平衡和钩子接口会在 1.4.5 发布后移除。以后需要很多特效时再考虑它。

### 必须守住的限制
- 特效只在玩家的电脑上运行，服务器不处理，不增加网络流量。
- 没有东西要画时，整套跳过。
- 粒子有上限；震屏和闪光可以关掉。
- 目标 144 帧，也就是每帧共 6.9 毫秒。特效总共不超过 1 毫秒（建议值，做的时候再测）。

## 五、没有研究到的
- 没有在游戏里看实际画面，也没有测它们的帧数。
- 图片和音乐没有下载，所以没有分析配色和音效。
- Calamity 公开的代码不一定等于玩家现在下载到的版本。

## 六、会动的平台和齿轮

平台在 Infernum（石巨人战）和星光之河里都有。齿轮谜题在**星光之河**的玻璃神殿。Luminance 是工具库，两样都没有。

### 会动的平台
地图物块固定在格子上，不能平滑移动，所以平台其实是一个**打不死、不伤人、不受重力的 NPC**。每帧做三步：

1. 按速度移动平台。
2. 检查玩家的脚底是否碰到平台顶面，而且玩家正在下落、没有起跳。
3. 如果是，就把玩家放到平台上，下落速度归零，再让玩家跟着平台移动。

| | Infernum | 星光之河 |
|---|---|---|
| 碰撞写在哪里 | 平台自己的 AI 里，很短 | 挂在玩家的碰撞函数上，更完整 |
| 按下键穿过 | 有 | 有，10 帧内不再碰撞 |
| 卡顿时防止穿过 | 用上一帧的位置加大判定范围 | 同样，另外处理了跳帧 |
| 抓钩 | 能抓住，但**只在单人有效**，作者注明多人的问题没找到原因 | 能抓住，并跟着平台走 |
| 多人 | 交给 NPC 自带的同步 | 另外每秒强制同步一次 |

**“动态”来自移动规则，不是碰撞：**
- Infernum：石巨人战每隔约 1.2 到 1.6 秒生成新平台，从场地底部升起，或从两侧横穿；离开场地就消失。
- 玻璃 Boss：平台循环滚动，到顶后回到底部。大师模式站太久会发红、爆炸，然后暂时变成虚影。
- 鱿鱼 Boss：冰平台浮在水面，跟着水位升降，有人踩上去会晃；小冰块站久了会下沉。
- 金色平台：有人站上去才慢慢下降，离开后自动回去，等于电梯。

来源：[Infernum 平台](https://github.com/InfernumTeam/InfernumMode/blob/399342f/Content/BehaviorOverrides/BossAIs/Golem/GolemArenaPlatform.cs)、[星光之河平台](https://github.com/ProjectStarlight/StarlightRiver/blob/d367416/Content/NPCs/BaseTypes/MovingPlatform.cs)、[玻璃 Boss 平台](https://github.com/ProjectStarlight/StarlightRiver/blob/d367416/Content/Bosses/VitricBoss/NPCs.VitricBossPlatforms.cs)、[冰平台](https://github.com/ProjectStarlight/StarlightRiver/blob/d367416/Content/Bosses/SquidBoss/NPCs.IcePlatform.cs)

### 齿轮谜题
齿轮**没有物理模拟**。每个齿轮只占一格，存四个值：大小、是否连上、转速、起始角度。图片由一个轻量实体画在格子上方。

1. **找邻居：** 小、中、大齿轮有 4、8、12 个齿。每种组合有一张固定的位置表，例如两个小齿轮相距 3 格才算咬合。
2. **传动：** 从源头齿轮开始，一个接一个传下去。`新转速 = -原转速 × 原齿数 ÷ 新齿数`，所以相邻齿轮方向相反，小的转得快。
3. **对齿：** 用两个齿轮的夹角和半个齿距算出起始角度，让齿正好插进齿缝。少了这一步，看起来就是两张图叠在一起。
4. **转动：** `角度 = 游戏时间 × 转速 + 起始角度`。每台电脑自己算，转动时不需要网络数据。
5. **玩法：** 右键切换大小（空、小、中、大），整套先断开，再从源头重新连接。15 个目标齿轮都转起来就解开，镜头移过去，齿轮变成水晶。

多人时，点击一次只发送齿轮的坐标和类型，每台电脑各自重算。

来源：[齿轮](https://github.com/ProjectStarlight/StarlightRiver/blob/d367416/Content/Tiles/Vitric/Temple/GearPuzzle/GearTile.cs)、[谜题](https://github.com/ProjectStarlight/StarlightRiver/blob/d367416/Content/Tiles/Vitric/Temple/GearPuzzle/GearPuzzleHandler.cs)、[网络包](https://github.com/ProjectStarlight/StarlightRiver/blob/d367416/Content/Packets/GearPuzzleClickPacket.cs)

### 用在我们的模组
- 平台做成一个通用零件：碰撞只写一次，移动规则可以换（来回、循环、电梯、浮在水面），和怪物的组合方式一样。
- 平台位置尽量由共同的时间算出，少发同步。
- 齿轮用在海底神殿：转动齿轮，打开大门或启动电梯。
- 星光之河是 GPL，所以这些要自己写，不能复制。

## 几千个实体同时行动（2026-12-28）

| 游戏 | 做法 | 我们学什么 |
|---|---|---|
| 亿万僵尸 | 引擎用 C# 写，开发者说在 i7 上能动 3 万个单位；AI、找路和逻辑分到多个核心，只有画图和少数步骤排队。最初用 Unity，400 个就不流畅 | C# 够快，关键是数据放得紧凑、能分给多个核心 |
| 最高指挥官 2 | 流场：地图切成 10×10 的小区，每个目标算一张“往哪走”的图，大家共用；地形改了只重算那几个小区；每次更新限定时间 | 找路系统的主体 |
| 异星工厂 | 先在 32×32 的大块上找大路线，再走细路；每次更新只算固定的格数；挡路时请对方让开，短距离的找路请求少了 10 倍 | 分层、限时、让路 |
| 星际争霸 2 | 导航网格找大路线，再用转向和互相避让保持队形（来自论坛和博客的二手说法，原演讲没找到） | 避让和队形 |
| 三日战争 | 只找到玩家攻略：多人对战、战线长、兵种多。没有公开的技术资料 | 大战线的玩法，技术学不到 |

来源：[亿万僵尸开发者](https://devtrackers.gg/theyarebillions/p/e49ddd3d-game-engine-for-20k-units)、[GamesBeat 访谈](https://gamesbeat.com/the-making-of-early-access-hit-they-are-billions/)（只看到搜索摘要）、[流场章节](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter23_Crowd_Pathfinding_and_Steering_Using_Flow_Field_Tiles.pdf)、[异星工厂 317](https://www.factorio.com/blog/post/fff-317)、[异星工厂 117](https://www.factorio.com/blog/post/fff-117)、[星际争霸 2 讨论](https://www.gamedev.net/topic/624135-does-starcraft2-use-navmesh-a-or-grid-a-for-pathfinding/)、[三日战争攻略](https://www.taptap.cn/moment/364558557925867943)。

### 我们自己的测速

不启动游戏的 C# 原型，横版地图 2400×500，有山、平台、悬崖和绳子，8 个目标，走路加互相避让：

| 数量 | 1 个核心，平均 / 最慢 1% | 4 个核心，平均 / 最慢 1% |
|---|---|---|
| 1000 | 0.11 / 0.20 毫秒 | 0.15 / 0.46 毫秒 |
| 5000 | 0.55 / 1.08 毫秒 | 0.34 / 0.59 毫秒 |
| 20000 | 2.09 / 3.70 毫秒 | 0.82 / 1.36 毫秒 |

- 5000 个里 99% 走到了目标。1000 个以下分给多个核心反而更慢
- 算一张路线图约 2 毫秒，但测试地图只有 38% 的地方连通，真实地图会更久，所以要分小区、分次算
- 没有包括：战斗、画图、网络，以及读取游戏的方块。真实游戏里会更慢

### 泰拉瑞亚自己的上限

`Main.npc` 只有 200 个位置（查过程序：数组长 201，最后一个备用）。游戏的很多地方都按这个数写，改大容易坏，也会和别的模组冲突。所以几千个实体不能都是原版 NPC。
