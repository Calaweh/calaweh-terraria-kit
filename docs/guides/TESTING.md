# 测试分级

原则：会让玩家掉线、丢东西、玩不下去的问题，每次提交都查。速度和流量变化慢，测得久，所以每 10 次提交查一次。

| 级别 | 什么时候跑 | 内容 | 失败时 |
|---|---|---|---|
| 每次提交 | `git commit` 时自动 | 需求表、单元测试，以及和改动有关的最重要的功能测试 | 提交被拒绝 |
| 一批 | 几次提交以后一起：`tests/run.py later`；完整检查也包括它们 | 较慢的功能测试：`machine` `height` `raided` `hot` `added` `leave` `rejoin` `steady` `warned` `groups` `work` `crowds` | 先修好，再做别的 |
| 完整 | 每 10 次提交，自动在后台；给版本打标签前必须通过 | 上面全部，加速度、流量、8 人差网络 | 下次提交时显示警告，并在提交后重跑 |
| 很少 | 约每 50 次提交，接在完整检查后面 | `crowd`：16 人、差网络（S1）；`gen`：大世界生成的时间和结果（G1、G2） | 只记录，不拦下任何东西 |
| 人工 | 大版本以前 | 两个真实游戏客户端、大世界测量、[MANUAL_TEST.md](../MANUAL_TEST.md) | 写进清单 |

在 `work/` 开头的分支上做一个大项目时，提交只跑 `trace` 和 `unit`，其余的在合并到 `main` 时一次跑完。

用同样的文件通过过的测试不会再跑一次（完整检查除外）。提交说明先检查，再跑测试。

## 每次提交和一批

| 测试 | 查什么 | 改到这些才跑 |
|---|---|---|
| `trace` | 每条需求都有代码和测试（G3） | 总是 |
| `unit` | 怪物逻辑、齿轮计算（F1–F6、F11、F13–F16、N1–N3、N7、L1、L2、K2–K5、K7、Y1–Y7、Y10、X1–X7、X10、Z1–Z7、J11、Q2、Q5、R1、R8、R9） | 任何模组 |
| `machine` | 齿轮和升降台（L3–L8） | WorldTravel |
| `height` | 没有太空和地狱的世界，以及不受影响的世界（W1–W4） | WorldTravel |
| `boats` | 船、码头、宝箱（B1、B2） | WorldTravel |
| `biomes` | 生态：认出来、环境、分层、分配位置、样子（BI1–BI18、BI20） | BiomeKit、ActionKit、PathKit |
| `leave` | 穿越时不掉线、不卡住（T2、T3、T5） | WorldTravel |
| `rejoin` | 别人在传送途中退出，新玩家马上接替他的位置（T6） | WorldTravel |
| `steady` | 十二个玩家不停发送数据，没有人被误认为已经退出（T2） | WorldTravel |
| `twins` `raid` `warned` | 一起进攻（F13）；目标在警告时离开（F14） | MonsterKit |
| `groups` | 分开生成的怪物组队、切换逻辑（F15）；玩家一直跑也会被攻击（F16） | MonsterKit |
| `classes` | 职业、天赋、能量条、共鸣，多人和换世界（K1–K9） | ClassKit |
| `seats` | 注射椅：坐下、注射、药剂、天赋树、配件，多人（Q1–Q7、Q9） | Infuser、ClassKit |
| `language` | 中英文的键和占位符一致，每个设置有说明，代码里没有写死的文字（Y8） | 全部模组 |
| `world` | 三段世界接成一张长地图：每段的地形、接缝的海、海里的怪物、箱子、认地形（LW1–LW4、LW7、I23） | WorldKit |
| `lands` | 各种地形的村庄：分布、每个都不同、同种子相同、每个地方走得到、每人有床和工作（I6–I8、I18–I20）；12 天没人看时会不会互相买卖（I22） | PlaceKit、WorldKit、WorldTravel |
| `voyage` | 从万村之地坐船到下一张地图再回来：码头、船、不同的地形，存档后每样东西都相同（LW5–LW7） | WorldKit、WorldTravel |
| `cycle` | 没有玩家时在地脉镇过 30 天：每种职业的来源还在、人人有收入、矿脉一直长（EC4、EC6、EC7、EC9） | PlaceKit、WorldTravel |
| `base` | 旧存档能打开，设置能升级，公开接口没有消失，居民的数值和装备，200 个村庄的速度和下载量（Y1–Y13）。有意改变时用 `tests/base_test.py … --accept` 重新记录 | 全部 Kit |
| `places` | 地点、状态、保存、敌我关系，用真实武器打居民，居民的一天、聊天和防守，事件和攻打，多人（R1–R11、V1–V10、J1–J11） | PlaceKit |
| `ways` | 100 只怪从唯一的绳子爬上悬崖找玩家，绳子断了知道走不到，找路的时间（Y3、Y7–Y9）；向导和僵尸爬绳子，开关打开和关闭（Y11、Y12） | PathKit、MonsterKit |
| `economy` | 地脉镇的两天：没人看的一天，和 40 人自己走路的一个工作日；工资、饭钱、收税、账目（O19–O25） | WorldTravel、PlaceKit、PathKit |
| `villages` | 生成村庄海岸，检查能不能走遍、房子和床，等一个晚上，再重启一次（U1、U3–U6、U8、Y8） | WorldTravel、PlaceKit、PathKit |
| `raided` | 同一张地图，等一次攻打和一次庆典（U7） | WorldTravel、PlaceKit |
| `renewed` | 重建村庄海岸：旧的真的没有了，新的完整（C4） | WorldTravel、PlaceKit、PathKit |
| `work` | 居民的背包、挖掘、修理、建造、委托、种植、商队、速度，分五台服务器跑（D1–D19、D21、D22） | PlaceKit、PathKit |
| `crowds` | 5000 只哥布林追一名玩家：速度、流量、打击、变成真怪再变回去（X1、X2、X6–X9） | CrowdKit、PathKit |
| `digger` | 哥布林掘地者挖到旁边、下面和上面的玩家，不碰砖墙（F17） | MonsterKit、ActionKit、PathKit |
| `flag` | 布局旗：打坏、捡走、收回、重建，由一位真的联网玩家来点（D20） | PlaceKit、ActionKit、PathKit |
| `actions` | Boss 的阶段和部位，破坏方块和保护，挖路，玩家动作的网络，速度（Z4、Z7–Z14） | ActionKit、PathKit |
| `hot` | 热更新和重做 `Load`（H1、H3） | HotReload |
| `added` | 运行时加入新怪物、物品、方块；存档后用正式版本再打开（H2） | HotReload |

