using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Life;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace WorkProbe;

public class Cutter : Job
{
	public override bool Gardens => true;
	public override bool Fells => true;
	public override string Spot => "yard";
	public override int[] Gear => new int[] { ItemID.IronAxe };
}

public class Digger : Job
{
	public override string Spot => "pit";
	public override int Pickaxe => ItemID.IronPickaxe;
	public override int[] Ores => new int[] { ItemID.IronOre, ItemID.CopperOre };
}

public class Chief : Job
{
	public override bool Governs => true;
}

/// <summary>Everybody who has it for certain.</summary>
public class Greed : Trait
{
	public static bool IsOn;
	public override float Robs(Persona who, int value) => IsOn ? 1 : 0;
	public override int ChangeTax(int rate, int value) => IsOn ? 99 : rate;
}

/// <summary>What each kind of work takes from the world, and how it comes back (docs/requirements/ECOLOGY.md).</summary>
public partial class Checks
{
	private static void Grow(int x)
	{
		for (int y = Floor - 12; y < Floor; y++)
			Main.tile[x, y].ResetToType(TileID.Trees);
	}

	private void CheckWoodcutter()
	{
		Place place = Build("cutter");
		for (int x = Left; x < Left + Width; x++)
			Main.tile[x, Floor].ResetToType(TileID.Grass);
		for (int x = Left + 20; x < Left + 50; x += 10)
			Grow(x);
		var tool = new Item(ItemID.IronAxe);
		(Hands player, Hands cutter) = (new(), new());
		(Bag quick, Bag slow) = (new(), new());
		(int few, int many, int first) = (0, 0, 0);
		while (few++ < 200 && player.Fell(new Point(Left + 20, Floor - 1), tool, quick) == Blow.Hit) { }
		while (many++ < 200 && cutter.Fell(new Point(Left + 30, Floor - 1), tool, slow, null, 3) == Blow.Hit)
			first = many == 1 ? slow.Count(ItemID.Wood) : first;
		int Wood(Bag bag) => bag.Count(item => Crafts.AreAlike(item.type, ItemID.Wood));
		Note($"a player: {few} blows, {Wood(quick)} wood; a woodcutter: {many} blows, {Wood(slow)} wood, {slow.Count(ItemID.Acorn)} acorns");
		Say("EC1", "a woodcutter is not about three times slower", many >= few * 2.5f && many <= few * 4);
		Say("EC1", "the first blow gives no wood", first > 0);
		Say("EC1", "a tree does not give more than to a player", Wood(slow) > Wood(quick) && Wood(quick) > 0);
		Say("EC2", "no acorns out of a felled tree", slow.Count(ItemID.Acorn) >= 2);

		Grow(Left + 20);
		Grow(Left + 30);
		Persona one = Add<Cutter>(place);
		var (garden, store) = (place.Get<Garden>(), place.Get<Storehouse>());
		garden.Look();
		store.Nearest(place.Center);
		store.Take(ItemID.Wood, 9999);
		bool IsReplanted() => new[] { 20, 30, 40 }.Any(x => Main.tile[Left + x, Floor - 1] is { HasTile: true } tile && tile.TileType == TileID.Saplings);
		int time = Live(200, () => IsReplanted() && store.Count(ItemID.Wood) > 20);
		Note($"felled, planted and brought home in {time} s, {garden.Trees.Count} places for trees");
		Say("EC2", "nothing is planted where a tree was: " + About(place), IsReplanted());
		Say("EC1", $"the wood does not come home, {store.Count(ItemID.Wood)}: " + About(place), store.Count(ItemID.Wood) > 20);
		Live(100, () => garden.Trees.Count > 3);
		Say("EC2", "no more trees although there are few", garden.Trees.Count > 3);
		Say("EC2", "trees too close to each other", garden.Trees.All(tree => garden.Trees.All(other => tree == other || Math.Abs(tree.X - other.X) >= 4)));
	}

