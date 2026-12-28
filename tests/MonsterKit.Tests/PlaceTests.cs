using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Core;

namespace MonsterKit.Tests;

/// <summary>The parts of PlaceKit that need no game.</summary>
public static class PlaceTests
{
	[Test("R1")]
	public static void Index_agrees_with_asking_everybody()
	{
		var random = new Random(5);
		string[] names = Enumerable.Range(0, 60).Select(i => "p" + i).ToArray(); // The same objects each time.
		var index = new AreaIndex<string>();
		var all = new Dictionary<string, Rectangle>();
		for (int round = 0; round < 300; round++)
		{
			string name = names[random.Next(names.Length)];
			if (all.Remove(name, out Rectangle old))
				index.Remove(old, name);
			else
				index.Add(all[name] = new Rectangle(random.Next(500), random.Next(300), random.Next(1, 200), random.Next(1, 90)), name);
			for (int i = 0; i < 30; i++)
			{
				(int x, int y) = (random.Next(-10, 700), random.Next(-10, 400));
				var here = all.Where(place => place.Value.Contains(x, y)).Select(place => place.Value.Width * place.Value.Height).ToList();
				string found = index.At(x, y);
				Check.Equal(here.Count == 0 ? -1 : here.Min(), found == null ? -1 : all[found].Width * all[found].Height, "size of the place found");
			}
		}
	}

	[Test("R8")]
	public static void Wars_end_by_absence()
	{
		var ledger = new Ledger();
		Check.True(ledger.Declare("a") && !ledger.Declare("a") && ledger.Declare("event", lasting: true), "declared");
		bool isNear = false;
		for (int i = 0; i < 9; i++)
			Check.True(!ledger.Tick(side => isNear, 10, 5), "too early");
		isNear = true;
		ledger.Tick(side => isNear, 10, 5); // Came back.
		isNear = false;
		for (int i = 0; i < 9; i++)
			Check.True(!ledger.Tick(side => isNear, 10, 5), "the time begins again");
		Check.True(ledger.Tick(side => isNear, 10, 5) && !ledger.IsEnemy("a") && ledger.HoldsGrudge("a"), "peace with a grudge");
		for (int i = 0; i < 5; i++)
			ledger.Tick(side => isNear, 10, 5);
		Check.True(!ledger.HoldsGrudge("a") && ledger.IsEnemy("event"), "forgiven, but the event goes on");
		Check.True(ledger.MakePeace("event", 0) && !ledger.HoldsGrudge("event"), "ends without a grudge");
	}

	[Test("R9")]
	public static void Only_aimed_attacks_are_meant()
	{
		foreach (Attack attack in Enum.GetValues<Attack>())
		{
			Check.True(AttackRules.IsMeant(attack, isMarked: true), "a marked target is always meant");
			Check.Equal(attack is Attack.Swing or Attack.Shot, AttackRules.IsMeant(attack, isMarked: false), attack.ToString());
		}
	}

	[Test("J11")]
	public static void A_lottery_is_fair_and_costs_the_same_for_many()
	{
		var lottery = new Lottery<int>();
		Check.True(!lottery.Draw(0, out _), "an empty one draws something");
		lottery.Add(1, 0.1);
		lottery.Add(2, 0);
		lottery.Add(3, 0.3);
		var random = new Random(5);
		var counts = new int[4];
		for (int i = 0; i < 100_000; i++)
			counts[lottery.Draw(random.NextDouble(), out int what) ? what : 0]++;
		Check.True(Math.Abs(counts[0] - 60_000) < 900 && Math.Abs(counts[1] - 10_000) < 500 && counts[2] == 0 && Math.Abs(counts[3] - 30_000) < 800, string.Join(" ", counts));
		lottery.Add(4, 1);
		Check.True(Enumerable.Range(0, 1000).All(i => lottery.Draw(i / 1000.0, out _)), "nothing happens although it is certain");

		lottery.Clear();
		for (int i = 0; i < 10_000; i++)
			lottery.Add(i, 0.00001);
		Check.True(lottery.Draw(0, out int first) && first == 0 && lottery.Draw(0.0999999, out int last) && last == 9999 && !lottery.Draw(0.2, out _), "the ends of a large one");
		double best = double.MaxValue;
		for (int round = 0; round < 20; round++)
		{
			long start = System.Diagnostics.Stopwatch.GetTimestamp();
			for (int i = 0; i < 1000; i++)
				lottery.Draw(i / 10_000.0, out _);
			best = Math.Min(best, System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds);
		}
		Check.True(best < 1, $"{best:F3} ms for 1000 draws from 10000");
	}

	public static void I20_sites_are_spread_evenly_and_no_kind_is_left_out()
	{
		var random = new Random(3);
		for (int world = 0; world < 50; world++)
		{
			var sites = new List<Site<int>>();
			for (int x = 0; x < 6000; x += 40)
				sites.Add(new(x, x, x is > 2000 and < 2300 ? "rare" : random.Next(4) == 0 ? "other" : "plain", 0.1f + random.NextSingle() * 0.9f));
			List<Site<int>> chosen = Spread.Choose(sites, 0, 6000, 6, 420);
			Check.True(chosen.Count == 6, $"{chosen.Count} of 6");
			Check.True(chosen.Zip(chosen.Skip(1)).All(two => two.Second.Middle - two.First.Middle >= 500), "too close: " + string.Join(" ", chosen.Select(site => site.Middle)));
			Check.True(chosen.Select(site => site.Kind).Distinct().Count() == 3, "a kind is missing");
			Check.True(chosen.SequenceEqual(Spread.Choose(sites, 0, 6000, 6, 420)), "not the same again");
		}
		Check.True(Spread.Choose(new List<Site<int>>(), 0, 6000, 6).Count == 0, "sites out of nothing");
	}
}
