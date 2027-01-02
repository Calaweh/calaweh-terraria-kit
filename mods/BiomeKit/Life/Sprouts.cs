using System.Collections.Generic;
using BiomeKit.Biomes;
using BiomeKit.Lands;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace BiomeKit.Life;

/// <summary>Lets the plants of biomes come up again. Only where the world is calculated, when the game looks at a tile anyway.</summary>
public sealed class Sprouts : GlobalTile
{
	private const int Near = 40;

	private static Dictionary<int, List<(Biome Biome, Sprout Sprout)>> byGround;

	internal static void Forget() => byGround = null;

	private static Dictionary<int, List<(Biome, Sprout)>> Find()
	{
		var found = new Dictionary<int, List<(Biome, Sprout)>>();
		foreach (BiomeContent one in BiomeContent.All<Biome>())
		{
			var biome = (Biome)one;
			foreach (Sprout sprout in biome.Sprouts)
			{
				foreach (int ground in sprout.Ground)
				{
					if (!found.TryGetValue(ground, out List<(Biome, Sprout)> list))
						found[ground] = list = new();
					list.Add((biome, sprout));
				}
			}
		}
		return found;
	}

	public override void RandomUpdate(int i, int j, int type)
	{
		byGround ??= Find();
		if (byGround.Count == 0 || !byGround.TryGetValue(type, out List<(Biome Biome, Sprout Sprout)> here) || Main.netMode == NetmodeID.MultiplayerClient)
			return;
		foreach ((Biome biome, Sprout sprout) in here)
		{
			if (Main.rand.NextFloat() < sprout.Chance && Grow(biome, sprout, i, j - 1))
				return;
		}
	}

	internal static bool Grow(Biome biome, Sprout sprout, int x, int y)
	{
		if (!WorldGen.InWorld(x, y, Near + 5) || Main.tile[x, y].HasTile || sprout.Where?.Invoke(x, y) == false || Grounds.IsKept(x, y) || Ecology.At(new Point(x, y)).Active(biome) <= 0)
			return false;
		var shape = TileObjectData.GetTileData(sprout.Tile, sprout.Style);
		int count = 0, full = sprout.Most * (shape == null ? 1 : shape.Width * shape.Height); // In tiles.
		for (int i = x - Near; i <= x + Near; i++)
		{
			for (int j = y - Near; j <= y + Near; j++)
			{
				if (Main.tile[i, j].HasTile && Main.tile[i, j].TileType == sprout.Tile && ++count >= full)
					return false;
			}
		}
		if (!WorldGen.PlaceTile(x, y, sprout.Tile, true, false, -1, sprout.Style) || !Main.tile[x, y].HasTile)
			return false;
		if (Main.netMode == NetmodeID.Server)
			NetMessage.SendTileSquare(-1, x - 2, y - 3, 5, 5);
		return true;
	}
}
