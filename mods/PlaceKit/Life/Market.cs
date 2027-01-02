using System;
using System.Collections.Generic;
using System.Linq;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader.IO;

namespace PlaceKit.Life;

/// <summary>Something simple that merchants always have, such as stone. What is precious is not among them: it is grown, dug or traded. A new one is one more class.</summary>
public abstract class Good : PlaceContent
{
	public abstract int Item { get; }

	/// <summary>For one piece, in copper.</summary>
	public abstract int Price { get; }

	/// <summary>Pieces in a day before it gets more expensive.</summary>
	public virtual int Cheap => 100;
}

public class Stone : Good
{
	public override int Item => ItemID.StoneBlock;
	public override int Price => 10;
}

public class Earth : Good
{
	public override int Item => ItemID.DirtBlock;
	public override int Price => 5;
}

public class Sand : Good
{
	public override int Item => ItemID.SandBlock;
	public override int Price => 8;
}

public class Clay : Good
{
	public override int Item => ItemID.ClayBlock;
	public override int Price => 15;
}

/// <summary>
/// Buys simple goods from merchants who pass by, for the money of the place or of one person, and sells what is left over when the place gets poor.
/// Buying much makes it expensive for some days, and selling brings less than buying costs. Only where the world is calculated.
/// </summary>
public class Market : PlaceData
{
	public override bool NeedsGround => true;

	private const int Day = 1440, Much = 60, Keeps = 40, AtOnce = 30, Kinds = 3; // Seconds; pieces; kinds of goods sold in a day.
	private const int SharedMoney = 10_000; // Copper that a place without a treasury likes to have.

	private readonly Dictionary<int, int> bought = new(); // By item. Half of it is forgotten each day.
	private int loose; // Copper that found no room in the chests.
	private int time = Main.rand?.Next(Day) ?? 0;

	public override int Version => 2; // 2: loose money.

	public static Good Find(int item) => All<Good>().Cast<Good>().FirstOrDefault(good => good.Item == item);

	private Economy Treasury => Place.Get<Economy>();

	/// <summary>In copper: the treasury, or the coins in the storehouse where everything is shared.</summary>
	public int Money => Treasury.IsActive ? Treasury.Treasury : (int)Math.Min(int.MaxValue, loose + Place.Get<Storehouse>().Chests.Sum(chest => Coins.In(chest.item, chest.item.Length)));

	/// <summary>What so many pieces cost now, in copper.</summary>
	public int PriceOf(Good good, int count)
	{
		double price = 0;
		int before = bought.GetValueOrDefault(good.Item);
		for (int i = 0; i < count; i++)
			price += good.Price * (1 + Math.Max(0, before + i - good.Cheap) / (double)good.Cheap);
		return (int)Math.Min(int.MaxValue, Math.Ceiling(price));
	}

	/// <summary>Pays for it. The caller gets the pieces.</summary>
	/// <param name="who">Pays with their own money when the place cannot.</param>
	/// <returns>False when nobody sells it, or there is not enough money.</returns>
	public bool Buy(int item, int count, Persona who = null)
	{
		if (count <= 0 || Find(item) is not Good good)
			return false;
		int price = PriceOf(good, count);
		if (!Pay(price) && (who == null || !Treasury.PayAlone(who, price)))
			return false;
		bought[item] = bought.GetValueOrDefault(item) + count;
		return true;
	}

	/// <summary>From the place to somebody outside.</summary>
	public bool Pay(int copper)
	{
		if (Treasury.IsActive)
			return Treasury.Spend(copper);
		if (Money < copper)
			return false;
		int left = copper - Math.Min(loose, copper);
		foreach (Chest chest in Place.Get<Storehouse>().Chests)
			left -= Coins.Take(chest.item, chest.item.Length, left);
		if (left > 0) // No room for the change somewhere. What was taken comes back.
		{
			loose += copper - left - Math.Min(loose, copper);
			return false;
		}
		loose -= Math.Min(loose, copper);
		return true;
	}

	/// <summary>From somebody outside to the place.</summary>
	public void Earn(int copper)
	{
		if (Treasury.IsActive)
		{
			Treasury.Earn(copper);
			return;
		}
		(copper, loose) = (copper + loose, 0);
		foreach (Item coins in Coins.Of(copper).ToList())
		{
			int each = coins.value / 5, left = Place.Get<Storehouse>().Put(coins.type, coins.stack);
			loose += left * each;
		}
	}

