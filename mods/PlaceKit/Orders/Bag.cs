using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader.IO;

namespace PlaceKit.Orders;

/// <summary>Real items that somebody carries. Costs nothing while nobody looks into it.</summary>
public sealed class Bag
{
	public const int Slots = 20;

	private readonly List<Item> items = new();

	public IReadOnlyList<Item> Items => items;
	public int Free => Slots - items.Count;

	public int Count(int type) => items.Where(item => item.type == type).Sum(item => item.stack);
	public int Count(Predicate<Item> fits) => items.Where(item => fits(item)).Sum(item => item.stack);

	/// <returns>How many did not fit.</returns>
	public int Add(int type, int count = 1) => type <= ItemID.None ? 0 : Add(new Item(type, count));

	/// <summary>Takes as much of this item as there is room for. What is left stays in it.</summary>
	/// <returns>How many are left.</returns>
	public int Add(Item item)
	{
		foreach (Item mine in items)
		{
			if (mine.type != item.type || mine.stack >= mine.maxStack || !Terraria.ModLoader.ItemLoader.CanStack(mine, item))
				continue;
			int more = Math.Min(item.stack, mine.maxStack - mine.stack);
			mine.stack += more;
			item.stack -= more;
			if (item.stack == 0)
				break;
		}
		while (item.stack > 0 && Free > 0)
		{
			Item mine = item.Clone();
			mine.stack = Math.Min(item.stack, item.maxStack);
			items.Add(mine);
			item.stack -= mine.stack;
		}
		int left = item.stack;
		if (left == 0)
			item.TurnToAir();
		return left;
	}

	/// <returns>How many it really had.</returns>
	public int Take(int type, int count)
	{
		int taken = 0;
		for (int i = items.Count - 1; i >= 0 && taken < count; i--)
		{
			if (items[i].type != type)
				continue;
			int less = Math.Min(count - taken, items[i].stack);
			taken += less;
			if ((items[i].stack -= less) == 0)
				items.RemoveAt(i);
		}
		return taken;
	}

	/// <summary>Takes a whole pile out.</summary>
	public Item TakeAt(int index)
	{
		Item item = items[index];
		items.RemoveAt(index);
		return item;
	}

	/// <summary>The one with the highest value, or null. Such as <c>Best(item => item.pick)</c>.</summary>
	public Item Best(Func<Item, int> value)
	{
		Item best = null;
		foreach (Item item in items)
		{
			if (value(item) > (best == null ? 0 : value(best)))
				best = item;
		}
		return best;
	}

	/// <summary>Used for work and for fighting. It is never put into a storehouse.</summary>
	public static bool IsGear(Item item) => item.maxStack == 1 && (item.pick > 0 || item.axe > 0 || item.hammer > 0 || item.damage > 0);

	public List<TagCompound> Save() => items.Select(ItemIO.Save).ToList();

	/// <summary>Items of missing mods are kept by the game as unknown ones.</summary>
	public void Load(IEnumerable<TagCompound> saved)
	{
		items.Clear();
		items.AddRange(saved.Select(ItemIO.Load).Where(item => !item.IsAir).Take(Slots));
	}
}