	private void CheckMarket()
	{
		Place place = Build("market");
		Persona chief = Add<Chief>(place);
		for (int i = 0; i < 5; i++)
			Add<Cook>(place);
		Live(2);
		var (market, money, store) = (place.Get<Market>(), place.Get<Economy>(), place.Get<Storehouse>());
		store.Nearest(place.Center);
		(int before, int issued) = (money.Treasury, money.Issued);
		int price = market.PriceOf(Market.Find(ItemID.StoneBlock), 50);
		Say("EC8", "nobody sells stone, earth or sand", new int[] { ItemID.StoneBlock, ItemID.DirtBlock, ItemID.SandBlock }.All(item => Market.Find(item) != null));
		Say("EC9", $"stone is not paid by the treasury: {before - money.Treasury} instead of {price}", market.Buy(ItemID.StoneBlock, 50) && before - money.Treasury == price && price > 0 && issued - money.Issued == price && money.Total == money.Issued);
		int high = 0;
		for (int i = 0; i < 6; i++)
			high = market.Buy(ItemID.StoneBlock, 50) ? market.PriceOf(Market.Find(ItemID.StoneBlock), 50) : high;
		Say("EC11", $"buying much is not more expensive: {price} and {high}", high > price * 2);
		for (int i = 0; i < 1440 * 6; i++)
			market.UpdateSecond();
		Say("EC11", "it does not get cheap again", market.PriceOf(Market.Find(ItemID.StoneBlock), 50) == price);
		Say("EC10", "ore and herbs can be bought", !market.Buy(ItemID.IronOre, 1) && !market.Buy(ItemID.Daybloom, 1) && !market.Buy(ItemID.Wood, 1));
		Say("EC11", "stone can be sold again", Market.WorthOf(ItemID.StoneBlock) == 0);
		while (market.Pay(1000)) { }
		while (market.Pay(1)) { }
		Say("EC9", "stone without money", !market.Buy(ItemID.StoneBlock, 10));
		typeof(Persona).GetProperty("Coins").SetValue(chief, 5000);
		money.UpdateSecond();
		Say("EC9", "money out of nothing after everything was spent", money.Treasury == 0);
		Say("EC9", "nobody pays with their own money", market.Buy(ItemID.StoneBlock, 10, chief) && chief.Coins == 5000 - 100);
		store.Put(ItemID.Silk, 200);
		int poor = money.Treasury, silk = store.Count(ItemID.Silk);
		int brought = market.SellSome();
		Say("EC11", "a poor place cannot sell what it has", brought > 0 && money.Treasury == poor + brought && store.Count(ItemID.Silk) == silk - 30);

		Greed.IsOn = true;
		typeof(Economy).GetField("sinceDay", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(money, 9999);
		typeof(Economy).GetMethod("BeginDay", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(money, null);
		Greed.IsOn = false;
		Say("EC21", $"the character of the chief does not change the taxes: {money.Rate}", money.Rate == Economy.HighestRate);

		// Without a treasury: the coins in the chest.
		Remove(place);
		Place small = Build("small");
		Add<Cook>(small);
		Live(1);
		var chest = small.Get<Storehouse>().Nearest(small.Center);
		small.Get<Storehouse>().Put(ItemID.GoldCoin, 1);
		Say("EC9", $"a small place does not pay with its coins: {small.Get<Market>().Money}", small.Get<Market>().Buy(ItemID.StoneBlock, 20) && small.Get<Market>().Money == 10_000 - 200 && Coins.In(chest.item, chest.item.Length) == 9800);
	}

	private void CheckRobbery()
	{
		Place place = Build("robbers");
		Persona thief = Add<Cook>(place), other = Add<Cook>(place);
		Player player = Main.player[0];
		Live(3);
		foreach (Item item in player.inventory)
			item.TurnToAir();
		player.inventory[50] = new Item(ItemID.GoldCoin, 40);
		player.inventory[10] = new Item(ItemID.GoldBar, 5);
		var mischief = place.Get<Mischief>();
		Say("EC19", "somebody without that trait robs", Mischief.Urge(thief) == 0);
		Greed.IsOn = true;
		for (int i = 0; i < 70 && !place.Get<Board>().All.OfType<Robbery>().Any(); i++)
			mischief.UpdateSecond();
		Greed.IsOn = false;
		Robbery order = place.Get<Board>().All.OfType<Robbery>().FirstOrDefault();
		Say("EC19", "nobody robs a rich player", order != null);
		if (order == null)
			return;
		Persona who = place.Get<Population>().ById(order.For);
		int warned = Live(60, () => order.Hurries), all = Mischief.PurseOf(player);
		Say("EC20", $"no warning before: {warned} s", warned >= 5 && all == 400_000);
		int time = Live(60, () => Main.netMode == NetmodeID.Server ? order.Age > 40 || !order.IsRunning : mischief.StolenBy(who.Id) > 0);
		if (Main.netMode == NetmodeID.Server) // The test client does not answer, so this is what its answer would do.
		{
			int asked = Coins.Take(player.inventory, 54, Mischief.Wanted(player));
			typeof(Mischief).GetMethod("Took", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(mischief, new object[] { who, player, asked });
		}
		int stolen = mischief.StolenBy(who.Id);
		Note($"warned after {warned} s, robbed after {time} s: {stolen} copper");
		Say("EC20", "more than a part of the money, or something else", stolen == 100_000 && Mischief.PurseOf(player) == all - stolen && player.inventory[10].stack == 5);
		Say("EC20", "only the thief may be struck, and only by this player", mischief.IsThief(who.Id, player) && !mischief.IsThief(who == thief ? other.Id : thief.Id, player));
		var copy = (Mischief)Activator.CreateInstance(typeof(Mischief));
		var tag = new TagCompound();
		mischief.Save(tag);
		copy.Load(tag);
		Say("EC20", "the theft is not saved", copy.StolenBy(who.Id) == stolen);
		foreach (Item item in Main.item)
			item.TurnToAir();
		if (Body(who, place) is Resident body)
			body.NPC.StrikeInstantKill();
		int back = Main.item.Where(item => item.active && Coins.IsCoin(item.type)).Sum(item => (int)Coins.In(new[] { item }, 1));
		Say("EC20", $"knocking the thief out does not bring it all back: {back} of {stolen}", back == stolen && mischief.StolenBy(who.Id) == 0);
	}

	private void CheckLodes()
	{
		Place place = Build("pit", Left, Width, new Spot("pit", new Point(Left + 30, Floor)));
		// A hill of earth beside the pit.
		for (int x = Left + 5; x < Left + 22; x++)
		{
			for (int y = Floor - 14; y < Floor; y++)
				Main.tile[x, y].ResetToType(TileID.Dirt);
		}
		Persona digger = Add<Digger>(place);
		Live(2);
		var (lodes, store) = (place.Get<Lodes>(), place.Get<Storehouse>());
		store.Nearest(place.Center);
		store.Take(ItemID.StoneBlock, 9999);
		store.Put(ItemID.GoldCoin, 2);
		int Copper() => place.Get<Market>().Money;
		int money = Copper();
		Live(130, () => lodes.All.Count > 0);
		Say("EC4", "no place for ore was found", lodes.All.Count > 0);
		if (lodes.All.Count == 0)
			return;
		Lode lode = lodes.All[0];
		int time = Live(700, () => lode.Grown > 0);
		int filled = Enumerable.Range(0, Lode.Cells).Count(lode.IsFilled);
		Note($"filled with stone and seeded after {time} s; the stone cost {money - Copper()} copper");
		Say("EC4", $"no ore in the rock, {filled} filled: " + About(place), lode.Grown > 0 && filled == Lode.Cells);
		Say("EC9", "the stone was free", Copper() < money);

		// Growing by itself.
		int most = 0;
		var sizes = new List<int>();
		for (int i = 0; i < 3000; i++)
		{
			lodes.UpdateSecond();
			most = Math.Max(most, lode.Grown);
			if (i % 300 == 0)
				sizes.Add(lode.Grown);
		}
		Note("pieces of ore every 5 minutes: " + string.Join(" ", sizes));
		Say("EC5", $"it does not stop at its largest size: {most}", most == Lode.Most);
		bool IsLoose(int x, int y) => Main.tile[x, y] is { HasTile: true } tile && TileID.Sets.Ore[tile.TileType] && !Lodes.Has(place, x, y);
		Say("EC4", "ore grows in natural ground", !Enumerable.Range(Left, Width).Any(x => Enumerable.Range(Floor - 45, 65).Any(y => IsLoose(x, y))));

		int ore = store.Count(ItemID.IronOre) + store.Count(ItemID.CopperOre);
		int least = Lode.Most;
		time = Live(500, () => (least = Math.Min(least, lode.Grown)) <= 3 && store.Count(ItemID.IronOre) + store.Count(ItemID.CopperOre) >= ore + 8);
		Note($"dug and brought home in {time} s: {store.Count(ItemID.IronOre) + store.Count(ItemID.CopperOre) - ore}");
		Say("EC3", "they do not dig what has grown: " + About(place), store.Count(ItemID.IronOre) + store.Count(ItemID.CopperOre) >= ore + 8);
		Say("EC3", $"faster than a player: {time} s", time > 30);
		Say("EC5", $"nothing stays as seed: {least}", least >= 3);

		// Too much ore around.
		Lode second = lodes.All[0];
		for (int x = Left + 72; x < Left + 90; x++)
		{
			for (int y = Floor; y < Floor + 6; y++)
				Main.tile[x, y].ResetToType(TileID.Iron);
		}
		var tag = new TagCompound();
		lodes.Save(tag);
		var copy = (Lodes)Activator.CreateInstance(typeof(Lodes));
		copy.Load(tag);
		Say("EC4", "the lodes are not saved", copy.All.Count == lodes.All.Count && copy.All[0].Area == second.Area && copy.All[0].Grown == second.Grown);
		bool crowded = (bool)typeof(Lodes).GetMethod("IsCrowded", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).Invoke(null, new object[] { new Point(Left + 80, Floor + 3) });
		Say("EC5", "it grows although there is much ore around", crowded);
	}
}
