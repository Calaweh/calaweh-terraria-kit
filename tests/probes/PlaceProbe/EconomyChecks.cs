using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using PlaceKit.Life;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader.IO;

namespace PlaceProbe;

public class Chief : Job
{
	public override string Spot => "hall";
	public override bool Governs => true;
}

public class Purser : Job
{
	public override string Spot => "square";
	public override bool Collects => true;
}

/// <summary>Wages, meals and taxes in the small village.</summary>
public partial class Recorder
{
	private static void Set(object who, string what, object value) => who.GetType().GetProperty(what, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(who, value);

	private void CheckEconomy()
	{
		if (Atlas.Find("test/hamlet") is Place old) // Of the checks before.
			Atlas.Remove(old);
		Place place = Build();
		place.Spots.Add(new Spot("hall", new Point(Left + 58, Floor)));
		(Population people, Storehouse store, Economy money, Board board) = (place.Get<Population>(), place.Get<Storehouse>(), place.Get<Economy>(), place.Get<Board>());
		Player player = Main.player[One];
		(bool day, double time, int mode) = (Main.dayTime, Main.time, Main.netMode);
		player.Center = Main.player[Two].Center = new Vector2(100, 100) * 16;
		Main.netMode = NetmodeID.Server;
		var workers = Enumerable.Range(0, 6).Select(_ => people.Add(Get<Baker>(), temper: Get<Friendly>())).ToList();
		store.Nearest(place.Center);
		store.Put(ItemID.ApplePie, 2000);

		float hour = 7;
		int wrong = 0, poor = 0;
		void Pass(int seconds)
		{
			for (int i = 0; i < seconds; i++)
			{
				hour = (hour + 1 / 60f) % 24;
				SetHour(hour);
				Atlas.UpdateSecond(place);
				wrong += money.Total != money.Issued ? 1 : 0;
				poor += people.All.Any(who => who.Food < 15) ? 1 : 0;
			}
		}

		// Without somebody who governs, it is a village as before.
		int pies = store.Count(ItemID.ApplePie);
		Pass(1440);
		Say("O23", "money in a place without a governor", money.Issued == 0 && !money.IsActive && people.All.All(who => who.Coins == 0) && store.Count(ItemID.ApplePie) < pies);

		Persona chief = people.Add(Get<Chief>()), purser = people.Add(Get<Purser>());
		Pass(1);
		Say("O25", "the treasury is empty at the beginning", money.IsActive && money.Treasury == money.Issued && money.Issued > 0);
		Pass(1439);
		Say("O24", "somebody got no wages in a day", people.All.All(who => who.Coins > 0));
		Say("O23", "nobody paid for a meal in a day", money.Today.Meals + money.Yesterday.Meals > 0);
		Pass(1440);
		Say("O20", "no taxes on the second day, or they are still on the way", money.Today.Taxes > 0 && money.Carried == 0 && people.All.All(who => who.Owes == 0) && !board.All.Any(order => order is CollectTaxes));
		int lowest = int.MaxValue;
		for (int i = 0; i < 30; i++)
		{
			Pass(1440);
			lowest = Math.Min(lowest, money.Treasury);
		}
		Say("O24", $"after 30 more days the treasury is empty (least {lowest / 100}, wages {money.DailyWages / 100} silver a day)", lowest > money.DailyWages / 2);
		Say("O25", "seconds in which money appeared or vanished", wrong, 0, "");
		Say("O23", "seconds in which somebody starved", poor, 0, "");
		Say("O21", $"the rate is outside of its limits: {money.Rate}", money.Rate is var rate && rate >= Economy.LowestRate && rate <= Economy.HighestRate);

		// The rate follows the treasury.
		void Move(int treasury)
		{
			Set(workers[0], "Coins", workers[0].Coins + money.Treasury - treasury);
			Set(money, "Treasury", treasury);
		}
		int before = money.Rate;
		Move(money.DailyWages / 2);
		Set(money, "Rate", 10);
		hour = 7;
		Pass(120);
		Say("O21", $"the rate does not rise with an empty treasury: {money.Rate}", money.Rate == 15);
		Set(workers[0], "Coins", workers[0].Coins + money.Treasury - 100);
		Set(money, "Treasury", 100);
		Pass(400);
		Say("O24", "the treasury has less than nothing, or money vanished", money.Treasury >= 0 && money.Total == money.Issued && wrong == 0);
		Set(money, "Issued", money.Issued + 10_000_000); // As if the place had found a fortune.
		Set(money, "Treasury", money.Treasury + 10_000_000);
		Pass(1440);
		Say("O21", $"the rate does not fall with a full treasury: {money.Rate}", money.Rate == 10);

		// Without a purse they eat all the same.
		while (hour is > 7 and < 20) // After work, so that no wages come in between.
			Pass(1);
		Persona beggar = workers[1];
		Set(money, "Treasury", money.Treasury + beggar.Coins);
		Set(beggar, "Coins", 0);
		beggar.Food = 30;
		Pass(2);
		Say("O23", "somebody without money gets nothing to eat", beggar.Food > 60 && beggar.Coins == 0);

		// Saved.
		var saved = new TagCompound();
		money.Save(saved);
		var again = (Economy)Activator.CreateInstance(typeof(Economy));
		again.Load(TagIO.FromStream(Pack(saved)));
		Say("O25", "money is not saved", again.Issued == money.Issued && again.Treasury == money.Treasury && again.Rate == money.Rate && again.Today == money.Today && again.Yesterday == money.Yesterday);
		var list = new TagCompound();
		people.Save(list);
		Say("O25", "the purses are not saved", list.GetList<TagCompound>("people").Select(who => who.GetInt("coins")).SequenceEqual(people.All.Select(who => who.Coins)));

		// With bodies: the purser goes from one to the next.
		while (hour is > 7.9f or < 7.8f)
			Pass(1);
		foreach (Order order in board.All.ToList())
			board.End(order, false);
		foreach (Persona who in people.All)
			who.Food = who.Energy = 100;
		player.Center = place.Center;
		int most = 0, visits = 0, seconds = 0;
		bool isClose = true;
		foreach (Persona who in people.All.Where(who => who.Coins < 1000)) // Whoever has no money owes nothing.
		{
			Set(money, "Issued", money.Issued + 1000 - who.Coins);
			Set(who, "Coins", 1000);
		}
		// The day begins here, and not in the middle of the walk: who owes is known before anybody is visited.
		typeof(Economy).GetMethod("BeginDay", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(money, null);
		Dictionary<int, int> owed = people.All.ToDictionary(who => who.Id, who => who.Owes);
		List<int> owing = people.All.Where(who => who.Owes > 0 && who != purser).Select(who => who.Id).ToList();
		for (; seconds < 400 && board.All.Any(order => order is CollectTaxes); seconds++)
		{
			hour += 1 / 60f;
			SetHour(hour);
			Live(place, 1);
			foreach (Persona who in people.All)
			{
				if (owed.GetValueOrDefault(who.Id) > 0 && who.Owes == 0 && who != purser)
				{
					visits++;
					isClose &= people.BodyOf(who) is NPC one && people.BodyOf(purser) is NPC other && Math.Abs(one.Center.X - other.Center.X) < 160;
				}
				owed[who.Id] = who.Owes;
			}
			most = Math.Max(most, money.Carried);
			wrong += money.Total != money.Issued ? 1 : 0;
		}
		Say("O20", $"the tax collector does not visit everybody: {visits} of {owing.Count} in {seconds} s", owing.Count >= 6 && visits == owing.Count && isClose);
		Say("O20", "the money does not come to the hall", most > 0 && money.Carried == 0 && people.BodyOf(purser) is NPC body && Math.Abs(body.Center.X / 16 - Left - 58) < 16);
		Say("O25", "money appeared or vanished during the visits", wrong, 0, "");

		// Without a tax collector the chief goes.
		people.Remove(purser);
		Say("O25", "the money of somebody who leaves is gone", money.Total == money.Issued);
		Say("O20", "nobody collects without a tax collector", PostedSuits(board, chief) > 0);

		var caller = new Caller(player);
		Get<PlaceCommand>().Action(caller, "", new[] { "economy" });
		Say("O26", "the command says nothing about the money: " + caller.Said, caller.Said.Contains($"{money.Rate}%"));

		(Main.dayTime, Main.time, Main.netMode) = (day, time, mode);
		Atlas.Remove(place);
	}

	private static float PostedSuits(Board board, Persona who)
	{
		Order order = board.Post(new CollectTaxes());
		float suits = order.Suits(who);
		board.End(order, false);
		return suits;
	}

	private static System.IO.MemoryStream Pack(TagCompound tag)
	{
		var stream = new System.IO.MemoryStream();
		TagIO.ToStream(tag, stream);
		stream.Position = 0;
		return stream;
	}
}
