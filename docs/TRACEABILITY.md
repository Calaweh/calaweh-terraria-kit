# 可追溯表

## 规则

每个改动都要能从用户的话一路查到代码和测试，也能反过来查。标“自动”的在提交时检查，不通过就不能提交。

| 规则 | 检查 |
|---|---|
| 新要求先记进 [REQUESTS.md](REQUESTS.md)，再写成有编号的需求，然后才写代码 | 人 |
| 需求写明来源：用户，或者建议。用户没说过的数字要标“建议” | 自动：有“来源”一栏的表不能留空 |
| 每一篇需求都在表里，每个编号都有代码、测试、版本和状态；测试里写着同一个编号 | 自动 |
| 编号不重用，也不消失。不要了，就把状态写成“取消”和原因 | 自动 |
| 每次提交的最后写 `Refs:` 加编号，或 `none` | 自动：编号必须存在 |
| 没测过、没达标照实写，不能写成“自动” | 人 |
| 交付的版本有标签，而且那份代码通过了完整测试 | 自动 |
| 游戏里也一样：村庄对玩家的好感每次变化都有原因和日期（LA9） | 自动 |

## 怎样看这张表

需求 → 代码 → 测试 → 版本。`tools/trace.py` 在每次提交前检查这张表：编号不能漏，文件必须存在，测试里必须真的有这个编号。
查一条需求的所有提交：`tools/trace.py L4`

- “人工 17–25”指 [MANUAL_TEST.md](MANUAL_TEST.md) 里的编号
- “版本”是第一次满足它的版本。0.6 以前的开发没有单独的提交，都包含在第一次提交里
- 状态：**自动** = 自动测试通过；**人工** = 只能由人检查；**部分** = 自动测试通过，但还要人看；**未达标**、**未测**、**未做** 照实写；**取消** 后面写原因

## 世界、机关、命令和工具（[REQUIREMENTS.md](requirements/REQUIREMENTS.md)）

| 编号 | 代码 | 测试 | 版本 | 状态 |
|---|---|---|---|---|
| B1 | `mods/WorldTravel/Boats/Harbor.cs` | `tests/boat_world_test.py` | WorldTravel-0.6 | 自动 |
| B2 | `mods/WorldTravel/Island/IslandBuilder.cs` `mods/WorldTravel/Island/IslandShape.cs` | `tests/boat_world_test.py` | WorldTravel-0.7 | 自动 |
| B3 | `mods/WorldTravel/Boats/HarborMenu.cs` `mods/WorldTravel/Boats/BoatTile.cs` | `tests/client_test.py`，人工 26 | WorldTravel-0.6 | 部分 |
| B4 | `mods/WorldTravel/Boats/Sailor.cs` | `tests/client_test.py`，人工 27 | WorldTravel-0.6 | 部分 |
| A1 | `mods/WorldTravel/Island/Decorations.cs` `art/scripts/export.py` `art/scripts/grove.py` | 人工 41，人工 55 | WorldTravel-0.6 | 人工 |
| W1 | `mods/WorldTravel/Worlds/CustomWorld.cs` `mods/WorldTravel/Worlds/HeightRules.cs` | `tests/height_test.py`，人工 56 | WorldTravel-0.8 | 部分 |
| W2 | `mods/WorldTravel/Worlds/CustomWorld.cs` `mods/WorldTravel/Worlds/HeightRules.cs` | `tests/height_test.py`，人工 56 | WorldTravel-0.8 | 部分 |
| W3 | `mods/WorldTravel/Worlds/CustomWorld.cs` `mods/WorldTravel/Worlds/HeightRules.cs` | `tests/height_test.py` | WorldTravel-0.8 | 自动 |
| W4 | `mods/WorldTravel/Worlds/HeightRules.cs` | `tests/height_test.py` | WorldTravel-0.8 | 自动 |
| L1 | `mods/WorldTravel/Machines/GearTrain.cs` `mods/WorldTravel/Island/SunkenTemple.cs` | `tests/MonsterKit.Tests/GearTests.cs`，人工 45 | WorldTravel-0.7 | 部分 |
| L2 | `mods/WorldTravel/Machines/GearTrain.cs` `mods/WorldTravel/Machines/Gears.cs` `art/scripts/machines.py` | `tests/MonsterKit.Tests/GearTests.cs`，人工 45 | WorldTravel-0.7 | 部分 |
| L3 | `mods/WorldTravel/Machines/Elevator.cs` | `tests/machine_test.py` | WorldTravel-0.7 | 自动 |
| L4 | `mods/WorldTravel/Machines/MovingPlatform.cs` `mods/WorldTravel/Machines/Elevator.cs` | `tests/machine_test.py`，人工 46 | WorldTravel-0.7 | 部分 |
| L5 | `mods/WorldTravel/Machines/Elevator.cs` | `tests/machine_test.py`，人工 47 | WorldTravel-0.7 | 部分 |
| L6 | `mods/WorldTravel/Machines/MovingPlatform.cs` | `tests/machine_test.py`，人工 48 | WorldTravel-0.7 | 部分 |
| L7 | `mods/WorldTravel/Machines/MovingPlatform.cs` | `tests/machine_test.py` | WorldTravel-0.7 | 自动 |
| L8 | `mods/WorldTravel/Machines/Gears.cs` `mods/WorldTravel/Machines/Elevator.cs` | `tests/machine_test.py` | WorldTravel-0.7 | 自动 |
| U1 | `mods/WorldTravel/Villages/CoastBuilder.cs` `mods/WorldTravel/Villages/VillageCoast.cs` | `tests/village_test.py` | WorldTravel-0.13 | 自动 |
| U2 | `mods/WorldTravel/Villages/Styles.cs` `mods/WorldTravel/Villages/Landmarks.cs` `mods/WorldTravel/Villages/VillageThings.cs` `art/scripts/village_export.py` `art/scripts/sprites_export.py` `art/scripts/fountain.py` | 人工 81–83、111、140 | WorldTravel-0.13 | 人工 |
| U3 | `mods/WorldTravel/Villages/Carpenter.cs` `mods/WorldTravel/Villages/Village.cs` | `tests/village_test.py` | WorldTravel-0.13 | 自动 |
| U4 | `mods/WorldTravel/Villages/Village.cs` | `tests/village_test.py` | WorldTravel-0.13 | 自动 |
| U5 | `mods/PathKit/Game/Walker.cs` `mods/PlaceKit/People/Resident.cs` | `tests/village_test.py` | WorldTravel-0.13 | 自动 |
| U6 | `mods/WorldTravel/Villages/Jobs.cs` `mods/WorldTravel/Villages/Sayings.cs` | `tests/village_test.py`，人工 84 | WorldTravel-0.13 | 部分 |
| U7 | `mods/WorldTravel/Villages/VillageEvents.cs` | `tests/village_test.py`，人工 79–80、86 | WorldTravel-0.13 | 部分 |
| U8 | `mods/WorldTravel/Villages/Village.cs` `mods/PlaceKit/Places/Atlas.cs` | `tests/village_test.py` | WorldTravel-0.13 | 自动 |
| U9 | `mods/WorldTravel/Villages/Flock.cs` `art/scripts/sheep.py` | `tests/village_test.py`，人工 89 | WorldTravel-0.13 | 部分 |
| U10 | `mods/WorldTravel/Villages/CoastBuilder.cs` | `tests/village_test.py`，人工 90 | WorldTravel-0.13 | 部分 |
| C1 | `mods/WorldTravel/Powers/PowerCommands.cs` `mods/WorldTravel/Powers/PowerPlayer.cs` `mods/WorldTravel/Powers/TeleportAim.cs` | 人工 17–25 | WorldTravel-0.6 | 人工 |
| C2 | `mods/WorldTravel/TravelCommands.cs` | `tests/village_test.py`，人工 87 | WorldTravel-0.13 | 部分 |
| C3 | `mods/WorldTravel/Worlds/Guests.cs` `mods/WorldTravel/Worlds/CustomWorld.cs` | `tests/village_test.py` | WorldTravel-0.13 | 自动 |
| C4 | `mods/WorldTravel/Renewal.cs` `mods/WindowKit/ChoiceWindow.cs` | `tests/village_test.py`，人工 110 | WorldTravel-0.13 | 部分 |
| C5 | `mods/WorldTravel/Powers/PowerCommands.cs` | 人工 126 | WorldTravel-0.13 | 人工 |
| C6 | `mods/WorldTravel/Powers/Preparations.cs` `mods/WorldTravel/Powers/Guide.cs` | `tests/probes/VillageProbe/Prepared.cs`，人工 141 | WorldTravel-0.13 | 部分 |
| H1 | `mods/HotReload/HotReload.cs` `mods/HotReload/Comparison.cs` `mods/HotReload/Supplement.cs` `mods/HotReload/Patches.cs` | `tests/hot_test.py`，人工 42–43 | HotReload-0.5 | 部分 |
| H2 | `mods/HotReload/Slots.cs` `mods/HotReload/Spares.cs` `mods/HotReload/Others.cs` `mods/HotReload/Living.cs` | `tests/added_test.py`，人工 44、57 | HotReload-0.5 | 部分 |
| H3 | `mods/HotReload/LoadingCode.cs` `mods/HotReload/Rerun.cs` | `tests/hot_test.py`，人工 63–64 | HotReload-0.5 | 部分 |
| G6 | `tools/hot.py` `mods/HotReload/ReturnToWorld.cs` `mods/HotReload/Subworlds.cs` | 人工 58、112 | HotReload-0.5 | 人工 |
| G3 | `tools/trace.py` `tools/git-hooks/commit-msg` | `tests/run.py` | WorldTravel-0.7 | 自动 |
| G4 | `tests/run.py` `tools/git-hooks/post-commit` `tools/git-hooks/reference-transaction` | `tests/run.py` | — | 自动 |
| G5 | `.github/workflows/check.yml` `tools/download.py` | `tests/run.py` | — | 自动 |
| G7 | `tests/run.py` | `tests/judge_test.py` | — | 自动 |
| G8 | `mods/ActionKit/Game/EffectPreview.cs` | 人工 154 | ActionKit-0.2 | 人工 |

