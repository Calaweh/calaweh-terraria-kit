# 职业、天赋、能量条和共鸣（ClassKit）

ClassKit 只是工具，里面**没有任何职业**。具体的职业、天赋以后写在内容模组里，不用改 ClassKit。
目前的例子只在测试里：`tests/probes/ClassProbe/Examples.cs`。

## 需求

| 编号 | 需求 | 怎样算完成 |
|---|---|---|
| K1 | 不写死职业 | 别的模组写一个类就多一个职业、天赋、能量条或共鸣；职业可以有自己的伤害类型；ClassKit 自己一个都没有 |
| K2 | 一人可以同时有几个职业，随时换 | 强度按顺序（默认 100%、50%）；换掉再换回来，经验还在 |
| K3 | 天赋自由搭配，不是一棵树 | 只受点数限制；可以先锁住，以后解锁 |
| K4 | 能量条充满后释放 | 没满不能放；效果按时结束；死亡时清空 |
| K5 | 共鸣可以双向，队友之间和自己的职业之间都有效 | 同一种不叠加，取最强；有数量上限和距离；可以一直有效，也可以触发后有效一段时间 |
| K6 | 战斗中不能更换 | 受伤后 5 秒内和 Boss 战中不行，之后可以 |
| K7 | 选择不会丢 | 重新保存后一样；缺少的模组装回来、规则改回来以后，原来的选择还在 |
| K8 | 多人时大家算出的结果一样 | 服务器、其他玩家、后来加入的人和另一个世界都知道；超出规则、不存在或冒充别人的消息无效 |
| K9 | 几乎不占资源 | 没有变化时 0 条消息；一条消息 ≤ 32 字节；16 人每次更新 ≤ 0.1 ms；日志没有异常 |

## 五个可以继承的类

| 类 | 用来做 | 必须写 |
|---|---|---|
| `Perk` | 下面四个的共同父类 | 不直接继承 |
| `CharacterClass` | 职业。`Tags` 是自由的标签，例如 `"magic"` | 无 |
| `Talent` | 天赋。`Cost` 是点数，`StartsUnlocked` 决定是否先锁住 | 无 |
| `Meter` | 能量条。`Charge` 里慢慢增减，`OnHit`、`OnHurt` 里充能 | `Duration` |
| `Bond` | 共鸣。`Duration` 为 0 就一直有效 | `Connects` |

写一个类就够了，不用注册，也可以写在任何模组里：

```csharp
public class Tinkerer : CharacterClass
{
	public override string[] Tags => new[] { "machine" };
	public override void Update(Player player, float strength) => player.GetDamage<Gadget>() += 0.2f * strength;
}

// 机关类职业和任何其他职业互相加防御，以后新加的职业也自动算在内。
public class Workshop : Bond
{
	public override bool Connects(CharacterClass giver, CharacterClass receiver) => giver.Is("machine") != receiver.Is("machine");
	public override void Update(Player player, float strength) => player.statDefense += (int)(8 * strength);
}
```

- `Update` 在所有电脑上运行，结果必须一样，所以不要用随机数，也不要用只有自己知道的东西（经验、能量条充了多少）
- 其他方法只在玩家自己的电脑上运行
- 每个类只有一个对象，所有玩家共用，不要在里面存某个玩家的数据
- ClassKit 没有提供的钩子：自己写 `ModPlayer`，用 `player.Build().Has<Tinkerer>()` 或 `Strength<T>()` 查询
- 触发式共鸣：给予的一方调用 `player.Build().Trigger(bond)`，可以频繁调用
- 新增或删除一个职业、天赋以后要重新加载模组；改已有类的内容可以直接热更新

## 可以调整的规则

都在模组设置 `ClassKitConfig` 里，由服务器决定，游戏中就能改：每个职业的强度（列表有几项，就能同时有几个职业）、天赋点数、能量条数量、共鸣数量和距离、自己的职业是否互相共鸣、受伤后等几秒才能更换。

## 试用

聊天命令 `/build`：显示现在的状态。`/build add 名字`、`/build remove 名字`、`/build first 名字` 更换，`/build fill` 充满能量条。
第一、二条能量条默认按 V 和 G 释放，第三、四条没有默认按键。

## 还没有做

- 选择界面和能量条的图：先用 `/build` 代替
- 真正的职业和数值
- 经验从哪里来：由内容模组调用 `AddExperience`
- 同时装 Calamity 时怎样避免两套怒气重复：等有了真正的能量条再决定
- 用两个真实游戏客户端测试；目前是真实服务器加模拟玩家
