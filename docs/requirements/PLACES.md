# 地点、居民和事件（PlaceKit）

PlaceKit 只是工具，里面**没有任何村庄、居民或事件**。最底层是**地点**：世界里任何一块有名字、有范围、有状态的地方。村庄只是带有 `"village"` 标签的地点。

## 地点和敌我关系

| 编号 | 需求 | 怎样算完成 |
|---|---|---|
| R1 | 地点 | 有名字、范围、自由的标签和重要的点；可以重叠，取最小的；有 1000 个地点时，查询“这里是哪里” ≤ 0.5 µs；知道玩家进出 |
| R2 | 来源不限 | 生成地图时、代码里、游戏中用命令加入，都一样；多人时马上知道 |
| R3 | 状态 | 别的模组可以加状态；改变时通知大家；可以限时，时间到自动换成下一个 |
| R4 | 保存和多人 | 跟着世界保存；新加入的人也知道；没有变化时 0 条消息；缺少模组时不丢它的数据 |
| R5 | 敌我关系 | 只有敌人之间才能造成伤害；一方可以是玩家、怪物队伍、野生怪物或另一个地点 |
| R6 | 平时打不到居民 | 剑、箭、穿透、魔法、追踪、爆炸、召唤物都不扣血；打仗时，旁人和别处的居民也不受影响 |
| R7 | 宣战要说清楚 | 对话里确认，或按住快捷键 1 秒；必须在附近；只算自己，不连累别人 |
| R8 | 战争会结束 | 离开 2 分钟，或道歉赔 2 金币；中途回来就重新计时；离线也算离开 |
| R9 | 宣战后仍防误伤 | 只有挥的武器和瞄准射出的东西算；召唤物、追踪、爆炸、碎片不算，除非用鞭子等标记了目标 |
| R10 | 记仇 | 因离开而和好的，一天内不肯理你；道歉的马上原谅 |
| R11 | 服务器说了算 | 没有宣战的伤害被拒绝，即使对方改过游戏；不能冒充别人；主机可以完全禁止 |
| R12 | 村庄的核心（可选） | 平时挖不动、炸不坏，怪物也不碰它；只有宣战的玩家和敌方士兵能打；被摧毁后地点永远消失，居民离开，房子和箱子留下；受伤会记住，不打仗时三天恢复；放的人能收回，收回不算摧毁；没有核心的地点不会这样消失；可以在设置里关掉 |
| R13 | 敲钟报警 | 守卫同时看见 3 个以上敌人或一个很强的（默认生命 300），跑到钟前敲响，村子进入警戒；单只小怪不惊动全村；两个数可以设置 | 用户 | ✅ |
| R14 | 没有钟时用喊的 | 钟被取下或本来没有时，守卫直接喊，看得见的距离只有一半（30 格） | 用户 | ✅ |
| R15 | 警报会结束 | 看得见敌人时一直警戒；看不见后 30 秒解除；解除后 1 分钟内不再响 | 用户 | ✅ |
| R16 | 居民挨打也算 | 怪物在村子附近（范围外 10 格以内）打到居民，立刻警戒；离村很远时不算 | 用户 | ✅ |
| R17 | 可以讲价 | 能雇的居民可以讲价：客气地问（六成把握，打九折）或狠狠压（两成半，打七折）；好感高、性格友善更容易；一人一天只讲一次 | 用户（数字是建议） | ✅ |
| R18 | 压价太狠有代价 | 狠压没成：他当天加价一成半，村子对你的好感减 2 | 建议 | ✅ |
| R19 | 讲好的价钱管一天 | 一天后恢复原价；存档不丢 | 建议 | ✅ |

## 居民