## 注射椅（[INFUSER.md](requirements/INFUSER.md)）

| 编号 | 代码 | 测试 | 版本 | 状态 |
|---|---|---|---|---|
| Q1 | `mods/Infuser/Chair/ChairTile.cs` `mods/Infuser/Chair/Items.cs` | `tests/seat_test.py` | Infuser-0.1 | 自动 |
| Q2 | `mods/Infuser/Core/Injection.cs` `mods/Infuser/Chair/Sitter.cs` | `tests/seat_test.py` `tests/MonsterKit.Tests/SeatTests.cs` | Infuser-0.1 | 自动 |
| Q3 | `mods/Infuser/Medicine/Drug.cs` `mods/Infuser/Chair/Pictures.cs` | `tests/seat_test.py`，人工 71 | Infuser-0.1 | 部分 |
| Q4 | `mods/Infuser/Medicine/DrugMeter.cs` | `tests/seat_test.py` | Infuser-0.1 | 自动 |
| Q5 | `mods/Infuser/Talents/SeatTalent.cs` `mods/Infuser/Core/Tree.cs` | `tests/seat_test.py` `tests/MonsterKit.Tests/SeatTests.cs` | Infuser-0.1 | 自动 |
| Q6 | `mods/Infuser/Chair/Items.cs` | `tests/seat_test.py` | Infuser-0.1 | 自动 |
| Q7 | `mods/Infuser/Infuser.cs` | `tests/seat_test.py`，人工 73 | Infuser-0.1 | 部分 |
| Q8 | `mods/Infuser/Chair/Effects.cs` `mods/Infuser/Chair/ChairView.cs` `mods/Infuser/InfuserConfig.cs` | 人工 65–72 | Infuser-0.1 | 人工 |
| Q9 | `mods/Infuser/Infuser.cs` `mods/Infuser/Chair/Sitter.cs` | `tests/seat_test.py` | Infuser-0.1 | 自动 |

## 地点（[PLACES.md](requirements/PLACES.md)）

