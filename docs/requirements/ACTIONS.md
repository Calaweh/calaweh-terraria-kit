# 动作（ActionKit）

玩家和 Boss 共用的动作工具：准备、出手、收招，连招，Boss 的阶段，身体部位，还有会破坏方块的怪物。
它是通用工具，不含任何具体的动作、Boss 或怪物。示例在 `tests/probes/ActionProbe/Examples.cs`。

## 需求

| 编号 | 需求 | 怎样算完成 |
|---|---|---|
| Z1 | 三个部分 | 每个动作有准备、出手、收招，长度可以不同；开始几次就结束几次，被打断也一样 |
| Z2 | 衔接 | 早按一点会记住（0.2 秒）；收招时可以接下一招；优先级高的可以打断；有冷却 |
| Z3 | 组合 | 一个接一个（连招）、同时进行，可以再套在一起；小动作不用改 |
| Z4 | 大家看到的一样 | 网络只说哪一招、什么时候开始；迟到的电脑从中间接上，后面完全一样 |
| Z5 | 大规模 | 200 个在出招、2000 个没事做、登记了 5000 种动作：每次更新 ≤ 0.1 ms |
| Z6 | 怎样选招可以换 | 按机会（少重复）、固定顺序；每招可以有条件；自己写一个类就能换掉 |
| Z7 | Boss 阶段 | 每个阶段有自己的招式、节奏和开场；一击打掉很多血会跳过中间的阶段；不会退回；出手前有预警，每招每人只中一次 |
| Z8 | 破坏方块的规则 | 谁、什么方块、多硬、哪里不准都是规则，别的模组可以加，一个“不”就够；箱子、祭坛、地牢和神庙永远安全；原版怪物不会破坏 |
| Z9 | 保护建筑 | 玩家放的方块和有墙的房子默认不坏，设置可以打开；保存在世界里，5000 块 ≤ 6 KB |
| Z10 | 挖路 | 会走路的怪能挖通土石，绕开不能挖的；居民和怪物各有各的规则，不会混用 |
| Z11 | 身体部位 | 每个部位跟着主体，能单独打；可以和主体共用血量，也可以被打掉；主体没了它也消失 |
| Z12 | 玩家动作 | 用键开始，键可以改；准备时被打会中断；动作中不能用武器，收招时可以；不能替别人出招 |
| Z13 | 不占资源 | 100 个 Boss 每次更新 ≤ 0.3 ms；一次开招 ≤ 24 字节；每次更新最多打 10 块方块；问 1000 块能不能破坏 ≤ 1 ms |
| Z14 | 兼容 | 不改原版的怪物、Boss 和武器；它们身上没有这个模组的任何东西 |
| Z15 | 特效有上限 | 现成特效和新版粒子：同时最多 600 颗星光，每次更新最多开始 8 个现成特效；屏幕外的不做；到时间就消失 |
| Z16 | 特效不占帧 | 600 颗星光每次更新 ≤ 0.3 ms；满了以后再要 1000 次 ≤ 1 ms；没有特效时 1000 次更新 ≤ 0.5 ms。画出来花多少时间要在游戏里看帧数 |
| Z17 | 特效不上网 | 只在各人自己的电脑上做，不发任何数据；服务器什么都不做 |
| Z18 | 特效可以调 | 每个玩家自己设：粒子数量 0–100%，震屏开关 |

## Boss 的一招

```csharp
public class Slam : MonsterMove            // 写了类就登记好了
{
	public static readonly Breaker Fists = new(Power: 100);                 // 像镐力 100

	public override Timing TimingFor(NPC body) => new(40, 6, 30);           // 准备、出手、收招，60 是一秒

	public override void Enter(Run<NPC> run, Phase phase)
	{
		if (phase == Phase.Strike)
			Breaking.Hit(run.Body, Fists, AreaOf(run.Body));                // 打碎地面
	}

	public override void Update(Run<NPC> run)
	{
		if (run.Phase == Phase.Windup)
			Warnings.Area(AreaOf(run.Body), run.Progress);                  // 红色预警，越来越亮
		if (run.Phase == Phase.Strike)
			Hits.OnPlayers(run, AreaOf(run.Body), 30);
	}
}
```

