# 好感、惩罚和官员

村庄记得每个玩家做过什么，好感太低就有后果。PlaceKit 只有通用的部分，具体的官员和惩罚在 WorldTravel。

## 需求

| 编号 | 需求 | 内容 | 来源 |
|---|---|---|---|
| LA1 | 每个村庄对每个玩家有一个数值 | 好感 -100 到 100。每次变化都有原因（`Deed`），可以设一天的上限；一整天没做坏事，负的好感回升 5。旧世界的好感照旧 | 用户（回升是建议） |
| LA2 | 拆村庄会扣好感 | 玩家用工具或炸弹弄坏 4 块扣 1 点；一件家具算一块。天然的地面、自己放的方块、怪物和居民弄坏的都不算。背后的墙不算，因为没有记录是谁放的 | 用户（数字是建议） |
| LA3 | 到了界线就有后果 | 一种后果写一个 `Consequence`：开始和结束是两个不同的数，所以不会来回跳。默认 -15 警告，-30 官员出动，-60 全村敌对 | 用户（数字是建议） |
| LA4 | 太过分时村民敌对 | -60 起全村把玩家当敌人，不会因为走开而结束；好感回到 -30 或者道歉就和好，而且不会马上又开始 | 用户 |
| LA5 | 官员只有几个 | 人数跟着级别（`Rank.MostOfficials`）：小村庄 1，城镇 3；设置里还有总上限。装备和生命比别人好；有人不在了，一天后补上 | 用户（数字是建议） |
| LA6 | 官员不能被委托 | 谈话里没有雇用他们的选项，服务器也不接受 | 用户 |
| LA7 | 官员惩罚玩家 | 走到玩家身边执行，完成后好感 +20；一分钟内追不到，再扣 8。已经开战时不派官员 | 用户（数字是建议） |
| LA8 | 每个官员的行为可以自己定 | 惩罚（`Punishment`）和怎样过去（`Approach`）各写一个类；职业列出自己会用哪些惩罚。可以一次派多人 | 用户 |
| LA9 | 每一点都说得清来由 | 每个玩家记最近 12 条：做了什么、几点、哪一天；同一天同一件事合成一条。`/place favour` 列出来 | 用户 |
| LA10 | 不拖慢游戏，不多占网络 | 一秒最多发一次好感，只发数字；原因只留在服务器。200 个村每秒一共 ≤ 1 毫秒 | 用户 |
| LA11 | 我们村庄的官员 | 治安官、执法官、卫队长。有钱的罚五分之一（50 银到 10 金），进村庄金库；没钱的扣住 12 秒，用不了东西 | 用户（名字和数字是建议） |
| LA12 | 追溯规则 | 写在 [TRACEABILITY](../TRACEABILITY.md) 开头，提交时自动检查 | 用户 |

## 基础和扩展

| 基础（PlaceKit，`Law/`） | 扩展（WorldTravel 或别的模组） |
|---|---|
| `Favour`：好感和记录 | 新的原因：写一个 `Deed`，再调用 `Do<它>(玩家)` |
| `Conduct`：谁现在有什么后果 | 新的后果：写一个 `Consequence`，好的坏的都行 |
| `Officials`：补人、派人 | 新的官员：写一个 `Job`，`IsOfficial => true` |
| `Duty`：一个官员去找玩家的过程 | 新的惩罚：写一个 `Punishment` |
| `OnFoot`：走过去 | 新的来法：写一个 `Approach` |

基础不认识任何具体的官员。测试用的小模组只靠右边的类加了一套自己的官员、惩罚和来法（LA8）。

```csharp
public class Sheriff : Job
{
	public override bool IsOfficial => true;
	public override int[] Weapons => new int[] { ItemID.PlatinumBroadsword };
	public override IEnumerable<Punishment> Punishments => new Punishment[] { ModContent.GetInstance<Jail>() };
}

public class Jail : Punishment
{
	public override int People => 2;
	public override Progress Work(Duty duty, Worker worker, Player player)
	{
		player.Teleport(...);
		return Progress.Done;
	}
}
```

## 以后要做，现在只留好位置

| 想法 | 接在哪里 |
|---|---|
| 村庄核心把官员传送到玩家身边 | 写一个 `Approach`：`Weight` 看核心在不在，`OnBegin` 传送。现在派人时官员必须有身体，玩家离村太远时要先让他们出现 |
| 用怪物的队列战术包围玩家 | 同一个 `Approach` 的 `Lead`：`duty.Index` 和 `duty.Count` 是队里的位置，再接 MonsterKit 的 `Formation` |
