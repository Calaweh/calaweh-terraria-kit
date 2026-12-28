using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.ModLoader.IO;

namespace PlaceKit.People;

/// <summary>What somebody wears, in the same slots as a player: head, body, legs and five accessories. Real items, not in the bag.</summary>
public sealed class Outfit
{
	public const int Head = 0, Body = 1, Legs = 2, Accessories = 3, Slots = 8;

	private readonly Item[] items = new Item[Slots];

	/// <summary>Null for nothing.</summary>
	public Item this[int slot] => items[slot];

	/// <summary>The sum of the numbers on the items. What a set or an accessory does besides is written for players only.</summary>
	public int Defense => items.Sum(item => item?.defense ?? 0);

	public static bool CanWear(Item item) => !item.IsAir && !item.vanity && (item.headSlot > 0 || item.bodySlot > 0 || item.legSlot > 0 || item.accessory);

	/// <summary>Puts it on when it is better than what they wear there.</summary>
	/// <param name="before">What they wore, or null.</param>
	/// <returns>False when they keep what they have.</returns>
	public bool TryWear(Item item, out Item before)
	{
		before = null;
		if (!CanWear(item) || item.accessory && items.Any(mine => mine?.type == item.type))
			return false;
		int slot = item.headSlot > 0 ? Head : item.bodySlot > 0 ? Body : item.legSlot > 0 ? Legs : Array.FindIndex(items, Accessories, mine => mine == null);
		if (slot < 0)
			slot = Enumerable.Range(Accessories, Slots - Accessories).MinBy(i => Worth(items[i]));
		if (items[slot] != null && Worth(items[slot]) >= Worth(item))
			return false;
		(before, items[slot]) = (items[slot], item.Clone());
		items[slot].stack = 1;
		return true;
	}

	public Item TakeOff(int slot)
	{
		Item item = items[slot];
		items[slot] = null;
		return item;
	}

	private static long Worth(Item item) => item.defense * 1_000_000_000L + item.value;

	internal List<TagCompound> Save() => Enumerable.Range(0, Slots).Where(slot => items[slot] != null).Select(slot => new TagCompound { ["slot"] = slot, ["item"] = ItemIO.Save(items[slot]) }).ToList();

	internal void Load(IEnumerable<TagCompound> saved)
	{
		Array.Clear(items);
		foreach (TagCompound tag in saved)
		{
			if (tag.GetInt("slot") is int slot and >= 0 and < Slots)
				items[slot] = ItemIO.Load(tag.GetCompound("item"));
		}
	}
}