同一招所有怪共用一个对象，所以不要在类里记东西。要记的放在 `run.Memory<T>()`，要随机的用 `run.Chance(n)`，这样每台电脑都一样。

## Boss 的阶段

```csharp
public class Ogre : ModNPC, IActor         // 加上 IActor 就会自己出招
{
	IReadOnlyList<Stage<NPC>> IActor.Stages => stages;

	public override void SetStaticDefaults() => stages = new Stage<NPC>[]
	{
		new(new Option<NPC>(slam, 2), new Option<NPC>(rush, When: npc => npc.HasValidTarget)),
		new(combo) { Begins = npc => npc.life < npc.lifeMax / 2, Opening = roar, Pause = 10, Chooser = new InOrder<NPC>(combo) },
	};
}
```

连招在 `Load` 里加：`Moves<NPC>.Add(Mod, "Combo", new Chain<NPC>(new Rush(), new Slam()))`。同时进行用 `Together`。
不要阶段、想自己决定的怪：`Actor.Of(npc).Ask(move, aim)`。
手臂和头：继承 `BodyPart`，写 `PlaceOn`，再用 `BodyPart.Attach<Arm>(npc)` 接上。部位加上 `IActor` 也能自己出招。

## 会破坏方块的怪

| 想要 | 写 |
|---|---|
| 一招打碎一片 | `Breaking.Hit(npc, breaker, area)` |
| 走路时挖通 | `if (!Breaking.Dig(npc, breaker) && Walker.Of(npc).Follow(...))` |
| 只破坏冰 | `new Breaker(100, Only: type => type == TileID.IceBlock)` |
| 保护一个地方 | 写一个 `BreakRule`，返回 `Verdict.No` |
| 代码盖的房子也要安全 | `Built.Note(x, y)` |
| 方块坏了要做别的事 | `Breaking.Broken += (npc, tile, type) => ...` |

坏掉的方块不掉落（`Drops: true` 才掉），也不会自己长回来。
几种会挖的怪同时在时，只会走大家都能挖的地方，这样谁都不会卡住。

设置：`MonstersBreakBlocks`（默认开）、`AlsoBuildings`（也破坏建筑，默认关）。都由主机决定。

## 玩家的动作

```csharp
public class Dodge : PlayerMove
{
	public override string DefaultKey => "F";                               // 玩家可以在控制设置里改
	public override int Cooldown => 40;
	public override Timing TimingFor(Player body) => new(2, 14, 6);

	public override void Update(Run<Player> run)
	{
		if (run.Phase == Phase.Strike)
			run.Body.velocity.X = run.Aim.X < run.Body.Center.X ? -9 : 9;
	}
}
```

打怪用 `Hits.OnMonsters`。没有键的动作由代码开始：`PlayerActor.Of(player).Ask(move, aim)`，例如给一件饰品。

## 怎样做到的

| 部分 | 文件 | 设计模式 |
|---|---|---|
| 动作和一次表演 | `Core/Move.cs` | State；动作本身共用（Flyweight） |
| 身体：一次一招、缓冲、冷却 | `Core/Performer.cs` | Command、Observer |
| 连招、同时 | `Core/Combined.cs` | Composite |
| 选招、阶段 | `Core/Fighter.cs` | Strategy、State |
| 规则和排队 | `Core/Orders.cs` | Strategy |
| 登记 | `Game/Moves.cs` | Registry |
| 怪物、玩家 | `Game/Actor.cs`、`Game/PlayerMoves.cs` | |
| 破坏、玩家放的方块 | `Game/Breaking.cs`、`Game/Built.cs` | Registry、Observer |

`Core` 不需要游戏，单独测试。

## 还没有的

- 预警的颜色和亮度没有在真实游戏里看过，要等第一个用它的 Boss
- 玩家动作的身体姿势和特效由每个动作自己画
- 居民村庄里天然的地面默认可以被破坏；要保护就加一个 `BreakRule`
- 群众（CrowdKit）只有变成真怪以后才能用
