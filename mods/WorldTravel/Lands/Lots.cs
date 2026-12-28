using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Settling;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using WorldTravel.Villages;
using Room = WorldTravel.Villages.Room;

namespace WorldTravel.Lands;

/// <summary>What the templates of this mod share.</summary>
public static class Lots
{
	public static LandVillage LandOf(Settlement town) => LandVillage.All.First(land => town.Is(land.Tag));
	public static Style StyleOf(Settlement town) => LandOf(town).Style;
}

/// <summary>A room with what somebody needs there, and other furniture as long as there is space.</summary>
public abstract class RoomTemplate : Template
{
	private const int Free = 6; // Columns for the rope, the doors and one more thing.

	public sealed override bool IsRoom => true;

	/// <summary>What must stand in it, and the spot that each thing makes or null.</summary>
	protected abstract (Thing What, string Spot)[] Things(Settlement town);

	public override Piece Plan(Settlement town)
	{
		(Thing What, string Spot)[] things = Things(town);
		int width = Math.Max(10, things.Sum(thing => thing.What.Width) + Free) + town.Random.Next(4);
		return new Piece(this, width, width.ToString(), lot =>
		{
			Style style = Lots.StyleOf(town);
			var room = new Room(lot.Left, lot.Right, lot.Floor, lot.Rope, true);
			Thing[] more = { style.Table, style.Chair, style.Dresser, style.Bookcase, ItemID.Barrel };
			var all = things.Select(thing => (thing.What, thing.Spot == null ? (Action<Point>)null : place => town.Add(thing.Spot, place.X, place.Y))).Concat(more.OrderBy(_ => town.Random.Next()).Select(thing => (thing, (Action<Point>)null)));
			town.Missed += Math.Max(0, things.Length - Carpenter.Fit(room, all));
		});
	}
}

/// <summary>For one or two people.</summary>
public class Home : RoomTemplate
{
	public override string Purpose => "home";
	protected override (Thing, string)[] Things(Settlement town) => Enumerable.Repeat(((Thing)Lots.StyleOf(town).Bed, "bed"), town.Random.Next(5) < 3 ? 2 : 1).ToArray();
}

public class Forge : RoomTemplate
{
	public override string Purpose => "forge";
	protected override (Thing, string)[] Things(Settlement town) => new (Thing, string)[] { (VillageThings.Forge, null), (ItemID.IronAnvil, "forge") };
}

public class WeaverRoom : RoomTemplate
{
	public override string Purpose => "loom";
	protected override (Thing, string)[] Things(Settlement town) => new (Thing, string)[] { (ItemID.Loom, "loom") };
}

public class Library : RoomTemplate
{
	public override string Purpose => "books";
	protected override (Thing, string)[] Things(Settlement town) => new (Thing, string)[] { (Lots.StyleOf(town).Bookcase, "books"), (Lots.StyleOf(town).Bookcase, "books") };
}

public class Bakery : RoomTemplate
{
	public override string Purpose => "oven";
	protected override (Thing, string)[] Things(Settlement town) => new (Thing, string)[] { (VillageThings.Stove, "oven"), (VillageThings.Shelf, null) };
}

/// <summary>Where the mayor and the tax collector work.</summary>
public class TownHall : RoomTemplate
{
	public override string Purpose => "hall";
	protected override (Thing, string)[] Things(Settlement town) => new (Thing, string)[] { (VillageThings.MayorDesk, "hall"), (VillageThings.TaxDesk, "taxes") };
}

/// <summary>The chest of the village, with goods around it.</summary>
public class StoreRoom : RoomTemplate
{
	public override string Purpose => "store";
	protected override (Thing, string)[] Things(Settlement town) => new (Thing, string)[] { (ItemID.WoodenCrate, null), (ItemID.WoodenCrate, null) };

