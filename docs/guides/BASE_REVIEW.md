# 技术基础总审查（2026-12-30）

问题（用户）：哪一块基础还要继续做好？尤其是跟上原版的全部模块；同时看 Steam 上的高质量模组，再决定我们的技术基础。

怎样查的：
- 原版：用程序列出 tModLoader 2026.10 的全部扩展点和 Terraria 的全部命名空间，再数我们的代码用了哪些。
- 别的模组：在线读公开源码的目录结构和几个关键文件，没有逐行读完，也没有运行。Calamity 和星光之河的画面部分见 [RESEARCH.md](RESEARCH.md)。
- 没有公开源码的模组没有看。

## 一、结论

1. **底层是强项，不用重写**：存档升级、联机数据、找路、居民、地形、自动测试。看过的 14 个模组里，只有 Everglow 和 Magic Storage 有测试文件。
2. **最大的外部风险是 Terraria 1.4.5**：tModLoader 正在移植，官方说还要很多个月，1.4.4 的模组**不能**直接用，.NET 也从 8 升到 10。
3. **最大的内部缺口是“接上原版”**：我们有自己的一套村庄和怪物，但几乎没接原版的进度、难度、图鉴、旗帜、音乐、地图图标。玩家会觉得像另一个游戏。
4. **最大的未知是画面**：102 条人工检查（42–44、57–155）还没有结果。

## 二、原版模块对照

| 原版模块 | 我们现在 | 判断 |
|---|---|---|
| 存档、联机、设置、语言 | 完整，有版本和自动检查 | 保持 |
| 世界生成、地形 | 完整（WorldKit、WorldTravel） | 保持 |
| NPC 行为、找路 | 完整（PathKit、PlaceKit、MonsterKit） | 保持 |
| 物品、方块、弹幕、增益 | 需要的才做 | 够用 |
| 尘粒、现成特效、新版粒子、震屏 | 有上限的工具（Z15–Z18），还没有招式用它 | 够用 |
| **进度**：打败过哪个 Boss、`Condition` | 只认得“困难模式” | **要补** |
| **难度**：专家、大师 | 没有用到 | **要补** |
| **世界事件**：血月、日食、入侵、下雨 | 只有原版居民的找路看下雨和日食；我们的村庄不管 | **要补** |
| **怪物配套**：旗帜、图鉴说明、掉落 | 旗帜没有；图鉴没有写说明；掉落很少 | **要补** |
| **区域**：`ModBiome`、背景、音乐 | 没有 | **要补** |
| **地图图标** `ModMapLayer` | 没有；村庄在大地图上看不到 | **要补**，便宜 |
| 居民表情 `EmoteBubble` | 没有 | 可以补，便宜 |
| 画布、拖尾 `VertexStrip`、滤镜、天空 | 只有 `/fx` 预览 | 做 Boss 前补 |
| Boss 血条、Boss 音乐、演出 | 没有 | 做 Boss 时补 |
| 界面 | 3 个各写各的窗口 | 第 4 个窗口之前合并 |
| 成就、晶塔、坐骑、发型、微光、旅途研究 | 没有 | 是内容，不是基础；以后按需要 |
| 商店、快乐度、住房 | 故意不用，居民有自己的经济和床 | 不做 |

## 三、别的模组怎么打基础

| 模组 | 它的基础强在哪里 | 我们学什么 |
|---|---|---|
| Magic Storage（MIT） | 慢的计算放到后台线程，数据用“提供者”交过去；有操作记录；对外接口一条一个类 | 对外接口的写法。后台线程我们已经在找路和生成里用 |
| Boss Checklist | 靠 `Mod.Call` 让别的模组登记，写错了在日志里说清楚 | 我们没有 `Mod.Call`，别的模组只能直接引用我们 |
| Luminance（MIT） | 画布、拖尾、粒子、演出、状态机 | 画布和拖尾照这个分法自己写。它已经把钩子包装标成过时：直接用原版的钩子就好 |
| 星光之河（GPL-3） | 约 30 个独立系统，每个区域一套规则 | 只学分法，不抄代码 |
| Spirit Reforged（GPL-3） | `Common` 按原版的类分（方块、NPC、物品、界面、兼容），世界生成占最多 | 兼容代码放在一个地方 |
| Terraria Overhaul（GPL-3） | 每个玩法一个小模块，互不依赖 | 和我们的做法一样 |
| Everglow（GPL-3） | 通用部分和内容模块分开，约 160 个测试文件，自动检查图片路径 | 自动检查素材。结构和我们最像 |
| Infernum（MIT） | 一种网络消息一个类 | 写法清楚，但每条都带类的全名，费流量；我们用 1 个字节，不改 |
| Fargo 魂（GPL-3）、Calamity | 改原版 Boss、内容量大 | 内容，不是基础 |
| Daybreak（AGPL-3） | 重做 tModLoader 的底层接口 | 许可证会传染，不依赖它 |

