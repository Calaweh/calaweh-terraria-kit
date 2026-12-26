# 可追溯表

需求 → 代码 → 测试 → 版本。`tools/trace.py` 在每次提交前检查这张表：编号不能漏，文件必须存在，测试里必须真的有这个编号。
查一条需求的所有提交：`tools/trace.py L4`

- “人工 17–25”指 [MANUAL_TEST.md](MANUAL_TEST.md) 里的编号
- “版本”是第一次满足它的版本。0.6 以前的开发没有单独的提交，都包含在第一次提交里
- 状态：**自动** = 自动测试通过；**人工** = 只能由人检查；**部分** = 自动测试通过，但还要人看；**未达标**、**未测** 照实写

## 世界、机关、命令和工具（[REQUIREMENTS.md](REQUIREMENTS.md)）

| 编号 | 代码 | 测试 | 版本 | 状态 |
|---|---|---|---|---|
| B1 | `WorldTravel/Boats/Harbor.cs` | `tools/boat_world_test.py` | WorldTravel-0.6 | 自动 |
| B2 | `WorldTravel/Island/IslandBuilder.cs` `WorldTravel/Island/IslandShape.cs` | `tools/boat_world_test.py` | WorldTravel-0.7 | 自动 |
| B3 | `WorldTravel/Boats/HarborMenu.cs` `WorldTravel/Boats/BoatTile.cs` | `tools/client_test.py`，人工 26 | WorldTravel-0.6 | 部分 |
| B4 | `WorldTravel/Boats/Sailor.cs` | `tools/client_test.py`，人工 27 | WorldTravel-0.6 | 部分 |
| A1 | `WorldTravel/Island/Decorations.cs` `tools/art/export.py` | 人工 41 | WorldTravel-0.6 | 人工 |
| L1 | `WorldTravel/Machines/GearTrain.cs` `WorldTravel/Island/SunkenTemple.cs` | `MonsterKit.Tests/GearTests.cs`，人工 45 | WorldTravel-0.7 | 部分 |
| L2 | `WorldTravel/Machines/GearTrain.cs` `WorldTravel/Machines/Gears.cs` `tools/art/machines.py` | `MonsterKit.Tests/GearTests.cs`，人工 45 | WorldTravel-0.7 | 部分 |
| L3 | `WorldTravel/Machines/Elevator.cs` | `tools/machine_test.py` | WorldTravel-0.7 | 自动 |
| L4 | `WorldTravel/Machines/MovingPlatform.cs` `WorldTravel/Machines/Elevator.cs` | `tools/machine_test.py`，人工 46 | WorldTravel-0.7 | 部分 |
| L5 | `WorldTravel/Machines/Elevator.cs` | `tools/machine_test.py`，人工 47 | WorldTravel-0.7 | 部分 |
| L6 | `WorldTravel/Machines/MovingPlatform.cs` | `tools/machine_test.py`，人工 48 | WorldTravel-0.7 | 部分 |
| L7 | `WorldTravel/Machines/MovingPlatform.cs` | `tools/machine_test.py` | WorldTravel-0.7 | 自动 |
| L8 | `WorldTravel/Machines/Gears.cs` `WorldTravel/Machines/Elevator.cs` | `tools/machine_test.py` | WorldTravel-0.7 | 自动 |
| C1 | `WorldTravel/Powers/PowerCommands.cs` `WorldTravel/Powers/PowerPlayer.cs` `WorldTravel/Powers/TeleportAim.cs` | 人工 17–25 | WorldTravel-0.6 | 人工 |
| H1 | `HotReload/HotReload.cs` `HotReload/Comparison.cs` `HotReload/Patches.cs` | `tools/hot_test.py`，人工 42–44 | HotReload-0.1 | 部分 |
| G3 | `tools/trace.py` `tools/git-hooks/pre-commit` `tools/git-hooks/commit-msg` | `tools/check.sh` | WorldTravel-0.7 | 自动 |

## 怪物（[MonsterKit/REQUIREMENTS.md](MonsterKit/REQUIREMENTS.md)）

