# 作物：会长的东西都用同一套

矿脉、树、药草都会长，但以前各写各的，所以加不了宝石树。这里把它们合成一个基础，放在 PlaceKit。

用户的话（2027-01-02）：矿脉可以像叶绿矿那样种，也可以像原版的宝石树那样种。**矿和宝石树是例子，保留的是逻辑**：以后加一种作物，只写一个小类。表里的数字和做法是 Claude 的建议，用户可以改。

| 编号 | 需求 | 内容 | 来源 |
|---|---|---|---|
| CR1 | 一种作物一个类 | 写明五件事：用什么种子、种在哪里、怎么长、什么时候收和收到什么、上限。别的模组也能加，PlaceKit 不用改 | 用户（五件事是建议） |
| CR2 | 三种长法，也能自己写 | **蔓延**：一格变成旁边的一格（叶绿矿）；**长成一棵**：树苗一次长成（宝石树）；**慢慢成熟**：一格换几个样子（药草） | 用户（第三种是建议） |
| CR3 | 一定有上限 | 一块地最多多少、一个地方最多几块、附近太密就停。作物没有写上限时，加载就报错 | 用户 |
| CR4 | 种子不断 | 收的时候留下种子，或留一点不收；来源恢复得了（接 EC6、EC7） | 建议 |
| CR5 | 旧的不变 | 矿脉、树、药草换成作物后，表现和 EC2–EC5、D18 一样；旧存档照样打开，公开的接口不消失（Y4） | 建议 |
| CR6 | 居民会种宝石树 | 七种宝石，用原版的种子和方块；种在天然的石头上，和原版一样要在地下、要有空间。砍下来得到宝石和种子，再种回去；一个地方最多 6 棵 | 用户（数量是建议） |
| CR7 | 不拖慢 | 没有东西要长时不花时间；Y11–Y13、V8 仍然达标 | 建议 |
| CR8 | 证明能扩展 | 测试模组加一种自己的作物和一种自己的长法，框架一行不改 | 建议 |
| CR9 | 玩家自己种矿脉 | 先定好规则再做，不能变成无限刷矿 | 用户，以后 |

## 做法和加一种作物

- 代码在 `mods/PlaceKit/Crops/`。`Crop` 是作物，`Growing` 是长法，`Fields` 记住一个地方种了什么、哪里还有空地，`TendCrops` 是居民去种和收的任务。
- 一个最小的作物：

```csharp
public class Bean : Crop
{
	public override int Seed => ItemID.PumpkinSeed;
	public override Growing Growth => ModContent.GetInstance<Ripening>();
	public override int MostInPlace => 10;
	public override bool CanPlantAt(Place place, Point at) => ...;   // 哪里可以种
	public override bool IsYoung(Place place, Point at) => ...;      // 还在长
	public override bool IsGrown(Place place, Point at) => ...;      // 长好了
	public override int NextStage(Place place, Point at) => ...;     // 下一个样子
	public override int Produce(Place place, Point at) => ...;       // 收到什么
}
```

- 其他都有默认做法，需要时再改：怎样种下（`Plant`）、怎样收（`Take`、`IsFelled`）、谁来做（`Suits`）、仓库里多少就够（`Enough`）、太密（`Crowded`、`CrowdedWithin`）、几种作物合用一个上限（`SharesLimit`）。
- 矿脉、树和药草的 `IsTended` 是 false：它们有自己的任务，不会做两次。
- 完整的例子：`tests/probes/WorkProbe/Crops.cs` 的 `Vine`（自己的长法）和 `Glitter`（蔓延）。
