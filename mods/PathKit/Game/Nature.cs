using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace PathKit.Game;

/// <summary>Knows which tiles belong to the land, and which ones somebody has built.</summary>
public sealed class Nature : ILoadable
{
	private static bool[] natural;

	/// <summary>Ground, plants and ore, but nothing that somebody has built. Never altars, hearts or the temple.</summary>
	public static bool Is(int type) => (natural ??= FindNatural())[type];

	/// <summary>For ground of other mods that is not in the sets of the game. Call it after all mods are loaded.</summary>
	public static void Add(int type) => (natural ??= FindNatural())[type] = true;

	private static bool[] FindNatural()
	{
		var found = new bool[TileLoader.TileCount];
		foreach (bool[] set in new[] { TileID.Sets.Ore, TileID.Sets.Grass, TileID.Sets.Snow, TileID.Sets.IsATreeTrunk, TileID.Sets.Leaves, 
			TileID.Sets.Conversion.Stone, TileID.Sets.Conversion.Sand, TileID.Sets.Conversion.Sandstone, TileID.Sets.Conversion.HardenedSand, TileID.Sets.Conversion.Ice, TileID.Sets.Conversion.Moss, TileID.Sets.Conversion.Dirt, Main.tileCut })
		{
			for (int i = 0; i < found.Length && i < set.Length; i++)
				found[i] |= set[i];
		}
		foreach (int type in new int[] { TileID.Dirt, TileID.Stone, TileID.ClayBlock, TileID.Mud, TileID.Ash, TileID.Silt, TileID.Slush, TileID.Marble, TileID.Granite, TileID.Obsidian, TileID.Cobweb, TileID.Sand, TileID.SnowBlock,
			TileID.IceBlock, TileID.Hive, TileID.Cactus, TileID.Pots, TileID.Stalactite, TileID.SmallPiles, TileID.LargePiles, TileID.LargePiles2, TileID.Vines, TileID.JungleVines, TileID.Plants, TileID.Plants2, TileID.Saplings, TileID.Sunflower,
			TileID.LongMoss, TileID.Coral, TileID.BeachPiles, TileID.DesertFossil, TileID.FossilOre, TileID.Sapphire, TileID.Ruby, TileID.Emerald, TileID.Topaz, TileID.Amethyst, TileID.Diamond, TileID.ExposedGems, TileID.MushroomPlants, TileID.OasisPlants })
			found[type] = true;
		foreach (int type in new int[] { TileID.DemonAltar, TileID.ShadowOrbs, TileID.Heart, TileID.LihzahrdBrick })
			found[type] = false;
		return found;
	}

	public void Load(Mod mod) { }

	public void Unload() => natural = null;
}