改到 PerfKit、BigWorld 或测试框架时，功能测试全部跑，因为大家都依赖它们。只改文档时只跑 `trace`。

## 只在完整检查里

| 测试 | 查什么 |
|---|---|
| `speed` | 8 人加 150 只怪的耗时和流量（N1、N4–N6），以及 F2、F7–F9、F12 |
| `first` | 第一个人进入还没生成的世界要等多久（T7） |
| `bad-net` | 8 人、100 ms 延迟、1% 丢包（P2–P4、T4、F8）。必须通过 |
| `netsim` | 测试用的网络模拟器本身是否准确 |

这些一次只跑一个，否则会互相影响。只有速度和流量没达标才重试一次，因为电脑可能正忙；结果里会注明“second try”。掉线、卡住等问题不重试。提交时同时跑的测试也一样：只有计时（ms）没达标、其他全对时，才在别的测试跑完后单独再测一次，标准不变。

## 没量成

重试后仍然只有时间超标时，如果电脑明显忙（Windows 上有游戏在跑，或一段固定的运算比这台电脑最快时慢 1.4 倍以上），这一项记为“没量成”（G7）：提交可以通过，下次还会再量；完整检查不算通过，所以不能打版本标签。别的任何东西失败照旧拦下。限值不变。

功能测试（村庄、地点、干活、布局旗）里，寻路的问题当场全部回答，结果不随电脑快慢变化。量速度的地方（`work` 的 40 人、`ways`、`base`）仍用游戏里的每次 0.5 毫秒。

## GitHub 上

`.github/workflows/check.yml` 在每次上传后运行，公开项目免费（G5）。四台电脑同时跑“每次提交”级的全部测试。tModLoader 和 Subworld Library 从它们自己的公开页面下载，版本固定在 `tools/download.py`，不进入这个项目。

- 速度和流量的测试不在那里跑，因为那些电脑的速度不稳定
- 失败时，日志在那次运行的页面下方，保留 7 天
- 上传 `MonsterKit-0.4` 这样的标签，测试通过后会编译那个模组，准备一个发布草稿。只有你按下发布，别人才看得到

## 命令

```bash
tests/run.py full
```

```bash
tests/run.py status
```

```bash
tests/run.py only hot unit
```

- 间隔在 `tests/run.py` 的 `FULL_EVERY` 和 `RARE_EVERY`；测试属于哪一级，也在那个文件的 `TESTS`
- 后台正在跑完整检查时提交：完整检查会先停下，提交后自动重新开始
- 测试用的是提交内容的副本，跑的时候可以继续改文件
- 临时文件在 `/tmp/terraria-tests`，重开电脑后第一次会慢一些
