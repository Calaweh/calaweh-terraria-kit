# 职务、隔墙说话、对话触发事情、村庄外的人

用户的话（2027-01-03）：破坏比创造容易，而且没有后果，所以要在村庄和城市里限制它，但不失去自由的乐趣；村民要更像真人，有地位和成长；大城市要更有策略才打得下。城墙太厚时也要能和守卫说话；村庄外也有独自生活或结伴的人；和某个人说话可以引出一场 Boss 战。

**具体的职务、人物和 Boss 都是例子，这里只保留逻辑**：加一个只写一个小类，PlaceKit 不用改。数字和做法是 Claude 的建议。

## 1. 四个通用的基础（做好了）

| 编号 | 需求 | 内容 | 来源 |
|---|---|---|---|
| RO1 | 一种职务一个类 | 职业以外的责任。写明几个名额、至少多少人、谁合适、先后。别的模组也能加。名额看地方，所以小村自然缺职务 | 用户（写法是建议） |
| RO2 | 自己找人，也会缺人 | 自动分配，一个人可以有几个；有人挨饿时先不分配；人没了要等几天才有新的；可以有代班，效果打折；跟世界一起保存 | 用户（数字是建议） |
| RO3 | 地点的功能要有人 | 一个功能写明需要哪些职务、要不要村庄核心；缺人就没有，只剩代班就弱。用之前问一句“现在有多强” | 用户 |
| RO4 | 职务可以有自己的位置 | 在写明的时间站到那里，可以选危险时也不走 | 建议 |
| RO5 | 隔着墙说话 | 城门外放一个说话点，墙多厚都行。回答的是负责的人，没有就是守卫；都倒下了就没有人回答 | 用户（做法是建议） |
| RO6 | 和面对面一样 | 里面的人先开口叫你；菜单、付钱、讨价还价都能用；说话时守卫也停下来；只有站在说话点旁边，服务器才答应 | 用户（做法是建议） |
| RO7 | 对话触发事情 | 谁 + 什么条件 + 玩家同意 = 发生什么。先问一次；几件事要么全部发生，要么都不发生并退钱；可以限制多久一次或只有一次，会保存 | 用户 |
| RO8 | 不属于村庄的人 | 一个人或几个人一起，也有职业、职务、性格、背包、对话和对玩家的记忆。不占地，不盖房，脚下发生什么都与他们无关 | 用户 |
| RO9 | 会走 | 留在原地、在附近走、去各个村庄，也能自己写。有人看见时用脚走，没人看见时只移动数据；会保存 | 用户（做法是建议） |
| RO10 | 有上限，生死可以选 | 每一种和全部都有上限（设置里可以改）；默认倒下后半天回来，也可以写明会死，死光了这群人就消失 | 建议 |
| RO11 | 不拖慢 | 200 群没人看见的人，每秒合计 ≤ 2 毫秒 | 建议 |

## 2. 以后用它们做的（用户要的方向，细节还没定）

| 编号 | 需求 | 内容 | 来源 |
|---|---|---|---|
| RO12 | 第一批职务 | 建议先做守护者、传送师、封印师、工程师、估价师、内应；用户还没确认 | 用户，以后 |
| RO13 | 破坏都经过村庄核心 | 核心在，村里的破坏都知道，不需要目击者；很小的村只知道有东西坏了，不知道是谁；核心没了就没人知道。自己放的随时能拆，村外不限制，第一次先警告 | 用户，以后 |
| RO14 | 封印建造能力 | 只在被通缉或交战时，封印师周围约 40 格，可以打断；用原版撒旦军团的效果。强弱两种都可以：只封建造，或连钩爪、传送和飞行 | 用户，以后 |
| RO15 | 更小和更大的级别 | 2–5 人只有复活，而且慢；6–20 人有守卫、一名队长、近处传送；21–50 人有三名队长、守护者、远处传送；50 人以上是大城市，有封印师 | 用户（数字是建议），以后 |
| RO16 | 资历 | 学徒 → 熟手 → 师傅，影响做得多好 | 用户，以后 |
| RO17 | 玩家的身份 | 外人 → 访客 → 居民 → 荣誉市民 → 领主，决定能不能建造 | 用户，以后 |
| RO18 | 城门的对话 | 说明来意、交过路费、出示身份、找镇长、贿赂、离开；进城永远还有别的办法 | 用户，以后 |

## 3. 怎样用

代码在 `mods/PlaceKit/` 的 `Roles/`、`Voices/`、`Deals/`、`Bands/`。完整的例子：`tests/probes/WorkProbe/Roles.cs`。

```csharp
// 职务和需要它的功能
public class Keeper : Office
{
	public override int LeastPeople => 20;
	public override float Suits(Place place, Persona who) => who.Job.Fights ? 1 : 0;
	public override float DeputyStrength => 0.5f;
}
public class FarCall : Faculty
{
	public override bool NeedsHeart => true;
	public override IEnumerable<Office> Needs => new[] { ModContent.GetInstance<Keeper>() };
}
float strength = Faculty.StrengthAt<FarCall>(place);   // 0 到 1

// 城门外可以说话的地方；说话的人是 Answers 为 true 的职务，或守卫
place.Get<VoicePoints>().Open(ground);

// 对话触发事情
public class Wake : Deal
{
	public override int Rest => Once;
	public override bool IsFrom(Talk talk) => talk.Job is Hermit;
	public override Effect What(Talk talk) => Effect.Boss(NPCID.EyeofCthulhu) & Effect.Favour(5);
}

// 村庄外的人
Band.Make("Mods.MyMod.Friends", feet, ModContent.GetInstance<Wandering>(), new[] { new Companion(ModContent.GetInstance<Hermit>()) });
```

- 让他们自己出现：写一个 `Wanderers`，说明最多几群、多久来一次、在哪里。
- 只在隔着墙时才有的话题：看 `talk.Through`。
- 大多数关于土地的数据（仓库、田、修房子、战争、级别）不用在 `Band` 上：`PlaceData.NeedsGround`。
- 命令：`/place voice` 在脚下放或拿掉说话点，`/place offices` 看谁有什么职务、功能有多强。