| 编号 | 代码 | 测试 | 版本 | 状态 |
|---|---|---|---|---|
| R1 | `mods/PlaceKit/Places/Atlas.cs` `mods/PlaceKit/Core/AreaIndex.cs` | `tests/place_test.py` `tests/MonsterKit.Tests/PlaceTests.cs` | PlaceKit-0.8 | 自动 |
| R2 | `mods/PlaceKit/Places/Atlas.cs` `mods/PlaceKit/Places/GlobalPlace.cs` `mods/PlaceKit/Places/PlaceCommand.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| R3 | `mods/PlaceKit/Places/PlaceState.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| R4 | `mods/PlaceKit/Places/Place.cs` `mods/PlaceKit/Packets.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| R5 | `mods/PlaceKit/Sides/Relations.cs` `mods/PlaceKit/Sides/Member.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| R6 | `mods/PlaceKit/Sides/Member.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| R7 | `mods/PlaceKit/Sides/War.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| R8 | `mods/PlaceKit/Core/Ledger.cs` `mods/PlaceKit/Sides/Relations.cs` | `tests/place_test.py` `tests/MonsterKit.Tests/PlaceTests.cs` | PlaceKit-0.8 | 自动 |
| R9 | `mods/PlaceKit/Sides/Member.cs` `mods/PlaceKit/Core/Ledger.cs` | `tests/place_test.py` `tests/MonsterKit.Tests/PlaceTests.cs` | PlaceKit-0.8 | 自动 |
| R10 | `mods/PlaceKit/Core/Ledger.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| R11 | `mods/PlaceKit/Sides/Member.cs` `mods/PlaceKit/Packets.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| R12 | `mods/PlaceKit/Hearts/Heart.cs` `mods/PlaceKit/Hearts/AltarTile.cs` | `tests/work_test.py`，人工 144、145 | PlaceKit-0.8 | 部分 |
| R13 | `mods/PlaceKit/Bells/Alarm.cs` `mods/PlaceKit/Bells/BellTile.cs` `art/scripts/bell.py` | `tests/work_test.py`，人工 151、152 | PlaceKit-0.8 | 部分 |
| R14 | `mods/PlaceKit/Bells/Alarm.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| R15 | `mods/PlaceKit/Bells/Alarm.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| R16 | `mods/PlaceKit/Bells/Alarm.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| R17 | `mods/PlaceKit/Life/Haggle.cs` `mods/PlaceKit/Life/Hired.cs` | `tests/work_test.py`，人工 153 | PlaceKit-0.8 | 部分 |
| R18 | `mods/PlaceKit/Life/Haggle.cs` `mods/PlaceKit/Law/Deed.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| R19 | `mods/PlaceKit/Life/Haggle.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| V1 | `mods/PlaceKit/People/Persona.cs` `mods/PlaceKit/People/Look.cs` | `tests/place_test.py`，人工 74–75 | PlaceKit-0.8 | 部分 |
| V2 | `mods/PlaceKit/People/Population.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| V3 | `mods/PlaceKit/People/Habit.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| V4 | `mods/PlaceKit/People/Resident.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| V5 | `mods/PlaceKit/People/Talk.cs` `mods/PlaceKit/People/Topics.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| V6 | `mods/PlaceKit/People/Talk.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| V7 | `mods/PlaceKit/People/Bubbles.cs` | 人工 77 | PlaceKit-0.8 | 人工 |
| V8 | `mods/PlaceKit/People/Population.cs` `mods/PlaceKit/People/Resident.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| V9 | `mods/PlaceKit/People/Resident.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| V10 | `mods/PlaceKit/People/Fighting.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| V11 | `mods/PlaceKit/People/Fighting.cs` `mods/PlaceKit/Sides/Member.cs` | `tests/place_test.py`，人工 91 | PlaceKit-0.8 | 部分 |
| V12 | `mods/PlaceKit/People/TalkMenu.cs` `mods/PlaceKit/People/Talk.cs` | `tests/place_test.py`，人工 115 | PlaceKit-0.8 | 部分 |
| V13 | `mods/PlaceKit/Hearts/Heart.cs` `mods/PlaceKit/Hearts/AltarTile.cs` `mods/PlaceKit/People/Population.cs` | `tests/work_test.py` `tests/probes/VillageProbe/VillageProbe.cs`，人工 143 | PlaceKit-0.8 | 部分 |
| V14 | `mods/PlaceKit/People/Resident.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| J1 | `mods/PlaceKit/Events/PlaceEvent.cs` `mods/PlaceKit/Events/Happening.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| J2 | `mods/PlaceKit/Events/PlaceEvent.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| J3 | `mods/PlaceKit/Events/Attack.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| J4 | `mods/PlaceKit/Events/Goal.cs` `mods/PlaceKit/Events/March.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| J5 | `mods/PlaceKit/Events/Attack.cs` `mods/PlaceKit/Events/PlaceEvent.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| J6 | `mods/PlaceKit/Events/Happening.cs` `mods/PlaceKit/Events/EventBar.cs` | `tests/place_test.py`，人工 79–80 | PlaceKit-0.8 | 部分 |
| J7 | `mods/PlaceKit/Events/Happening.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| J8 | `mods/PlaceKit/Events/Happening.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| J9 | `mods/PlaceKit/Events/Happening.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| J10 | `mods/PlaceKit/Events/Need.cs` `mods/PlaceKit/Events/Parts.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| J11 | `mods/PlaceKit/Core/Lottery.cs` `mods/PlaceKit/Events/Happening.cs` | `tests/MonsterKit.Tests/PlaceTests.cs` `tests/place_test.py` | PlaceKit-0.8 | 自动 |

## 职业（[CLASSES.md](requirements/CLASSES.md)）

| 编号 | 代码 | 测试 | 版本 | 状态 |
|---|---|---|---|---|
| K1 | `mods/ClassKit/Game/Perk.cs` `mods/ClassKit/Game/Perks.cs` | `tests/class_test.py` | ClassKit-0.1 | 自动 |
| K2 | `mods/ClassKit/Game/BuildPlayer.cs` `mods/ClassKit/Core/Levels.cs` | `tests/class_test.py` `tests/MonsterKit.Tests/ClassTests.cs` | ClassKit-0.1 | 自动 |
| K3 | `mods/ClassKit/Core/Choices.cs` | `tests/class_test.py` `tests/MonsterKit.Tests/ClassTests.cs` | ClassKit-0.1 | 自动 |
| K4 | `mods/ClassKit/Core/Gauge.cs` | `tests/class_test.py` `tests/MonsterKit.Tests/ClassTests.cs` | ClassKit-0.1 | 自动 |
| K5 | `mods/ClassKit/Core/Bonds.cs` `mods/ClassKit/Game/BuildPlayer.cs` | `tests/class_test.py` `tests/MonsterKit.Tests/ClassTests.cs` | ClassKit-0.1 | 自动 |
| K6 | `mods/ClassKit/Game/BuildPlayer.cs` | `tests/class_test.py` | ClassKit-0.1 | 自动 |
| K7 | `mods/ClassKit/Core/Choices.cs` `mods/ClassKit/Game/BuildPlayer.cs` | `tests/class_test.py` `tests/MonsterKit.Tests/ClassTests.cs` | ClassKit-0.1 | 自动 |
| K8 | `mods/ClassKit/Game/Packets.cs` | `tests/class_test.py` | ClassKit-0.1 | 自动 |
| K9 | `mods/ClassKit/Game/Packets.cs` `mods/ClassKit/Game/BuildPlayer.cs` | `tests/class_test.py` | ClassKit-0.1 | 自动 |

## 怪物（[MONSTERS.md](requirements/MONSTERS.md)）

| 编号 | 代码 | 测试 | 版本 | 状态 |
|---|---|---|---|---|
| F1 | `mods/MonsterKit/Game/CoordinatedNPC.cs` | `tests/MonsterKit.Tests/FlockTests.cs` `tests/MonsterKit.Tests/SystemTests.cs` | MonsterKit-0.3 | 自动 |
| F2 | `mods/MonsterKit/Core/Squad.cs` | `tests/MonsterKit.Tests/SquadTests.cs` `tests/perf_gate.py` | MonsterKit-0.3 | 自动 |
| F3 | `mods/MonsterKit/Core/Director.cs` | `tests/MonsterKit.Tests/DirectorTests.cs` | MonsterKit-0.3 | 自动 |
| F4 | `mods/MonsterKit/Core/Flock.cs` | `tests/MonsterKit.Tests/FlockTests.cs` | MonsterKit-0.3 | 自动 |
| F5 | `mods/MonsterKit/Game/Coordination.cs` | `tests/MonsterKit.Tests/SystemTests.cs` | MonsterKit-0.3 | 自动 |
| F6 | `mods/MonsterKit/Game/Coordination.cs` | `tests/MonsterKit.Tests/SystemTests.cs` | MonsterKit-0.3 | 自动 |
| F7 | `mods/MonsterKit/Game/CoordinatedNPC.cs` | `tests/perf_gate.py` | MonsterKit-0.3 | 自动 |
| F8 | `mods/MonsterKit/Core/Sync.cs` `mods/MonsterKit/Game/CoordinatedNPC.cs` | `tests/perf_gate.py` `tests/multiplayer_test.py`，人工 11 | MonsterKit-0.3 | 部分 |
| F9 | `mods/MonsterKit/Game/MonsterLimit.cs` | `tests/perf_gate.py` | MonsterKit-0.3 | 自动 |
| F10 | `mods/MonsterKit/Examples/Monsters.cs` | 人工 7–10 | MonsterKit-0.3 | 人工 |
| F11 | `mods/MonsterKit/Core/Brain.cs` | `tests/MonsterKit.Tests/BrainTests.cs` | MonsterKit-0.3 | 自动 |
| F12 | `mods/MonsterKit/Game/ICoordinatedMonster.cs` | `tests/perf_gate.py` | MonsterKit-0.3 | 自动 |
| F13 | `mods/MonsterKit/Core/Maneuver.cs` `mods/MonsterKit/Game/Tactic.cs` `mods/MonsterKit/Game/Attacks.cs` | `tests/MonsterKit.Tests/ManeuverTests.cs` `tests/tactic_test.py`，人工 36–39 | MonsterKit-0.3 | 部分 |
| F14 | `mods/MonsterKit/Core/Commander.cs` `mods/MonsterKit/Core/JointAttack.cs` `mods/MonsterKit/Core/Director.cs` | `tests/MonsterKit.Tests/CommandModelTests.cs` `tests/tactic_test.py` | MonsterKit-0.4 | 自动 |
| F15 | `mods/MonsterKit/Core/Groups.cs` `mods/MonsterKit/Game/Team.cs` | `tests/MonsterKit.Tests/GroupTests.cs` `tests/MonsterKit.Tests/CommandModelTests.cs` `tests/group_test.py`，人工 59–61 | MonsterKit-0.8.2 | 部分 |
| F16 | `mods/MonsterKit/Core/Maneuver.cs` `mods/MonsterKit/Game/Movement.cs` | `tests/MonsterKit.Tests/ManeuverTests.cs` `tests/group_test.py`，人工 62 | MonsterKit-0.8.2 | 部分 |
| F17 | `mods/MonsterKit/Examples/Goblins/GoblinDigger.cs` `mods/PathKit/Game/Walker.cs` `mods/PathKit/Core/Steps.cs` | `tests/digger_test.py`，人工 103–104 | MonsterKit-0.8.2 | 部分 |
| F18 | `mods/MonsterKit/Game/ToolInHand.cs` `art/scripts/goblin_digger.py` | 人工 114 | MonsterKit-0.8.2 | 人工 |
| N1 | `mods/MonsterKit/Game/Coordination.cs` | `tests/MonsterKit.Tests/SystemTests.cs` `tests/perf_gate.py` | MonsterKit-0.3 | 自动 |
| N2 | `mods/MonsterKit/Core/Director.cs` | `tests/MonsterKit.Tests/SystemTests.cs` | MonsterKit-0.3 | 自动 |
| N3 | `mods/MonsterKit/Core/Director.cs` `mods/MonsterKit/Core/Squad.cs` | `tests/MonsterKit.Tests/DirectorTests.cs` `tests/MonsterKit.Tests/SquadTests.cs` | MonsterKit-0.3 | 自动 |
| N4 | `mods/MonsterKit/Game/Coordination.cs` | `tests/perf_gate.py` | MonsterKit-0.3 | 自动 |
| N5 | `mods/MonsterKit/Core/Sync.cs` | `tests/perf_gate.py` | MonsterKit-0.3 | 自动 |
| N6 | `mods/MonsterKit/Game/Coordination.cs` | `tests/perf_gate.py` | MonsterKit-0.3 | 自动 |
| N7 | `mods/MonsterKit/Game/Movement.cs` | `tests/MonsterKit.Tests/NetworkTests.cs` `tests/client_test.py` | MonsterKit-0.3 | 部分（临界） |

## 找路（[PATHS.md](requirements/PATHS.md)）

| 编号 | 代码 | 测试 | 版本 | 状态 |
|---|---|---|---|---|
| Y1 | `mods/PathKit/Core/Steps.cs` | `tests/MonsterKit.Tests/WayTests.cs` | PathKit-0.4 | 自动 |
| Y2 | `mods/PathKit/Core/Field.cs` | `tests/MonsterKit.Tests/WayTests.cs` | PathKit-0.4 | 自动 |
| Y3 | `mods/PathKit/Core/Planner.cs` | `tests/MonsterKit.Tests/WayTests.cs` `tests/way_test.py` | PathKit-0.4 | 自动 |
| Y4 | `mods/PathKit/Core/Terrain.cs` | `tests/MonsterKit.Tests/WayTests.cs` | PathKit-0.4 | 自动 |
| Y5 | `mods/PathKit/Core/Planner.cs` | `tests/MonsterKit.Tests/WayTests.cs` | PathKit-0.4 | 自动 |
| Y6 | `mods/PathKit/Core/Steps.cs` | `tests/MonsterKit.Tests/WayTests.cs` | PathKit-0.4 | 自动 |
| Y7 | `mods/PathKit/Core/Planner.cs` | `tests/MonsterKit.Tests/WayTests.cs` `tests/way_test.py` | PathKit-0.4 | 自动 |
| Y8 | `mods/PathKit/Game/Walker.cs` `mods/MonsterKit/Game/Movement.cs` `mods/PlaceKit/Events/March.cs` | `tests/way_test.py`，人工 92 | PathKit-0.4 | 部分 |
| Y9 | `mods/PathKit/Game/Paths.cs` | `tests/way_test.py` | PathKit-0.4 | 自动 |
| Y10 | `mods/PathKit/Core/Steps.cs` `mods/PathKit/Game/Paths.cs` | `tests/MonsterKit.Tests/WayTests.cs` | PathKit-0.4 | 自动 |
| Y11 | `mods/PathKit/Game/OldWalkers.cs` `mods/PathKit/PathConfig.cs` | `tests/way_test.py`，人工 100 | PathKit-0.4 | 部分 |
| Y12 | `mods/PathKit/Game/OldWalkers.cs` `mods/PathKit/PathConfig.cs` | `tests/way_test.py`，人工 101 | PathKit-0.4 | 部分 |

## 性能、网络和穿越（[NFR.md](requirements/NFR.md)）

| 编号 | 代码 | 测试 | 版本 | 状态 |
|---|---|---|---|---|
| P1 | `mods/PerfKit/PerfKit.cs` | `tests/load_test.py`（测量，没有自动界限） | WorldTravel-0.6 | 部分 |
| P2 | `mods/PerfKit/FrameBudget.cs` | `tests/multiplayer_test.py` | WorldTravel-0.6 | 自动 |
| P3 | `mods/PerfKit/Fixes/SectionSending.cs` | `tests/multiplayer_test.py` | WorldTravel-0.6 | 自动 |
| P4 | `mods/PerfKit/Warmup.cs` `mods/PerfKit/Fixes/VanillaWarmup.cs` | `tests/multiplayer_test.py` | WorldTravel-0.6 | 自动 |
| P5 | `mods/PerfKit/Warmup.cs` | `tests/load_test.py`（测量，没有自动界限） | — | 未达标 |
| N1 | `mods/PerfKit/PerfKit.cs` | `tests/load_test.py`（测量，没有自动界限） | WorldTravel-0.6 | 部分 |
| N2 | `mods/PerfKit/Fixes/SectionSending.cs` | `tests/load_test.py`（测量，没有自动界限） | WorldTravel-0.6 | 部分 |
| N3 | `mods/PerfKit/PerfKit.cs` | `tests/load_test.py`（测量，没有自动界限） | WorldTravel-0.6 | 部分 |
| N4 | `mods/PerfKit/PerfKit.cs` | `tests/load_test.py`（测量，没有自动界限） | WorldTravel-0.6 | 部分 |
| M1 | `mods/WorldTravel/WorldServers.cs` | `tests/load_test.py`（测量，没有自动界限） | WorldTravel-0.6 | 部分 |
| G1 | `mods/BigWorld/ParallelDesertSystem.cs` `mods/BigWorld/NearbyClusters.cs` `mods/BigWorld/FastTrackGenerator.cs` `mods/BigWorld/ReadyGeneration.cs` `mods/WorldTravel/WorldServers.cs` | `tests/gen_test.py` | — | 自动 |
| G2 | `mods/BigWorld/ParallelDesertSystem.cs` `mods/BigWorld/NearbyClusters.cs` | `tests/gen_test.py` | BigWorld-0.2 | 自动 |
| E1 | `mods/MonsterKit/Game/Movement.cs` | `tests/client_test.py`（测量，没有自动界限），人工 14 | WorldTravel-0.6 | 部分 |
| E2 | `mods/MonsterKit/Game/Coordination.cs` | 人工 14 | WorldTravel-0.6 | 人工 |
| E3 | `mods/MonsterKit/Game/Coordination.cs` | `tests/client_test.py`（测量，没有自动界限），人工 52–53 | WorldTravel-0.6 | 部分 |
| E4 | `mods/MonsterKit/Game/Movement.cs` | `tests/client_test.py`（测量，没有自动界限） | WorldTravel-0.6 | 部分 |
| T1 | `mods/WorldTravel/Powers/TeleportAim.cs` | `tests/client_test.py` | WorldTravel-0.6 | 部分 |
| T2 | `mods/WorldTravel/SafeLeaving.cs` | `tests/leave_test.py` `tests/rejoin_test.py` `tests/client_test.py` | WorldTravel-0.6 | 自动 |
| T3 | `mods/WorldTravel/SafeLeaving.cs` | `tests/leave_test.py` | WorldTravel-0.6 | 自动 |
| T5 | `mods/WorldTravel/WorldClosing.cs` | `tests/leave_test.py`，人工 54 | WorldTravel-0.7.1 | 部分 |
| T6 | `mods/WorldTravel/SafeLeaving.cs` | `tests/rejoin_test.py` | WorldTravel-0.13 | 自动 |
| T7 | `mods/WorldKit/Lands/Edges.cs` | `tests/first_test.py` `tests/probes/VillageProbe/Framed.cs` | — | 自动 |
| T4 | `mods/WorldTravel/TravelCommands.cs` | `tests/multiplayer_test.py` | WorldTravel-0.6 | 自动 |
| S1 | `mods/PerfKit/FrameBudget.cs` | `tests/multiplayer_test.py`（16 人，合并 P2–P4 判断，很少跑） | — | 未达标（临界） |

## 居民的工作（[WORK.md](requirements/WORK.md)）

| 编号 | 代码 | 测试 | 版本 | 状态 |
|---|---|---|---|---|
| D1 | `mods/PlaceKit/Orders/Bag.cs` `mods/PlaceKit/People/Persona.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| D2 | `mods/PlaceKit/Orders/Hands.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| D3 | `mods/PlaceKit/Orders/Storehouse.cs` `mods/PlaceKit/Orders/Crafts.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| D4 | `mods/PlaceKit/Orders/Order.cs` `mods/PlaceKit/Orders/Worker.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| D5 | `mods/PlaceKit/Orders/Building.cs` `mods/PlaceKit/Orders/Blueprint.cs` | `tests/work_test.py`，人工 93 | PlaceKit-0.8 | 部分 |
| D6 | `mods/PlaceKit/Orders/Building.cs` `mods/PlaceKit/Orders/Blueprint.cs` | `tests/work_test.py`，人工 94 | PlaceKit-0.8 | 部分 |
| D7 | `mods/PlaceKit/Orders/Ground.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| D8 | `mods/PlaceKit/Orders/Worker.cs` `mods/PathKit/Core/Steps.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| D9 | `mods/PlaceKit/Life/Hired.cs` | `tests/work_test.py`，人工 95 | PlaceKit-0.8 | 部分 |
| D10 | `mods/PlaceKit/Life/Hired.cs` | `tests/work_test.py`，人工 96 | PlaceKit-0.8 | 部分 |
| D11 | `mods/PlaceKit/Life/Living.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| D12 | `mods/PlaceKit/Life/Living.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| D13 | `mods/PlaceKit/Life/Living.cs` `mods/PlaceKit/Orders/Order.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| D14 | `mods/PlaceKit/Life/Growth.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| D15 | `mods/PlaceKit/Life/Trade.cs` | `tests/work_test.py`，人工 97 | PlaceKit-0.8 | 部分 |
| D16 | `mods/PlaceKit/Life/Trade.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| D17 | `mods/PlaceKit/Orders/Worker.cs` `mods/PlaceKit/Orders/Storehouse.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| D18 | `mods/PlaceKit/Orders/Garden.cs` | `tests/work_test.py`，人工 98 | PlaceKit-0.8 | 部分 |
| D19 | `mods/PlaceKit/Orders/Garden.cs` | `tests/work_test.py`，人工 98 | PlaceKit-0.8 | 部分 |
| D20 | `mods/PlaceKit/Layouts/Layout.cs` `mods/PlaceKit/Layouts/Loot.cs` `mods/PlaceKit/Layouts/LayoutFlag.cs` `mods/PlaceKit/Layouts/Siege.cs` `mods/ActionKit/Game/Breaking.cs` | `tests/flag_test.py`，人工 105–107 | PlaceKit-0.8 | 部分 |
| D21 | `mods/PlaceKit/Orders/TearDown.cs` | `tests/work_test.py`，人工 108 | PlaceKit-0.8 | 部分 |
| D22 | `mods/PlaceKit/Orders/Building.cs` | `tests/work_test.py`，人工 109 | PlaceKit-0.8 | 部分 |

## 群众（[CROWD.md](requirements/CROWD.md)）

| 编号 | 代码 | 测试 | 版本 | 状态 |
|---|---|---|---|---|
| X1 | `mods/CrowdKit/Core/Herd.cs` | `tests/MonsterKit.Tests/HerdTests.cs` `tests/crowd_test.py`，人工 99 | CrowdKit-0.1 | 部分 |
| X2 | `mods/CrowdKit/Core/Herd.cs` | `tests/MonsterKit.Tests/HerdTests.cs` `tests/crowd_test.py` | CrowdKit-0.1 | 自动 |
| X3 | `mods/CrowdKit/Core/Herd.cs` | `tests/MonsterKit.Tests/HerdTests.cs`，人工 99 | CrowdKit-0.1 | 部分 |
| X4 | `mods/CrowdKit/Core/Herd.cs` | `tests/MonsterKit.Tests/HerdTests.cs` | CrowdKit-0.1 | 自动 |
| X5 | `mods/CrowdKit/Core/Corrections.cs` | `tests/MonsterKit.Tests/HerdTests.cs` | CrowdKit-0.1 | 自动 |
| X6 | `mods/CrowdKit/Core/Corrections.cs` | `tests/MonsterKit.Tests/HerdTests.cs` `tests/crowd_test.py` | CrowdKit-0.1 | 自动 |
| X7 | `mods/CrowdKit/Game/Fighting.cs` | `tests/MonsterKit.Tests/HerdTests.cs` `tests/crowd_test.py`，人工 99 | CrowdKit-0.1 | 部分 |
| X8 | `mods/CrowdKit/Game/Crowds.cs` | `tests/crowd_test.py`，人工 99 | CrowdKit-0.1 | 部分 |
| X9 | `mods/CrowdKit/Game/Packets.cs` | `tests/crowd_test.py` | CrowdKit-0.1 | 自动 |
| X10 | `mods/CrowdKit/Core/Herd.cs` | `tests/MonsterKit.Tests/HerdTests.cs` | CrowdKit-0.1 | 自动 |

## 动作（[ACTIONS.md](requirements/ACTIONS.md)）

| 编号 | 代码 | 测试 | 版本 | 状态 |
|---|---|---|---|---|
| Z1 | `mods/ActionKit/Core/Move.cs` | `tests/MonsterKit.Tests/ActionTests.cs` | ActionKit-0.2 | 自动 |
| Z2 | `mods/ActionKit/Core/Performer.cs` | `tests/MonsterKit.Tests/ActionTests.cs` | ActionKit-0.2 | 自动 |
| Z3 | `mods/ActionKit/Core/Combined.cs` | `tests/MonsterKit.Tests/ActionTests.cs` | ActionKit-0.2 | 自动 |
| Z4 | `mods/ActionKit/Core/Move.cs` `mods/ActionKit/Game/Actor.cs` | `tests/MonsterKit.Tests/ActionTests.cs` `tests/action_test.py` | ActionKit-0.2 | 自动 |
| Z5 | `mods/ActionKit/Core/Performer.cs` | `tests/MonsterKit.Tests/ActionTests.cs` | ActionKit-0.2 | 自动 |
| Z6 | `mods/ActionKit/Core/Fighter.cs` | `tests/MonsterKit.Tests/ActionTests.cs` | ActionKit-0.2 | 自动 |
| Z7 | `mods/ActionKit/Core/Fighter.cs` `mods/ActionKit/Game/Actor.cs` `mods/ActionKit/Game/Hits.cs` | `tests/MonsterKit.Tests/ActionTests.cs` `tests/action_test.py` | ActionKit-0.2 | 自动 |
| Z8 | `mods/ActionKit/Game/Breaking.cs` `mods/ActionKit/Core/Orders.cs` | `tests/action_test.py` | ActionKit-0.2 | 自动 |
| Z9 | `mods/ActionKit/Game/Built.cs` `mods/ActionKit/Game/Breaking.cs` | `tests/action_test.py` | ActionKit-0.2 | 自动 |
| Z10 | `mods/ActionKit/Game/Breaking.cs` `mods/PathKit/Core/Steps.cs` | `tests/action_test.py` | ActionKit-0.2 | 自动 |
| Z11 | `mods/ActionKit/Game/BodyPart.cs` | `tests/action_test.py` | ActionKit-0.2 | 自动 |
| Z12 | `mods/ActionKit/Game/PlayerMoves.cs` `mods/ActionKit/Game/Packets.cs` | `tests/action_test.py` | ActionKit-0.2 | 自动 |
| Z13 | `mods/ActionKit/Game/Actor.cs` `mods/ActionKit/Game/Breaking.cs` | `tests/action_test.py` | ActionKit-0.2 | 自动 |
| Z14 | `mods/ActionKit/Game/Actor.cs` | `tests/action_test.py` | ActionKit-0.2 | 自动 |
| Z15 | `mods/ActionKit/Game/Effects.cs` | `tests/action_test.py`，人工 155 | ActionKit-0.2 | 部分 |
| Z16 | `mods/ActionKit/Game/Effects.cs` | `tests/action_test.py`，人工 155 | ActionKit-0.2 | 部分 |
| Z17 | `mods/ActionKit/Game/Effects.cs` | `tests/action_test.py` | ActionKit-0.2 | 自动 |
| Z18 | `mods/ActionKit/ActionEffects.cs` `mods/ActionKit/Game/Effects.cs` | `tests/action_test.py` | ActionKit-0.2 | 自动 |

## 地基（[FOUNDATION.md](requirements/FOUNDATION.md)）

| 编号 | 代码 | 测试 | 版本 | 状态 |
|---|---|---|---|---|
| Y1 | `mods/PlaceKit/Places/PlaceContent.cs` `mods/PlaceKit/Places/PlaceData.cs` `mods/PlaceKit/Orders/Order.cs` | `tests/base_test.py`，人工 127 | PlaceKit-0.8 | 部分 |
| Y2 | `mods/PlaceKit/Places/Atlas.cs` `mods/PlaceKit/Packets.cs` | `tests/base_test.py` | PlaceKit-0.8 | 自动 |
| Y3 | `mods/PlaceKit/Places/Address.cs` `mods/WorldTravel/Worlds/CustomWorld.cs` | `tests/probes/BaseProbe/BaseProbe.cs` | PlaceKit-0.8 | 自动 |
| Y4 | `tests/samples/api-PlaceKit.txt` | `tests/base_test.py` | PlaceKit-0.8 | 自动 |
| Y5 | `tests/samples/places-0.8-deep.nbt` | `tests/probes/BaseProbe/BaseProbe.cs` | PlaceKit-0.8 | 自动 |
| Y6 | `mods/PlaceKit/PlaceKitConfig.cs` `mods/WorldTravel/WorldTravelConfig.cs` | 人工 129 | PlaceKit-0.8 | 人工 |
| Y7 | `mods/PlaceKit/Settings.cs` | `tests/probes/BaseProbe/BaseProbe.cs` | PlaceKit-0.8 | 自动 |
| Y8 | `mods/BigWorld/Localization/zh-Hans_Mods.BigWorld.hjson` `mods/MonsterKit/Localization/zh-Hans_Mods.MonsterKit.hjson` | `tests/language_test.py`，人工 129 | PlaceKit-0.8 | 部分 |
| Y9 | `mods/PlaceKit/Settings.cs` `mods/PlaceKit/People/Stat.cs` | `tests/probes/BaseProbe/BaseProbe.cs` | PlaceKit-0.8 | 自动 |
| Y10 | `mods/PlaceKit/Places/Place.cs` | `tests/base_test.py` | PlaceKit-0.8 | 自动 |
| Y11 | `mods/PlaceKit/Places/Atlas.cs` | `tests/probes/BaseProbe/BaseProbe.cs` | PlaceKit-0.8 | 自动 |
| Y12 | `mods/PlaceKit/Places/Atlas.cs` | `tests/probes/BaseProbe/BaseProbe.cs` | PlaceKit-0.8 | 自动 |
| Y13 | `mods/PlaceKit/Life/Living.cs` | `tests/probes/BaseProbe/BaseProbe.cs` | PlaceKit-0.8 | 自动 |
| Y14 | `mods/BigWorld/BigWorldConfig.cs` | `tests/gen_test.py` | — | 自动 |
| Y15 | `tools/hot.py` | `tests/probes/BaseProbe/BaseProbe.cs` | — | 自动 |

## 居民的生态（[ECOLOGY.md](requirements/ECOLOGY.md)）

| 编号 | 代码 | 测试 | 版本 | 状态 |
|---|---|---|---|---|
| EC1 | `mods/PlaceKit/Orders/Hands.cs` `mods/PlaceKit/Orders/Worker.cs` | `tests/work_test.py`，人工 132 | PlaceKit-0.8 | 部分 |
| EC2 | `mods/PlaceKit/Orders/Garden.cs` | `tests/work_test.py`，人工 132 | PlaceKit-0.8 | 部分 |
| EC3 | `mods/PlaceKit/Orders/Lode.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| EC4 | `mods/PlaceKit/Orders/Lode.cs` | `tests/work_test.py` `tests/probes/VillageProbe/Cycles.cs`，人工 133 | PlaceKit-0.8 | 部分 |
| EC5 | `mods/PlaceKit/Orders/Lode.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| EC6 | `mods/PlaceKit/Life/Source.cs` | `tests/probes/VillageProbe/Cycles.cs` | PlaceKit-0.8 | 自动 |
| EC7 | `mods/PlaceKit/Life/Source.cs` `mods/PlaceKit/Life/Living.cs` | `tests/probes/VillageProbe/Cycles.cs` | PlaceKit-0.8 | 自动 |
| EC8 | `mods/PlaceKit/Life/Market.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| EC9 | `mods/PlaceKit/Life/Market.cs` `mods/PlaceKit/Life/Economy.cs` | `tests/work_test.py` `tests/probes/VillageProbe/Cycles.cs` | PlaceKit-0.8 | 自动 |
| EC10 | `mods/PlaceKit/Life/Market.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| EC11 | `mods/PlaceKit/Life/Market.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| EC12 | `mods/PlaceKit/Life/Trade.cs` | `tests/work_test.py` `tests/probes/WorkProbe/Neighbours.cs` | PlaceKit-0.8 | 自动 |
| EC13 | `mods/PlaceKit/People/Stat.cs` | `tests/probes/BaseProbe/BaseProbe.cs` | PlaceKit-0.8 | 自动 |
| EC14 | `mods/PlaceKit/People/Stat.cs` | `tests/probes/BaseProbe/BaseProbe.cs` | PlaceKit-0.8 | 自动 |
| EC15 | `mods/PlaceKit/People/Outfit.cs` | `tests/probes/BaseProbe/BaseProbe.cs` | PlaceKit-0.8 | 自动 |
| EC16 | `mods/PlaceKit/People/Look.cs` | 人工 134 | PlaceKit-0.8 | 人工 |
| EC17 | `mods/PlaceKit/People/Stat.cs` | `tests/probes/BaseProbe/BaseProbe.cs` | PlaceKit-0.8 | 自动 |
| EC18 | `mods/PlaceKit/People/Stat.cs` | `tests/probes/BaseProbe/BaseProbe.cs` | PlaceKit-0.8 | 自动 |
| EC19 | `mods/PlaceKit/Life/Mischief.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| EC20 | `mods/PlaceKit/Life/Mischief.cs` | `tests/work_test.py`，人工 135 | PlaceKit-0.8 | 部分 |
| EC21 | `mods/PlaceKit/Life/Economy.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| EC22 | `mods/PlaceKit/Life/Mischief.cs` `mods/PlaceKit/People/Stat.cs` | `tests/probes/WorkProbe/Ecology.cs` | PlaceKit-0.8 | 自动 |

