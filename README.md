# terraria-big-world

tModLoader 模组合集。

| 模组 | 用途 |
|---|---|
| BigWorld | 生成更大的世界 |
| PerfKit | 减少服务器卡顿 |
| WorldTravel | 坐船去热带小岛，海底神殿、机关、命令开关 |
| MonsterKit | 怪物的协作逻辑和一起进攻 |
| HotReload | 游戏运行时更新模组 |

## 文档

| 想知道 | 看 |
|---|---|
| 要做什么 | [REQUIREMENTS.md](REQUIREMENTS.md)、[MonsterKit/REQUIREMENTS.md](MonsterKit/REQUIREMENTS.md)、[NFR.md](NFR.md) |
| 哪段代码、哪个测试对应哪条需求 | [TRACEABILITY.md](TRACEABILITY.md) |
| 每个版本改了什么 | [CHANGELOG.md](CHANGELOG.md) |
| 要亲手测什么 | [MANUAL_TEST.md](MANUAL_TEST.md) |
| 美术和地图 | [WorldTravel/ART.md](WorldTravel/ART.md) |
| 其他模组的做法 | [RESEARCH.md](RESEARCH.md) |

## 每次更新

1. 新功能先在需求文档加编号，再写代码和测试（测试里写上编号）
2. 更新 `TRACEABILITY.md` 和 `CHANGELOG.md`，改 `build.txt` 的版本号
3. 运行 `tools/check.sh 工作目录`
4. 提交，说明最后写 `Refs: L4, L6`（与需求无关写 `Refs: none`）
5. 交付的版本打标签，例如 `git tag WorldTravel-0.7`

git 只在这台电脑上，没有上传。重新克隆后运行一次 `git config core.hooksPath tools/git-hooks`，提交前的检查才会生效。
