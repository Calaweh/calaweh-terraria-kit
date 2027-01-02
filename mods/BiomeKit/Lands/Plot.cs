using System.Collections.Generic;
using BiomeKit.Life;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Utilities;
using BiomeKit.Biomes;

namespace BiomeKit.Lands;

/// <summary>An area in which a biome is being made. Everything that is changed through it leaves buildings, chests and treasures alone, also in an old world.</summary>
public sealed class Plot
{
	internal Plot(Biome biome, Rectangle area, UnifiedRandom random) => (Biome, Area, Random) = (biome, area, random);

	private readonly HashSet<Point> own = new(); // It may change its mind about its own blocks, whatever they are.

	public Biome Biome { get; }

	/// <summary>In tiles.</summary>
	public Rectangle Area { get; }

	public UnifiedRandom Random { get; }

	/// <summary>Tiles that had to stay as they were.</summary>
	public int Refused { get; private set; }

	/// <summary>Whether this tile may be changed.</summary>
	public bool May(int x, int y)
	{
		bool may = Area.Contains(x, y) && WorldGen.InWorld(x, y, 10) && (Grounds.IsLand(x, y) || own.Contains(new Point(x, y)) && !Grounds.IsBelowSomething(x, y));
		if (!may)
			Refused++;
		return may;
	}

	/// <summary>Puts a block there, in place of whatever was there.</summary>
	public bool Place(int x, int y, int type)
	{
		if (!May(x, y))
			return false;
		Main.tile[x, y].ResetToType((ushort)type);
		own.Add(new Point(x, y));
		return true;
	}

	/// <summary>Takes the block away. With a liquid the hole is full of it.</summary>
	/// <param name="liquid">Such as <see cref="LiquidID.Water"/>, or -1 for air.</param>
	public bool Dig(int x, int y, int liquid = -1)
	{
		if (!May(x, y))
			return false;
		Tile tile = Main.tile[x, y];
		tile.HasTile = false;
		tile.LiquidAmount = liquid >= 0 ? byte.MaxValue : (byte)0;
		if (liquid >= 0)
			tile.LiquidType = liquid;
		return true;
	}

	public bool Wall(int x, int y, int type)
	{
		if (!May(x, y))
			return false;
		Main.tile[x, y].WallType = (ushort)type;
		return true;
	}

	/// <summary>A lump of ore or of something else in the blocks that are there. Holes stay holes.</summary>
	/// <param name="most">Tiles. It has less where something is in the way.</param>
	/// <returns>How many it has become.</returns>
	public int Vein(int x, int y, int type, int most)
	{
		var open = new List<Point> { new(x, y) };
		var seen = new HashSet<Point>(open);
		int count = 0;
		while (open.Count > 0 && count < most)
		{
			int chosen = Random.Next(open.Count);
			Point at = open[chosen];
			(open[chosen], _) = (open[^1], 0);
			open.RemoveAt(open.Count - 1);
			if (!Area.Contains(at) || !Main.tile[at.X, at.Y].HasTile || !Main.tileSolid[Main.tile[at.X, at.Y].TileType] || !Place(at.X, at.Y, type))
				continue;
			count++;
			foreach (Point next in new Point[] { new(at.X + 1, at.Y), new(at.X - 1, at.Y), new(at.X, at.Y + 1), new(at.X, at.Y - 1) })
			{
				if (seen.Add(next))
					open.Add(next);
			}
		}
		return count;
	}

	/// <summary>A chest with the <see cref="Biome.Treasures"/> of the biome, on two solid tiles.</summary>
	/// <param name="x">Of its lower left tile.</param>
	/// <returns>Null when there is no room.</returns>
	public Chest Chest(int x, int y, int type = TileID.Containers, int style = 0)
	{
		if (!May(x, y) || !May(x + 1, y - 1))
			return null;
		int number = WorldGen.PlaceChest(x, y, (ushort)type, false, style);
		if (number < 0)
			return null;
		Chest chest = Main.chest[number];
		int slot = 0;
		foreach (Treasure treasure in Biome.Treasures)
		{
			if (slot >= Terraria.Chest.maxItems || Random.NextFloat() >= treasure.Chance)
				continue;
			chest.item[slot].SetDefaults(treasure.Item);
			chest.item[slot].stack = System.Math.Clamp(Random.Next(treasure.Least, treasure.Most + 1), 1, chest.item[slot].maxStack);
			slot++;
		}
		return chest;
	}

	/// <summary>Turns this tile as the <see cref="Spread"/> of the biome would do, and lets it go on from there. It can fade later.</summary>
	public bool Sow(int x, int y) => Area.Contains(x, y) && Growths.Of(Biome)?.Take(x, y) == true;

	/// <summary>The game still has to choose the right pictures, and the players have to be told.</summary>
	internal void Finish()
	{
		if (WorldGen.gen)
			return;
		WorldGen.RangeFrame(Area.Left, Area.Top, Area.Right, Area.Bottom);
		if (Main.netMode != NetmodeID.Server)
			return;
		const int Part = 50;
		for (int x = Area.Left; x < Area.Right; x += Part)
		{
			for (int y = Area.Top; y < Area.Bottom; y += Part)
				NetMessage.SendTileSquare(-1, x, y, System.Math.Min(Part, Area.Right - x), System.Math.Min(Part, Area.Bottom - y));
		}
	}
}