	public override Piece Plan(Settlement town) => new(this, 14, "", lot =>
	{
		Style style = Lots.StyleOf(town);
		bool isLeft = lot.Rope < 0 || lot.Rope > lot.Middle; // The larger half of the room.
		int left = isLeft ? lot.Left + 2 : lot.Rope + 2;
		int chest = WorldGen.PlaceChest(left, lot.Floor - 1);
		town.Missed += chest >= 0 ? 0 : 1;
		town.Add("store", left, lot.Floor);
		town.Missed += Carpenter.Furnish(left + 2, lot.Floor - 1, ItemID.WoodenCrate) ? 0 : 1;
		Carpenter.Furnish(left + 2, lot.Floor - 3, ItemID.WoodenCrate);
		Carpenter.Furnish(left + 4, lot.Floor - 1, ItemID.WoodenCrate);
		VillageThings.StoreSign.TryPlace(left, lot.Floor - 4, 0);
		int slot = 0;
		if (chest < 0)
			return;
		foreach (Item item in Supplies.For(style))
			Main.chest[chest].item[slot++] = item;
	});
}

/// <summary>Things beside each other on open ground.</summary>
public abstract class YardTemplate : Template
{
	/// <summary>What stands there, from left to right, and the spot that each of them makes or null.</summary>
	protected abstract (Thing What, string Spot)[] Things(Settlement town);

	/// <summary>Free columns between them.</summary>
	protected virtual int Between => 2;

	public override Piece Plan(Settlement town)
	{
		(Thing What, string Spot)[] things = Things(town);
		var level = new List<(int, int)>(); // Each thing stands on its own small piece of level ground.
		int width = Between;
		foreach ((Thing what, _) in things)
		{
			level.Add((width, what.Width));
			width += what.Width + Between;
		}
		return new Piece(this, width, "", lot =>
		{
			int x = lot.Left + Between;
			foreach ((Thing what, string spot) in things)
			{
				town.Missed += what.Place(x, lot.FloorAt(x) - 1) ? 0 : 1;
				if (spot != null)
					town.Add(spot, x + what.Width / 2, lot.FloorAt(x));
				x += what.Width + Between;
			}
		}) { Level = level };
	}
}

public class Square : YardTemplate
{
	public override string Purpose => "square";
	protected override int Between => 3;
	protected override (Thing, string)[] Things(Settlement town)
		=> new (Thing, string)[] { (ItemID.Bench, null), (town.Is("town") ? VillageThings.Fountain : town.Is("snow") || town.Is("cave") ? ItemID.Campfire : VillageThings.Well, "square"), (ItemID.Bench, null), (VillageThings.Signpost, null) };
}

public class NetYard : YardTemplate
{
	public override string Purpose => "nets";
	protected override (Thing, string)[] Things(Settlement town) => new (Thing, string)[] { (VillageThings.NetRack, "nets"), (ItemID.Barrel, null), (VillageThings.NetRack, "nets") };
}

public class Shipyard : YardTemplate
{
	public override string Purpose => "shipyard";
	protected override (Thing, string)[] Things(Settlement town) => new (Thing, string)[] { (VillageThings.BoatFrame, "shipyard"), (ItemID.WoodenCrate, null) };
}

public class FishMarket : YardTemplate
{
	public override string Purpose => "dock";
	protected override (Thing, string)[] Things(Settlement town) => new (Thing, string)[] { (ItemID.Barrel, null), (VillageThings.Stall, "dock"), (ItemID.WoodenCrate, null) };
}

public class HuntingGround : YardTemplate
{
	public override string Purpose => "hunt";
	protected override (Thing, string)[] Things(Settlement town) => new (Thing, string)[] { (ItemID.TargetDummy, "hunt"), (ItemID.TargetDummy, "hunt") };
}

public class BeeYard : YardTemplate
{
	public override string Purpose => "hives";
	protected override (Thing, string)[] Things(Settlement town) => new (Thing, string)[] { (VillageThings.Hive, "hives"), (VillageThings.Hive, "hives"), (VillageThings.Hive, "hives") };
}

