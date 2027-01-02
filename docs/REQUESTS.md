# 我的要求

用户提过的每一个要求、写在哪份需求里、现在的状态。新要求先记在这里，再写成有编号的需求。

✅ 做好并通过自动测试（画面和手感仍要在游戏里看，见 [MANUAL_TEST.md](MANUAL_TEST.md)）　⚠️ 部分达到　⏸ 停在这里

## 世界和地图

| 要求 | 写在哪里 | 状态 |
|---|---|---|
| 把地图做得更大，可以的话再大一些 | [NFR](requirements/NFR.md) G1–G3、[LONG_WORLD](requirements/LONG_WORLD.md) LW1–LW3 | ✅ 主世界最宽 16800；长地图最宽 29400 |
| 生成世界时用多个核心，修好卡顿 | [NFR](requirements/NFR.md) | ✅ 10000×3000 最快 59.4 秒，目标是 60 秒；余量很小 |
| 坐船去别的岛，岛上有特别的地形和美术 | [REQUIREMENTS](requirements/REQUIREMENTS.md) A1、B1–B4 | ✅ |
| 世界的上面不是太空，下面不是地狱 | [REQUIREMENTS](requirements/REQUIREMENTS.md) W1–W4 | ✅ |
| 地图往横向加长，中间有海，环境自然，最好没有尽头 | [LONG_WORLD](requirements/LONG_WORLD.md) LW1–LW7 | ✅ 8 张长地图首尾相连 |
| 地图的分界线看不出切割痕迹，更自然 | [LONG_WORLD](requirements/LONG_WORLD.md) LW8 | ✅ |
| 帮我准备好测试指令的前置条件 | [REQUIREMENTS](requirements/REQUIREMENTS.md) C6 | ✅ |
| 齿轮谜题和齿轮升降台 | [REQUIREMENTS](requirements/REQUIREMENTS.md) L1–L8 | ✅ |
| 用命令重建模组的世界，先问一次再删 | [REQUIREMENTS](requirements/REQUIREMENTS.md) C4 | ✅ `/renew` |

## 村庄和国度

| 要求 | 写在哪里 | 状态 |
|---|---|---|
| 新地图里有不同的村庄，居民会聊天、有自己的床和职业 | [REQUIREMENTS](requirements/REQUIREMENTS.md) U1–U10、[PLACES](requirements/PLACES.md) V1–V12 | ✅ |
| 村庄是一种通用的概念，不写死；可以被攻打 | [PLACES](requirements/PLACES.md) R1–R11、J1–J11 | ✅ |
| 很复杂的村庄：靠山，地上地下连成一整座，像地脉镇那样 | [DEEP_TOWN](requirements/DEEP_TOWN.md) O1–O33 | ✅ |
| 房子适当陷进地里，可以很多层，往高处建 | [REALMS](requirements/REALMS.md) I6–I8 | ✅ |
| 村庄适配不同的地形，均匀分布，没有两个一样 | [REALMS](requirements/REALMS.md) I5–I9、I18–I20 | ✅ 海边、雪地、丛林、沙漠、洞穴、平原、山边 |
| 小村庄、大城镇、整个国度，会长大 | [REALMS](requirements/REALMS.md) I1–I4 | ✅ |
| 村庄之间有买卖，也会打仗 | [REALMS](requirements/REALMS.md) I10–I17、I22 | ✅ |
| 城墙、弓箭手、射箭口，怪物进不来 | [DEEP_TOWN](requirements/DEEP_TOWN.md) O14–O18 | ✅ |
| 村庄对玩家有一个数值：拆村庄到一定程度，村民就敌对 | [LAW](requirements/LAW.md) LA1–LA4 | ✅ |
| 几个装备更好的官员，惩罚做坏事的玩家，不能被委托；人数跟着村庄大小；行为可以自己定 | [LAW](requirements/LAW.md) LA5–LA8、LA11 | ✅ |
| 村庄核心把执法队传送到玩家身边，按队形围住 | [LAW](requirements/LAW.md) LA13、LA14 | ✅ |
| 叫执法队，不叫官员；只有队长指挥，其他人是普通守卫，守卫遇到怪物会自卫 | [LAW](requirements/LAW.md) LA15、LA16 | ✅ |
| 发现敌人时敲钟，全村躲避或迎战 | [PLACES](requirements/PLACES.md) R13–R16 | ✅ 没在游戏里看过 |
| 和居民讨价还价 | [PLACES](requirements/PLACES.md) R17–R19 | ✅ 没在游戏里看过 |
| 分清基础和扩展 | [LAW](requirements/LAW.md)“基础和扩展” | ✅ |
| 定一套追溯规则 | [TRACEABILITY](TRACEABILITY.md) 开头，LA12 | ✅ |
| 旗子记住布局，被毁后可以还原 | [WORK](requirements/WORK.md) D20 | ✅ |

## 居民

