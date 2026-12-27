# terraria-big-world

tModLoader 模组合集。

| 模组 | 用途 |
|---|---|
| BigWorld | 生成更大的世界 |
| PerfKit | 减少服务器卡顿 |
| WorldTravel | 坐船去热带小岛，海底神殿、机关、命令开关 |
| MonsterKit | 怪物的协作逻辑和一起进攻 |
| ClassKit | 职业、天赋、能量条和共鸣的通用工具 |
| HotReload | 游戏运行时更新模组 |

## 文件夹

| 文件夹 | 内容 |
|---|---|
| `mods/` | 六个模组的代码。游戏里要用的图片也在各自的模组里，编译时需要 |
| `art/scripts/` | 画图的程序：怪物、岩石、神殿、机关 |
| `art/pictures/` | 效果图和预览，不会放进游戏 |
| `docs/` | 所有文档 |
| `tests/` | 自动测试；`probes/` 是只在测试时使用的小模组 |
| `tools/` | 热更新、需求检查、git 自动检查、训练程序 |
| `build/` | 编译好的 `.tmod`，不进 git |

## 文档

| 想知道 | 看 |
|---|---|
| 要做什么 | [REQUIREMENTS.md](docs/REQUIREMENTS.md)、[MONSTERS.md](docs/MONSTERS.md)、[CLASSES.md](docs/CLASSES.md)、[NFR.md](docs/NFR.md) |
| 哪段代码、哪个测试对应哪条需求 | [TRACEABILITY.md](docs/TRACEABILITY.md) |
| 每个版本改了什么 | [CHANGELOG.md](docs/CHANGELOG.md) |
| 要亲手测什么 | [MANUAL_TEST.md](docs/MANUAL_TEST.md) |
| 测试分几级、什么时候跑 | [TESTING.md](docs/TESTING.md) |
| 美术和地图 | [ART.md](docs/ART.md) |
| 其他模组的做法 | [RESEARCH.md](docs/RESEARCH.md) |

## 每次更新

1. 新功能先在需求文档加编号，再写代码和测试（测试里写上编号）
2. 更新 `docs/TRACEABILITY.md` 和 `docs/CHANGELOG.md`，改 `build.txt` 的版本号
3. 提交，说明最后写 `Refs: L4, L6`（与需求无关写 `Refs: none`）。重要的测试会自动运行，不通过就不能提交
4. 交付以前运行 `tests/run.py full`，再打标签，例如 `git tag WorldTravel-0.8`

git 只在这台电脑上，没有上传。重新克隆后运行一次 `git config core.hooksPath tools/git-hooks`，自动检查才会生效。
