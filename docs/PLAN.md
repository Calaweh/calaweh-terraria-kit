# 计划

所有计划的入口。还没做的事只写在这里和它链接的文档里；做完的写进 [CHANGELOG.md](CHANGELOG.md)。

## 1. 现在做

| 内容 | 需求 | 状态 |
|---|---|---|
| 地脉镇：靠山的镇子、矿洞、城墙和守卫、从吃饭到收税的经济 | [DEEP_TOWN.md](requirements/DEEP_TOWN.md) | 全部做好，在没有画面的服务器上测过；还没在真的游戏里看过（手动测试见第 2 节） |
| **第一阶段：打好基础**，包括下面两项的顺序 | [FOUNDATION.md](requirements/FOUNDATION.md) | 7 步都做好了，等用户在游戏里看 |
| 居民的生态、数值和特质 | [ECOLOGY.md](requirements/ECOLOGY.md) | 做好了 |
| 很长的世界：一段一段生成，中间是海 | [LONG_WORLD.md](requirements/LONG_WORLD.md) | 做好了：每张 2–7 段，共 8 张，坐船相连 |
| 村庄、城镇和国度：级别、各种地形的村庄、交易、结盟和战争 | [REALMS.md](requirements/REALMS.md) | 做好了 |
| 执法队：玩家做了坏事，村子派人抓；离得远时由村庄核心传送 | [LAW.md](requirements/LAW.md) | 做好了；还没在真的游戏里看过 |
| 敲钟报警：守卫发现敌人，全村躲避或迎战 | [PLACES.md](requirements/PLACES.md) | 做好了；还没在真的游戏里看过 |
| 和居民讨价还价 | [PLACES.md](requirements/PLACES.md) | 做好了；还没在真的游戏里看过 |
| **第二阶段：接上原版，再做 Boss 战框架**，步骤见下 | [VANILLA.md](requirements/VANILLA.md)、[ENCOUNTERS.md](requirements/ENCOUNTERS.md) | 第 1–6 步做好了 |
| **打基础：作物**，步骤见下 | [CROPS.md](requirements/CROPS.md) | 做好了（CR9 以后）；宝石树还没在真的游戏里看过 |
| **打基础：职务和村庄外的人**，步骤见下 | [ROLES.md](requirements/ROLES.md) | 四个基础做好了；具体的职务以后 |
| **打基础：生态**，步骤见下 | [BIOMES.md](requirements/BIOMES.md) | 第 1–5 步做好了；还有和村庄有关、第一个具体的生态 |
| 打基础：第一个人进入新世界 ≤ 2 秒；生成大世界离 60 秒远一点 | [NFR.md](requirements/NFR.md) T4、T7、G1 | 做好了：1.1–1.3 秒；约 57 秒 |
| 打基础：建造偶尔卡住，测试结果受电脑忙闲影响 | [TESTING.md](guides/TESTING.md) | 做好了 |

### 第二阶段的步骤

一次只做一步。每一步：先看需求 → 写代码和同编号的测试 → 更新追溯表 → 通过后提交。原因见 [BASE_REVIEW](guides/BASE_REVIEW.md)。

| 步 | 做什么 | 需求 | 状态 |
|---|---|---|---|
| 1 | 进度、难度和世界事件，当作通用的条件 | GA1–GA5 | 做好了 |
| 2 | 怪物的配套、区域和音乐、大地图图标 | GA6–GA8 | 做好了，画面还没在游戏里看过 |
| 3 | 1.4.5 的清单 | GA9 | 做好了，移植等预览版 |
| 4 | 和别的模组互通 | GA10 | 做好了 |
| 5 | 界面用同一套部件 | GA11 | 做好了，画面和手柄还没在游戏里试过 |
| 6 | 像素画布和拖尾 | GA12 | 做好了，画面还没在游戏里看过 |
| 7 | Boss 战框架：五段、同步、取消 | EN1、EN6–EN9 | 未来 |
| 8 | 触发、开场和已有的 Boss | EN2–EN4 | 未来 |
| 9 | 打法的接口，证明能扩展 | EN5、EN10 | 未来 |

### 作物的步骤

| 步 | 做什么 | 需求 | 状态 |
|---|---|---|---|
| 1 | 作物的基础，把矿脉、树和药草换过去 | CR1–CR5、CR7 | 做好了 |
| 2 | 宝石树，和证明能扩展的测试模组 | CR6、CR8 | 做好了 |
| 3 | 玩家自己种矿脉，先定规则 | CR9 | 以后 |

