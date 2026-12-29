using System;
using System.Linq;
using Microsoft.Xna.Framework;
using PathKit.Game;
using PlaceKit.Layouts;
using PlaceKit.Places;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;
using Body = PathKit.Core.Body;
using Field = PathKit.Core.Field;

namespace PlaceKit.Bells;

/// <summary>A bell under a small roof, 2 wide and 3 high. Anybody can take it down; then the guards can only shout.</summary>
public class BellTile : ModTile
{
	private const int Wide = 2, High = 3;

	public override void SetStaticDefaults()
	{
		Main.tileFrameImportant[Type] = Main.tileNoAttach[Type] = true;
		Main.tileLavaDeath[Type] = false;
		TileID.Sets.DisableSmartCursor[Type] = true;
		TileObjectData.newTile.CopyFrom(TileObjectData.Style2x2);
		TileObjectData.newTile.Height = High;
		TileObjectData.newTile.Origin = new Point16(0, High - 1);
		TileObjectData.newTile.CoordinateHeights = new[] { 16, 16, 16 };
		TileObjectData.newTile.DrawYOffset = 2;
		TileObjectData.newTile.LavaDeath = false;
		TileObjectData.addTile(Type);
		DustType = DustID.WoodFurniture;
		AddMapEntry(new Color(214, 170, 80), CreateMapEntryName());
	}

	/// <summary>The ground below the left column of the bell to which this tile belongs.</summary>
	internal static Point GroundOf(int x, int y) => new(x - Main.tile[x, y].TileFrameX / 18 % Wide, y - Main.tile[x, y].TileFrameY / 18 % High + High);

	internal static bool StandsOn(Point ground) => WorldGen.InWorld(ground.X, ground.Y, 10) && Main.tile[ground.X, ground.Y - 1] is { HasTile: true } tile
		&& TileLoader.GetTile(tile.TileType) is BellTile && GroundOf(ground.X, ground.Y - 1) == ground;

	/// <summary>Hangs one near a spot, where there is room and people can walk to it from there. For whoever builds a place.</summary>
	/// <returns>False without room.</returns>
	public static bool PutNear(Place place, Point ground, int within = 60)
	{
		const int farthest = 100_000; // Steps that are looked at.
		var ways = new Field(Paths.Look(), new Body(0, 3), new PathKit.Core.Spot(ground.X, ground.Y));
		ways.Grow(farthest);
		foreach (int away in Enumerable.Range(0, within * 2).Select(i => i % 2 == 0 ? i / 2 : -i / 2 - 1))
		{
			foreach (int y in Enumerable.Range(0, 31).Select(i => ground.Y + (i % 2 == 0 ? i / 2 : -i / 2 - 1)))
			{
				var here = new Point(ground.X + away, y);
				if (ways.PriceFrom(new PathKit.Core.Spot(here.X, here.Y)) == null || !HasRoom(place, here))
					continue;
				Clear(here);
				WorldGen.PlaceObject(here.X, here.Y - 1, ModContent.TileType<BellTile>(), mute: true);
				if (!StandsOn(here))
					continue;
				place.Get<Alarm>().Hang(here);
				return true;
			}
		}
		return false;
	}

	/// <summary>Free, with a free column on each side, and no spot of the place in it.</summary>
	private static bool HasRoom(Place place, Point ground)
	{
		if (!place.Area.Contains(ground) || !WorldGen.InWorld(ground.X, ground.Y, 12) || place.Spots.Any(spot => Math.Abs(spot.Tile.X - ground.X) < 4 && Math.Abs(spot.Tile.Y - ground.Y) < 4))
			return false;
		for (int x = ground.X - 1; x <= ground.X + Wide; x++)
		{
			if (Main.tile[x, ground.Y] is not { HasUnactuatedTile: true } below || !Main.tileSolid[below.TileType] || Main.tileSolidTop[below.TileType] || Main.tileFrameImportant[below.TileType])
				return false;
			for (int y = ground.Y - High; y < ground.Y; y++)
			{
				if (Main.tile[x, y].LiquidAmount > 0 || Main.tile[x, y].HasTile && !Main.tileCut[Main.tile[x, y].TileType])
					return false;
			}
		}
		return true;
	}

	/// <summary>Makes the floor flat, and takes away grass and flowers.</summary>
	private static void Clear(Point ground)
	{
		for (int x = ground.X; x < ground.X + Wide; x++)
		{
			Tile floor = Main.tile[x, ground.Y];
			(floor.Slope, floor.IsHalfBlock) = (SlopeType.Solid, false);
			for (int y = ground.Y - High; y < ground.Y; y++)
				Main.tile[x, y].ClearTile();
		}
	}

	public override void PlaceInWorld(int i, int j, Item item) // Only on the computer of that player.
	{
		if (Main.netMode == NetmodeID.MultiplayerClient)
			Packets.SendPlanted(i, j);
		else
			FlagCare.Plant(i, j);
	}
}

public class AlarmBell : ModItem
{
	public override void SetDefaults()
	{
		Item.DefaultToPlaceableTile(ModContent.TileType<BellTile>());
		(Item.width, Item.height, Item.rare, Item.value) = (28, 32, ItemRarityID.Blue, Item.sellPrice(silver: 20));
	}

	public override void AddRecipes()
	{
		foreach (int bar in new[] { ItemID.IronBar, ItemID.LeadBar })
			CreateRecipe().AddIngredient(bar, 8).AddIngredient(ItemID.Wood, 12).AddTile(TileID.Anvils).Register();
	}
}
