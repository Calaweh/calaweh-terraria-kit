# 接上原版

我们的工具要认得原版的进度、难度、事件和配套，而不是另外一个游戏。原因和对照表见 [BASE_REVIEW](../guides/BASE_REVIEW.md)。
这里只有通用的逻辑。文字里提到的 Boss、事件和怪物都是例子，不绑定任何一个。

## 需求

| 编号 | 需求 | 怎样算完成 | 来源 |
|---|---|---|---|
| GA1 | 认得进度 | 任何条件都能问“打败过谁”“困难模式了没有”，原版和别的模组的都一样；直接用原版的 `Condition`，不另记一份 | 用户（跟上原版的模块） |
| GA2 | 认得难度 | 条件能问普通、专家、大师；我们怪物的生命和伤害按原版的规则随难度变 | 用户（跟上原版的模块） |
| GA3 | 认得世界事件 | 血月、日食、入侵、下雨和别的模组的事件，开始和结束时地点都会知道 | 用户（跟上原版的模块） |
| GA4 | 哪里都能用 | 同一个条件能用在地点的事件、级别、价钱和怪物的招式里；别的模组写一个类就能加新条件 | 用户（保持能扩展） |
| GA5 | 不改原版，不占资源 | 原版的进度和怪物不变；旧存档照常打开；200 个地点问一遍 ≤ 0.1 ms；不多发网络数据 | 建议 |
| GA6 | 怪物的配套齐全 | 我们的每只怪物都有旗帜、图鉴说明和掉落，或写明为什么不要；提交时自动检查 | 用户（跟上原版的模块） |
| GA7 | 区域和音乐 | 一个区域可以有自己的背景和音乐，先用原版已有的；离开就恢复 | 用户（跟上原版的模块） |
| GA8 | 大地图上看得到村庄 | 发现过的村庄在大地图上有图标和名字；不多发网络数据 | 建议 |
| GA9 | 为 Terraria 1.4.5 做准备 | 一份清单列出所有碰到游戏内部的地方；多出一处，提交时会提醒 | 建议 |
| GA10 | 不引用我们也能互通 | 别的模组用 `Mod.Call` 查地点、查好感、登记事件；写错时日志说清楚 | 用户（和别的模组兼容） |
| GA11 | 界面用同一套部件 | 现在的 3 个窗口（谈话、航行和重建、注射椅）都换成它；跟着界面缩放，手柄能用 | 建议 |
| GA12 | 像素画布和拖尾 | 特效先画到小画布再放大；每帧 ≤ 1 ms，没有东西画时不花时间；可以关掉 | 建议 |

## 怎样用

| 想要 | 写法 |
|---|---|
| 事件要等某个 Boss 被打败 | `Needs => Need.Tag("village") & Condition.DownedSkeletron` |
| 用别的模组的进度 | `new Condition(说明, () => 那个模组的进度)` |
| 只在某个世界事件里 | `Need.During<BloodMoon>()` |
| 加一种世界事件 | 写一个类继承 `WorldEvent`；内容必须是每台电脑都知道的 |
| 事件开始或结束时做事 | `GlobalPlace.OnWorldEvent` |
| 级别要等世界到某个进度 | `Rank.When`；升上去后不会再掉 |
| 价钱跟着变 | `GlobalPlace.Price` |
| 怪物只在专家模式用的招式 | `Option` 的 `When` 写 `Only.If<NPC>(Condition.InExpertMode)` |
| 区域有自己的音乐或背景 | 写一个类继承 `Scene`；强度低于 Boss 和入侵 |
| 大地图上换图标，或不显示 | `GlobalPlace.MapIcon`、`GlobalPlace.IsOnMap` |
| 新怪物没有某样配套 | 在 `tests/probes/VillageProbe/Monsters.cs` 写下原因，否则测试不过 |
| 做一个窗口 | WindowKit：写一个类继承 `Window`；只要问一句话就继承 `ChoiceWindow` |
| 拖尾 | ActionKit：`new Trail(宽度, 颜色)`，每次更新调用 `Follow`，消失时调用 `Leave` |
| 画成像素风的特效 | ActionKit：每次更新调用 `Canvas.Paint(位置, 怎么画)` |
| 窗口能用手柄 | 每个按钮调用原版的 `SetSnapPoint`，其余不用管 |

只能用关于世界的条件。地点没有玩家，“玩家在哪个地形”这类条件在这里没有意义。
怪物的生命和伤害由原版自动按难度放大，自己不要再乘一次。

## 别的模组怎样互通

不用引用 PlaceKit：`ModLoader.TryGetMod("PlaceKit", out Mod kit)`，再写 `kit.Call("命令", …)`。
进出的都是游戏和 .NET 自己的类型，地点用它的编号文字（`key`）表示。**命令的名字和意思以后不改，只会增加。**

| 命令 | 要给 | 得到 |
|---|---|---|
| `Places` | 标签（可以不给） | 所有地点的 `key`，`string[]` |
| `PlaceAt` | `Vector2` 世界坐标 | 那里的 `key`，没有就是 null |
| `PlaceInfo` | `key` | `Dictionary<string, object>`：`name`、`area`、`tags`、`state`、`event`、`people`、`rank` |
| `Favour` | `key`、`Player` | -100 到 100 |
| `ChangeFavour` | `key`、`Player`、点数 | 真正加了多少。只在单人或服务器有效，别处是 0 |
| `StartEvent` | `key`、`"模组/事件"` | 开始了没有。只在单人或服务器有效，别处是 false |
| `AddEvent` | 你的 `Mod`、名字、秒数、每天的机会、`Func<string, bool>` 适合哪里、开始时做什么、结束时做什么（后两个可以不给） | `"模组/事件"`。只能在你的 `Load` 里 |

用 `AddEvent` 时，在你的 `build.txt` 写 `weakReferences = PlaceKit`，这样 PlaceKit 先加载。
写错时得到 null，日志写明错在哪里和正确的写法。