## 很长的世界（[LONG_WORLD.md](requirements/LONG_WORLD.md)）

| 编号 | 代码 | 测试 | 版本 | 状态 |
|---|---|---|---|---|
| LW1 | `mods/WorldKit/Segments/SegmentBuilder.cs` | `tests/probes/WorldProbe/WorldProbe.cs` | WorldKit-0.1 | 自动 |
| LW2 | `mods/WorldKit/Segments/SegmentBuilder.cs` | `tests/probes/WorldProbe/WorldProbe.cs` | WorldKit-0.1 | 自动 |
| LW3 | `mods/WorldKit/Seas/SeaRules.cs` | `tests/probes/WorldProbe/WorldProbe.cs` | WorldKit-0.1 | 自动 |
| LW4 | `mods/WorldKit/Segments/Ruins.cs` | `tests/probes/WorldProbe/WorldProbe.cs`，人工 139 | WorldKit-0.1 | 部分 |
| LW5 | `mods/WorldTravel/Lands/WideLands.cs` | `tests/probes/VillageProbe/Voyages.cs` | WorldTravel-0.13 | 自动 |
| LW6 | `mods/WorldTravel/Lands/Voyage.cs` `mods/WorldTravel/Boats/Sailor.cs` | `tests/probes/VillageProbe/Voyages.cs`，人工 138 | WorldTravel-0.13 | 部分 |
| LW7 | `mods/WorldKit/Segments/LongMap.cs` `mods/WorldTravel/Lands/Voyage.cs` | `tests/probes/VillageProbe/Voyages.cs` | WorldTravel-0.13 | 自动 |
| LW8 | `mods/WorldKit/Segments/SeamMixer.cs` `mods/WorldKit/Segments/SegmentBuilder.cs` | `tests/probes/WorldProbe/WorldProbe.cs`，人工 142 | WorldTravel-0.13 | 自动 |

