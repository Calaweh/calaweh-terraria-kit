using System;
using System.IO;
using SubworldLibrary;
using Terraria;
using Terraria.ModLoader;

namespace VillageProbe;

/// <summary>A new map is finished in a faster way than the game does it (WorldKit's Edges). Would the game itself still change something?</summary>
public partial class Recorder
{
	public override void OnWorldLoad()
	{
		if (Folder == null || !Main.dedServ || SubworldSystem.Current == null || File.Exists(Folder + "/people.txt"))
			return;
		int[] before = Tiles();
		WorldGen.RangeFrame(1, 1, Main.maxTilesX - 2, Main.maxTilesY - 2);
		int[] after = Tiles();
		int changed = 0;
		for (int i = 0; i < before.Length; i++)
			changed += before[i] != after[i] ? 1 : 0;
		Say("T7", "tiles of a new map that the game would still change", changed);
	}

	/// <summary>What is saved or sent of each tile, as one number.</summary>
	private static int[] Tiles()
	{
		var all = new int[Main.maxTilesX * Main.maxTilesY];
		for (int i = 0; i < all.Length; i++)
		{
			Tile tile = Main.tile[i / Main.maxTilesY, i % Main.maxTilesY];
			bool hasPicture = tile.HasTile && Main.tileFrameImportant[tile.TileType];
			all[i] = HashCode.Combine(tile.HasTile ? tile.TileType + 1 : 0, hasPicture ? tile.TileFrameX : 0, hasPicture ? tile.TileFrameY : 0, tile.BlockType, tile.WallType, tile.LiquidAmount);
		}
		return all;
	}
}
