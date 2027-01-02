# 碰到游戏内部的地方，和移植到 1.4.5 的顺序

这些地方不是公开的接口。游戏、tModLoader 或 Subworld Library 一更新，它们就可能失效，而编译器不一定会发现。
`tools/inside.py` 在提交时把下表和代码对一遍：多一处或少一处都不能提交。

## 规则

1. 先找公开的做法（`GlobalNPC`、`ModSystem` 等），真的没有才用这里的办法
2. 对不上时要写进日志，并退回原版的做法；不能让游戏停下
3. 加了新的一处：运行 `tools/inside.py --write`，再填最后两栏
4. 给我们自己的小方法挂钩子时，方法要标 `[MethodImpl(MethodImplOptions.NoInlining)]`；开着优化（Y15）时，运行时会把小方法并进调用处，钩子就碰不到了

- **改写**：改方法里面的指令，风险最高。小写的名字是代码里的变量，看同一行的“用名字找的”
- **钩子**：包住整个方法。方法没有了，编译就不过
- **用名字找的**：反射。没有了，要到运行时才知道

## 清单

<!-- inside.py -->
| 文件 | 改写 | 钩子 | 用名字找的 | 做什么 | 对不上时 |
|---|---|---|---|---|---|
| `mods/ActionKit/Game/Breaking.cs` |  |  | `GetPickaxeDamage` | 怪物挖方块时，用玩家镐子的伤害算法 | 怪物挖不动，日志报错 |
| `mods/ActionKit/Game/Effects.cs` |  | `Main.DrawDust` |  | 在原版尘粒之后画我们的粒子 | 编译不过 |
| `mods/BigWorld/BigWorldSystem.cs` | `WorldGen.makeTemple` | `WorldFile.LoadWorld` `WorldGen.CreateNewWorld` `WorldGen.clearWorld` |  | 按新的大小生成和读取世界；放大神庙的房间 | 日志提醒，很宽的世界可能生成失败 |
| `mods/BigWorld/FastTrackGenerator.cs` |  | `calculate` `place` | `CalculateStateForLocation` `InvalidTiles` `InvalidWalls` `Place` | 矿车轨道生成得更快 | 日志提醒，用原版的速度 |
| `mods/BigWorld/NearbyClusters.cs` |  |  | `Height` `Position` `Width` `_items` `_size` | 沙漠只看附近的洞穴 | 日志提醒，每一段都看全部，较慢 |
| `mods/BigWorld/ParallelDesertSystem.cs` | `method` | `WorldGen.UpdateDesertHiveBounds` `method` | `PlaceClustersArea` `Terraria.GameContent.Biomes.Desert.DesertHive` | 沙漠分成几段同时生成 | 日志提醒，只用一个核心 |
| `mods/HotReload/HotReload.cs` |  |  | `FirstRecipeForItem` `HotReloaded` `SetupRecipes` | 更换后重新加入合成表；`HotReloaded` 是我们自己的约定 | 报错并改为重新加载全部模组 |
| `mods/HotReload/Living.cs` |  |  | `LoadGlobals` `SaveGlobals` | 更换时保留物品上的资料 | 报错并改为重新加载全部模组 |
| `mods/HotReload/ModFile.cs` |  |  | `Close` `File` `Reload` `ReloadLanguage` `RootContentSource` `SubmitLoadedContent` `_assets` `_effects` `_shader` `_shaderData` `_sources` `ownValue` | 更换模组文件、图片、音效和语言 | 报错并改为重新加载全部模组 |
| `mods/HotReload/Others.cs` |  |  | `Add` `Commands` `Index` `Method` `RebuildHooks` `ResizeArrays` `Systems` `SystemsByMod` `UpdateHookLists` `_dollPlayer` `defaultInstances` `hookGlobals` `hookGlobalsByType` `hooks` `indices` `modHooks` `modPlayers` `players` | 更换全局类和模组系统 | 报错并改为重新加载全部模组 |
| `mods/HotReload/Rerun.cs` |  |  | `Hooks` `ILHooks` `Load` `ReInitialize` `_hookCache` `_npcIndexWhoHoldsHeadIndex` `assemblyDetours` `bossHeads` `detours` `heads` `ilHooks` `loading` `modKeybinds` `nextBossHead` `nextHead` `npcToBossHead` | 更换后重跑 `Load`，换掉旧的钩子 | 报错并改为重新加载全部模组 |
| `mods/HotReload/Slots.cs` |  |  | `BuffLoader` `Content` `ConvertBlockToEntry` `DustLoader` `FinishSetup` `InitTemplateInstance` `Initialized` `ItemLoader` `Mod` `ModItem` `NPCLoader` `PostSetupContent` `ProjectileLoader` `ResetStats` `Terraria.ModLoader.` `Terraria.ModLoader.ContentCache` `Terraria.ModLoader.IO.TileIO` `Terraria.ModLoader.MapEntry` `Terraria.ModLoader.MapLoader` `Texture2D` `TileLoader` `Type` `ValidateType` `WallLoader` `_cachedContent` `_cachedContentForAllMods` `_content` `_data` `_entriesByItemId` `_entriesByNpcNetId` `claw` `color` `colorLookup` `dict` `entries` `getName` `initialized` `loading` `name` `nameFuncs` `readOnlyData` `staff` `tieredDict` `tileTypeAndTileStyleToItemType` | 在运行时加入新内容 | 报错并改为重新加载全部模组 |
| `mods/HotReload/Subworlds.cs` |  |  | `BeginEntering` `SubworldLibrary.SubworldSystem` `current` `main` | 更换后回到原来的子世界 | 玩家留在主世界 |
| `mods/Infuser/Chair/ChairView.cs` |  | `Main.DrawPlayers_BehindNPCs` |  | 在玩家后面画椅子 | 编译不过 |
| `mods/PerfKit/Fixes/SectionSending.cs` | `Main.UpdateServer` | `NetMessage.CompressTileBlock` |  | 地图区块压缩得更快，并分到多帧发送 | 日志提醒，用原版的发送方式 |
| `mods/PerfKit/Fixes/VanillaWarmup.cs` |  |  | `GrowCactus` `UpdateWorld_Inner` `plantDye` | 提前编译会卡顿的大方法 | 日志提醒，游戏中途才编译，会卡一下 |
| `mods/PerfKit/Warmup.cs` | `method` |  |  | 让 .NET 立刻编译；不改内容 | 没有影响 |
| `mods/PlaceKit/Layouts/Loot.cs` |  | `MessageBuffer.GetData` `Player.ItemCheck` `Projectile.Kill` |  | 知道掉落的东西是谁打出来的 | 编译不过 |
| `mods/PlaceKit/Orders/Hands.cs` |  |  | `KillTile_GetItemDrops` | 砍树的人得到对应的木头 | 都当作普通木头 |
| `mods/WindowKit/Words/AccentTag.cs` |  |  | `_handlers` | 卸载时拿掉关键字的标记，游戏自己没有这个方法 | 关掉模组后它会留在内存里，直到重开游戏；别的照常 |
| `mods/WorldKit/Seas/SeaRules.cs` | `method` | `WorldGen.oceanDepths` | `FishingCheck` `FishingCheck_RollItemDrop` `IsPalmOasisTree` `PlaceCatTail` `PlantAlch` `SeaOatWaterCheck` `SpawnNPC` `UpdateWorld_OvergroundTile` | 两段陆地之间的海也算海洋 | 日志提醒，那些海里钓不到海鱼、刷不出海怪 |
| `mods/WorldTravel/Powers/PowerPlayer.cs` |  | `Player.GetPickaxeDamage` |  | `/god` 时一下挖开 | 编译不过 |
| `mods/WorldTravel/Renewal.cs` |  | `load` | `LoadWorld` | 重建一个世界 | 日志提醒，不能重建 |
| `mods/WorldTravel/SafeLeaving.cs` |  | `RemoteClient.Reset` `denyRead` `disconnect` | `DenyRead` `SyncDisconnect` `_connection` `pendingMoves` `playerLocations` | 网络慢的玩家离开世界时不被踢；退出的人马上空出位置 | 日志提醒，可能被踢，或位置占两分钟 |
| `mods/WorldTravel/WorldClosing.cs` |  | `checkClients` | `CheckClients` `link` `pendingMoves` `playerLocations` `subworlds` | 最后一人离开、别人正要进来时，世界不关 | 日志提醒，那名玩家可能要再进一次 |
| `mods/WorldTravel/WorldServers.cs` | `start` | `Netplay.UpdateServerInMainThread` | `playerLocations` | 子世界服务器不弹窗口；大世界生成时不断线 | 日志提醒，会看到窗口，或生成时断线 |
| `mods/WorldTravel/Worlds/Guests.cs` |  | `Main.UpdateTime_SpawnTownNPCs` `WorldGen.SpawnTravelNPC` |  | 原版居民不来我们的世界 | 编译不过 |
| `mods/WorldTravel/Worlds/HeightRules.cs` | `Liquid.Update` `Main.DrawBlack` `Main.DrawInfoAccs` `Main.UpdateAtmosphereTransparencyToSkyColor` `Main.UpdateAudio_DecideOnNewMusic` `MapHelper.CreateMapTile` `NPC.SpawnNPC` `NPC.SpawnWOF` `NPC.UpdateNPC_UpdateGravity` `Player.Update` `Player.UpdateBiomes` `Projectile.FishingCheck` `WallDrawing.DrawWalls` |  | `get_UnderworldLayer` `get_gravity` `gravity` `maxTilesY` `worldSurface` | 我们的世界上面不是太空，下面不是地狱 | 日志提醒，那一处会出现太空或地狱 |
<!-- /inside.py -->

## 移植的顺序

等 tModLoader 给出 1.4.5 的预览版再做。原因见 [BASE_REVIEW](BASE_REVIEW.md)。

1. 装上 .NET 10 和预览版，用官方的 `tModPorter` 改能自动改的
2. 先移植不碰内部的：WorldKit 以外的工具（ClassKit、CrowdKit、MonsterKit、PathKit、ActionKit、PlaceKit）
3. 跑全部无画面测试；旧存档的样本必须打得开（Y1）
4. 按上表一处一处看“改写”。先看日志里的提醒，再改数字
5. WorldTravel 要等 Subworld Library 有 1.4.5 的版本；没有的话，另外决定
6. HotReload 最后做：它碰得最多，但只有开发时用