## 村庄、城镇和国度（[REALMS.md](requirements/REALMS.md)）

| 编号 | 代码 | 测试 | 版本 | 状态 |
|---|---|---|---|---|
| I1 | `mods/PlaceKit/Places/Rank.cs` | `tests/probes/BaseProbe/BaseProbe.cs` | WorldTravel-0.13 | 自动 |
| I2 | `mods/PlaceKit/Places/Rank.cs` | `tests/probes/BaseProbe/BaseProbe.cs` | WorldTravel-0.13 | 自动 |
| I3 | `mods/PlaceKit/Realms/RealmAtlas.cs` | `tests/probes/BaseProbe/BaseProbe.cs` | WorldTravel-0.13 | 部分 |
| I4 | `mods/PlaceKit/Places/Rank.cs` | `tests/probes/BaseProbe/BaseProbe.cs` | WorldTravel-0.13 | 自动 |
| I5 | `mods/PlaceKit/Settling/Template.cs` | `tests/probes/VillageProbe/LandVillages.cs` | WorldTravel-0.13 | 自动 |
| I6 | `mods/PlaceKit/Settling` | `tests/probes/VillageProbe/LandVillages.cs` | WorldTravel-0.13 | 自动 |
| I7 | `mods/PlaceKit/Settling` | `tests/probes/VillageProbe/LandVillages.cs` | WorldTravel-0.13 | 自动 |
| I8 | `mods/PlaceKit/Settling` | `tests/probes/VillageProbe/LandVillages.cs` | WorldTravel-0.13 | 自动 |
| I9 | `mods/PlaceKit/Settling/Template.cs` | `tests/probes/VillageProbe/LandVillages.cs` | WorldTravel-0.13 | 部分 |
| I10 | `mods/PlaceKit/Life/Trade.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| I11 | `mods/PlaceKit/Sides/Wars.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| I12 | `mods/PlaceKit/Sides/Reasons.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| I13 | `mods/PlaceKit/Sides/Wars.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| I14 | `mods/PlaceKit/Life/Trade.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| I15 | `mods/PlaceKit/Sides/Wars.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| I16 | `mods/PlaceKit/Sides/Reasons.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| I17 | `mods/PlaceKit/Life/Trade.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| I18 | `mods/WorldTravel/Lands` | `tests/probes/VillageProbe/LandVillages.cs` | WorldTravel-0.13 | 自动 |
| I19 | `mods/WorldTravel/Lands` | `tests/probes/VillageProbe/LandVillages.cs` | WorldTravel-0.13 | 自动 |
| I20 | `mods/WorldTravel/Lands` | `tests/probes/VillageProbe/LandVillages.cs` | WorldTravel-0.13 | 自动 |
| I21 | `mods/WorldTravel/Lands/Focus.cs` | `tests/probes/VillageProbe/LandVillages.cs` | WorldTravel-0.13 | 自动 |
| I22 | `mods/PlaceKit/Life/Trade.cs` `mods/WorldTravel/Lands/Focus.cs` | `tests/probes/VillageProbe/LandVillages.cs` | WorldTravel-0.13 | 自动 |
| I23 | `mods/WorldTravel/Lands/LandVillage.cs` | `tests/probes/WorldProbe/WorldProbe.cs` | WorldTravel-0.13 | 自动 |
| I24 | `mods/PlaceKit/Sides/Wars.cs` `mods/PlaceKit/Hearts/Heart.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |

## 地脉镇（[DEEP_TOWN.md](requirements/DEEP_TOWN.md)）

2026-12-28 补上：这一篇以前没有进表。

| 编号 | 代码 | 测试 | 版本 | 状态 |
|---|---|---|---|---|
| O1 | `mods/WorldTravel/Villages/DeepBuilder.cs` | 人工 117 | WorldTravel-0.13 | 人工 |
| O2 | `mods/WorldTravel/Villages/DeepBuilder.cs` | 人工 117 | WorldTravel-0.13 | 人工 |
| O3 | `mods/WorldTravel/Villages/DeepBuilder.cs` | 人工 117 | WorldTravel-0.13 | 人工 |
| O4 | `mods/WorldTravel/Villages/DeepBuilder.cs` | 人工 117 | WorldTravel-0.13 | 人工 |
| O5 | `mods/WorldTravel/Villages/DeepBuilder.cs` | 人工 117 | WorldTravel-0.13 | 部分 |
| O6 | `mods/WorldTravel/Villages/DeepBuilder.cs` | `tests/probes/VillageProbe/DeepTown.cs` | WorldTravel-0.13 | 部分 |
| O7 | `mods/WorldTravel/Villages/DeepBuilder.cs` | 人工 118 | WorldTravel-0.13 | 人工 |
| O8 | `mods/WorldTravel/Villages/DeepBuilder.cs` | `tests/probes/VillageProbe/DeepTown.cs` | WorldTravel-0.13 | 自动 |
| O9 | `mods/WorldTravel/Villages/DeepBuilder.cs` | `tests/probes/VillageProbe/DeepTown.cs` | WorldTravel-0.13 | 自动 |
| O10 | `mods/PlaceKit/Orders/Quarry.cs` | `tests/probes/VillageProbe/DeepTown.cs` | WorldTravel-0.13 | 自动 |
| O11 | `mods/WorldTravel/Villages/DeepBuilder.cs` | 人工 117–118 | WorldTravel-0.13 | 部分 |
| O12 | `mods/PathKit/Game/Walker.cs` `mods/WorldTravel/Villages/DeepBuilder.cs` | `tests/probes/VillageProbe/DeepTown.cs` | WorldTravel-0.13 | 自动 |
| O13 | `mods/PathKit/Game/Paths.cs` | `tests/MonsterKit.Tests/MoreWayTests.cs` | WorldTravel-0.13 | 自动 |
| O14 | `mods/WorldTravel/Villages/DeepBuilder.cs` | 人工 117、121 | WorldTravel-0.13 | 人工 |
| O15 | `mods/PlaceKit/People/Watch.cs` | `tests/probes/VillageProbe/DeepTown.cs` `tests/wall_test.py`，人工 121 | WorldTravel-0.13 | 部分 |
| O16 | `mods/PlaceKit/People/Watch.cs` `mods/WorldTravel/Villages/DeepBuilder.cs` | `tests/probes/VillageProbe/DeepTown.cs` `tests/wall_test.py` | WorldTravel-0.13 | 自动 |
| O17 | `mods/PlaceKit/People/Watch.cs` | `tests/probes/VillageProbe/DeepTown.cs` | WorldTravel-0.13 | 自动 |
| O18 | `mods/PlaceKit/Orders/Building.cs` | `tests/probes/VillageProbe/DeepTown.cs`，人工 122 | WorldTravel-0.13 | 部分 |
| O19 | `mods/WorldTravel/Villages/Jobs.cs` `mods/PlaceKit/Orders/Crafts.cs` | `tests/probes/VillageProbe/DeepEconomy.cs`，人工 123 | WorldTravel-0.13 | 部分 |
| O20 | `mods/PlaceKit/Life/Economy.cs` | `tests/place_test.py` `tests/probes/VillageProbe/DeepEconomy.cs`，人工 124 | WorldTravel-0.13 | 部分 |
| O21 | `mods/PlaceKit/Life/Economy.cs` | `tests/place_test.py` | WorldTravel-0.13 | 自动 |
| O22 | `mods/WorldTravel/Villages/Jobs.cs` | 人工 121、123 | WorldTravel-0.13 | 人工 |
| O23 | `mods/PlaceKit/Life/Economy.cs` `mods/PlaceKit/Life/Living.cs` | `tests/place_test.py` `tests/probes/VillageProbe/DeepEconomy.cs`，人工 125 | WorldTravel-0.13 | 部分 |
| O24 | `mods/PlaceKit/Life/Economy.cs` | `tests/place_test.py` `tests/probes/VillageProbe/DeepEconomy.cs` | WorldTravel-0.13 | 自动 |
| O25 | `mods/PlaceKit/Life/Economy.cs` | `tests/place_test.py` `tests/probes/VillageProbe/DeepEconomy.cs` | WorldTravel-0.13 | 自动 |
| O26 | `mods/PlaceKit/Life/Economy.cs` `mods/PlaceKit/Places/PlaceCommand.cs` | `tests/place_test.py`，人工 125 | WorldTravel-0.13 | 部分 |
| O27 | `mods/WorldTravel/Villages/DeepBuilder.cs` | `tests/probes/VillageProbe/DeepTown.cs` | WorldTravel-0.13 | 自动 |
| O28 | `mods/WorldTravel/Villages/DeepBuilder.cs` | 人工 118 | WorldTravel-0.13 | 人工 |
| O29 | `mods/WorldTravel/Villages/DeepBuilder.cs` | `tests/probes/VillageProbe/DeepTown.cs`，人工 120 | WorldTravel-0.13 | 部分 |
| O30 | `mods/WorldTravel/Villages/DeepBuilder.cs` | 人工 119 | WorldTravel-0.13 | 人工 |
| O31 | `mods/WorldTravel/Villages/DeepBuilder.cs` `mods/PlaceKit/Orders/Garden.cs` | `tests/probes/VillageProbe/DeepTown.cs` | WorldTravel-0.13 | 自动 |
| O32 | — | — | — | 取消：改成矿工种矿脉（EC3–EC5） |
| O33 | — | — | — | 未做 |

## 好感、惩罚和官员（[LAW.md](requirements/LAW.md)）

| 编号 | 代码 | 测试 | 版本 | 状态 |
|---|---|---|---|---|
| LA1 | `mods/PlaceKit/Life/Favour.cs` `mods/PlaceKit/Law/Deed.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| LA2 | `mods/PlaceKit/Law/Damage.cs` `mods/PlaceKit/Layouts/Loot.cs` | `tests/work_test.py`，人工 146 | PlaceKit-0.8 | 部分 |
| LA3 | `mods/PlaceKit/Law/Consequence.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| LA4 | `mods/PlaceKit/Law/Consequence.cs` `mods/PlaceKit/Sides/War.cs` | `tests/work_test.py`，人工 148 | PlaceKit-0.8 | 部分 |
| LA5 | `mods/PlaceKit/Law/Officials.cs` `mods/PlaceKit/Places/Rank.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| LA6 | `mods/PlaceKit/People/Job.cs` `mods/PlaceKit/Life/Hired.cs` | `tests/work_test.py`，人工 147 | PlaceKit-0.8 | 部分 |
| LA7 | `mods/PlaceKit/Law/Officials.cs` `mods/PlaceKit/Law/Punishment.cs` | `tests/work_test.py`，人工 147 | PlaceKit-0.8 | 部分 |
| LA8 | `mods/PlaceKit/Law/Punishment.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| LA9 | `mods/PlaceKit/Life/Favour.cs` `mods/PlaceKit/Places/PlaceCommand.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| LA10 | `mods/PlaceKit/Life/Favour.cs` `mods/PlaceKit/Law/Consequence.cs` | `tests/work_test.py` | PlaceKit-0.8 | 自动 |
| LA11 | `mods/WorldTravel/Villages/Officials.cs` `mods/WorldTravel/Villages/Ranks.cs` | `tests/village_test.py`，人工 147 | WorldTravel-0.13 | 部分 |
| LA12 | `tools/trace.py` `tools/git-hooks/commit-msg` | `tools/trace.py` | PlaceKit-0.8 | 自动 |
| LA13 | `mods/PlaceKit/Law/Punishment.cs` `mods/PlaceKit/Law/Officials.cs` | `tests/work_test.py`，人工 149 | PlaceKit-0.8 | 部分 |
| LA14 | `mods/PlaceKit/Law/Punishment.cs` | `tests/work_test.py`，人工 149 | PlaceKit-0.8 | 部分 |
| LA15 | `mods/PlaceKit/Law/Officials.cs` `mods/PlaceKit/Life/Hired.cs` `mods/WorldTravel/Villages/Jobs.cs` | `tests/work_test.py`，人工 149 | PlaceKit-0.8 | 部分 |
| LA16 | `mods/PlaceKit/People/Fighting.cs` | `tests/work_test.py`，人工 150 | PlaceKit-0.8 | 部分 |