| 要求 | 写在哪里 | 状态 |
|---|---|---|
| 居民会挖矿、盖房、修理、种树、种药草，用真的材料 | [WORK](requirements/WORK.md) D1–D22 | ✅ |
| 给钱请居民挖矿、砍树、打架 | [WORK](requirements/WORK.md) D9、D10 | ✅ |
| 居民吃饭、交税，有厨师、收税员和镇长，整个经济能自己运转 | [DEEP_TOWN](requirements/DEEP_TOWN.md) O19–O26 | ✅ |
| 每个职业都能一直持续下去 | [ECOLOGY](requirements/ECOLOGY.md) EC1–EC7 | ✅ |
| 矿不会挖完：像叶绿矿那样慢慢长，但有上限 | [ECOLOGY](requirements/ECOLOGY.md) EC3–EC5 | ✅ |
| 矿脉可以像叶绿矿那样种，也可以像宝石树那样种（例子，只保留逻辑） | [CROPS](requirements/CROPS.md) CR1–CR8 | ✅（玩家自己种矿脉 CR9：⬜ 以后） |
| 大城市有封印玩家建造的人和保护核心的人，小村缺职位；破坏要受限制，但不失去自由；核心知道村里的一切破坏；村民有地位和成长 | [ROLES](requirements/ROLES.md) RO1–RO4、RO12–RO17 | ⚠️ 通用的基础做好了；具体的职务和限制以后 |
| 城墙太厚也能和守卫说话 | [ROLES](requirements/ROLES.md) RO5、RO6、RO18 | ⚠️ 做好了，样子还没在游戏里看过；城门的话题以后 |
| 村庄外也有独自生活或结伴的人，有自己的身份；和人对话可以触发事情，例如 Boss 战（例子，只保留逻辑） | [ROLES](requirements/ROLES.md) RO7–RO11 | ✅（游戏里还没有具体的人物） |
| 关于生态的通用模块；先查原版和 Steam 上的模组，再讨论怎样做 | [BIOMES](requirements/BIOMES.md) BI1–BI21、[资料](guides/BIOME_RESEARCH.md) | ⬜ 基础做好了（第 1–5 步）；和村庄有关的部分、第一个具体的生态还没做 |
| 对话更独特：只有关键字有效果（颤动、浮动、涂黑），对话框用原版的 | [VANILLA](requirements/VANILLA.md) GA13 | ⚠️ 做好了，样子还没在游戏里看过；村民平时说的话还没标关键字 |
| 石头、泥土这类基础材料向居民买 | [ECOLOGY](requirements/ECOLOGY.md) EC8–EC11 | ✅ |
| 居民有数值和特质，会因事件和帮玩家做委托而增长；没做的只长到一个随机的上限；欲望、恶念也会影响他们 | [ECOLOGY](requirements/ECOLOGY.md) EC13–EC22 | ✅ |
| 居民能穿装备，看得见 | [ECOLOGY](requirements/ECOLOGY.md) EC16 | ✅ |
| 用原版的挥动和描边，跟着原版的画风 | [PLACES](requirements/PLACES.md) V11、[ART](guides/ART.md) | ✅ |
| 主世界的 NPC 不会来到别的世界 | [REQUIREMENTS](requirements/REQUIREMENTS.md) C3 | ✅ |
| 找路要快、要准，全图共用一套 | [PATHS](requirements/PATHS.md) | ✅ 用 C# 写，实测够快 |

## 怪物和战斗

| 要求 | 写在哪里 | 状态 |
|---|---|---|
| 怪物会合作：首领、战术、阵形、机器学习 | [MONSTERS](requirements/MONSTERS.md) F1–F18 | ✅ |
| 不改原版的怪物和 Boss | [MONSTERS](requirements/MONSTERS.md) F7 | ✅ 一直遵守 |
| 几千只怪同时走来 | [CROWD](requirements/CROWD.md) X1–X10 | ✅ |
| 动作、Boss 阶段、会破坏方块的怪的通用工具 | [ACTIONS](requirements/ACTIONS.md) Z1–Z14 | ✅ 具体的 Boss 以后再做 |
| 怪物的大小和原版差不多，图画得更好 | [ART](guides/ART.md) | ⏸ 新图画好了；用户决定先不放进游戏 |

## 玩家

| 要求 | 写在哪里 | 状态 |
|---|---|---|
| 职业和天赋可以自由搭配，不绑死 | [CLASSES](requirements/CLASSES.md) K1–K9 | ✅ 只有工具，具体职业以后再做 |
| 注射椅 | [INFUSER](requirements/INFUSER.md) | ✅ |
| 无敌、飞行、传送、给钱都用命令 | [REQUIREMENTS](requirements/REQUIREMENTS.md) C1、C2、C5 | ✅ |

## 开发和品质

| 要求 | 写在哪里 | 状态 |
|---|---|---|
| 以后的更新不能推翻前面的技术 | [FOUNDATION](requirements/FOUNDATION.md) Y1–Y12 | ✅ |
| Boss 战有很多种触发方式；召唤有动画；打法不止弹幕，也有蓄力和回合感；以后想不到的也能加。提到的 Boss 和打法只是例子，只保留逻辑 | [ENCOUNTERS](requirements/ENCOUNTERS.md) EN1–EN10 | 未来，排在第二阶段最后 |
| 跟上原版的全部模块，对照高质量模组决定技术基础 | [BASE_REVIEW](guides/BASE_REVIEW.md)、[VANILLA](requirements/VANILLA.md) GA1–GA13 | ⚠️ 审查做完，按计划一步步补 |
| 方便扩展、和其他模组兼容 | [FOUNDATION](requirements/FOUNDATION.md)、[NFR](requirements/NFR.md) | ✅ 测试里用小模组试着加新内容 |
| 管好设置：语言、数值和其他 | [FOUNDATION](requirements/FOUNDATION.md) 第 2 节 | ✅ |
| 144 帧，多人不掉线，流量小 | [NFR](requirements/NFR.md) | ⚠️ 服务器上达标；真的画面和多人要在游戏里看 |
| 不关游戏就能更新模组 | [REQUIREMENTS](requirements/REQUIREMENTS.md) H1–H3 | ✅ |
| 每次更新都有文档、能追溯、测试过才上传 | [TESTING](guides/TESTING.md)、[TRACEABILITY](TRACEABILITY.md) | ✅ 提交时自动检查 |
