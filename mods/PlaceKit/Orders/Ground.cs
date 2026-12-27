using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using PathKit.Game;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.Orders;

/// <summary>
/// Who may remove what. People only take natural ground, and never what a player has put there.
/// Outside of their own place they may only dig in an area that somebody has given them for an order.
/// </summary>
public class Ground : PlaceData
{
	private const int Around = 20; // Tiles outside of the place in which it also remembers what players build.
	private const int DiggingFor = 600; // Updates after the last question of a digger.

	private static readonly Dictionary<Order, Rectangle> given = new();
	private static bool[] natural;
	private static uint lastDigger;

	private readonly HashSet<Point> players = new(); // Tiles that players have put here.

	public int PlayerTiles => players.Count;

	public bool IsFromPlayer(int x, int y) => players.Contains(new Point(x, y));

	/// <summary>Ground, plants and ore, but nothing that somebody has built.</summary>
	public static bool IsNatural(int type) => (natural ??= FindNatural())[type];

	/// <summary>Walls that the world was made with.</summary>
	public static bool IsNaturalWall(int type) => type == 0 || !Main.wallHouse[type];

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

	/// <summary>Whether somebody of this place may remove the tile.</summary>
	public static bool MayDig(Place place, int x, int y)
	{
		if (!PlaceKitConfig.Rules.PeopleMayDig || !WorldGen.InWorld(x, y, 10) || Main.tile[x, y] is not { HasTile: true } tile || !IsNatural(tile.TileType))
			return false;
		Place here = Atlas.At(x, y);
		if (here != null && here.Get<Ground>().IsFromPlayer(x, y))
			return false;
		if (here != null && here == place)
			return true;
		foreach (Rectangle area in given.Values)
		{
			if (area.Contains(x, y))
				return here == null;
		}
		return false;
	}

	internal static void Give(Order order, Rectangle area) => given[order] = area;
	internal static void TakeBack(Order order) => given.Remove(order);

	/// <summary>Called by whoever wants to dig a way. Nobody pays for these questions while nobody digs.</summary>
	internal static void StartDigging() => lastDigger = Main.GameUpdateCount;

	private static bool IsSoft(int x, int y)
	{
		if (lastDigger == 0 || Main.GameUpdateCount - lastDigger > DiggingFor || !IsNatural(Main.tile[x, y].TileType))
			return false;
		if (Atlas.At(x, y) is Place here) // The same as MayDig, but this is asked for thousands of tiles.
			return !here.Get<Ground>().players.Contains(new Point(x, y)) && PlaceKitConfig.Rules.PeopleMayDig;
		return given.Count > 0 && MayDig(null, x, y);
	}

	public override void SetStaticDefaults() => Paths.AddDiggers(IsSoft);

	public override void Unload()
	{
		given.Clear();
		natural = null;
		Hands.Unload();
	}

	// What players build. The game tells only the computer of that player about it.

	internal static void Note(int x, int y)
	{
		Place place = Atlas.Nearest(new Vector2(x, y) * 16, distance: Around);
		if (place != null && place.Get<Population>().All.Count > 0)
			place.Get<Ground>().players.Add(new Point(x, y));
	}

	internal static void Forget(int x, int y)
	{
		foreach (Place place in Atlas.All)
			place.Get<Ground>().players.Remove(new Point(x, y));
	}

	public override void Save(TagCompound tag)
	{
		if (players.Count == 0)
			return;
		using var bytes = new MemoryStream();
		using var writer = new BinaryWriter(bytes);
		foreach (Point point in players)
		{
			writer.Write7BitEncodedInt(point.X);
			writer.Write7BitEncodedInt(point.Y);
		}
		writer.Flush();
		tag["players"] = bytes.ToArray();
	}

	public override void Send(TagCompound tag) { }

	public override void Load(TagCompound tag)
	{
		players.Clear();
		using var reader = new BinaryReader(new MemoryStream(tag.GetByteArray("players")));
		while (reader.BaseStream.Position < reader.BaseStream.Length)
			players.Add(new Point(reader.Read7BitEncodedInt(), reader.Read7BitEncodedInt()));
	}
}

internal sealed class GroundWatch : GlobalTile
{
	public override void PlaceInWorld(int i, int j, int type, Item item)
	{
		if (Main.netMode == NetmodeID.MultiplayerClient)
			Packets.SendBuilt(i, j);
		else
			Ground.Note(i, j);
	}

	public override void KillTile(int i, int j, int type, ref bool fail, ref bool effectOnly, ref bool noItem)
	{
		if (!fail && !effectOnly && Atlas.IsAuthority && !WorldGen.gen)
			Ground.Forget(i, j);
	}
}