public class WoodYard : YardTemplate
{
	public override string Purpose => "woods";
	protected override (Thing, string)[] Things(Settlement town) => new (Thing, string)[] { (VillageThings.LogPile, "woods"), (ItemID.Sawmill, null) };
}

public class Market : YardTemplate
{
	public override string Purpose => "market";
	protected override (Thing, string)[] Things(Settlement town) => new (Thing, string)[] { (VillageThings.Stall, null), (VillageThings.Stall, null), (VillageThings.Stall, null) };
}

public class Garden : YardTemplate
{
	public override string Purpose => "garden";
	protected override (Thing, string)[] Things(Settlement town) => new (Thing, string)[] { (VillageThings.Cabbages, null), (VillageThings.Cabbages, "garden"), (VillageThings.Cabbages, null), (VillageThings.Cabbages, "garden") };
}

public class StreetLamp : YardTemplate
{
	public override string Purpose => "lamp";
	protected override (Thing, string)[] Things(Settlement town) => new (Thing, string)[] { (ItemID.LampPost, null) };
}

/// <summary>The entrance of a mine, in a cave.</summary>
public class MineYard : YardTemplate
{
	public override string Purpose => "mine";
	public override float Suits(Settlement town) => town.Is("cave") ? 1 : 0;
	protected override (Thing, string)[] Things(Settlement town) => new (Thing, string)[] { (VillageThings.Cart, "mine"), (ItemID.WoodenCrate, null) };
}

/// <summary>Something of a fixed width that is built by one call.</summary>
public abstract class SingleTemplate : Template
{
	protected abstract int Width { get; }
	protected abstract void Build(Lot lot);

	/// <summary>The columns that need level ground.</summary>
	protected virtual (int Left, int Width)[] Level => new[] { (0, Width) };

	public override Piece Plan(Settlement town) => new(this, Width, "", Build) { Level = Level };
}

/// <summary>Where players read what the village needs.</summary>
public class Board : YardTemplate
{
	public override string Purpose => "board";
	protected override (Thing, string)[] Things(Settlement town) => new (Thing, string)[] { (VillageThings.NoticeBoard, null) };
}

/// <summary>Trees of the land, on ground that stays as it is.</summary>
public class Grove : Template
{
	private const int Each = 5;

	public override string Purpose => "trees";

	public override Piece Plan(Settlement town)
	{
		int count = town.Random.Next(1, 4);
		return new Piece(this, count * Each + 2, count.ToString(), lot =>
		{
			for (int i = 0; i < count; i++)
			{
				int x = lot.Left + 3 + i * Each, y = lot.FloorAt(x);
				WorldGen.RangeFrame(x - 3, y - 2, x + 3, y + 2);
				for (int tries = 0; tries < 20 && !Main.tile[x, y - 1].HasTile; tries++)
				{
					if (Main.tile[x, y].TileType is TileID.HardenedSand or TileID.Sand)
					{
						Main.tile[x, y].TileType = TileID.Sand;
						WorldGen.GrowPalmTree(x, y);
					}
					else
						WorldGen.GrowTree(x, y);
				}
			}
		}) { Level = Enumerable.Range(0, count).Select(i => (2 + i * Each, 3)).ToArray() };
	}
}

/// <summary>A sign with the name, a lamp, and where the guards stand.</summary>
public class VillageGate : SingleTemplate
{
	public override string Purpose => "gate";
	protected override int Width => 6;

	protected override void Build(Lot lot)
	{
		Buildings.Gate(lot.Left, lot.Floor, Language.GetTextValue(lot.Town.Name));
		lot.Town.Add("gate", lot.Left + 2, lot.Floor);
	}
}

public class WheatField : SingleTemplate
{
	private const int Plants = 6;

	public override string Purpose => "field";
	protected override int Width => Plants * VillageThings.Wheat.Width + 2;
	protected override (int, int)[] Level => Enumerable.Range(0, Plants / 2).Select(i => (1 + i * 2 * VillageThings.Wheat.Width, 2 * VillageThings.Wheat.Width)).ToArray(); // In small steps.

