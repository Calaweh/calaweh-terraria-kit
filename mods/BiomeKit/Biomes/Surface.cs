using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace BiomeKit.Biomes;

/// <summary>The ground under the sky, and where two biomes meet on it.</summary>
public static class Surface
{
	private const int Border = 50, Sky = 40; // So many rows without anything are the sky. Floating islands are farther away.

	/// <summary>The first solid row of the land in this column: not of a floating island, a tree or the water.</summary>
	public static int RowAt(int x)
	{
		int found = (int)Main.worldSurface;
		for (int y = found, empty = 0; y > Border && empty < Sky; y--)
		{
			Tile tile = Main.tile[x, y];
			if (IsLand(tile))
				(found, empty) = (y, 0);
			else if (tile.WallType == WallID.None)
				empty++;
		}
		return found;
	}

	private static bool IsLand(Tile tile) => tile.HasTile && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType] && !Main.tileFrameImportant[tile.TileType]
		&& tile.TileType is not (TileID.LivingWood or TileID.LeafBlock or TileID.LivingMahogany or TileID.LivingMahoganyLeaves or TileID.Cloud or TileID.RainCloud or TileID.SnowCloud);

	/// <summary>Where one biome ends and the other begins on the surface, with no more than this between them. From left to right.</summary>
	public static List<Point> Meetings(Biome first, Biome second, int within = 120)
	{
		const int Step = 16;
		var found = new List<Point>();
		Biome last = null;
		int seen = 0;
		for (int x = Border + Step; x < Main.maxTilesX - Border; x += Step)
		{
			Reading here = Ecology.At(new Point(x, RowAt(x)));
			float one = here[first], other = here[second];
			if (one <= 0 && other <= 0)
				continue;
			Biome now = one >= other ? first : second;
			if (last != null && now != last && x - seen <= within + Step)
			{
				int middle = (x + seen) / 2;
				found.Add(new Point(middle, RowAt(middle)));
			}
			(last, seen) = (now, x);
		}
		return found;
	}
}
