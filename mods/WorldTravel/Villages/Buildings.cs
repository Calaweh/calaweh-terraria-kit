using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace WorldTravel.Villages;

/// <summary>Whole buildings with everything in them, for all villages. They return how many things had no place.</summary>
public static class Buildings
{
	/// <summary>Beds, tables and what somebody needs for their work.</summary>
	/// <param name="add">Hears of each spot: its kind and its tile.</param>
	public static int Furnish(Style style, List<Room> rooms, Action<string, Point> add, params (Thing What, string Spot)[] special)
	{
		int missed = 0;
		(Thing, Action<Point>) bed = (style.Bed, place => add("bed", place));
		for (int i = 0; i < rooms.Count; i++)
		{
			var things = new List<(Thing, Action<Point>)>();
			if (i == 0)
				things.AddRange(special.Select(thing => (thing.What, thing.Spot == null ? (Action<Point>)null : place => add(thing.Spot, place))));
			if (i == rooms.Count - 1)
				things.Add(bed);
			if (i > 0)
				things.Add(bed);
			(Thing, Action<Point>)[] more = { (style.Table, null), (style.Chair, null), (style.Dresser, null), (style.Bookcase, null) };
			int needed = things.Count;
			things.AddRange(more.OrderBy(_ => WorldGen.genRand.Next()));
			missed += Math.Max(0, needed - Carpenter.Fit(rooms[i], things));
		}
		return missed;
	}

	/// <summary>The chest of a village in a barn that is open at both sides, so that everybody can walk through, and the notice board beside it.</summary>
	public static int Barn(Style style, int left, int row)
	{
		int missed = 0;
		void Try(bool stands) => missed += stands ? 0 : 1;
		int right = left + 9, ceiling = row - 6;
		Carpenter.Wall(left + 1, right - 1, ceiling, row - 1, style.StoreWall);
		Carpenter.Fill(left, right, ceiling, ceiling, style.Frame);
		Carpenter.Roof(style with { Wall = style.StoreWall }, RoofShape.Gable, left, right - left + 1, ceiling);
		foreach (int post in new[] { left, right })
			Carpenter.Post(post, ceiling + 1, style.Beam);
		Try(VillageThings.StoreSign.TryPlace(left + 4, ceiling - 1, 0)); // In the gable, to be seen from far away.
		Try(VillageThings.ToolBoard.TryPlace(left + 6, row - 3, 0));
		Try(Carpenter.Furnish(left + 2, ceiling + 1, style.Lantern, hangs: true));
		foreach ((int x, int up) in new[] { (4, 1), (6, 1), (4, 3) }) // Goods on top of each other.
			Try(Carpenter.Furnish(left + x, row - up, ItemID.WoodenCrate));
		Try(VillageThings.NoticeBoard.TryPlace(left + 11, row - 1, 0));
		int chest = WorldGen.PlaceChest(left + 2, row - 1);
		Try(chest >= 0);
		int slot = 0;
		if (chest < 0)
			return missed;
		foreach (Item item in Supplies.For(style))
			Main.chest[chest].item[slot++] = item;
		return missed;
	}

	/// <summary>A sign with the name, and a lamp. Five columns.</summary>
	public static void Gate(int left, int row, string title)
	{
		Carpenter.Furnish(left + 4, row - 1, ItemID.LampPost);
		if (!Carpenter.Furnish(left, row - 1, ItemID.Sign))
			return;
		int sign = Sign.ReadSign(left, row - 1, true);
		if (sign >= 0)
			Sign.TextSign(sign, title);
	}
}