## 接上原版（[VANILLA.md](requirements/VANILLA.md)）

| 编号 | 代码 | 测试 | 版本 | 状态 |
|---|---|---|---|---|
| GA1 | `mods/PlaceKit/Events/Need.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| GA2 | `mods/PlaceKit/Events/Need.cs` `mods/ActionKit/Game/Moves.cs` | `tests/place_test.py` `tests/digger_test.py` | PlaceKit-0.8 | 自动 |
| GA3 | `mods/PlaceKit/Events/WorldEvent.cs` `mods/PlaceKit/Places/GlobalPlace.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| GA4 | `mods/PlaceKit/Events/Need.cs` `mods/PlaceKit/Places/Rank.cs` `mods/PlaceKit/Life/Hired.cs` `mods/ActionKit/Game/Moves.cs` | `tests/probes/BaseProbe/BaseProbe.cs` `tests/work_test.py` `tests/digger_test.py` | PlaceKit-0.8 | 自动 |
| GA5 | `mods/PlaceKit/Events/WorldEvent.cs` `mods/PlaceKit/Events/Need.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| GA6 | `mods/MonsterKit/Examples/ExampleMonster.cs` `mods/WorldTravel/Villages/VillageEvents.cs` | `tests/village_test.py`，人工 157 | WorldTravel-0.13 | 部分 |
| GA7 | `mods/PlaceKit/Places/Scene.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| GA8 | `mods/PlaceKit/Places/PlaceMap.cs` `mods/PlaceKit/Places/GlobalPlace.cs` | `tests/place_test.py`，人工 156 | PlaceKit-0.8 | 部分 |
| GA9 | `tools/inside.py` `docs/guides/PORTING.md` | `tests/run.py` | PlaceKit-0.8 | 自动 |
| GA10 | `mods/PlaceKit/Calls.cs` | `tests/place_test.py` | PlaceKit-0.8 | 自动 |
| GA11 | `mods/WindowKit/Window.cs` `mods/WindowKit/Pad.cs` `mods/WindowKit/Core/Steps.cs` `mods/WindowKit/ChoiceWindow.cs` | `tests/MonsterKit.Tests/WindowTests.cs`，人工 158–161 | WindowKit-0.1 | 部分 |
| GA12 | `mods/ActionKit/Game/Canvas.cs` `mods/ActionKit/Game/Trail.cs` `mods/ActionKit/Core/Ribbon.cs` | `tests/action_test.py` `tests/MonsterKit.Tests/ActionTests.cs`，人工 162 | ActionKit-0.2 | 部分 |
| GA13 | `mods/WindowKit/Words/Accent.cs` `mods/WindowKit/Words/AccentTag.cs` `mods/WindowKit/Words/WordSettings.cs` `mods/WindowKit/Words/WordPreview.cs` `mods/PlaceKit/People/TalkMenu.cs` | `tests/place_test.py` `tests/probes/PlaceProbe/WordChecks.cs`，人工 164 | WindowKit-0.1 | 部分 |

