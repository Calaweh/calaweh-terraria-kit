# 生态的资料（2027-01-03）

给 [BIOMES](../requirements/BIOMES.md) 用的。方块数量直接读自 tModLoader v2026.10 的游戏文件，其他来自各自的维基和搜索摘要。

## 原版怎样认出一个生态

数玩家周围约 170×125 格里的方块。

| 生态 | 需要 | 备注 |
|---|---|---|
| 雪地、沙漠 | 1500 | |
| 腐化、血腥、微光 | 300 | 附近的神圣方块会提高腐化、血腥的门槛，反过来也一样 |
| 丛林 | 140 | |
| 神圣 | 125 | |
| 发光蘑菇 | 100 | |
| 陨石 | 75 | |
| 墓地 | 28 格，约 7 个墓碑 | 从 16 格开始有雾，36 格最强：原版唯一明显的“强度” |
| 海边 | 离边缘约 340 格以内 | 只看位置 |
| 太空、地表、地下、洞穴、地狱 | 高度 | |
| 地牢、丛林神庙、地下沙漠 | 还要身后是对应的墙 | |
| 腐化沙漠、神圣冰原等 | 两种条件同时成立 | |
| 绿洲、蜘蛛洞、花岗岩、大理石、蜂巢、宝石洞、发光苔藓、灰烬森林 | 各有各的方法 | |

- 会扩散的只有腐化、血腥、神圣。困难模式后快很多，打败世纪之花后减半；隔开至少 3 格就停。
- 特殊环境很少：太空重力低，陨石烫伤，墓地有雾。
- `ModBiome` 有：判断、先后、背景、水、音乐、地图背景、图鉴、火把和营火。没有：环境效果、强度给其他部分用、分层、过渡带、分配位置。
- 方块的转换和蔓延用 tModLoader 的 `TileLoader.RegisterConversion` 和 `ModBiomeConversion`，不用改游戏内部。

## 模组的独特做法

| 模组 | 做法 | 我们学到的 |
|---|---|---|
| Calamity：深渊 | 四层，越深越暗，氧气掉得越快，防御越低 | 分层和强度（BI3、BI12） |
| Calamity：硫磺海 | 海水慢慢积累中毒，满了才伤人 | 先积累再伤人（BI8） |
| Calamity：星辉感染 | 由陨石带来，自己不扩散，数量有上限 | 出现和上限（BI5、BI7） |
| Thorium：水下深渊 | 整片是水，抽干会补满；气泡可以换气 | 生态里自带解决办法（BI8） |
| Spirit Reforged：稀树草原、盐滩 | 长在两个生态之间的过渡带 | BI13 |
| Redemption：废土 | 玩家引爆才出现；辐射在下雨时更重；防护服可以抵抗 | 玩家造成、受天气影响、可以抵抗（BI5、BI8） |
| Starlight River：月石 | 代替陨石落下，画面扭曲 | 事件带来（BI5） |
| The Depths、Confection | 创建世界时代替地狱或神圣 | 以后可能要“二选一” |

## 常见的问题

- 抢位置：玩家反映不同模组的生态互相挤掉，或根本没有生成。所以要先登记再分配，并写进日志（BI6）。
- 世界生成的大改动容易不兼容：Remnants 的维基列出了一批不能一起用的模组。
- Alternatives Library 主要管“代替原版的哪个生态”，没看到它管环境效果。

## 没查到的

Steam 的页面大多读不到，所以没有订阅数和更新日期。Spooky Mod 每个生态的细节没有看。

## 来源

[原版生态](https://terraria.wiki.gg/wiki/Biomes)、[人工生态](https://terraria.wiki.gg/wiki/Guide:Artificial_biomes)、[扩散](https://terraria.wiki.gg/wiki/Biome_spread)、[深渊](https://calamitymod.wiki.gg/wiki/Abyss)、[硫磺海](https://calamitymod.wiki.gg/wiki/Sulphurous_Sea)、[星辉感染](https://calamitymod.wiki.gg/wiki/Astral_Infection)、[水下深渊](https://thoriummod.wiki.gg/wiki/Aquatic_Depths)、[过渡带](https://spiritmod.wiki.gg/wiki/Spirit_Reforged/Ecotone)、[废土](https://modofredemption.wiki.gg/wiki/Wasteland)、[月石](https://starlightrivermod.wiki.gg/wiki/Biomes)、[Remnants](https://terrariamods.wiki.gg/wiki/Remnants)、[The Depths](https://github.com/Lion8cake/TheDepths)、[Confection](https://github.com/Lion8cake/ConfectionREBAKED)、[Alternatives Library](https://steamcommunity.com/sharedfiles/filedetails/changelog/3375898765)