## 四、1.4.5 会碰到我们哪里

官方指南还没写完，下面按现在的内容数的：

| 改动 | 我们的代码 | 难度 |
|---|---|---|
| 游戏内部代码大改 | 20 处改写内部代码（`IL`），22 处钩子，55 处读内部成员（多数在 HotReload） | **高**，工具不能自动改 |
| 地上的物品变成 `WorldItem` | `Item.NewItem` 9 处，`Main.item` 4 处 | 中，工具能改大部分 |
| 居民对话按钮换了做法 | 1 个文件（居民） | 中；新的最多 32 个按钮，可能可以代替我们自己画的一部分 |
| `Entity.active` 取消 | 用到 `Entity` 的地方约 18 处要看 | 低 |
| 弹幕的画图顺序、刷怪信息 | 几处 | 低 |
| Subworld Library 也要升级 | WorldTravel 靠它；公开的只有一个分支，没看到 1.4.5 的工作 | **不在我们手里** |

好的一面：改写内部代码的 8 个文件都会在对不上时写进日志。

## 五、决定

**保持不变**
- 继续分成 12 个小模组：工具归工具，内容归内容。
- 继续用 C#，不用 Rust；不依赖 Luminance 或 Daybreak；不做钩子包装；网络消息的格式不改。
- 现在留在 1.4.4。等 tModLoader 给出 1.4.5 预览版再移植，太早会反复返工。

**要补的，按顺序**

| 顺序 | 做什么 | 怎样算完成 | 大小 |
|---|---|---|---|
| 0 | 在真游戏里看一遍 | 先看 148–155，再看更早的 | 要用户 |
| 1 | **接上进度和难度**：读原版的 `Condition`、Boss 进度、专家和大师、血月等事件；村庄的级别、袭击、价钱和怪物的强度都能用 | 别的模组写一个条件就能用；血月时村庄会守夜；专家模式怪物更强；存档不变 | 中 |
| 2 | **接上原版的配套清单**：旗帜、图鉴说明、掉落、大地图上的村庄图标、区域和音乐（音乐先用原版的） | 自动检查每只怪物和每个区域有没有缺 | 中 |
| 3 | **为 1.4.5 做准备**：列出所有碰到游戏内部的地方，自动检查有没有多出来；能不用 `IL` 的改掉 | 一份清单加一个测试；移植时照单修改 | 小 |
| 4 | **对外接口 `Mod.Call`**：查地点、查好感、加事件 | 不引用我们的模组也能用；写错时日志说清楚 | 小 |
| 5 | **界面合成一个部件** | 3 个窗口用同一套，支持手柄和缩放 | 中 |
| 6 | **画布和拖尾**，接着现在的粒子工具 | 每帧 ≤ 1 ms；没有东西画时不花时间 | 中，做招式或 Boss 之前 |

为什么 1 和 2 在 1.4.5 前面：它们用的是公开接口，移植工具大多能改，不会白做。第 3 项很小，可以穿插。

编号在 [VANILLA](../requirements/VANILLA.md) GA1–GA12，步骤和状态在 [PLAN](../PLAN.md)。

## 六、来源

[1.4.5 支持说明](https://github.com/tModLoader/tModLoader/issues/5070)、[1.4.5 移植指南](https://github.com/tModLoader/tModLoader/blob/1.4.5/MigrationGuide_1.4.5.md)、[Magic Storage](https://github.com/blushiemagic/MagicStorage)、[Boss Checklist](https://github.com/JavidPack/BossChecklist)、[Luminance](https://github.com/LucilleKarma/Luminance)、[星光之河](https://github.com/ProjectStarlight/StarlightRiver)、[Spirit Reforged](https://github.com/GabeHasWon/SpiritReforged)、[Terraria Overhaul](https://github.com/Mirsario/TerrariaOverhaul)、[Everglow](https://github.com/CycloneClub/Everglow)、[Infernum](https://github.com/InfernumTeam/InfernumMode)、[Fargo 魂](https://github.com/Fargowilta/FargowiltasSouls)、[Calamity](https://github.com/CalamityTeam/CalamityModPublic)、[Daybreak](https://github.com/gold-meridian/daybreak-mod)、[Subworld Library](https://github.com/jjohnsnaill/SubworldLibrary)。