## Boss 战框架（[ENCOUNTERS.md](requirements/ENCOUNTERS.md)）

| 编号 | 代码 | 测试 | 版本 | 状态 |
|---|---|---|---|---|
| EN1 | — | — | — | 未做 |
| EN2 | — | — | — | 未做 |
| EN3 | — | — | — | 未做 |
| EN4 | — | — | — | 未做 |
| EN5 | — | — | — | 未做 |
| EN6 | — | — | — | 未做 |
| EN7 | — | — | — | 未做 |
| EN8 | — | — | — | 未做 |
| EN9 | — | — | — | 未做 |
| EN10 | — | — | — | 未做 |

## 作物（[CROPS.md](requirements/CROPS.md)）

| 编号 | 代码 | 测试 | 版本 | 状态 |
|---|---|---|---|---|
| CR1 | `mods/PlaceKit/Crops/Crop.cs` `mods/PlaceKit/Crops/Fields.cs` `mods/PlaceKit/Crops/TendCrops.cs` | `tests/work_test.py` `tests/probes/WorkProbe/Crops.cs` | PlaceKit-0.8 | 自动 |
| CR2 | `mods/PlaceKit/Crops/Growing.cs` | `tests/work_test.py` `tests/probes/WorkProbe/Crops.cs` | PlaceKit-0.8 | 自动 |
| CR3 | `mods/PlaceKit/Crops/Crop.cs` `mods/PlaceKit/Crops/Fields.cs` | `tests/work_test.py` `tests/probes/WorkProbe/Crops.cs` | PlaceKit-0.8 | 自动 |
| CR4 | `mods/PlaceKit/Crops/TendCrops.cs` `mods/PlaceKit/Crops/Fields.cs` | `tests/work_test.py` `tests/probes/WorkProbe/Crops.cs` | PlaceKit-0.8 | 自动 |
| CR5 | `mods/PlaceKit/Crops/OreVein.cs` `mods/PlaceKit/Crops/Oak.cs` `mods/PlaceKit/Crops/Herb.cs` `mods/PlaceKit/Orders/Garden.cs` `mods/PlaceKit/Orders/Lode.cs` | `tests/work_test.py` `tests/probes/WorkProbe/Crops.cs` | PlaceKit-0.8 | 自动 |
| CR6 | `mods/PlaceKit/Crops/GemTree.cs` | `tests/work_test.py` `tests/probes/WorkProbe/Crops.cs`，人工 163 | PlaceKit-0.8 | 部分 |
| CR7 | `mods/PlaceKit/Crops/Fields.cs` | `tests/work_test.py` `tests/probes/WorkProbe/Crops.cs` | PlaceKit-0.8 | 自动 |
| CR8 | `mods/PlaceKit/Crops/Crop.cs` `mods/PlaceKit/Crops/Growing.cs` | `tests/work_test.py` `tests/probes/WorkProbe/Crops.cs` | PlaceKit-0.8 | 自动 |
| CR9 | — | — | — | 未做 |