	protected override void Build(Lot lot)
	{
		for (int i = 0; i < Plants; i++)
			lot.Town.Missed += VillageThings.Sow(lot.Left + 1 + i * VillageThings.Wheat.Width, lot.FloorAt(lot.Left + 1 + i * VillageThings.Wheat.Width)) ? 0 : 1;
		lot.Town.Add("field", lot.Middle, lot.Floor);
	}
}

/// <summary>Sheep live here, between two fences.</summary>
public class SheepPasture : SingleTemplate
{
	public override string Purpose => "pasture";
	protected override int Width => 18;
	protected override (int, int)[] Level => new[] { (0, 2), (4, 3), (10, 3), (16, 2) };

	protected override void Build(Lot lot)
	{
		int fence = Lots.StyleOf(lot.Town).Snow ? ItemID.BorealWoodFence : ItemID.WoodenFence;
		foreach (int x in new[] { lot.Left, lot.Right - 1 })
			Carpenter.Wall(x, x + 1, lot.FloorAt(x) - 2, lot.FloorAt(x) - 1, fence);
		lot.Town.Add("sheep", lot.Left + 5, lot.FloorAt(lot.Left + 5));
		lot.Town.Add("sheep", lot.Left + 11, lot.FloorAt(lot.Left + 11));
		lot.Town.Add("pasture", lot.Right - 1, lot.FloorAt(lot.Right - 1));
	}
}

/// <summary>Free ground on which the village can build its next house.</summary>
public class FreeGround : SingleTemplate
{
	public override string Purpose => "plot";
	protected override int Width => 21;
	protected override void Build(Lot lot) => lot.Town.Missed += VillageThings.Trestle.TryPlace(lot.Left + 1, lot.Floor - 1, 0) ? 0 : 1;
}

public class Mill : SingleTemplate
{
	public override string Purpose => "mill";
	protected override int Width => 25;

	protected override void Build(Lot lot)
	{
		Landmarks.Windmill(lot.Middle, lot.Floor);
		lot.Town.Add("mill", lot.Middle, lot.Floor);
	}
}

/// <summary>A shaft with a bell over it, in the mountains.</summary>
public class MineGate : SingleTemplate
{
	private const int Deep = 22;

	public override string Purpose => "mine";
	public override float Suits(Settlement town) => town.Is("cave") ? 0 : 1;
	protected override int Width => 17;

	protected override void Build(Lot lot)
	{
		Landmarks.BellGate(lot.Middle, lot.Floor, Deep);
		for (int side = -1; side <= 1; side += 2) // Two short galleries at its end.
		{
			for (int i = 1; i <= 14; i++)
			{
				for (int y = lot.Floor + Deep - 4; y <= lot.Floor + Deep; y++)
				{
					Main.tile[lot.Middle + side * i, y].ClearEverything();
					Main.tile[lot.Middle + side * i, y].WallType = WallID.Stone;
				}
				Carpenter.Block(lot.Middle + side * i, lot.Floor + Deep + 1, TileID.Stone);
			}
		}
		lot.Town.Add("mine", lot.Middle - 4, lot.Floor);
	}
}

/// <summary>The tower by which a town at the sea is known.</summary>
public class SeaLight : SingleTemplate
{
	public override string Purpose => "landmark";
	public override float Suits(Settlement town) => town.Is("coast") ? 1 : 0;
	protected override int Width => 13;
	protected override void Build(Lot lot) => Landmarks.Lighthouse(lot.Middle, lot.Floor);
}

public class Clock : SingleTemplate
{
	public override string Purpose => "landmark";
	public override float Suits(Settlement town) => town.Is("coast") || town.Is("cave") ? 0 : 1;
	protected override int Width => 15;

	protected override void Build(Lot lot)
	{
		Landmarks.ClockTower(lot.Middle, lot.Floor);
		lot.Town.Add("treasure", lot.Middle + 1, lot.Floor);
	}
}
