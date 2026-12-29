using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PathKit.Game;
using PlaceKit.Life;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using WorldTravel.Villages;

namespace VillageProbe;

/// <summary>Two days in the deep town: one while nobody looks, and a working day with everybody on their feet. Only with VILLAGE_PART=economy.</summary>
public partial class Recorder
{
	private static readonly int[] cooked = { ItemID.BowlofSoup, ItemID.PumpkinPie, ItemID.FruitSalad };

	private static void SetHour(float hour)
	{
		Main.dayTime = hour is >= 4.5f and < 19.5f;
		Main.time = (Main.dayTime ? hour - 4.5f : (hour + 24 - 19.5f) % 24) * 3600;
	}

	private IEnumerable<int> EconomyDays(Place place)
	{
		(Population people, Economy money, Storehouse store) = (place.Get<Population>(), place.Get<Economy>(), place.Get<Storehouse>());
		foreach ((string job, int count) in new[] { (nameof(Cook), 2), (nameof(TaxCollector), 1), (nameof(Mayor), 1) })
			Say("O19", $"wrong number of {job}", Math.Abs(people.All.Count(who => who.Job.Name == job) - count));
		int wrong = 0, starved = 0;
		float hour = 6;
		void Second()
		{
			hour = (hour + 1 / 60f) % 24;
			SetHour(hour);
			Main.raining = false;
			wrong += money.Total != money.Issued ? 1 : 0;
			starved = Math.Max(starved, people.All.Count(who => who.Food < 10));
		}
		int Food() => store.Count(Living.IsFood);

		// Nobody is near.
		int foodBefore = Food();
		for (int i = 0; i < 1440; i++)
		{
			Visitor.Bottom = new Vector2(60, 100) * 16;
			Second();
			Atlas.UpdateSecond(place);
		}
		Say("O24", "people without wages after a day", people.All.Count(who => who.Coins == 0));
		Say("O19", "nothing was cooked on the first day", cooked.Sum(store.Count) > 0 ? 0 : 1);
		Say("info", "food in the storehouse, before and after a day; cooked; treasury in silver", $"{foodBefore}, {Food()}; {cooked.Sum(store.Count)}; {money.Treasury / 100}; {money.Today}");
		for (int i = 0; i < 100; i++) // Until half past seven.
		{
			Second();
			Atlas.UpdateSecond(place);
		}

		List<Resident> bodies = new();
		for (int i = 0; i < 600 && bodies.Count < people.All.Count; i++)
		{
			SetHour(hour);
			Visit(place);
			yield return 1;
			bodies = Main.npc.Where(npc => npc.active && npc.ModNPC is Resident body && body.Home == place).Select(npc => (Resident)npc.ModNPC).ToList();
		}
		Say("O24", "people who do not appear", people.All.Count - bodies.Count);
		(int meals, int soups, int most, int seconds, int delivered) = (0, 0, 0, 0, -1);
		Dictionary<int, float> fed = people.All.ToDictionary(who => who.Id, who => who.Food);
		HashSet<int> owing = new(), paid = new();
		int atTable = 0;
		int cookedBefore = cooked.Sum(store.Count);
		for (; seconds < 820 && (seconds < 540 || delivered < 0); seconds++) // The working day. The tax collector may need the evening.
		{
			Second();
			Atlas.UpdateSecond(place);
			foreach (Persona who in people.All)
			{
				if (who.Owes > 0)
					owing.Add(who.Id);
				else if (owing.Contains(who.Id))
					paid.Add(who.Id);
			}
			for (int i = 0; i < 60; i++)
			{
				Tick();
				Paths.Planner?.Update(1000); // Every way at once: what happens must not depend on how fast this computer is.
				foreach (Resident body in bodies)
				{
					float before = body.Persona.Food;
					body.NPC.UpdateNPC(body.NPC.whoAmI);
					if (body.Persona.Food <= before + 30)
						continue;
					meals++;
					atTable += place.SpotsOf(EatMeal.Table).Any(spot => Vector2.Distance(spot.World, body.NPC.Bottom) < 80) ? 1 : 0;
				}
			}
			most = Math.Max(most, money.Carried);
			if (delivered < 0 && most > 0 && money.Carried == 0)
				delivered = seconds;
		}
		soups = cooked.Sum(store.Count) - cookedBefore;
		Say("O20", "people who owed taxes and did not pay on foot in one day", owing.Count - paid.Count);
		Say("O20", "nobody owed anything", owing.Count > 30 ? 0 : 1);
		Say("O20", "the taxes did not come to the hall", delivered >= 0 ? 0 : 1);
		Say("O23", "nobody ate, or not at a table", meals > 0 && atTable * 10 >= meals * 9 ? 0 : 1);
		Say("O23", "people who starved", starved);
		Say("O25", "seconds in which money appeared or vanished", wrong);
		Say("info", "owed, paid, seconds until the money was in the hall, meals, at a table, dishes more", $"{owing.Count}, {paid.Count}, {delivered}, {meals}, {atTable}, {soups}");
		Say("info", "day", $"{money.Today}; rate {money.Rate}; treasury {money.Treasury / 100} silver of {money.Issued / 100}; daily wages {money.DailyWages / 100}");
		foreach (Persona who in people.All.Where(who => owing.Contains(who.Id) && !paid.Contains(who.Id)))
			Say("info", $"{who.Job.Name} did not pay, at {people.BodyOf(who)?.Bottom / 16}", (people.BodyOf(who)?.ModNPC as Resident)?.Habit?.Name);
		Persona purser = people.All.First(who => who.Job.Collects);
		Say("info", $"tax collector at {people.BodyOf(purser)?.Bottom / 16}", $"{(people.BodyOf(purser)?.ModNPC as Resident)?.Habit?.Name}, {purser.Order?.GetType().Name}");
		Finish("report");
	}
}