## 职务和村庄外的人（[ROLES.md](requirements/ROLES.md)）

| 编号 | 代码 | 测试 | 版本 | 状态 |
|---|---|---|---|---|
| RO1 | `mods/PlaceKit/Roles/Office.cs` | `tests/work_test.py` `tests/probes/WorkProbe/Roles.cs` | PlaceKit-0.8 | 自动 |
| RO2 | `mods/PlaceKit/Roles/Offices.cs` | `tests/work_test.py` `tests/probes/WorkProbe/Roles.cs` | PlaceKit-0.8 | 自动 |
| RO3 | `mods/PlaceKit/Roles/Office.cs` | `tests/work_test.py` `tests/probes/WorkProbe/Roles.cs` | PlaceKit-0.8 | 自动 |
| RO4 | `mods/PlaceKit/Roles/Office.cs` | `tests/work_test.py` `tests/probes/WorkProbe/Roles.cs` | PlaceKit-0.8 | 自动 |
| RO5 | `mods/PlaceKit/Voices/VoicePoints.cs` `mods/PlaceKit/Voices/Voice.cs` | `tests/work_test.py` `tests/probes/WorkProbe/Roles.cs`，人工 165 | PlaceKit-0.8 | 部分 |
| RO6 | `mods/PlaceKit/Voices/Voice.cs` `mods/PlaceKit/Packets.cs` `mods/PlaceKit/People/Talk.cs` | `tests/work_test.py` `tests/probes/WorkProbe/Roles.cs`，人工 165 | PlaceKit-0.8 | 部分 |
| RO7 | `mods/PlaceKit/Deals/Deal.cs` `mods/PlaceKit/Deals/Effect.cs` | `tests/work_test.py` `tests/probes/WorkProbe/Roles.cs` | PlaceKit-0.8 | 自动 |
| RO8 | `mods/PlaceKit/Bands/Band.cs` `mods/PlaceKit/Places/PlaceData.cs` `mods/PlaceKit/Places/Atlas.cs` | `tests/work_test.py` `tests/probes/WorkProbe/Roles.cs` | PlaceKit-0.8 | 自动 |
| RO9 | `mods/PlaceKit/Bands/Roam.cs` `mods/PlaceKit/Bands/Band.cs` | `tests/work_test.py` `tests/probes/WorkProbe/Roles.cs` | PlaceKit-0.8 | 自动 |
| RO10 | `mods/PlaceKit/Bands/Band.cs` `mods/PlaceKit/PlaceKitConfig.cs` | `tests/work_test.py` `tests/probes/WorkProbe/Roles.cs` | PlaceKit-0.8 | 自动 |
| RO11 | `mods/PlaceKit/Bands/Band.cs` | `tests/work_test.py` `tests/probes/WorkProbe/Roles.cs` | PlaceKit-0.8 | 自动 |
| RO12 | — | — | — | 未做 |
| RO13 | — | — | — | 未做 |
| RO14 | — | — | — | 未做 |
| RO15 | — | — | — | 未做 |
| RO16 | — | — | — | 未做 |
| RO17 | — | — | — | 未做 |
| RO18 | — | — | — | 未做 |

## 生态（[BIOMES.md](requirements/BIOMES.md)）

| 编号 | 代码 | 测试 | 版本 | 状态 |
|---|---|---|---|---|
| BI1 | `mods/BiomeKit/BiomeContent.cs` `mods/BiomeKit/Biomes/Biome.cs` | `tests/biome_test.py` `tests/probes/BiomeProbe/` | BiomeKit-0.1 | 自动 |
| BI2 | `mods/BiomeKit/Biomes/Trait.cs` | `tests/biome_test.py` `tests/probes/BiomeProbe/` | BiomeKit-0.1 | 自动 |
| BI3 | `mods/BiomeKit/Biomes/Reading.cs` | `tests/biome_test.py` `tests/probes/BiomeProbe/` | BiomeKit-0.1 | 自动 |
| BI4 | `mods/BiomeKit/Biomes/BiomePlayer.cs` `mods/BiomeKit/Packets.cs` `mods/BiomeKit/Biomes/Ecology.cs` | `tests/biome_test.py` `tests/probes/BiomeProbe/` | BiomeKit-0.1 | 自动 |
| BI5 | `mods/BiomeKit/Lands/Origin.cs` `mods/BiomeKit/Lands/Grounds.cs` | `tests/biome_test.py` `tests/probes/BiomeProbe/` | BiomeKit-0.1 | 自动 |
| BI6 | `mods/BiomeKit/Lands/Grounds.cs` `mods/BiomeKit/Lands/Plot.cs` | `tests/biome_test.py` `tests/probes/BiomeProbe/` | BiomeKit-0.1 | 自动 |
| BI7 | `mods/BiomeKit/Lands/Spread.cs` `mods/BiomeKit/Lands/Growths.cs` | `tests/biome_test.py` `tests/probes/BiomeProbe/` | BiomeKit-0.1 | 自动 |
| BI8 | `mods/BiomeKit/Hazards/Hazard.cs` `mods/BiomeKit/Hazards/Levels.cs` `mods/BiomeKit/Hazards/HazardPlayer.cs` `mods/BiomeKit/Hazards/Ready.cs` | `tests/biome_test.py` `tests/probes/BiomeProbe/` | BiomeKit-0.1 | 自动 |
| BI9 | `mods/BiomeKit/Hazards/HazardNPC.cs` | `tests/biome_test.py` `tests/probes/BiomeProbe/` | BiomeKit-0.1 | 自动 |
| BI10 | `mods/BiomeKit/Looks/Look.cs` `mods/BiomeKit/Looks/Backdrops.cs` `mods/BiomeKit/Looks/Air.cs` `mods/BiomeKit/Biomes/BiomeScene.cs` | `tests/biome_test.py` `tests/probes/BiomeProbe/` | BiomeKit-0.1 | 自动 |
| BI11 | `mods/BiomeKit/Life/Contents.cs` `mods/BiomeKit/Life/Dwellers.cs` `mods/BiomeKit/Life/Sprouts.cs` `mods/BiomeKit/Lands/Plot.cs` | `tests/biome_test.py` `tests/probes/BiomeProbe/` | BiomeKit-0.1 | 自动 |
| BI12 | `mods/BiomeKit/Biomes/Joined.cs` | `tests/biome_test.py` `tests/probes/BiomeProbe/` | BiomeKit-0.1 | 自动 |
| BI13 | `mods/BiomeKit/Biomes/Joined.cs` `mods/BiomeKit/Biomes/Surface.cs` | `tests/biome_test.py` `tests/probes/BiomeProbe/` | BiomeKit-0.1 | 自动 |
| BI14 | — | — | — | 未做 |
| BI15 | `mods/BiomeKit/Biomes/VanillaBiome.cs` | `tests/biome_test.py` `tests/probes/BiomeProbe/` | BiomeKit-0.1 | 自动 |
| BI16 | `mods/BiomeKit/Biomes/BiomeScene.cs` `mods/BiomeKit/Calls.cs` | `tests/biome_test.py` `tests/probes/BiomeProbe/` | BiomeKit-0.1 | 自动 |
| BI17 | `mods/BiomeKit/Lands/Grounds.cs` `mods/BiomeKit/Lands/Growths.cs` | `tests/biome_test.py` `tests/probes/BiomeProbe/` | BiomeKit-0.1 | 自动 |
| BI18 | `mods/BiomeKit/Biomes/Spot.cs` | `tests/biome_test.py` `tests/probes/BiomeProbe/` | BiomeKit-0.1 | 自动 |
| BI19 | — | — | — | 未做 |
| BI20 | `mods/BiomeKit/BiomeCommand.cs` | `tests/biome_test.py` `tests/probes/BiomeProbe/` | BiomeKit-0.1 | 自动 |
| BI21 | — | — | — | 未做 |