| 编号 | 需求 | 怎样算完成 |
|---|---|---|
| V1 | 每个人都不同 | 名字、职业、性格、床不重复；外观用游戏的“创建人物”模型，按编号随机搭配，每次都一样 |
| V2 | 跟着地点保存 | 重新打开世界还是这些人，不会变成两个；缺少某个模组时，职业不丢 |
| V3 | 自己过日子 | 干活、散步、中午和傍晚聚会、睡觉、躲雨、躲藏；由时间、天气和地点状态决定；别的模组可以加新的行为 |
| V4 | 走得到 | 自己开门关门、回到自己的床；真的走不到时才直接送过去，尽量在没人看见时 |
| V5 | 聊天 | 右键对话，所有话题一次列出（V12），没有商店；说的话随时间、天气、职业、地点状态而变；对话里也能宣战和道歉，都要再确认一次 |
| V6 | 记得你 | 第一次见面、熟人和老朋友说的话不同；记在玩家身上，不用联网 |
| V7 | 互相聊天 | 头上冒出文字；武器挥得太近会说“小心点” |
| V8 | 不占资源 | 50 人同时活动 ≤ 1.5 ms（包括游戏自己处理 NPC 的时间）；附近没有玩家时 ≤ 0.05 ms，世界里也没有他们的身体；没有变化时，每人每秒的消息 ≤ 0.7 条 |
| V9 | 只会被打倒 | 半天后回来；规则打开后才会真正死亡 |
| V10 | 保护自己 | 守卫和勇敢的人主动对抗敌人，其他人躲起来 |
| V11 | 普通居民也有武器，攻击方式和玩家一样 | 近战按武器的伤害、速度和大小挥动，弓射出真的箭；敌人靠近才反击，胆小的和伤到一半的会躲；箭不会伤到没有开战的玩家 |
| V12 | 对话菜单 | 打开对话就看到全部能说能做的事，分成“聊天”“委托”“敌对与和解”三栏，点一下就选，不用一个一个切换；委托下面写着价钱；要花钱的和宣战、道歉会再问一次；用手柄时仍是两个按钮 |
| V13 | 复活祭坛（可选） | 被打倒的居民在祭坛旁醒来，再走去做自己的事；没有祭坛时照旧在床边；新建的村庄都有一座，通常同时是核心（R12） |
| V14 | 不会被送到空中 | 床的地板没了，居民不会反复出现在半空再掉下来 |

## 事件

| 编号 | 需求 | 怎样算完成 |
|---|---|---|
| J1 | 事件 | 说明能在哪些地点发生、分几个阶段、怎样算赢和输、结束后地点变成什么状态；同一地点一次只有一个 |
| J2 | 不只是攻打 | 节日、来访和攻打用同一套；节日时居民会聚到广场 |
| J3 | 攻打 | 先警告，再一波一波来；目标是任何地点，按标签选或只选一处；结束后攻击方不再是敌人 |
| J4 | 目标可以换 | 打倒守卫、占住一个点、偷走东西带出去、撑过时间；都能自己再加 |
| J5 | 后果可以选 | 默认只会被打倒，房子不坏；某个事件可以自己改成会真正死亡 |
| J6 | 看得到进度 | 名字、进度、第几波、方向；多人一致；中途加入的人也知道 |
| J7 | 保存 | 中途关掉世界，回来后继续：时间照算，打完的波次不会再来，正在打的那一波重来；模组不见了就平静地结束 |
| J8 | 自己开始和放弃 | 按每天的机会开始，只在有玩家在附近时；之后休息一段时间；所有人离开 60 秒就结束，不算输赢 |
| J9 | 不占资源 | 攻打时每秒 ≤ 0.2 ms；每位玩家每秒的消息 ≤ 1.5 条 |
| J10 | 像积木一样拼 | 条件、阶段和结果各自独立，可以共用和组合，不用为每一段写一个类 |
| J11 | 没事时几乎不花时间 | 没有事件的地点每次 ≤ 1 微秒；有一万种事件时，抽签的时间也一样 |

外观由游戏自己画，和人体模型用的是同一种方法。模组里没有原版图片。

## 怎样用

```csharp
// 生成地图时，或以后任何时候（只在单人或服务器上）
Atlas.Add(new Place("MyMod/harbor")
{
	Name = "Mods.MyMod.Harbor",             // 文字，或语言文件里的键
	Area = new Rectangle(1200, 300, 90, 40),
	Tags = { "village", "harbor" },
	Spots = { new Spot("square", new Point(1240, 330)) },
});

Place here = Atlas.At(player.Center);
Place village = Atlas.Nearest(player.Center, "village");
Atlas.SetState<Attacked>(village);
village.Get<Relations>().Declare(Side.Group("goblins"), lasting: true);
Member.Join(npc, Side.Group("goblins"));   // 这只怪是攻击方
Member.Join(npc, village);                 // 这个人住在村里
```

让人住进去：