	public override void UpdateSecond()
	{
		if (++time < Day || Place.Get<Population>().All.Count == 0) // Merchants come once a day.
			return;
		time = 0;
		if (loose > 0)
			Earn(0);
		foreach (int item in bought.Keys.ToList())
		{
			if ((bought[item] /= 2) == 0)
				bought.Remove(item);
		}
		if (Place.State.IsNormal && (Treasury.IsActive ? Treasury.IsPoor : Money < SharedMoney))
			SellSome();
	}

	/// <summary>Sells some of what there is most of.</summary>
	/// <returns>What it brought, in copper.</returns>
	public int SellSome()
	{
		var store = Place.Get<Storehouse>();
		int sum = 0;
		foreach ((int item, int count) in store.Stock().Where(pair => pair.Value >= Much && WorthOf(pair.Key) > 0).OrderByDescending(pair => pair.Value * WorthOf(pair.Key)).Take(Kinds).ToList())
			sum += store.Take(item, Math.Min(AtOnce, count - Keeps)) * WorthOf(item);
		if (sum > 0)
			Earn(sum);
		return sum;
	}

	/// <summary>What merchants pay for one piece, as in the shops of the game. Nothing for what they have themselves.</summary>
	public static int WorthOf(int item) => Find(item) != null || Coins.IsCoin(item) ? 0 : ContentSamples.ItemsByType[item].value / 5;

	public override void Save(TagCompound tag)
	{
		if (loose > 0)
			tag["loose"] = loose;
		if (bought.Count > 0)
			(tag["items"], tag["bought"]) = (bought.Keys.Select(type => ItemIO.Save(new Item(type))).ToList(), bought.Values.ToList());
	}

	public override void Send(TagCompound tag) { }

	public override void Load(TagCompound tag)
	{
		loose = tag.GetInt("loose");
		bought.Clear();
		foreach ((TagCompound item, int count) in tag.GetList<TagCompound>("items").Zip(tag.GetList<int>("bought")))
			bought[ItemIO.Load(item).type] = count;
	}
}

/// <summary>Counts and moves real coins.</summary>
public static class Coins
{
	private static readonly int[] worth = { 1, 100, 10_000, 1_000_000 };

	public static bool IsCoin(int item) => item is >= ItemID.CopperCoin and <= ItemID.PlatinumCoin;

	public static IEnumerable<Item> Of(int copper)
	{
		int[] coins = Utils.CoinsSplit(copper);
		for (int i = 0; i < coins.Length; i++)
		{
			if (coins[i] > 0)
				yield return new Item(ItemID.CopperCoin + i, coins[i]);
		}
	}

	/// <summary>In the first slots, in copper.</summary>
	public static long In(Item[] slots, int count)
	{
		long sum = 0;
		for (int i = 0; i < count; i++)
		{
			if (slots[i] is { IsAir: false } item && IsCoin(item.type))
				sum += (long)worth[item.type - ItemID.CopperCoin] * item.stack;
		}
		return sum;
	}

	/// <summary>Takes money out of the first slots, and puts the change back.</summary>
	/// <param name="all">Nothing is taken when there is less.</param>
	/// <returns>What was taken, in copper.</returns>
	public static int Take(Item[] slots, int count, int copper, bool all = false)
	{
		long there = In(slots, count);
		if (copper <= 0 || there == 0 || all && there < copper)
			return 0;
		int taken = (int)Math.Min(there, copper);
		List<int> free = Enumerable.Range(0, count).Where(i => slots[i] == null || slots[i].IsAir || IsCoin(slots[i].type)).ToList();
		int[] change = Utils.CoinsSplit(there - taken);
		if (change.Count(coins => coins > 0) > free.Count)
			return 0; // No room for the change.
		foreach (int i in free)
			slots[i] = new Item();
		int next = 0;
		for (int i = change.Length - 1; i >= 0; i--)
		{
			if (change[i] > 0)
				slots[free[next++]] = new Item(ItemID.CopperCoin + i, change[i]);
		}
		return taken;
	}
}