### 职务和村庄外的人的步骤

| 步 | 做什么 | 需求 | 状态 |
|---|---|---|---|
| 1 | 职务，和需要有人才有的功能 | RO1–RO4 | 做好了 |
| 2 | 隔着墙说话 | RO5、RO6 | 做好了，样子还没在游戏里看过 |
| 3 | 对话触发事情 | RO7 | 做好了 |
| 4 | 不属于村庄的人 | RO8–RO11 | 做好了 |
| 5 | 城门的对话 | RO18 | 以后 |
| 6 | 第一批职务，更小和更大的级别 | RO12、RO15 | 以后，先确认名单 |
| 7 | 破坏经过核心，玩家的身份 | RO13、RO17 | 以后 |
| 8 | 封印，资历 | RO14、RO16 | 以后 |

### 生态的步骤

| 步 | 做什么 | 需求 | 状态 |
|---|---|---|---|
| 1 | 新模组 BiomeKit：认出来、强度、多人一致、登记原版的生态、`/biome` | BI1–BI4、BI15、BI16、BI18、BI20 | ✅ 做好了 |
| 2 | 环境效果 | BI8、BI9 | ✅ 做好了 |
| 3 | 分层、混合和过渡带 | BI12、BI13 | ✅ 做好了 |
| 4 | 出现、分配位置、变化的上限、旧世界 | BI5–BI7、BI17 | ✅ 做好了 |
| 5 | 样子，和里面有什么 | BI10、BI11 | ✅ 做好了 |
| 6 | 和村庄有关 | BI14 | 未做 |
| 7 | 三种测试的生态证明能扩展（每一步都先写自己那部分） | BI19 | 未做 |
| 8 | 第一个具体的生态 | BI21 | 以后，由用户决定 |

## 2. 等用户决定或动手

| 内容 | 在哪里 |
|---|---|
| 人工检查：79–165 还没有结果，更早的 42–44、57–78 也留到最后一起做 | [MANUAL_TEST.md](MANUAL_TEST.md) |
| 模组图标：ClassKit、CrowdKit、MonsterKit 等要不要重画，然后放进模组 | [DUET_ART2.md](archive/DUET_ART2.md) 第 1 组 |
| Duet 的其余美术：头顶小图标、提灯、哥布林营地、节日、店铺挂牌 | [DUET_ART2.md](archive/DUET_ART2.md) 第 2–6 组 |
| 把最新版本装进游戏（要先关掉游戏）、发布到创意工坊 | — |

## 3. 以后再做

只是记下来，没有排顺序。

| 内容 | 从哪里来 |
|---|---|
| 具体的玩家动作，例如翻滚、连招、格挡 | [旧计划：通用工具](archive/UTILITIES_PLAN.md) |
| 具体的 Boss 和它们的招式 | 同上 |
| 更多具体的事件和会破坏方块的怪 | 同上 |
| 更好的特效：像素化拖尾、统一的攻击预警（有上限的粒子已经做了，Z15–Z18，还没有招式用它） | [RESEARCH.md](guides/RESEARCH.md) 第四节 |

## 4. 做完的计划

| 旧计划 | 内容 | 现在的需求和说明 |
|---|---|---|
| [PLAN_FIRST.md](archive/PLAN_FIRST.md) | 热替换、天赋椅、地点和居民、村庄海岸 | [REQUIREMENTS.md](requirements/REQUIREMENTS.md)、[INFUSER.md](requirements/INFUSER.md)、[PLACES.md](requirements/PLACES.md) |
| [NPC_PLAN.md](archive/NPC_PLAN.md) | 居民的找路、工作、建造、委托、商队，几千个实体 | [PATHS.md](requirements/PATHS.md)、[WORK.md](requirements/WORK.md)、[CROWD.md](requirements/CROWD.md) |
| [UTILITIES_PLAN.md](archive/UTILITIES_PLAN.md) | 动作、Boss 招式、事件、破坏方块的通用工具 | [ACTIONS.md](requirements/ACTIONS.md)、[PLACES.md](requirements/PLACES.md) |
| [DUET_ART.md](archive/DUET_ART.md) | Duet 的第一批美术，五张图都在游戏里 | [ART.md](guides/ART.md) |

所有文档的目录在 [README.md](README.md)，用户提过的全部要求在 [REQUESTS.md](REQUESTS.md)。

## 新想法

写在这里，之后再排进上面：

- 