```csharp
var people = village.Get<Population>();
people.Add(ModContent.GetInstance<Fisher>());      // 名字、性格和外观随机
```

地点里叫 `"bed"` 的点是床，`"square"` 是聚会的地方，职业的 `Spot`（例如 `"dock"`）是干活的地方。

一次攻打：

```csharp
public class GoblinRaid : AttackEvent
{
	public override bool Fits(Place place) => place.Is("village");          // 或 place.Key == "MyMod/harbor"
	public override float ChancePerDay(Place place) => 0.2f;
	public override Goal Goal(Place place) => new Steal("treasure");        // 或 Beat、Hold、Survive
	public override IReadOnlyList<Wave> Waves(Place place) => new[]
	{
		Wave.Of((NPCID.GoblinPeon, 4), (NPCID.GoblinArcher, 2)),
		new Wave(start => MyTeam.Spawn(start)),                             // 例如 MonsterKit 的一整支队伍
	};
}
```

原版怪物会照常追玩家，不一定走向目标。自己写的怪物可以在 `AI` 里调用 `March.Walk(NPC, speed)`（会找路和爬绳子），或用 `March.GoalOf(NPC)` 读目标。

一个节日：

```csharp
public class Harvest : PlaceEvent
{
	public override bool Fits(Place place) => place.Is("village");
	public override bool Gathers => true;
	public override IReadOnlyList<Phase> Phases(Place place) => new Phase[] { new Lasting(300) };
}
```

用积木拼一个事件：

```csharp
public class Visit : PlaceEvent
{
	public override Need Needs => Need.Tag("village") & Need.Night & !Need.Rain;

	public override IReadOnlyList<Phase> Phases(Place place) => new Phase[]
	{
		new Do(LightLamps),                                     // 做一次
		new Until(Need.That(GuestIsHere), seconds: 120),        // 等，太久就算输
		new AtOnce(new Lasting(60), new Dance()),               // 同时进行
	};

	public override IReadOnlyList<Ending> Endings => new[] { Ending.Won(GiveGift), Ending.Always(PutOutLamps) };
}
```

自己写的 `Phase` 要在关掉世界后接着做，就写 `Save` 和 `Load`。经过的时间会自动保存。

写一个类，继承下面之一，就会自动出现，不用登记：

| 类 | 用来做 |
|---|---|
| `PlaceState` | 新的状态。`IsDangerous`、`IsNormal` 决定居民怎样反应，`Seconds` 和 `Next` 决定多久后换成什么 |
| `PlaceData` | 每个地点多记住一样东西，例如金库或声望。自动保存和同步 |
| `GlobalPlace` | 听所有地点发生的事：加入、移除、状态改变、玩家进出、每秒一次 |
| `WorldPlace` | 代码固定放进世界的地点 |
| `Job` | 职业：在哪里、几点干活，戴什么帽子，拿什么工具，用什么武器（`Weapons`，挥动的或弓），会不会主动迎战。工具用游戏自己的挥动方式；只拿着不挥的把 `Swings` 关掉 |
| `Temper` | 性格 |
| `Habit` | 一种行为。`Wish` 说有多想做，最想做的那一种会赢 |
| `Topic` | 对话里的一个话题 |
| `Remark` | 会说的一组话。`Weight` 决定什么时候说；文字写在语言文件里 |
| `PlaceEvent` | 一种事件，由几个 `Phase` 组成 |
| `AttackEvent` | 一种攻打，由几波 `Wave` 和一个 `Goal` 组成 |

内置状态：平静、警戒（30 秒）、被攻打、被占领、重建中（半天）。

命令（只有主机）：`/place add 名字 [半径] [标签…]`、`/place state <状态>`、`/place people 数量`、`/place event [名字]`（不写名字就停止）、`/place remove`、`/place list`。

规则在模组设置里，由服务器决定：能不能攻击居民、多久恢复和平、记仇多久、道歉的价格、会不会真正死亡。

## 层次

| 文件夹 | 是什么 | 只依赖 |
|---|---|---|
| `Core/` | 纯逻辑，不启动游戏就能测试 | – |
| `Places/` | 地点 | `Core` |
| `Sides/` | 敌我关系 | `Places` |
| `People/` | 居民 | `Places`、`Sides`；会看有没有事件 |
| `Events/` | 事件 | 上面全部 |
