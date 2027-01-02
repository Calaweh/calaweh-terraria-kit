# 文档目录

最常用的五份放在最外面，其余按用途分在三个文件夹。

| 想知道 | 看 |
|---|---|
| 我提过什么要求，做到哪里了 | [REQUESTS.md](REQUESTS.md) |
| 现在做什么、接下来做什么 | [PLAN.md](PLAN.md) |
| 每次更新改了什么 | [CHANGELOG.md](CHANGELOG.md) |
| 要我亲手在游戏里试什么 | [MANUAL_TEST.md](MANUAL_TEST.md) |
| 每条需求对应哪段代码、哪个测试 | [TRACEABILITY.md](TRACEABILITY.md) |

## `requirements/`：需求和说明

每条需求有自己的编号，例如 `I10`。提交时会自动检查每个编号都有代码和测试。

| 主题 | 文档 | 编号 |
|---|---|---|
| 船、小岛、机关、村庄海岸、命令、开发工具 | [REQUIREMENTS.md](requirements/REQUIREMENTS.md) | A、B、C、G、H、L、U、W |
| 地点、居民、事件 | [PLACES.md](requirements/PLACES.md) | R、V、J |
| 居民的工作 | [WORK.md](requirements/WORK.md) | D |
| 居民的生态、数值和特质 | [ECOLOGY.md](requirements/ECOLOGY.md) | EC |
| 村庄、城镇、国度、交易和战争 | [REALMS.md](requirements/REALMS.md) | I |
| 好感、惩罚和官员 | [LAW.md](requirements/LAW.md) | LA |
| 接上原版：进度、难度、事件、配套（第二阶段） | [VANILLA.md](requirements/VANILLA.md) | GA |
| 作物：矿脉、树、药草、宝石树 | [CROPS.md](requirements/CROPS.md) | CR |
| 职务、隔墙说话、对话触发事情、村庄外的人 | [ROLES.md](requirements/ROLES.md) | RO |
| 生态 | [BIOMES.md](requirements/BIOMES.md) | BI |
| Boss 战框架（未来） | [ENCOUNTERS.md](requirements/ENCOUNTERS.md) | EN |
| 地脉镇 | [DEEP_TOWN.md](requirements/DEEP_TOWN.md) | O |
| 很长的世界 | [LONG_WORLD.md](requirements/LONG_WORLD.md) | LW |
| 第一阶段的地基：存档、兼容、设置、速度 | [FOUNDATION.md](requirements/FOUNDATION.md) | Y |
| 怪物和战术 | [MONSTERS.md](requirements/MONSTERS.md) | F、N |
| 几千只怪的群众 | [CROWD.md](requirements/CROWD.md) | X |
| 动作、Boss 的招式、破坏方块 | [ACTIONS.md](requirements/ACTIONS.md) | Z |
| 找路 | [PATHS.md](requirements/PATHS.md) | Y |
| 职业、天赋、能量条 | [CLASSES.md](requirements/CLASSES.md) | K |
| 注射椅 | [INFUSER.md](requirements/INFUSER.md) | Q |
| 速度和网络 | [NFR.md](requirements/NFR.md) | E、G、M、N、P、S、T |

## `guides/`：怎样做

| 文档 | 内容 |
|---|---|
| [TESTING.md](guides/TESTING.md) | 自动测试分几级，什么时候跑 |
| [ART.md](guides/ART.md) | 美术和地图的画法 |
| [RESEARCH.md](guides/RESEARCH.md) | 其他模组的技术和做法 |
| [BIOME_RESEARCH.md](guides/BIOME_RESEARCH.md) | 原版和其他模组的生态 |
| [ENCOUNTER_DESIGN.md](guides/ENCOUNTER_DESIGN.md) | 设计稿：Boss 战的触发、开场、规则、打法和结局 |
| [BASE_REVIEW.md](guides/BASE_REVIEW.md) | 技术基础总审查：对照原版全部模块和高质量模组，决定先补什么 |
| [PORTING.md](guides/PORTING.md) | 碰到游戏内部的所有地方，和移植到 1.4.5 的顺序 |

## `archive/`：做完或停下的旧计划

只留作记录：[最早的计划](archive/PLAN_FIRST.md)、[NPC](archive/NPC_PLAN.md)、[通用工具](archive/UTILITIES_PLAN.md)、给 Duet 的美术任务[第一批](archive/DUET_ART.md)（做完）和[第二批](archive/DUET_ART2.md)（暂停）。
