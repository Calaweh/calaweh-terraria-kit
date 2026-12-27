# 给 Duet 的美术任务

这是一个泰拉瑞亚模组，画风要像原版。仓库：https://github.com/Calaweh/calaweh-terraria-kit

## 要画的东西

| 文件名 | 占几格（宽 × 高） | 内容 |
|---|---|---|
| `TradeCart.png` | 5 × 3 | 商队的手推车：木轮、布篷，车上有木箱和布袋。朝右；游戏里会翻转 |
| `NoticeBoard.png` | 3 × 3 | 村里的告示板：两根木柱、小斜顶、钉着几张纸。纸上不要有真的文字 |
| `StoreSign.png` | 2 × 2 | 仓库的挂牌：木牌上画一个箱子 |
| `Trestle.png` | 3 × 3 | 工地的木架：两条斜撑，上面放着木板和锤子 |
| `ToolRack.png` | 3 × 2 | 挂在墙上的工具架：镐、斧、锤各一把 |

不用画：种植盆、箱子、床、门、灯。这些用原版的（种植盆就是树妖卖的那几种）。

## 格式

- 透明背景的 PNG。每格 16 × 16 像素，按整张画，不留格与格之间的缝；导入时由我们的程序切
- 所以 `TradeCart.png` 是 80 × 48 像素，其余照此计算
- 泰拉瑞亚的像素是 2 × 2 一组：请先画一半大小（例如 40 × 24），再用“最近邻”放大两倍，不要平滑
- 不要半透明的边，不要渐变，不要抗锯齿

## 画风（我们的美术 skill）

原文在 Terraria 那台电脑上，你可能打不开，所以规则全部写在下面：

- `/home/Calaweh/projects/.claude/skills/terraria-mod/SKILL.md`
- `/home/Calaweh/projects/.claude/skills/terraria-mod/references/art.md`

你能打开的（公开仓库，分支 `Calaweh`）：

- 画图工具：https://github.com/Calaweh/calaweh-terraria-kit/blob/Calaweh/art/scripts/shading.py
- 美术说明：https://github.com/Calaweh/calaweh-terraria-kit/blob/Calaweh/docs/ART.md
- 村庄的样子：https://github.com/Calaweh/calaweh-terraria-kit/blob/Calaweh/art/pictures/villages_concept.png

规则：

1. **先定大小，再画细节。** 玩家是 20 × 42 像素（约 1.5 × 3 格），东西要跟人的大小相称
2. 光从左上来。每个部分有圆的明暗，5 到 6 个颜色，边缘用自己色系的深色；整个东西外面再加 1 像素的深色外框
3. 颜色会偏：阴影偏蓝或紫，亮部偏黄。不要只是变暗、变亮，也不用纯黑
4. 较远的部分用更暗、颜色更少的一组
5. 用一两个醒目的颜色带路，例如红布、黄铜
6. **细节看大小。** 画的时候小于 40 像素：不要缝线、小点、皱褶，任何小于 2 像素的东西都会变成杂点。只要外形、大块的明暗、少数亮点
7. 画大再缩小会有杂点，缩小后要手动简化
8. 细杆子：一条亮线加一条暗线，不要画成一节一节的
9. 站着的东西要有厚度、有底面、脚踩在地上。平的半圆和一样大的方块以前被退回过
10. 画完放大看一次，再用真实大小跟原版的家具放在一起看一次，改好才算完成

木头的颜色例子（暗到亮）：`#4a2f2a` `#6e4630` `#96643c` `#c08a50` `#e0b070`

全部自己画。不要复制或描原版、Calamity 或别的模组的图。

## 交回来的东西

每张图的 PNG，或者画出它的 Python 脚本（只用 Pillow）；再加一张把五样放在一起、放大 4 倍的预览。
不用改仓库里的代码。看不懂的地方直接问，不要猜。