| 编号 | 代码 | 测试 | 版本 | 状态 |
|---|---|---|---|---|
| F1 | `MonsterKit/Game/CoordinatedNPC.cs` | `MonsterKit.Tests/FlockTests.cs` `MonsterKit.Tests/SystemTests.cs` | MonsterKit-0.3 | 自动 |
| F2 | `MonsterKit/Core/Squad.cs` | `MonsterKit.Tests/SquadTests.cs` `tools/perf_gate.py` | MonsterKit-0.3 | 自动 |
| F3 | `MonsterKit/Core/Director.cs` | `MonsterKit.Tests/DirectorTests.cs` | MonsterKit-0.3 | 自动 |
| F4 | `MonsterKit/Core/Flock.cs` | `MonsterKit.Tests/FlockTests.cs` | MonsterKit-0.3 | 自动 |
| F5 | `MonsterKit/Game/Coordination.cs` | `MonsterKit.Tests/SystemTests.cs` | MonsterKit-0.3 | 自动 |
| F6 | `MonsterKit/Game/Coordination.cs` | `MonsterKit.Tests/SystemTests.cs` | MonsterKit-0.3 | 自动 |
| F7 | `MonsterKit/Game/CoordinatedNPC.cs` | `tools/perf_gate.py` | MonsterKit-0.3 | 自动 |
| F8 | `MonsterKit/Core/Sync.cs` `MonsterKit/Game/CoordinatedNPC.cs` | `tools/perf_gate.py` `tools/multiplayer_test.py`，人工 11 | MonsterKit-0.3 | 部分 |
| F9 | `MonsterKit/Game/MonsterLimit.cs` | `tools/perf_gate.py` | MonsterKit-0.3 | 自动 |
| F10 | `MonsterKit/Examples/Monsters.cs` | 人工 7–10 | MonsterKit-0.3 | 人工 |
| F11 | `MonsterKit/Core/Brain.cs` | `MonsterKit.Tests/BrainTests.cs` | MonsterKit-0.3 | 自动 |
| F12 | `MonsterKit/Game/ICoordinatedMonster.cs` | `tools/perf_gate.py` | MonsterKit-0.3 | 自动 |
| F13 | `MonsterKit/Core/Maneuver.cs` `MonsterKit/Game/Tactic.cs` `MonsterKit/Game/Attacks.cs` | `MonsterKit.Tests/ManeuverTests.cs` `tools/tactic_test.py`，人工 36–39 | MonsterKit-0.3 | 部分 |
| N1 | `MonsterKit/Game/Coordination.cs` | `MonsterKit.Tests/SystemTests.cs` `tools/perf_gate.py` | MonsterKit-0.3 | 自动 |
| N2 | `MonsterKit/Core/Director.cs` | `MonsterKit.Tests/SystemTests.cs` | MonsterKit-0.3 | 自动 |
| N3 | `MonsterKit/Core/Director.cs` `MonsterKit/Core/Squad.cs` | `MonsterKit.Tests/DirectorTests.cs` `MonsterKit.Tests/SquadTests.cs` | MonsterKit-0.3 | 自动 |
| N4 | `MonsterKit/Game/Coordination.cs` | `tools/perf_gate.py` | MonsterKit-0.3 | 自动 |
| N5 | `MonsterKit/Core/Sync.cs` | `tools/perf_gate.py` | MonsterKit-0.3 | 自动 |
| N6 | `MonsterKit/Game/Coordination.cs` | `tools/perf_gate.py` | MonsterKit-0.3 | 自动 |
| N7 | `MonsterKit/Game/Movement.cs` | `MonsterKit.Tests/NetworkTests.cs` `tools/client_test.py` | MonsterKit-0.3 | 部分（临界） |

## 性能、网络和穿越（[NFR.md](NFR.md)）

| 编号 | 代码 | 测试 | 版本 | 状态 |
|---|---|---|---|---|
| P1 | `PerfKit/PerfKit.cs` | `tools/load_test.py`（测量，没有自动界限） | WorldTravel-0.6 | 部分 |
| P2 | `PerfKit/FrameBudget.cs` | `tools/multiplayer_test.py` | WorldTravel-0.6 | 自动 |
| P3 | `PerfKit/Fixes/SectionSending.cs` | `tools/multiplayer_test.py` | WorldTravel-0.6 | 自动 |
| P4 | `PerfKit/Warmup.cs` `PerfKit/Fixes/VanillaWarmup.cs` | `tools/multiplayer_test.py` | WorldTravel-0.6 | 自动 |
| P5 | `PerfKit/Warmup.cs` | `tools/load_test.py`（测量，没有自动界限） | — | 未达标 |
| N1 | `PerfKit/PerfKit.cs` | `tools/load_test.py`（测量，没有自动界限） | WorldTravel-0.6 | 部分 |
| N2 | `PerfKit/Fixes/SectionSending.cs` | `tools/load_test.py`（测量，没有自动界限） | WorldTravel-0.6 | 部分 |
| N3 | `PerfKit/PerfKit.cs` | `tools/load_test.py`（测量，没有自动界限） | WorldTravel-0.6 | 部分 |
| N4 | `PerfKit/PerfKit.cs` | `tools/load_test.py`（测量，没有自动界限） | WorldTravel-0.6 | 部分 |
| M1 | `WorldTravel/WorldServers.cs` | `tools/load_test.py`（测量，没有自动界限） | WorldTravel-0.6 | 部分 |
| G1 | `BigWorld/ParallelDesertSystem.cs` | 只测量过一次 | — | 未达标 |
| G2 | `BigWorld/ParallelDesertSystem.cs` | 只测量过一次 | WorldTravel-0.6 | 部分 |
| E1 | `MonsterKit/Game/Movement.cs` | `tools/client_test.py`（测量，没有自动界限），人工 14 | WorldTravel-0.6 | 部分 |
| E2 | `MonsterKit/Game/Coordination.cs` | 人工 14 | WorldTravel-0.6 | 人工 |
| E3 | `MonsterKit/Game/Coordination.cs` | `tools/client_test.py`（测量，没有自动界限） | WorldTravel-0.6 | 部分 |
| E4 | `MonsterKit/Game/Movement.cs` | `tools/client_test.py`（测量，没有自动界限） | WorldTravel-0.6 | 部分 |
| T1 | `WorldTravel/Powers/TeleportAim.cs` | `tools/client_test.py` | WorldTravel-0.6 | 部分 |
| T2 | `WorldTravel/SafeLeaving.cs` | `tools/leave_test.py` `tools/client_test.py` | WorldTravel-0.6 | 自动 |
| T3 | `WorldTravel/SafeLeaving.cs` | `tools/leave_test.py` | WorldTravel-0.6 | 自动 |
| T4 | `WorldTravel/TravelCommands.cs` | `tools/multiplayer_test.py` | WorldTravel-0.6 | 自动 |
| S1 | `PerfKit/FrameBudget.cs` | `tools/multiplayer_test.py`（16 人，合并 P2–P4 判断） | — | 未达标（临界） |
