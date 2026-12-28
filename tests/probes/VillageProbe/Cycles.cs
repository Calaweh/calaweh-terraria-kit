using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Life;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;

namespace VillageProbe;

/// <summary>Thirty days in the deep town while nobody looks: does every kind of work go on? Only with VILLAGE_PART=cycle.</summary>
public partial class Recorder
{
	private IEnumerable<int> Cycle(Place place)
	{
		const int days = 30, last = 5;
		foreach (Job job in PlaceContent.All<Job>())
		{
			foreach (Product product in job.Products.Where(product => product.From.Length == 0 && Source.Of(product) == null))
				Say("EC6", $"{job.Name} makes {new Item(product.Item).Name} out of nothing", 1);
		}
		Say("EC6", "no jobs were looked at", PlaceContent.All<Job>().Count > 10 ? 0 : 1);

		var (people, money, store, garden, lodes) = (place.Get<Population>(), place.Get<Economy>(), place.Get<Storehouse>(), place.Get<Garden>(), place.Get<Lodes>());
		garden.Look();
		Source[] used = people.All.SelectMany(who => who.Job.Products).Select(Source.Of).Where(source => source != null).Distinct().ToArray();
		Dictionary<Source, float> before = used.ToDictionary(source => source, source => source.Left(place));
		int[] ores = { ItemID.IronOre, ItemID.CopperOre };
		int treesBefore = garden.Trees.Count(Garden.IsTree), wrong = 0, starved = 0, felled = 0, dug = 0, grown = 0;
		var paid = new Dictionary<int, int>();
		float hour = 6;
		var watch = Stopwatch.StartNew();
		for (int second = 0; second < days * 1440; second++)
		{
			Visitor.Bottom = new Vector2(60, 100) * 16;
			hour = (hour + 1 / 60f) % 24;
			SetHour(hour);
			Main.raining = false;
			bool isLate = second >= (days - last) * 1440;
			Dictionary<int, int> purse = isLate ? people.All.ToDictionary(who => who.Id, who => who.Coins) : null;
			Atlas.UpdateSecond(place);
			if (isLate)
			{
				foreach (Persona who in people.All)
					paid[who.Id] = paid.GetValueOrDefault(who.Id) + Math.Max(0, who.Coins - purse.GetValueOrDefault(who.Id));
				starved = Math.Max(starved, people.All.Count(who => who.Food < 10));
			}
			wrong += money.Total != money.Issued ? 1 : 0;
			if (second % 1440 == 0)
			{
				grown = Math.Max(grown, lodes.All.Sum(lode => lode.Grown));
				// Somebody needs it: otherwise the storehouse is full and nobody has a reason to work.
				dug += ores.Sum(ore => store.Take(ore, 25));
				felled += store.Take(ItemID.Wood, 40);
				if (second % (5 * 1440) == 0)
					Say("info", $"day {second / 1440}", $"treasury {money.Treasury / 100} of {money.Issued / 100} silver, ore used {dug}, wood used {felled}, in lodes {string.Join("+", lodes.All.Select(lode => lode.Grown))}, trees {garden.Trees.Count(Garden.IsTree)} of {garden.Trees.Count}, food {store.Count(Living.IsFood)}, {watch.ElapsedMilliseconds} ms");
			}
			if (second % 60 == 59)
				yield return 1;
		}
		foreach (Source source in used)
			Say("EC7", $"{source.Name}: less than half of what there was ({before[source]:F2}, now {source.Left(place):F2})", source.Left(place) >= Math.Min(before[source], 1) / 2 ? 0 : 1);
		Say("EC7", $"trees: {treesBefore} before, {garden.Trees.Count(Garden.IsTree)} of {garden.Trees.Count} now", garden.Trees.Count(Garden.IsTree) * 2 >= treesBefore ? 0 : 1);
		Say("EC7", "people without wages in the last days", people.All.Count(who => paid.GetValueOrDefault(who.Id) == 0));
		Say("EC7", "people who starve in the last days", starved);
		Say("EC4", $"the miners have no lodes: {lodes.All.Count}, ore used {dug}", lodes.All.Count > 0 && grown > 5 ? 0 : 1);
		Say("EC9", "seconds in which money appeared or vanished", wrong);
		foreach (Persona who in people.All.Where(who => paid.GetValueOrDefault(who.Id) == 0))
			Say("info", $"no wages for {who.Job.Name}", $"{who.Coins} copper, {who.Order?.GetType().Name}");
		Finish("report");
	}
}
