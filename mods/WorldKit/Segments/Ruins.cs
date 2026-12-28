using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace WorldKit.Segments;

/// <summary>
/// The game counts on one dungeon, one jungle temple and one lake of shimmer in a world. In every part but the first they become ruins:
/// bricks that can be mined, holes in the walls, no guardians, no altar, and ordinary things in the chests instead of what comes later in the game.
/// </summary>
public static class Ruins
{
	private const int Hole = 5; // Tiles: the size of a hole in the walls.
	private const float Holes = 0.3f;

	private static readonly HashSet<int> dungeon = new() { TileID.BlueDungeonBrick, TileID.GreenDungeonBrick, TileID.PinkDungeonBrick, TileID.CrackedBlueDungeonBrick, TileID.CrackedGreenDungeonBrick, TileID.CrackedPinkDungeonBrick };
	private static readonly HashSet<int> templeWalls = new() { WallID.LihzahrdBrickUnsafe, WallID.LihzahrdBrick };

	private static readonly (int Item, int Least, int Most)[] finds =
	{
		(ItemID.SilverCoin, 30, 90), (ItemID.HealingPotion, 2, 4), (ItemID.IronskinPotion, 1, 2), (ItemID.SpelunkerPotion, 1, 2),
		(ItemID.Torch, 10, 25), (ItemID.GoldBar, 4, 9), (ItemID.Rope, 30, 60), (ItemID.Bone, 10, 30),
	};

	/// <summary>Whether something of the dungeon or the temple is still there as the game made it.</summary>
	public static bool IsUntouched(Tile tile)
		=> tile.HasTile && (dungeon.Contains(tile.TileType) || tile.TileType is TileID.LihzahrdBrick or TileID.LihzahrdAltar) || Main.wallDungeon[tile.WallType] || templeWalls.Contains(tile.WallType) || tile.LiquidAmount > 0 && tile.LiquidType == LiquidID.Shimmer;

	/// <summary>Turns everything between two columns into ruins.</summary>
	/// <param name="seed">The same one makes the same ruins.</param>
	/// <returns>How many tiles of the dungeon and the temple there were.</returns>
	internal static int Make(int left, int width, int seed)
	{
		var random = new Terraria.Utilities.UnifiedRandom(seed);
		for (int i = 0; i < Main.maxChests; i++) // First, as long as the walls tell where they stand.
		{
			if (Main.chest[i] is Chest chest && chest.x >= left && chest.x < left + width && IsInside(chest.x, chest.y) && !Refill(chest, random))
				Main.chest[i] = null;
		}
		int changed = 0;
		Parallel.For(left, left + width, x =>
		{
			int here = 0;
			for (int y = 0; y < Main.maxTilesY; y++)
				here += Change(x, y, seed) ? 1 : 0;
			System.Threading.Interlocked.Add(ref changed, here);
		});
		return changed;
	}

	private static bool IsInside(int x, int y) => Main.wallDungeon[Main.tile[x, y].WallType] || templeWalls.Contains(Main.tile[x, y].WallType);

	/// <returns>False when the chest is gone.</returns>
	private static bool Refill(Chest chest, Terraria.Utilities.UnifiedRandom random)
	{
		const int slotWidth = 36, gold = 1, lockedGold = 2, mostFinds = 4;
		Tile tile = Main.tile[chest.x, chest.y];
		int style = tile.TileFrameX / slotWidth;
		if (tile.TileType == TileID.Containers2 || tile.TileType == TileID.Containers && style is >= 18 and <= 27) // Those with a weapon of their biome.
		{
			for (int i = 0; i < 4; i++)
				Main.tile[chest.x + i % 2, chest.y + i / 2].ClearTile();
			return false;
		}
		if (tile.TileType == TileID.Containers && style == lockedGold)
		{
			for (int i = 0; i < 4; i++)
				Main.tile[chest.x + i % 2, chest.y + i / 2].TileFrameX -= (lockedGold - gold) * slotWidth;
		}
		int slot = 0;
		foreach ((int item, int least, int most) in finds.OrderBy(_ => random.Next()).Take(random.Next(2, mostFinds + 1)).ToList())
			chest.item[slot++] = new Item(item, random.Next(least, most + 1));
		for (; slot < chest.item.Length; slot++)
			chest.item[slot] = new Item();
		return true;
	}

	/// <returns>True for bricks and walls that were changed.</returns>
	private static bool Change(int x, int y, int seed)
	{
		const int waterBolt = 90, templeDoor = 11 * 54, doorHeight = 54;
		Tile tile = Main.tile[x, y];
		if (tile.LiquidAmount > 0 && tile.LiquidType == LiquidID.Shimmer)
			tile.LiquidType = LiquidID.Water;
		bool isDungeonWall = Main.wallDungeon[tile.WallType], isTempleWall = templeWalls.Contains(tile.WallType), isChanged = isDungeonWall || isTempleWall;
		if (tile.HasTile)
		{
			switch (tile.TileType)
			{
				case TileID.LihzahrdBrick:
					(tile.TileType, isChanged) = (TileID.StoneSlab, true);
					break;
				case TileID.LihzahrdAltar:
				case TileID.Traps when isTempleWall:
				case TileID.ClosedDoor when tile.TileFrameY >= templeDoor && tile.TileFrameY < templeDoor + doorHeight && tile.TileFrameX < doorHeight:
					tile.ClearTile();
					break;
				case TileID.Books when tile.TileFrameX == waterBolt:
					tile.TileFrameX = 0;
					break;
				default:
					if (dungeon.Contains(tile.TileType))
						(tile.TileType, isChanged) = (TileID.GrayBrick, true);
					break;
			}
		}
		if (isDungeonWall || isTempleWall)
			tile.WallType = IsHole(x, y, seed) ? WallID.None : isTempleWall ? WallID.StoneSlab : WallID.GrayBrick;
		return isChanged;
	}

	private static bool IsHole(int x, int y, int seed)
	{
		uint mix = (uint)(x / Hole * 73856093 ^ (y + x % Hole / 3) / Hole * 19349663 ^ seed * 83492791);
		mix = (mix ^ mix >> 13) * 1274126177;
		return (mix >> 8) % 1000 < Holes * 1000;
	}
}
