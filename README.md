# calaweh-terraria-kit

[![check](https://github.com/Calaweh/calaweh-terraria-kit/actions/workflows/check.yml/badge.svg)](https://github.com/Calaweh/calaweh-terraria-kit/actions/workflows/check.yml)

Modular [tModLoader](https://github.com/tModLoader/tModLoader) toolkits for Terraria: huge worlds, multiplayer world travel, monster AI, classes and performance.

[English](#english) · [中文](#中文)

![海底神殿的预览图 / Preview of the undersea temple](art/pictures/temple_machine.png)

*预览图由 `art/scripts/` 里的程序生成，不是游戏截图。 / A preview made by the programs in `art/scripts/`, not a screenshot.*

## English

Thirteen mods for Terraria 1.4.4.9, developed with tModLoader v2026.10.3.1. They are in active development and not on the Steam Workshop.

| Mod | What it does | Needs |
|---|---|---|
| BigWorld | Worlds larger than Large (8400×2400): 10000×3000 by default, up to 16800×3450 in the settings | PerfKit |
| PerfKit | Fewer stutters on multiplayer servers | – |
| WorldTravel | Boats to a tropical island with its own art, an undersea temple, a gear puzzle and lifts, to a coast with five villages, and to a long land with villages and towns in snow, jungle, desert, mountains and caves. Worlds can have no space and no underworld | [Subworld Library](https://steamcommunity.com/sharedfiles/filedetails/?id=2785100219), PlaceKit, WindowKit |
| MonsterKit | Building blocks for monsters that follow a leader, obey a director, flock, use a small trained neural network, or attack together. Monsters that meet form teams by themselves and change their logic to fit. Vanilla monsters stay unchanged | PathKit |
| ClassKit | Building blocks for classes, talents, meters and bonds between classes. Contains no classes of its own | – |
| WindowKit | Building blocks for windows in the game: opening, closing, scaling, mouse and gamepad are done once. Contains no window of its own | – |
| WorldKit | Joins several complete worlds into one long map with real seas between them, and tells what kind of land is where. Nothing happens by itself | |
| PlaceKit | Building blocks for places with a state, for who may hurt whom there, for residents who work, sleep, talk, build, repair, plant, trade and can be hired, and for events such as attacks and festivals, put together from parts. Contains no village of its own | PathKit, WindowKit |
| BiomeKit | Building blocks for biomes: recognise them, say how strong they are, and let them do something. It also answers for the biomes of the game and leaves them as they are. Contains no biome of its own | PathKit, ActionKit |
| PathKit | One system that finds the way on the ground for everybody: steps, ropes, platforms and doors. Many with the same goal share one way. The game's own town people use it too, and its ground monsters when you switch it on | – |
| CrowdKit | Thousands of monsters at once: light ones far away, real ones near the players. `/crowd 5000` shows it | PathKit |
| ActionKit | Building blocks for moves of players and bosses: combos, stages of a fight, warnings, body parts, and monsters that break blocks. Contains no moves of its own | PathKit |
| Infuser | A chair that injects adrenaline and talents, and improves with parts found in the world | ClassKit, WindowKit |
| HotReload | For mod makers: updates a mod while the game is running | – |

**Known limits**

- Above 10000×3000, world generation takes longer and memory use grows. Our measurements were made at 10000×3000.
- Multiplayer is tested automatically with 8 simulated players. With 16 players, speed is at the edge of our targets.
- ClassKit, Infuser and PlaceKit have been tested on real servers with simulated players, but not yet with real game clients.

**Build:** see [编译](#编译). Everything else in `docs/` is written in Chinese.

## 中文

十三个 Terraria 1.4.4.9 模组，用 tModLoader v2026.10.3.1 开发。仍在开发中，还没有放上创意工坊。

| 模组 | 用途 | 需要 |
|---|---|---|
| BigWorld | 生成比“大”（8400×2400）更大的世界：默认 10000×3000，设置里最大 16800×3450 | PerfKit |
| PerfKit | 减少服务器卡顿 | – |
| WorldTravel | 坐船去热带小岛，海底神殿、齿轮机关、升降台、命令开关；去村庄海岸，那里有五个村庄；去万村之地，雪地、丛林、沙漠、山地和洞穴里都有村庄和城镇；世界可以没有太空和地狱 | [Subworld Library](https://steamcommunity.com/sharedfiles/filedetails/?id=2785100219), PlaceKit, WindowKit |
| MonsterKit | 怪物的协作逻辑和一起进攻，靠近后自动组队并切换逻辑，不修改原版怪物 | PathKit |
| ClassKit | 职业、天赋、能量条和共鸣的通用工具，本身不含职业 | – |
| WindowKit | 游戏里窗口的通用工具：打开、关闭、缩放、鼠标和手柄只写一次；自己没有窗口 | – |
| WorldKit | 把几个完整的世界接成一张长地图，中间是真的海；认出每块地的地形。自己不会做任何事 | |
| PlaceKit | 地点和敌我关系的通用工具：给世界的一块地方名字和状态，平时打不到那里的居民；居民会干活、睡觉、聊天、盖房、修理、种植、运货，也可以请他们做事；攻打、节日等事件 | PathKit, WindowKit |
| BiomeKit | 生态的通用工具：认出在哪个生态、有多强，再让它起作用；原版的生态也能问，但不会被改；本身不含新生态 | PathKit, ActionKit |
| PathKit | 地面上的找路系统，大家共用：台阶、绳子、平台和门；很多人去同一个地方只算一次。原版城镇 NPC 也会用，地面怪物可以打开 | – |
| CrowdKit | 几千只怪同时出现：远处的很轻，靠近玩家的变成真怪。`/crowd 5000` 看效果 | PathKit |
| ActionKit | 玩家和 Boss 动作的通用工具：连招、阶段、预警、身体部位、会破坏方块的怪物；本身不含动作 | PathKit |
| Infuser | 注射椅：坐下注射，得到肾上腺素条和天赋树，用找到的配件升级 | ClassKit, WindowKit |
| HotReload | 游戏运行时更新模组，给开发者用 | – |

### 聊天命令

| 命令 | 作用 | 模组 |
|---|---|---|
| `/travel`、`/travel village`、`/travel deep`、`/travel lands`、`/home` | 去小岛、去村庄海岸、去地脉镇、去万村之地、回主世界 | WorldTravel |
| `/renew [名字]` | 删掉一个模组世界并重建，会先问你；主世界不受影响（只限单人） | WorldTravel |
| `/god` `/fast` `/fly` `/dig` `/tp` | 无敌、加速、飞行、快速挖掘、传送，再输入一次关闭 | WorldTravel |
| `/money 50` | 给自己 50 金币，不写数字是 100 | WorldTravel |
| `/monsters` | 召唤示范怪物 | MonsterKit |
| `/crowd 5000 [怪物名]`、`/crowd clear` | 一大群怪从两边走来（只限主机） | CrowdKit |
| `/build` | 选择职业和天赋 | ClassKit |
| `/chair` | 试用注射椅 | Infuser |
| `/place` | 标记地点（只限主机） | PlaceKit |
| `/revealmap` | 点亮整张地图（只限单人） | BigWorld |

### 编译

目前只在 Windows 的 WSL2 里试过。需要 Steam 版 tModLoader、已订阅的 Subworld Library、Python 3，以及装在 `~/.dotnet` 的 .NET 8 SDK。

先把 `STEAMAPPS` 设为 Steam 的 `steamapps` 文件夹。存档文件夹会自动寻找；找不到时，把 `TML_SAVE` 设为里面有 `Mods` 的那个文件夹。然后运行：

```bash
python3 tools/hot.py PerfKit BigWorld
```

边玩边改：下面这条命令会启动游戏，直接进入上次的世界。之后每次保存代码或图片，改动会自动进入游戏，新怪物、物品和方块也可以。联机时，每位玩家都要启用 HotReload。

```bash
python3 tools/hot.py --start --watch
```

没有 Steam 时，也可以只编译：`tools/download.py` 从 GitHub 下载 tModLoader 和 Subworld Library，然后 `tools/build.py BigWorld` 把模组放进 `build/`。

游戏关着时，它会编译并装进 `Mods` 文件夹；游戏开着并启用了 HotReload 时，直接更新运行中的游戏。

### 文件夹

| 文件夹 | 内容 |
|---|---|
| `mods/` | 十二个模组的代码。游戏里要用的图片也在各自的模组里，编译时需要 |
| `art/scripts/` | 画图的程序：怪物、岩石、神殿、机关 |
| `art/pictures/` | 效果图和预览，不会放进游戏 |
| `docs/` | 所有文档 |
| `tests/` | 自动测试；`probes/` 是只在测试时使用的小模组 |
| `tools/` | 热更新、需求检查、git 自动检查、训练程序 |
| `build/` | 编译好的 `.tmod`，不进 git |

### 文档

| 想知道 | 看 |
|---|---|
| 所有文档的目录 | [docs/README.md](docs/README.md) |
| 提过的全部要求和状态 | [REQUESTS.md](docs/REQUESTS.md) |
| 现在做什么、接下来做什么 | [PLAN.md](docs/PLAN.md) |
| 每个版本改了什么 | [CHANGELOG.md](docs/CHANGELOG.md) |
| 要亲手测什么 | [MANUAL_TEST.md](docs/MANUAL_TEST.md) |
| 哪段代码、哪个测试对应哪条需求 | [TRACEABILITY.md](docs/TRACEABILITY.md) |

### 每次更新

1. 新要求先记进 `docs/REQUESTS.md`，再在 `docs/requirements/` 里加编号，再写代码和测试（测试里写上编号）
2. 更新 `docs/TRACEABILITY.md` 和 `docs/CHANGELOG.md`，改 `build.txt` 的版本号
3. 提交，说明最后写 `Refs: L4, L6`（与需求无关写 `Refs: none`）。重要的测试会自动运行，不通过就不能提交
4. 交付以前运行 `tests/run.py full`，再打标签，例如 `git tag WorldTravel-0.8`

重新克隆后运行一次 `git config core.hooksPath tools/git-hooks`，自动检查才会生效。检查使用的 Python 可以用环境变量 `PYTHON` 指定。

### 版权

代码和美术使用 [MIT License](LICENSE)。美术都是自己画的，不包含 Terraria 或其他模组的素材。

这是玩家制作的模组，与 Re-Logic 和 tModLoader 团队无关。
