using System.Collections.Generic;
using PlaceKit.Orders;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;

namespace WorldTravel.Villages;

/// <summary>What is in the storehouse of a village at the beginning: enough to repair the houses, to eat for some days, and to sow the first herbs.</summary>
public class Supplies : GlobalPlace
{
	private static readonly int[] seeds = { ItemID.DaybloomSeeds, ItemID.MoonglowSeeds, ItemID.BlinkrootSeeds, ItemID.DeathweedSeeds, ItemID.WaterleafSeeds, ItemID.FireblossomSeeds, ItemID.ShiverthornSeeds };

	public static IEnumerable<Item> For(Style style)
	{
		foreach (int block in new[] { style.Frame, style.Roof, style.Beam })
		{
			if (Crafts.ItemOfTile(block, 0) is int item and > 0)
				yield return new Item(item, 100);
		}
		(int Item, int Count)[] more =
		{
			(style.Wall, 100), (style.Platform, 30), (style.Window, 20), (ItemID.Wood, 150), (ItemID.StoneBlock, 60), (ItemID.Rope, 60), (ItemID.Torch, 40), (ItemID.Silk, 10), (ItemID.IronBar, 8),
			(ItemID.Acorn, 10), (style == Style.Fishing ? ItemID.CookedFish : style == Style.Mountain ? ItemID.RoastedBird : ItemID.ApplePie, 30),
		};
		foreach ((int item, int count) in more)
			yield return new Item(item, count);
		if (style.StoreWall != style.Wall)
			yield return new Item(style.StoreWall, 50);
		if (style != Style.Forest)
			yield break;
		foreach (int seed in seeds)
			yield return new Item(seed, 3);
	}

	/// <summary>A village from before there were storehouses gets the same.</summary>
	public override void OnFirstStorehouse(Place place, Storehouse store)
	{
		if (Style.Of(place) is not Style style)
			return;
		foreach (Item item in For(style))
			store.Put(item);
	}
}

/// <summary>One more house for a village that grows, in its own style. One room, so that there is place for it everywhere.</summary>
public class Cottage : Design
{
	private const int Width = 13, Room = 6, Roof = 6; // The roof hangs over by one column at each side.

	public override bool Fits(Place place) => Style.Of(place) != null;

	public override Blueprint Draw(Place place) => Draw(Style.Of(place));

	public static Blueprint Draw(Style style)
	{
		const int height = Room + Roof, left = 1, right = Width - 2;
		var plan = new Blueprint(Width, height);
		for (int x = 0; x < Width; x++)
		{
			int slope = System.Math.Min(x, Width - 1 - x), top = Roof - 1 - System.Math.Min(slope, Roof - 1);
			for (int y = 0; y < height; y++)
			{
				bool isWall = x is left or right && y >= Roof, isInside = x > left && x < right && y > top;
				ref Part part = ref plan[x, y];
				part.Tile = y == top || y == top + 1 && y < Roof ? style.Roof : isWall ? style.Frame : Part.Empty;
				if (isInside && y > 0)
					part.Wall = ContentSamples.ItemsByType[x is 5 or 6 && y is Roof + 1 or Roof + 2 ? style.Window : style.Wall].createWall;
			}
		}
		plan.Put(style.Door, left, height - 1);
		plan.Put(style.Door, right, height - 1);
		plan.Put(style.Bed, 6, height - 1);
		plan.Put(style.Table, 3, height - 1);
		plan.Spots.Add(new Spot("bed", new Microsoft.Xna.Framework.Point(7, height)));
		return plan;
	}
}
