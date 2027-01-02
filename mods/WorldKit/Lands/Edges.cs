using Terraria;
using Terraria.ID;

namespace WorldKit.Lands;

/// <summary>The last step of a new map: whatever stands, hangs or can fall looks at its surroundings, and water begins to flow.</summary>
public static class Edges
{
	/// <summary>
	/// Does for the whole map what the game does with WorldGen.RangeFrame. A server draws nothing, so it leaves out the pictures of plain ground and of walls:
	/// they are neither saved nor sent, and were half of the time for which the first visitor of a small world had to wait.
	/// </summary>
	public static void Finish()
	{
		if (Main.netMode != NetmodeID.Server)
		{
			WorldGen.RangeFrame(1, 1, Main.maxTilesX - 2, Main.maxTilesY - 2);
			return;
		}
		for (int x = 1; x < Main.maxTilesX - 1; x++)
		{
			for (int y = 1; y < Main.maxTilesY - 1; y++)
			{
				Tile tile = Main.tile[x, y];
				if (tile.HasTile ? Main.tileFrameImportant[tile.TileType] || !Main.tileSolid[tile.TileType] || TileID.Sets.Falling[tile.TileType] : tile.IsHalfBlock || tile.Slope != SlopeType.Solid)
					WorldGen.TileFrame(x, y);
				else if (!tile.HasTile && tile.LiquidAmount > 0 && Flows(x, y, tile.LiquidAmount))
					Liquid.AddWater(x, y);
			}
		}
	}

	/// <summary>Still water stays as it is. The game would look at all of a sea.</summary>
	private static bool Flows(int x, int y, int amount) => HasRoom(x, y + 1, byte.MaxValue) || HasRoom(x - 1, y, amount) || HasRoom(x + 1, y, amount);

	private static bool HasRoom(int x, int y, int amount) => !WorldGen.SolidTile(x, y) && Main.tile[x, y].LiquidAmount < amount;
}
